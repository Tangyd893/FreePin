using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using FreePin.Native;
using System.Windows.Threading;
using FreePin.Annotations;
using FreePin.Imaging;
using FreePin.Models;
using FreePin.Services;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingRectangle = System.Drawing.Rectangle;

namespace FreePin.UI
{
    public enum CaptureAction
    {
        Copy,
        Pin,
        Save,
        SaveAs,
        Ocr,
        LongCapture,
        Cancel
    }

    public sealed class CaptureResult
    {
        public DrawingBitmap Image { get; set; }
        public BitmapSource Source { get; set; }
        public CaptureAction Action { get; set; }
        public DrawingRectangle ScreenBounds { get; set; }
    }

    public sealed class CaptureOverlayWindow : Window
    {
        private ScreenFrame _frame;
        private readonly double _scale;
        private readonly Action<CaptureResult> _completed;
        private readonly CaptureSurface _surface;
        private readonly Canvas _root;
        private readonly Border _smartBorder;
        private CaptureToolbar _toolbar;
        private readonly Border _cancelBadge;
        private readonly PixelMagnifier _magnifier;
        private Rect _toolbarRect;
        private bool _placing;
        private bool _finished;
        private bool _smartSelectionEnabled;
        private readonly bool _ownsSmartSelection;
        private readonly SmartSelectionService _smartSelection;
        private readonly DispatcherTimer _smartTimer;
        private readonly Stopwatch _smartClock = Stopwatch.StartNew();
        private long _lastFastTimestamp;
        private bool _smartDetecting;
        private bool _smartPendingRefine;
        private int _smartRetryCount;
        private Point _smartPointer;
        private int _smartRequest;
        private HotkeyBinding _exitHotkey;
        private string _saveHint;

        public CaptureStyle CurrentStyle { get; }

        /// <summary>
        /// What the last capture asked for; the owner uses it to decide whether the
        /// previous foreground window should get focus back (copy/save) or whether
        /// the app keeps it because a result window is about to open (OCR, long
        /// capture).
        /// </summary>
        public CaptureAction? LastAction { get; private set; }

        /// <summary>
        /// Raised after the overlay has hidden itself (or was cancelled) and the
        /// screen frame is released, so the owner can restore focus and persist
        /// the pen style before the capture result is handled.
        /// </summary>
        public event EventHandler Suspended;

