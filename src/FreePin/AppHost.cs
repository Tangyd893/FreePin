using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FreePin.Imaging;
using FreePin.Models;
using FreePin.Native;
using FreePin.Services;
using FreePin.UI;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Win32;
using DrawingBitmap = System.Drawing.Bitmap;

namespace FreePin
{
    public sealed class AppHost : IDisposable
    {
        private readonly Application _application;
        private readonly SettingsService _settingsService;
        private readonly OcrService _ocr;
        private readonly SmartSelectionService _smartSelection;
        private DispatcherTimer _smartWarmTimer;
        private IntPtr _warmedForeground;
        private DateTime _lastWarmUtc;
        private AppSettings _settings;
        private CacheService _cache;
        private Window _messageWindow;
        private HotkeyManager _hotkeys;
        private TaskbarIcon _tray;
        private CaptureOverlayWindow _overlay;
        private LongCaptureWindow _longCapture;
        private CacheWindow _cacheWindow;
        private SettingsWindow _settingsWindow;
        private EditorWindow _editor;
        private readonly List<PinWindow> _pins = new List<PinWindow>();
        private PinManagerWindow _pinManager;
        private readonly System.Collections.Concurrent.BlockingCollection<BitmapSource> _cacheQueue =
            new System.Collections.Concurrent.BlockingCollection<BitmapSource>(8);
        private System.Threading.Thread _cacheWorker;
        private BitmapSource _lastSource;
        private IntPtr _previousForeground;
        private double _pinOffset;
        private bool _disposed;

        public AppHost(Application application)
        {
            _application = application ?? throw new ArgumentNullException(nameof(application));
            _settingsService = new SettingsService();
            _settings = _settingsService.Load();
            _cache = new CacheService(_settings);
            _ocr = new OcrService();
            _smartSelection = new SmartSelectionService();
        }