        public CaptureOverlayWindow(ScreenFrame frame, double dpiScale, Action<CaptureResult> completed,
            CaptureStyle initialStyle = null, bool smartSelectionEnabled = true,
            SmartSelectionService sharedSmartSelection = null, double dimOpacity = 0.45,
            HotkeyBinding exitHotkey = null, bool fullScreen = false, string saveHint = null)
        {
            _exitHotkey = exitHotkey ?? HotkeyBinding.DefaultExit();
            _frame = frame ?? throw new ArgumentNullException(nameof(frame));
            _completed = completed;
            _saveHint = saveHint;
            _scale = dpiScale <= 0 ? 1 : dpiScale;

            Title = "FreePin - 截图";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            // The overlay always covers the whole virtual screen, so it never
            // needs per-pixel transparency. A layered window makes WPF fall back
            // to software composition and costs ~25 ms extra every time it is
            // created; an opaque borderless window is hardware accelerated and
            // still fully covered by the captured image.
            AllowsTransparency = false;
            Background = new SolidColorBrush(Color.FromRgb(16, 14, 12));
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            // Keeps tool shortcuts arriving as plain keys; the text annotation
            // box turns the IME back on for itself.
            InputMethod.SetIsInputMethodEnabled(this, false);

            Left = frame.Bounds.Left / _scale;
            Top = frame.Bounds.Top / _scale;
            Width = frame.Bounds.Width / _scale;
            Height = frame.Bounds.Height / _scale;

            var root = new Canvas { ClipToBounds = true, Background = Brushes.Transparent };
            _root = root;
            // The style object is owned by the overlay: the caller's per-capture
            // style is copied in, never mutated.
            _surface = new CaptureSurface(frame, _scale, null, dimOpacity);
            _surface.ExitKeyHint = _exitHotkey.Display;
            CurrentStyle = _surface.Style;
            ApplyStyle(initialStyle);
            _surface.Width = Width;
            _surface.Height = Height;

            _smartSelectionEnabled = smartSelectionEnabled;
            _ownsSmartSelection = sharedSmartSelection == null;
            _smartSelection = sharedSmartSelection ?? new SmartSelectionService();
            _smartTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
            _smartTimer.Tick += (s, e) => RequestSmartDetection();

            _surface.SelectionChanged += (s, e) =>
            {
                CancelSmartDetection();
                UpdateChrome();
            };
            _surface.AnnotationsChanged += (s, e) => UpdateHistory();
            _surface.StyleChanged += (s, e) =>
            {
                if (_toolbar != null)
                    _toolbar.SetStyle();
                UpdateMagnifier();
            };
            _surface.ToolChanged += (s, e) =>
            {
                if (_toolbar != null)
                    _toolbar.SetTool(_surface.Tool, false);
                UpdateCursorForToolbar();
                UpdateMagnifier();
            };
            _surface.CursorMoved += OnSurfaceCursorMoved;
            _surface.SmartCandidateChanged += (s, e) => UpdateSmartBorder();
            _surface.CancelRequested += (s, e) => Cancel();
            root.Children.Add(_surface);

            Color accent = UiTheme.Accent;
            _smartBorder = new Border
            {
                BorderBrush = new SolidColorBrush(accent),
                BorderThickness = new Thickness(1.8),
                Background = new SolidColorBrush(Color.FromArgb(18, accent.R, accent.G, accent.B)),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                SnapsToDevicePixels = true
            };
            root.Children.Add(_smartBorder);

            _magnifier = new PixelMagnifier();
            root.Children.Add(_magnifier);

            // Mouse-only escape hatch, visible from the first frame: if the
            // keyboard ever misbehaves the user can still click this instead of
            // right-clicking or killing the process.
            _cancelBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(196, 27, 27, 29)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 96, 96, 94)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                Cursor = Cursors.Hand,
                ToolTip = "取消截图（等同 Esc / 右键）",
                Child = new TextBlock
                {
                    Text = "✕  取消",
                    Foreground = Brushes.White,
                    FontFamily = UiTheme.UiFont,
                    FontSize = 12
                }
            };
            _cancelBadge.MouseLeftButtonDown += (s, e) =>
            {
                Cancel();
                e.Handled = true;
            };
            root.Children.Add(_cancelBadge);

            // Build the toolbar lazily. It is only needed once a selection
            // exists, and constructing ~70 templated controls costs ~18 ms on
            // the first paint of the overlay.
            if (fullScreen)
                _surface.SelectFullScreen();