        public void Start()
        {
            try
            {
                UiTheme.Apply(_settings.ThemeId);
                CreateMessageWindow();
                CreateTray();
                try
                {
                    _settings.StartWithWindows = StartupService.IsEnabled();
                    if (_settings.StartWithWindows)
                        StartupService.RefreshCommandIfEnabled();
                }
                catch (Exception ex)
                {
                    Log.Warn("读取开机自启动状态失败: " + ex.Message);
                }
                _hotkeys = new HotkeyManager(_messageWindow);
                _hotkeys.Pressed += OnHotkey;
                var errors = new List<string>();
                if (!_hotkeys.TryApply(_settings, out errors))
                {
                    Log.Warn("初始快捷键注册失败: " + string.Join("; ", errors));
                    Notify("快捷键注册失败", string.Join("\n", errors));
                }

                _cache.Cleanup();
                NativeMethods.HideUtilityWindowsFromTaskSwitcher(
                    System.Diagnostics.Process.GetCurrentProcess().Id);

                _smartWarmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                _smartWarmTimer.Tick += (s, e) => WarmSmartSelection();
                _smartWarmTimer.Start();
                WarmSmartSelection();

                Log.Info("FreePin 已启动，OCR: " + (_ocr.IsAvailable ? _ocr.LanguageName : "不可用"));
                Log.Info("显示环境：" + NativeMethods.DescribeDpiContext());
            }
            catch (Exception ex)
            {
                Log.Error("FreePin 启动失败", ex);
                MessageBox.Show("FreePin 启动失败：\n" + ex.Message, "FreePin",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                _application.Shutdown();
            }
        }

        private void CreateMessageWindow()
        {
            _messageWindow = new Window
            {
                Title = "FreePin",
                Width = 1,
                Height = 1,
                Left = -30000,
                Top = -30000,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize
            };
            _messageWindow.Show();
            NativeMethods.MarkToolWindow(new WindowInteropHelper(_messageWindow).Handle);
        }

        private void CreateTray()
        {
            _tray = new TaskbarIcon
            {
                Icon = ImageUtil.LoadTrayIcon(),
                ToolTipText = "FreePin · 左键截图，右键菜单",
                NoLeftClickDelay = true
            };
            _tray.TrayLeftMouseUp += (s, e) => StartScreenshotFromTray();
            UpdateTrayMenu();
        }

        private void UpdateTrayMenu()
        {
            if (_tray == null)
                return;

            var menu = new ContextMenu();
            menu.Items.Add(TrayItem("截图", _settings.ScreenshotHotkey.Display, () => StartScreenshotFromTray()));
            menu.Items.Add(TrayItem("全屏截图", _settings.FullscreenHotkey.Display, () => StartScreenshotFromTray(true)));
            menu.Items.Add(TrayItem("贴图", _settings.PinHotkey.Display, PinFromClipboard));
            menu.Items.Add(TrayItem("贴图管理", null, ShowPinManager));
            menu.Items.Add(TrayItem("最近截图", _settings.CacheHotkey.Display, ShowCache));
            menu.Items.Add(new Separator());
            menu.Items.Add(TrayItem("设置", null, ShowSettings));
            menu.Items.Add(new Separator());
            menu.Items.Add(TrayItem("退出 FreePin", null, Exit));
            UiTheme.StyleContextMenu(menu);
            _tray.ContextMenu = menu;
            _tray.ToolTipText = "FreePin · 左键截图，右键菜单";
        }

        private static MenuItem TrayItem(string header, string gesture, Action action)
        {
            var item = new MenuItem
            {
                Header = header,
                InputGestureText = gesture ?? string.Empty,
                FontFamily = UiTheme.UiFont,
                Foreground = UiTheme.Brush(UiTheme.Foreground)
            };
            item.Click += (s, e) => action();
            return item;
        }

        private void OnHotkey(HotkeyAction action)
        {
            if (_disposed || _settingsWindow != null)
                return;

            switch (action)
            {
                case HotkeyAction.Screenshot:
                    StartScreenshotFromTray();
                    break;
                case HotkeyAction.Fullscreen:
                    StartScreenshotFromTray(true);
                    break;
                case HotkeyAction.Pin:
                    PinFromClipboard();
                    break;
                case HotkeyAction.Cache:
                    ShowCache();
                    break;
            }
        }

        private async void StartScreenshotFromTray(bool fullScreen = false)
        {
            if (_disposed || _settingsWindow != null)
                return;

            // Let the tray menu close before capturing the screen.
            await System.Threading.Tasks.Task.Delay(120);
            StartScreenshot(fullScreen);
        }

        private void WarmSmartSelection()
        {
            if (_disposed || _overlay != null || !_settings.SmartSelectionEnabled)
                return;

            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return;
            if (foreground == _warmedForeground &&
                DateTime.UtcNow - _lastWarmUtc < TimeSpan.FromSeconds(8))
            {
                return;
            }

            _warmedForeground = foreground;
            _lastWarmUtc = DateTime.UtcNow;
            _smartSelection.PrefetchWindow(foreground);
        }

        private void StartScreenshot(bool fullScreen = false)
        {
            if (_disposed)
                return;
            if (_overlay != null && _overlay.IsVisible)
            {
                _overlay.Activate();
                return;
            }

            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                // Start warming the foreground window's accessibility tree
                // while the screen bitmap is being captured.
                if (_settings.SmartSelectionEnabled && !fullScreen)
                    _smartSelection.PrefetchForeground();
                _previousForeground = NativeMethods.GetForegroundWindow();
                ScreenFrame frame = ScreenCapture.CaptureVirtualScreen();
                long captureMs = clock.ElapsedMilliseconds;

                CaptureStyle style = CreateInitialCaptureStyle();
                bool smartSelection = _settings.SmartSelectionEnabled && !fullScreen;
                string saveHint = _settings.OutputAskEachTime ? null : _settings.OutputDirectory;

                if (_overlay == null)
                {
                    var overlay = new CaptureOverlayWindow(frame, frame.Scale, OnCaptureResult, style,
                        smartSelection, _smartSelection, _settings.CaptureDimOpacity,
                        _settings.ExitHotkey, fullScreen, saveHint);
                    long builtMs = clock.ElapsedMilliseconds;
                    _overlay = overlay;
                    overlay.Suspended += (s, e) => OnOverlaySuspended(overlay);
                    overlay.Closed += (s, e) =>
                    {
                        if (ReferenceEquals(_overlay, overlay))
                            _overlay = null;
                    };
                    EventHandler onFirstRendered = null;
                    onFirstRendered = (s, e) =>
                    {
                        overlay.ContentRendered -= onFirstRendered;
                        Log.Info("截图已就绪：抓屏 " + captureMs + " ms，构造 " + (builtMs - captureMs) +
                                 " ms，覆盖层显示 " + clock.ElapsedMilliseconds + " ms，画面 " +
                                 frame.Bounds.Width + "×" + frame.Bounds.Height + " @" +
                                 frame.Scale.ToString("0.##"));
                    };
                    overlay.ContentRendered += onFirstRendered;
                    overlay.Show();
                    overlay.Activate();
                }
                else
                {
                    _overlay.Reopen(frame, style, fullScreen, smartSelection, _settings.ExitHotkey,
                        _settings.CaptureDimOpacity, saveHint);
                    Log.Info("截图已就绪：抓屏 " + captureMs + " ms，复用覆盖层 " +
                             clock.ElapsedMilliseconds + " ms，画面 " + frame.Bounds.Width + "×" +
                             frame.Bounds.Height + " @" + frame.Scale.ToString("0.##"));
                }
            }
            catch (Exception ex)
            {
                Log.Error("启动截图失败", ex);
                Notify("截图失败", ex.Message);
            }
        }

        private void OnOverlaySuspended(CaptureOverlayWindow overlay)
        {
            SaveCaptureStyle(overlay.CurrentStyle);

            // OCR and long capture open a result window right away. Handing the
            // foreground back to the previous app first would make that window
            // fail to activate and stay hidden behind it, so keep focus until the
            // result window has been shown.
            CaptureAction? action = overlay.LastAction;
            if (action == CaptureAction.Ocr || action == CaptureAction.LongCapture)
                return;

            RestorePreviousForeground();
        }

        private void RestorePreviousForeground()
        {
            if (_previousForeground == IntPtr.Zero)
                return;
            try
            {
                NativeMethods.SetForegroundWindow(_previousForeground);
            }
            catch
            {
                // focus restoration is best effort
            }
        }

        private CaptureStyle CreateInitialCaptureStyle()
        {
            var style = new CaptureStyle();
            if (_settings.RememberCaptureStyle)
            {
                style.Color = CaptureStyle.ParseColor(_settings.CaptureColor, style.Color);
                style.Thickness = _settings.CaptureThickness;
            }
            return style;
        }

        private void SaveCaptureStyle(CaptureStyle style)
        {
            if (!_settings.RememberCaptureStyle || style == null)
                return;

            string color = CaptureStyle.ToHex(style.Color);
            double thickness = style.Thickness;
            // Every capture used to rewrite settings.json even when the user did
            // not change the pen color or thickness.
            if (string.Equals(_settings.CaptureColor, color, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(_settings.CaptureThickness - thickness) < 0.01)
            {
                return;
            }

            _settings.CaptureColor = color;
            _settings.CaptureThickness = thickness;
            try
            {
                _settingsService.Save(_settings);
            }
            catch (Exception ex)
            {
                Log.Warn("保存截图样式失败: " + ex.Message);
            }
        }

        private void OnCaptureResult(CaptureResult result)
        {
            if (result == null || result.Source == null)
            {
                if (result != null && result.Image != null)
                    result.Image.Dispose();
                return;
            }

            _lastSource = result.Source;

            // Queue the cache write first: it runs on a background thread, so the
            // capture still lands in "最近截图" even if copying to the clipboard
            // fails or the user cancels a save dialog.
            QueueCache(result.Source);

            try
            {
                switch (result.Action)
                {
                    case CaptureAction.Copy:
                        CopyCapture(result.Source);
                        break;

                    case CaptureAction.Pin:
                        ShowPin(result.Source);
                        break;

                    case CaptureAction.Save:
                        SaveCapture(result.Source);
                        break;

                    case CaptureAction.SaveAs:
                        SaveCaptureAs(result.Source);
                        break;

                    case CaptureAction.Ocr:
                        ShowOcr(result.Source);
                        break;

                    case CaptureAction.LongCapture:
                        StartLongCapture(result);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("处理截图结果失败", ex);
                Notify("截图处理失败", ex.Message);
                if (result.Image != null)
                    result.Image.Dispose();
            }
        }

        private void CopyCapture(BitmapSource source)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                ImageUtil.CopyToClipboard(source);
                watch.Stop();
                Log.Info("截图已复制: " + source.PixelWidth + " × " + source.PixelHeight +
                         "，耗时 " + watch.ElapsedMilliseconds + " ms");
                Toast.Show("已复制  " + source.PixelWidth + " × " + source.PixelHeight);
            }
            catch (Exception ex)
            {
                watch.Stop();
                Log.Error("复制到剪贴板失败", ex);
                Toast.Show(_cache.Enabled
                    ? "剪贴板被其他程序占用，未能复制；已存入最近截图"
                    : "剪贴板被其他程序占用，未能复制");
            }
        }