            Content = root;
            PreviewKeyDown += OnPreviewKeyDown;
            SizeChanged += (s, e) => PlaceCancelBadge();
            Closed += (s, e) =>
            {
                CancelSmartDetection();
                _surface.DetachFrame();
                if (_ownsSmartSelection && _smartSelection != null)
                    _smartSelection.Dispose();
                ScreenFrame frame = _frame;
                _frame = null;
                if (frame != null)
                    frame.Dispose();
            };
            Loaded += (s, e) =>
            {
                Activate();
                _surface.Focus();
                Keyboard.Focus(_surface);
                PrepareForCapture();
            };
        }

        /// <summary>
        /// Reuses this overlay for another capture. The window, its visual tree
        /// and the toolbar survive between captures; only the screen frame and
        /// the per-capture state are replaced. This is the difference between
        /// paying WPF's first-frame cost (~200 ms) on every Ctrl+1 and paying it
        /// once per session.
        /// </summary>
        public void Reopen(ScreenFrame frame, CaptureStyle style, bool fullScreen, bool smartSelectionEnabled,
            HotkeyBinding exitHotkey, double dimOpacity, string saveHint)
        {
            if (frame == null)
                throw new ArgumentNullException(nameof(frame));

            _finished = false;
            _placing = false;
            _toolbarRect = Rect.Empty;
            _smartDetecting = false;
            _smartPendingRefine = false;
            _smartRetryCount = 0;
            _smartPointer = new Point();
            _lastFastTimestamp = 0;
            _smartRequest++;
            _smartClock.Restart();
            _smartSelectionEnabled = smartSelectionEnabled;
            _exitHotkey = exitHotkey ?? HotkeyBinding.DefaultExit();
            _saveHint = saveHint;

            ApplyFrameGeometry(frame);
            _surface.ExitKeyHint = _exitHotkey.Display;
            _surface.Reopen(frame, dimOpacity);
            ApplyStyle(style);

            ScreenFrame previous = _frame;
            _frame = frame;
            if (previous != null)
                previous.Dispose();

            if (_toolbar != null)
            {
                _toolbar.SetSaveHint(_saveHint);
                _toolbar.SetTool(CaptureTool.Select, false);
                _toolbar.SetHistory(false, false);
                _toolbar.Visibility = Visibility.Collapsed;
            }

            _smartBorder.Visibility = Visibility.Collapsed;
            _magnifier.Hide();

            if (fullScreen)
                _surface.SelectFullScreen();

            Show();
            Activate();
            _surface.Focus();
            Keyboard.Focus(_surface);
            PrepareForCapture();
        }

        private void ApplyFrameGeometry(ScreenFrame frame)
        {
            Left = frame.Bounds.Left / _scale;
            Top = frame.Bounds.Top / _scale;
            Width = frame.Bounds.Width / _scale;
            Height = frame.Bounds.Height / _scale;
            _surface.Width = Width;
            _surface.Height = Height;
        }

        private void ApplyStyle(CaptureStyle style)
        {
            if (style == null)
                return;
            _surface.SetCornerRadius(style.CornerRadius);
            _surface.SetRoundedRectangle(style.RoundedRectangle);
            _surface.SetFontSize(style.FontSize);
            _surface.SetThickness(style.Thickness);
            _surface.SetColor(style.Color);
        }

        private void PrepareForCapture()
        {
            PlaceCancelBadge();
            UpdateChrome();
            UpdateFastCandidate(GetCursorScreen());
            OnSurfaceCursorMoved(this, EventArgs.Empty);
            LogOverlaySize();
        }

        /// <summary>
        /// Logs the logical and physical size of the overlay. Mismatches here
        /// mean the process DPI context and the window DPI disagree, which is
        /// what made the capture come out at a virtualised 2048x1152 size.
        /// </summary>
        private void LogOverlaySize()
        {
            try
            {
                System.Windows.DpiScale dpi = VisualTreeHelper.GetDpi(this);
                Log.Info("覆盖层：DIP " + Math.Round(ActualWidth) + "×" + Math.Round(ActualHeight) +
                         "，缩放 " + dpi.DpiScaleX.ToString("0.##") +
                         "，物理 " + Math.Round(ActualWidth * dpi.DpiScaleX) + "×" +
                         Math.Round(ActualHeight * dpi.DpiScaleY));
            }
            catch
            {
                // diagnostics only
            }
        }

        private void PlaceCancelBadge()
        {
            if (_cancelBadge == null)
                return;

            double width = ActualWidth > 0 ? ActualWidth : Width;
            if (width <= 0)
                return;

            _cancelBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size size = _cancelBadge.DesiredSize;
            if (size.Width <= 0 || double.IsInfinity(size.Width))
                size = new Size(88, 30);

            Canvas.SetLeft(_cancelBadge, Math.Max(8, width - size.Width - 14));
            Canvas.SetTop(_cancelBadge, 14);
            _cancelBadge.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Hides the overlay and releases the screen frame while keeping the
        /// window alive for the next capture.
        /// </summary>
        private void Suspend()
        {
            CancelSmartDetection();
            _magnifier.Hide();
            Hide();
            _surface.DetachFrame();

            ScreenFrame frame = _frame;
            _frame = null;
            if (frame != null)
                frame.Dispose();

            EventHandler handler = Suspended;
            if (handler != null)
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    Log.Error("处理遮罩收起事件失败", ex);
                }
            }
        }

        private void EnsureToolbar()
        {
            if (_toolbar != null)
                return;

            var toolbar = new CaptureToolbar(_surface.Style);
            toolbar.ToolChanged += tool => _surface.Tool = tool;
            toolbar.ColorChanged += color => _surface.SetColor(color);
            toolbar.ThicknessChanged += value => _surface.SetThickness(value);
            toolbar.FontSizeChanged += value => _surface.SetFontSize(value);
            toolbar.RoundedChanged += value => _surface.SetRoundedRectangle(value);
            toolbar.UndoRequested += () => _surface.Undo();
            toolbar.RedoRequested += () => _surface.Redo();
            toolbar.ActionRequested += action =>
            {
                if (action == CaptureAction.Cancel)
                    Cancel();
                else
                    Finish(action);
            };
            toolbar.Visibility = Visibility.Collapsed;
            toolbar.SetSaveHint(_saveHint);
            toolbar.SetTool(_surface.Tool, false);
            toolbar.SetHistory(_surface.CanUndo, _surface.CanRedo);
            _root.Children.Add(toolbar);
            _toolbar = toolbar;

            // Adding focusable controls to the tree can move keyboard focus off
            // the surface; the surface disables the IME, the toolbar buttons do
            // not, so P/M/T shortcuts would arrive as ImeProcessed instead.
            _surface.Focus();
            Keyboard.Focus(_surface);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // Keep the tool-window overlay out of Alt+Tab and Task View.
            NativeMethods.MarkToolWindow(new WindowInteropHelper(this).Handle);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_finished || _surface.IsTextEditing)
                return;

            Key key = NormalizeKey(e);
            ModifierKeys modifiers = PhysicalModifiers();
            if (IsExitKey(key, modifiers))
            {
                // Esc has to leave the overlay on the first press. It used to
                // cancel a pending smart-selection highlight instead, and since
                // the highlight is re-detected as soon as it is cleared, the
                // overlay became impossible to dismiss with the keyboard.
                Cancel();
                e.Handled = true;
                return;
            }
            if (key == Key.Enter || (key == Key.C && (modifiers & ModifierKeys.Control) != 0))
            {
                if (_surface.HasSelection)
                    Finish(CaptureAction.Copy);
                else if (key == Key.Enter)
                    CaptureWithoutSelection(false);
                e.Handled = true;
                return;
            }
            if (key == Key.S && (modifiers & ModifierKeys.Control) != 0)
            {
                if (_surface.HasSelection)
                    Finish((modifiers & ModifierKeys.Shift) != 0
                        ? CaptureAction.SaveAs
                        : CaptureAction.Save);
                e.Handled = true;
                return;
            }

            if (key == Key.O && (modifiers & (ModifierKeys.Alt | ModifierKeys.Shift)) == 0)
            {
                if (!_surface.HasSelection)
                    CaptureWithoutSelection(true);
                else
                    Finish(CaptureAction.Ocr);
                e.Handled = true;
                return;
            }

            if ((modifiers & (ModifierKeys.Alt | ModifierKeys.Shift)) == 0)
            {
                // Ctrl is deliberately not required to be up: when a modifier
                // gets stuck the tool shortcuts would otherwise all go dead.
                if (key == Key.D1 || key == Key.NumPad1)
                {
                    // "1" inside the overlay = full-screen selection, the same
                    // state Ctrl+Shift+1 starts from.
                    _surface.SelectFullScreen();
                    Log.Info("按 1 选中整屏：" + _surface.Selection.Width + " × " + _surface.Selection.Height);
                    e.Handled = true;
                    return;
                }

                CaptureTool? tool = ToolForKey(key);
                if (tool.HasValue)
                {
                    if (_toolbar != null)
                        _toolbar.SetTool(tool.Value);
                    else
                        _surface.Tool = tool.Value;
                    e.Handled = true;
                    return;
                }
            }

            if (_surface.HandleKey(key, modifiers))
            {
                e.Handled = true;
            }
        }

        /// <summary>
        /// Enter/O with no rectangle yet: use the window/control under the
        /// highlight, and fall back to the whole screen when nothing is
        /// highlighted.
        /// </summary>
        private void CaptureWithoutSelection(bool ocr)
        {
            CaptureAction action = ocr ? CaptureAction.Ocr : CaptureAction.Copy;
            string keyName = ocr ? "O" : "Enter";

            if (ConfirmSmartCandidate())
            {
                Log.Info(keyName + " 确认高亮选区：" + _surface.Selection.Width + " × " +
                         _surface.Selection.Height);
                Finish(action);
                return;
            }

            _surface.SelectFullScreen();
            Log.Info(keyName + " 无选区，按整屏" + (ocr ? "识别" : "复制"));
            Finish(action);
        }

        private bool ConfirmSmartCandidate()
        {
            if (!_smartSelectionEnabled || !_surface.HasSmartCandidate)
                return false;
            return _surface.SelectSmartCandidate();
        }

        private static ModifierKeys PhysicalModifiers()
        {
            var modifiers = ModifierKeys.None;
            if (NativeMethods.IsKeyDown(NativeMethods.VkControl))
                modifiers |= ModifierKeys.Control;
            if (NativeMethods.IsKeyDown(NativeMethods.VkShift))
                modifiers |= ModifierKeys.Shift;
            if (NativeMethods.IsKeyDown(NativeMethods.VkMenu))
                modifiers |= ModifierKeys.Alt;
            return modifiers;
        }

        /// <summary>
        /// Turns the raw WPF key into the physical key. With a Chinese IME active
        /// the key arrives as ImeProcessed (and Alt combinations as System), so
        /// passing e.Key straight to ToolForKey silently lost P/M/T/... shortcuts.
        /// </summary>
        private static Key NormalizeKey(KeyEventArgs e)
        {
            if (e.Key == Key.System)
                return e.SystemKey;
            if (e.Key == Key.ImeProcessed)
                return e.ImeProcessedKey;
            return e.Key;
        }

        private bool IsExitKey(Key key, ModifierKeys modifiers)
        {
            if (KeyInterop.VirtualKeyFromKey(key) != _exitHotkey.VirtualKey)
                return false;

            // Require the configured modifiers but ignore extras: a stuck
            // Ctrl/Shift (or a mis-detected modifier state) must never make it
            // impossible to leave the overlay.
            return ((int)(_exitHotkey.Modifiers & (int)modifiers)) == _exitHotkey.Modifiers;
        }

        private static CaptureTool? ToolForKey(Key key)
        {
            switch (key)
            {
                case Key.V: return CaptureTool.Select;
                case Key.P: return CaptureTool.Pen;
                case Key.L: return CaptureTool.Line;
                case Key.A: return CaptureTool.Arrow;
                case Key.R: return CaptureTool.Rectangle;
                case Key.M: return CaptureTool.Mosaic;
                case Key.B: return CaptureTool.Blur;
                case Key.T: return CaptureTool.Text;
                case Key.I: return CaptureTool.Eyedropper;
                default: return null;
            }
        }

        private void UpdateChrome()
        {
            bool hasSelection = _surface.HasSelection && !_surface.IsCreatingSelection;
            if (hasSelection)
                EnsureToolbar();
            if (_toolbar != null)
                _toolbar.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
            if (hasSelection)
            {
                DrawingRectangle selection = _surface.Selection;
                _toolbar.SetSelectionSize(selection.Width, selection.Height);
                SchedulePlaceToolbar();
            }
            UpdateHistory();
            UpdateSmartBorder();
            UpdateMagnifier();
        }

        private void UpdateSmartBorder()
        {
            if (_smartBorder == null)
                return;

            if (!_smartSelectionEnabled || _finished ||
                _surface.HasSelection || _surface.IsCreatingSelection ||
                !_surface.HasSmartCandidate)
            {
                _smartBorder.Visibility = Visibility.Collapsed;
                return;
            }

            Rect candidate = ToLogical(_surface.SmartCandidate);
            if (candidate.Width < 2 || candidate.Height < 2)
            {
                _smartBorder.Visibility = Visibility.Collapsed;
                return;
            }

            Canvas.SetLeft(_smartBorder, Math.Round(candidate.X));
            Canvas.SetTop(_smartBorder, Math.Round(candidate.Y));
            _smartBorder.Width = Math.Max(2, Math.Round(candidate.Width));
            _smartBorder.Height = Math.Max(2, Math.Round(candidate.Height));
            _smartBorder.Visibility = Visibility.Visible;
        }

        private void UpdateHistory()
        {
            if (_toolbar != null)
                _toolbar.SetHistory(_surface.CanUndo, _surface.CanRedo);
        }

        private void UpdateCursorForToolbar()
        {
            _surface.Focus();
        }

        private void SchedulePlaceToolbar()
        {
            if (_placing)
                return;
            _placing = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                _placing = false;
                PlaceToolbar();
            }));
        }

        private void PlaceToolbar()
        {
            if (_finished || _toolbar == null || _toolbar.Visibility != Visibility.Visible)
                return;

            double overlayWidth = ActualWidth > 0 ? ActualWidth : Width;
            double overlayHeight = ActualHeight > 0 ? ActualHeight : Height;
            if (overlayWidth <= 0 || overlayHeight <= 0)
                return;

            _toolbar.MaxWidth = Math.Max(1, overlayWidth - 16);
            _toolbar.Measure(new Size(_toolbar.MaxWidth, double.PositiveInfinity));
            Size toolbarSize = _toolbar.DesiredSize;
            if (toolbarSize.Width <= 0 || toolbarSize.Height <= 0)
                toolbarSize = new Size(_toolbar.ActualWidth, _toolbar.ActualHeight);
            if (toolbarSize.Width <= 0 || toolbarSize.Height <= 0)
                return;

            Rect selection = ToLogical(_surface.Selection);
            _toolbarRect = ComputeToolbarRect(new Size(overlayWidth, overlayHeight), selection, toolbarSize);
            Canvas.SetLeft(_toolbar, _toolbarRect.X);
            Canvas.SetTop(_toolbar, _toolbarRect.Y);
            UpdateMagnifier();
        }

        internal static Rect ComputeToolbarRect(
            Size overlaySize, Rect selection, Size toolbarSize,
            double gap = 8, double edge = 8)
        {
            if (overlaySize.Width <= 0 || overlaySize.Height <= 0)
                return new Rect();

            double width = Math.Max(1, toolbarSize.Width);
            double height = Math.Max(1, toolbarSize.Height);
            double maxX = Math.Max(edge, overlaySize.Width - width - edge);
            double x = selection.X + (selection.Width - width) / 2;
            x = Math.Max(edge, Math.Min(maxX, x));

            double below = selection.Bottom + gap;
            double above = selection.Top - gap - height;
            double y;
            if (below + height <= overlaySize.Height - edge)
                y = below;
            else if (above >= edge)
                y = above;
            else
            {
                double maxY = Math.Max(edge, overlaySize.Height - height - edge);
                y = Math.Max(edge, Math.Min(maxY, selection.Bottom - height - gap));
            }

            return new Rect(Math.Round(x), Math.Round(y), Math.Round(width), Math.Round(height));
        }

        private void OnSurfaceCursorMoved(object sender, EventArgs e)
        {
            UpdateMagnifier();
            if (!_smartSelectionEnabled || _finished || _surface.HasSelection ||
                _surface.IsCreatingSelection || _surface.IsSmartPendingClick ||
                _surface.IsDrawingAnnotation)
            {
                CancelSmartDetection();
                return;
            }

            Point previousPointer = _smartPointer;
            _smartPointer = GetCursorScreen();
            if (_smartPointer != previousPointer)
                _smartRetryCount = 0;
            long now = _smartClock.ElapsedMilliseconds;
            if (now - _lastFastTimestamp >= 14)
            {
                _lastFastTimestamp = now;
                UpdateFastCandidate(_smartPointer);
            }

            if (_smartTimer == null)
                return;

            // Do not reset the timer on every mouse move: that was the source of
            // the "not following the cursor" feeling. Refinement runs at most a
            // few times per second, while the fast window/control preview above
            // updates on every rendered frame.
            _smartPendingRefine = true;
            if (!_smartDetecting && !_smartTimer.IsEnabled)
                _smartTimer.Start();
        }

        private void UpdateFastCandidate(Point pointer)
        {
            if (_smartSelection == null || _finished || _surface.HasSelection ||
                _surface.IsCreatingSelection)
            {
                return;
            }

            var smartPoint = new SmartPoint(pointer.X, pointer.Y);
            SmartSelectionCandidate window = _smartSelection.FindWindow(smartPoint);
            if (window == null)
            {
                _surface.ClearSmartCandidate();
                return;
            }

            SetSmartCandidateLocal(window);
            SmartSelectionCandidate cached = _smartSelection.FindCachedControl(window, smartPoint);
            if (cached != null)
                SetSmartCandidateLocal(cached);
        }

        private void SetSmartCandidateLocal(SmartSelectionCandidate candidate)
        {
            if (candidate == null || _frame == null)
                return;
            DrawingRectangle bounds = candidate.Bounds;
            _surface.SetSmartCandidate(new DrawingRectangle(
                bounds.X - _frame.Bounds.Left,
                bounds.Y - _frame.Bounds.Top,
                bounds.Width,
                bounds.Height));
        }

        private void CancelSmartDetection()
        {
            if (_smartTimer != null)
                _smartTimer.Stop();
            _smartPendingRefine = false;
            _smartRetryCount = 0;
            _smartRequest++;
        }

        private void RequestSmartDetection()
        {
            if (_smartTimer != null)
                _smartTimer.Stop();
            if (!_smartSelectionEnabled || _finished || _surface.HasSelection ||
                _surface.IsCreatingSelection || _surface.IsSmartPendingClick)
            {
                return;
            }
            if (_smartDetecting)
            {
                _smartPendingRefine = true;
                return;
            }

            int request = ++_smartRequest;
            _smartDetecting = true;
            _smartPendingRefine = false;
            Point pointer = _smartPointer;
            _ = DetectSmartAsync(pointer, request);
        }

        private async Task DetectSmartAsync(Point pointer, int request)
        {
            bool foundControl = false;
            try
            {
                SmartSelectionCandidate candidate = await _smartSelection.DetectAsync(pointer.X, pointer.Y);
                if (_finished || request != _smartRequest || !_smartSelectionEnabled ||
                    _surface.HasSelection || _surface.IsCreatingSelection || _surface.IsSmartPendingClick)
                {
                    return;
                }

                if (candidate == null)
                {
                    _surface.ClearSmartCandidate();
                    return;
                }

                foundControl = candidate.Kind == SmartCandidateKind.Control;
                SetSmartCandidateLocal(candidate);
            }
            catch (Exception ex)
            {
                Log.Warn("智能选区检测失败: " + ex.Message);
            }
            finally
            {
                _smartDetecting = false;
                bool retry = !foundControl && _smartRetryCount < 2 &&
                    !_finished && request == _smartRequest &&
                    _smartSelectionEnabled && !_surface.HasSelection &&
                    !_surface.IsCreatingSelection && !_surface.IsSmartPendingClick;
                if (retry)
                    _smartRetryCount++;
                if ((_smartPendingRefine || retry) && _smartTimer != null &&
                    !_finished && request == _smartRequest && _smartSelectionEnabled &&
                    !_surface.HasSelection && !_surface.IsCreatingSelection &&
                    !_surface.IsSmartPendingClick)
                {
                    _smartTimer.Start();
                }
            }
        }

        private Point GetCursorScreen()
        {
            NativeMethods.POINT point;
            if (NativeMethods.GetCursorPos(out point))
                return new Point(point.X, point.Y);
            if (_frame == null)
                return new Point();
            return new Point(_frame.Bounds.Left + _surface.MagnifierAnchor.X,
                _frame.Bounds.Top + _surface.MagnifierAnchor.Y);
        }

        private void UpdateMagnifier()
        {
            if (_finished || _frame == null || !_surface.HasSelection || _surface.IsCreatingSelection ||
                _toolbarRect.IsEmpty)
            {
                _magnifier.Hide();
                return;
            }

            // The sampler is part of the fixed toolbar chrome. Its position is
            // anchored to the toolbar, not to the mouse, so it never wanders.
            _magnifier.Update(_frame, _surface.MagnifierAnchor);
            if (_magnifier.Visibility != Visibility.Visible)
                return;

            _magnifier.Measure(new Size(_magnifier.Width, _magnifier.Height));
            Size size = _magnifier.DesiredSize;
            double overlayWidth = ActualWidth > 0 ? ActualWidth : Width;
            double overlayHeight = ActualHeight > 0 ? ActualHeight : Height;
            Rect placed = ComputeMagnifierRect(new Size(overlayWidth, overlayHeight), _toolbarRect, size);
            Canvas.SetLeft(_magnifier, placed.X);
            Canvas.SetTop(_magnifier, placed.Y);
        }

        private static Rect ComputeMagnifierRect(Size overlay, Rect toolbar, Size magnifier,
            double gap = 8, double edge = 8)
        {
            var candidates = new[]
            {
                new Rect(toolbar.Right + gap, toolbar.Top + (toolbar.Height - magnifier.Height) / 2,
                    magnifier.Width, magnifier.Height),
                new Rect(toolbar.Left - gap - magnifier.Width,
                    toolbar.Top + (toolbar.Height - magnifier.Height) / 2,
                    magnifier.Width, magnifier.Height),
                new Rect(toolbar.Right - magnifier.Width, toolbar.Top - gap - magnifier.Height,
                    magnifier.Width, magnifier.Height),
                new Rect(toolbar.Right - magnifier.Width, toolbar.Bottom + gap,
                    magnifier.Width, magnifier.Height)
            };
            foreach (Rect candidate in candidates)
            {
                Rect clamped = ClampRect(candidate, overlay, edge);
                if (!Intersects(clamped, toolbar))
                    return clamped;
            }
            return ClampRect(candidates[0], overlay, edge);
        }

        private static Rect ClampRect(Rect rect, Size overlay, double edge)
        {
            double x = Math.Max(edge, Math.Min(overlay.Width - rect.Width - edge, rect.X));
            double y = Math.Max(edge, Math.Min(overlay.Height - rect.Height - edge, rect.Y));
            return new Rect(Math.Round(x), Math.Round(y), Math.Round(rect.Width), Math.Round(rect.Height));
        }

        private static bool Intersects(Rect a, Rect b)
        {
            return !a.IsEmpty && !b.IsEmpty && a.IntersectsWith(b);
        }

        private Rect ToLogical(DrawingRectangle rect)
        {
            return new Rect(rect.X / _scale, rect.Y / _scale, rect.Width / _scale, rect.Height / _scale);
        }

        private Point ToLogical(Point physical)
        {
            return new Point(physical.X / _scale, physical.Y / _scale);
        }

        private void Cancel()
        {
            if (_finished)
                return;
            _finished = true;
            Suspend();
        }

        private void Finish(CaptureAction action)
        {
            if (_finished || !_surface.HasSelection || _frame == null)
                return;
            _finished = true;
            LastAction = action;
            CancelSmartDetection();
            var clock = Stopwatch.StartNew();

            DrawingRectangle selection = _surface.Selection;
            DrawingRectangle frameBounds = _frame.Bounds;
            DrawingBitmap cropped;
            try
            {
                cropped = ScreenCapture.Crop(_frame.Bitmap, selection);
            }
            catch (Exception ex)
            {
                Log.Error("裁剪截图失败", ex);
                Suspend();
                NotifyFailure("裁剪截图失败：" + ex.Message);
                return;
            }

            // The desktop is released first: once the region is cropped there is
            // nothing left to show, and composing/copying/encoding while the
            // overlay is still on screen is what made Enter feel slow.
            Suspend();

            BitmapSource source;
            DrawingBitmap pendingLongCapture = null;
            try
            {
                if (action == CaptureAction.LongCapture)
                {
                    source = ScreenCapture.ToBitmapSource(cropped);
                    pendingLongCapture = cropped;
                }
                else if (_surface.Annotations.Count == 0)
                {
                    // Nothing to composite: hand the cropped pixels over directly
                    // instead of paying for a RenderTargetBitmap and a second copy.
                    source = ScreenCapture.ToBitmapSource(cropped);
                    cropped.Dispose();
                }
                else
                {
                    List<Annotation> annotations = _surface.Annotations.Select(a => a.Clone()).ToList();
                    source = AnnotationRenderer.Render(cropped, annotations);
                    cropped.Dispose();
                }
            }
            catch (Exception ex)
            {
                Log.Error("合成标注失败", ex);
                cropped.Dispose();
                NotifyFailure("合成标注失败：" + ex.Message);
                return;
            }

            var result = new CaptureResult
            {
                Image = pendingLongCapture,
                Source = source,
                Action = action,
                ScreenBounds = new DrawingRectangle(
                    frameBounds.Left + selection.X,
                    frameBounds.Top + selection.Y,
                    selection.Width,
                    selection.Height)
            };

            clock.Stop();
            Log.Info("截图完成(" + action + ")：裁剪+合成 " + clock.ElapsedMilliseconds + " ms，已收起遮罩");

            if (_completed == null)
                return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    _completed(result);
                }
                catch (Exception ex)
                {
                    Log.Error("处理截图结果失败", ex);
                }
            }), DispatcherPriority.Background);
        }

        private void NotifyFailure(string message)
        {
            try
            {
                MessageBox.Show(message, "FreePin", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch
            {
                // Ignore UI failures in the overlay.
            }
        }
    }
}