        private void QueueCache(BitmapSource source)
        {
            if (source == null || !_cache.Enabled)
                return;

            try
            {
                EnsureCacheWorker();
                _cacheQueue.TryAdd(source);
            }
            catch (Exception ex)
            {
                Log.Warn("排队写入最近截图缓存失败: " + ex.Message);
            }
        }

        private void EnsureCacheWorker()
        {
            if (_cacheWorker != null)
                return;

            _cacheWorker = new System.Threading.Thread(CacheWorkerLoop)
            {
                IsBackground = true,
                Name = "FreePin Cache Writer"
            };
            _cacheWorker.Start();
        }

        private void CacheWorkerLoop()
        {
            try
            {
                foreach (BitmapSource source in _cacheQueue.GetConsumingEnumerable())
                {
                    try
                    {
                        _cache.Save(source);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("写入最近截图缓存失败: " + ex.Message);
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // shutting down
            }
            catch (InvalidOperationException)
            {
                // queue completed
            }
        }

        private async void ShowOcr(BitmapSource source)
        {
            if (source == null)
                return;
            if (!_ocr.IsAvailable)
            {
                Notify("无法识别文字", "系统未安装可用的 OCR 语言。");
                return;
            }

            try
            {
                Toast.Show("正在识别文字…");
                var clock = System.Diagnostics.Stopwatch.StartNew();
                string text = await _ocr.RecognizeAsync(source);
                clock.Stop();
                int characters = (text ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty).Length;
                Log.Info("文字识别完成：" + clock.ElapsedMilliseconds + " ms，" + characters + " 字");

                if (characters == 0)
                {
                    Toast.Show("没有识别到文字");
                    return;
                }

                var window = new TextResultWindow(source, text, _ocr.LanguageName);
                window.Closed += (s, e) => RestorePreviousForeground();
                UiTheme.ShowInFront(window);
            }
            catch (Exception ex)
            {
                Log.Error("OCR 识别失败", ex);
                Notify("OCR 识别失败", ex.Message);
            }
        }

        private void OpenEditor(DrawingBitmap image, BitmapSource source, bool ocr)
        {
            try
            {
                _editor = new EditorWindow(image, source, ScreenCapture.PrimaryScale, _ocr,
                    ShowPin, ocr);
                _editor.Closed += (s, e) => _editor = null;
                _editor.Show();
                _editor.Activate();
            }
            catch (Exception ex)
            {
                if (image != null)
                    image.Dispose();
                throw new InvalidOperationException("打开编辑器失败：" + ex.Message, ex);
            }
        }

        private void StartLongCapture(CaptureResult result)
        {
            if (_longCapture != null)
            {
                result.Image.Dispose();
                Notify("长截图正在进行", "请先完成或取消当前长截图。");
                return;
            }

            try
            {
                _longCapture = new LongCaptureWindow(result.ScreenBounds, result.Image, OnLongCaptureCompleted);
                _longCapture.Closed += (s, e) => _longCapture = null;
                _longCapture.Show();
            }
            catch (Exception ex)
            {
                result.Image.Dispose();
                Log.Error("启动长截图失败", ex);
                Notify("长截图失败", ex.Message);
            }
        }

        private void OnLongCaptureCompleted(LongCaptureResult result)
        {
            if (result == null || result.Image == null || result.Source == null)
                return;

            _lastSource = result.Source;
            QueueCache(result.Source);
            try
            {
                var window = new ImageResultWindow(result.Source, SaveCapture, SaveCaptureAs,
                    ShowPin, ShowOcr);
                window.Closed += (s, e) => RestorePreviousForeground();
                UiTheme.ShowInFront(window);
            }
            catch (Exception ex)
            {
                Log.Error("显示长截图结果失败", ex);
                Notify("长截图失败", ex.Message);
            }
        }

        private void SaveCapture(BitmapSource source)
        {
            if (source == null)
                return;

            string format = NormalizeOutputFormat(_settings.OutputFormat);
            string extension = format == "jpg" ? ".jpg" : ".png";
            string fileName = "FreePin_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + extension;
            string targetPath;

            bool ask = _settings.OutputAskEachTime || string.IsNullOrWhiteSpace(_settings.OutputDirectory);
            if (ask)
            {
                var dialog = new SaveFileDialog
                {
                    Title = "保存截图",
                    Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg",
                    FilterIndex = format == "jpg" ? 2 : 1,
                    DefaultExt = extension,
                    AddExtension = true,
                    FileName = fileName,
                    InitialDirectory = Directory.Exists(_settings.OutputDirectory)
                        ? _settings.OutputDirectory
                        : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
                };
                if (!ShowSaveDialog(dialog))
                    return;
                targetPath = dialog.FileName;
                string selectedFormat = Path.GetExtension(targetPath).Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                    ? "jpg" : "png";
                format = selectedFormat;
            }
            else
            {
                string dir = _settings.OutputDirectory;
                try
                {
                    Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    Log.Error("创建保存目录失败", ex);
                    Notify("保存失败", "无法创建默认保存目录：" + ex.Message);
                    return;
                }
                targetPath = Path.Combine(dir, fileName);
            }

            SaveToPath(source, targetPath, format);
        }

        /// <summary>
        /// Encodes and writes on a background thread: a long screenshot can be
        /// several megapixels and take hundreds of milliseconds to turn into a
        /// PNG, which used to freeze the result window until the toast appeared.
        /// </summary>
        private async void SaveToPath(BitmapSource source, string targetPath, string format)
        {
            if (source == null || string.IsNullOrWhiteSpace(targetPath))
                return;

            try
            {
                BitmapSource frame = source;
                if (!frame.IsFrozen)
                {
                    if (!frame.CanFreeze)
                    {
                        // Something mutable slipped through; write it on the UI
                        // thread rather than crossing threads with it.
                        ImageUtil.SaveImage(frame, targetPath, format, _settings.OutputJpegQuality);
                        Log.Info("截图已保存: " + targetPath);
                        Toast.Show("已保存到  " + targetPath);
                        return;
                    }
                    frame.Freeze();
                }

                int quality = _settings.OutputJpegQuality;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                await System.Threading.Tasks.Task.Run(
                    () => ImageUtil.SaveImage(frame, targetPath, format, quality));
                clock.Stop();

                Log.Info("截图已保存: " + targetPath + "（编码 " + clock.ElapsedMilliseconds + " ms）");
                Toast.Show("已保存到  " + targetPath);
            }
            catch (Exception ex)
            {
                Log.Error("保存截图失败", ex);
                Notify("保存失败", ex.Message);
            }
        }

        private static bool ShowSaveDialog(SaveFileDialog dialog)
        {
            if (dialog == null)
                return false;

            // Attach the common dialog to the active FreePin window, otherwise
            // the borderless result window can cover the dialog.
            var owner = Application.Current == null
                ? null
                : Application.Current.Windows.OfType<Window>()
                    .FirstOrDefault(w => w.IsVisible && w.IsActive);
            return owner != null ? dialog.ShowDialog(owner) == true : dialog.ShowDialog() == true;
        }

        private void SaveCaptureAs(BitmapSource source)
        {
            if (source == null)
                return;

            string format = NormalizeOutputFormat(_settings.OutputFormat);
            string extension = format == "jpg" ? ".jpg" : ".png";
            var dialog = new SaveFileDialog
            {
                Title = "另存为",
                Filter = "PNG 图片 (*.png)|*.png|JPEG 图片 (*.jpg)|*.jpg",
                FilterIndex = format == "jpg" ? 2 : 1,
                DefaultExt = extension,
                AddExtension = true,
                FileName = "FreePin_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + extension,
                InitialDirectory = Directory.Exists(_settings.OutputDirectory)
                    ? _settings.OutputDirectory
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };

            if (!ShowSaveDialog(dialog))
                return;

            string targetPath = dialog.FileName;
            string selectedFormat = Path.GetExtension(targetPath).Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                ? "jpg" : "png";
            SaveToPath(source, targetPath, selectedFormat);
        }

        private static string NormalizeOutputFormat(string value)
        {
            return string.Equals(value, "jpg", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "jpeg", StringComparison.OrdinalIgnoreCase) ? "jpg" : "png";
        }

        private void PinFromClipboard()
        {
            if (_disposed)
                return;
            try
            {
                BitmapSource source = _lastSource;
                if (source == null && Clipboard.ContainsImage())
                {
                    source = Clipboard.GetImage();
                    if (source != null && source.CanFreeze)
                        source.Freeze();
                }

                if (source == null)
                {
                    var latest = _cache.List().FirstOrDefault();
                    if (latest != null)
                        source = ImageUtil.LoadBitmapSource(latest.Path);
                }

                if (source == null)
                {
                    Notify("没有可贴图的内容", "先按 Ctrl+1 截图，或把图片复制到剪贴板。");
                    return;
                }

                ShowPin(source);
            }
            catch (Exception ex)
            {
                Log.Error("贴图失败", ex);
                Notify("贴图失败", ex.Message);
            }
        }

        private void ShowPin(BitmapSource source)
        {
            if (source == null)
                return;

            var pin = new PinWindow(source, ScreenCapture.PrimaryScale,
                _settings.PinDoubleClickCloses, ShowOcr)
            {
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            Rect area = SystemParameters.WorkArea;
            double maxWidth = area.Width * 0.72;
            double maxHeight = area.Height * 0.72;
            double fit = Math.Min(1, Math.Min(maxWidth / pin.Width, maxHeight / pin.Height));
            if (fit < 1)
                pin.ApplyInitialFit(fit);
            _pinOffset = (_pinOffset + 22) % 154;
            pin.Left = area.Left + Math.Max(0, (area.Width - pin.Width) / 2) + _pinOffset;
            pin.Top = area.Top + Math.Max(0, (area.Height - pin.Height) / 2) + _pinOffset;
            _pins.Add(pin);
            pin.Closed += (s, e) => _pins.Remove(pin);
            pin.Show();
            pin.Activate();
        }

        private void ShowPinManager()
        {
            if (_pinManager != null)
            {
                _pinManager.Activate();
                _pinManager.Refresh(_pins);
                return;
            }
            _pinManager = new PinManagerWindow(_pins);
            _pinManager.Closed += (s, e) => _pinManager = null;
            UiTheme.ShowInFront(_pinManager);
        }

        private void ShowCache()
        {
            if (_disposed)
                return;
            try
            {
                if (_cacheWindow != null)
                {
                    UiTheme.ShowInFront(_cacheWindow);
                    _cacheWindow.Refresh();
                    return;
                }

                _cacheWindow = new CacheWindow(_cache);
                _cacheWindow.Closed += (s, e) => _cacheWindow = null;
                UiTheme.ShowInFront(_cacheWindow);
            }
            catch (Exception ex)
            {
                Log.Error("打开最近截图失败", ex);
                Notify("打开最近截图失败", ex.Message);
            }
        }

        public void OpenSettings()
        {
            ShowSettings();
        }

        private void ShowSettings()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }

            var draft = _settings.Clone();
            _settingsWindow = new SettingsWindow(draft, ApplySettings);
            _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            _settingsWindow.ShowDialog();
        }

        private string ApplySettings(AppSettings draft)
        {
            if (draft == null)
                return "设置无效。";

            SettingsService.Normalize(draft);
            var backup = _settings.Clone();
            var errors = new List<string>();
            if (!_hotkeys.TryApply(draft, out errors))
                return string.Join("\n", errors);

            string startupError = StartupService.Apply(draft.StartWithWindows);
            if (startupError != null)
            {
                _hotkeys.TryApply(backup, out errors);
                return startupError;
            }

            try
            {
                _settingsService.Save(draft);
            }
            catch (Exception ex)
            {
                Log.Error("保存设置失败", ex);
                _hotkeys.TryApply(backup, out errors);
                StartupService.Apply(backup.StartWithWindows);
                return "保存设置失败：" + ex.Message;
            }

            _settings = draft;
            UiTheme.Apply(draft.ThemeId);
            _cache.UpdateSettings(draft);
            UpdateTrayMenu();

            // The parked overlay is themed at construction time; drop it so the
            // next capture picks up the new palette instead of showing stale
            // toolbar colors.
            if (!string.Equals(backup.ThemeId, draft.ThemeId, StringComparison.OrdinalIgnoreCase) &&
                _overlay != null && !_overlay.IsVisible)
            {
                _overlay.Close();
                _overlay = null;
            }

            Log.Info("设置已保存");
            return null;
        }

        public void Notify(string title, string message)
        {
            try
            {
                if (_tray != null)
                {
                    _tray.ShowBalloonTip(title, message, BalloonIcon.Info);
                }
            }
            catch (Exception ex)
            {
                Log.Error("显示通知失败", ex);
            }
        }

        private void Exit()
        {
            if (_disposed)
                return;
            Dispose();
            _application.Shutdown();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            try
            {
                // Let the pending cache write finish so the most recent capture
                // is not lost when the user quits right after taking it.
                _cacheQueue.CompleteAdding();
                if (_cacheWorker != null)
                    _cacheWorker.Join(600);
            }
            catch (Exception ex)
            {
                Log.Warn("等待缓存写入线程结束失败: " + ex.Message);
            }

            try
            {
                if (_hotkeys != null)
                    _hotkeys.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error("释放快捷键失败", ex);
            }

            try
            {
                if (_overlay != null)
                    _overlay.Close();
            }
            catch
            {
                // ignored
            }

            try
            {
                if (_longCapture != null)
                    _longCapture.Close();
            }
            catch
            {
                // ignored
            }

            try
            {
                if (_tray != null)
                {
                    _tray.Dispose();
                    _tray = null;
                }
            }
            catch (Exception ex)
            {
                Log.Error("释放托盘失败", ex);
            }

            try
            {
                if (_smartWarmTimer != null)
                {
                    _smartWarmTimer.Stop();
                    _smartWarmTimer = null;
                }
            }
            catch
            {
                // ignored
            }

            try
            {
                if (_smartSelection != null)
                    _smartSelection.Dispose();
            }
            catch
            {
                // ignored
            }

            try
            {
                if (_messageWindow != null)
                    _messageWindow.Close();
            }
            catch
            {
                // ignored
            }
        }
    }
}
