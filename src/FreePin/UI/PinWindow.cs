using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using FreePin.Imaging;
using FreePin.Native;
using FreePin.Services;
using Microsoft.Win32;

namespace FreePin.UI
{
    public sealed class PinWindow : Window
    {
        private readonly BitmapSource _image;
        private readonly Image _imageControl;
        private readonly Border _border;
        private readonly bool _doubleClickCloses;
        private readonly Action<BitmapSource> _recognizeText;
        private double _baseWidth;
        private double _baseHeight;
        private double _zoom = 1.0;
        private bool _locked;

        public BitmapSource Source { get { return _image; } }
        public bool IsLocked { get { return _locked; } }

        public PinWindow(BitmapSource image, double dpiScale, bool doubleClickCloses = true,
            Action<BitmapSource> recognizeText = null)
        {
            _image = image ?? throw new ArgumentNullException(nameof(image));
            _doubleClickCloses = doubleClickCloses;
            _recognizeText = recognizeText;
            if (dpiScale <= 0)
                dpiScale = 1;

            _baseWidth = image.PixelWidth / dpiScale;
            _baseHeight = image.PixelHeight / dpiScale;

            Title = "FreePin - 贴图";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Width = _baseWidth + 4;
            Height = _baseHeight + 4;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Focusable = true;
            SnapsToDevicePixels = true;

            _border = new Border
            {
                Background = UiTheme.Brush(UiTheme.CanvasBackground),
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, 223, 208, 188)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 20,
                    ShadowDepth = 2,
                    Opacity = 0.35,
                    Color = Colors.Black
                }
            };

            _imageControl = new Image
            {
                Source = image,
                Width = _baseWidth,
                Height = _baseHeight,
                Stretch = Stretch.Fill
            };
            RenderOptions.SetBitmapScalingMode(_imageControl, BitmapScalingMode.HighQuality);
            _border.Child = _imageControl;
            Content = _border;

            var menu = UiTheme.ContextMenu(
                UiTheme.MenuItem("复制图片", (s, e) => CopyImage()),
                UiTheme.MenuItem("识别文字", (s, e) => RecognizeText()),
                UiTheme.MenuItem("另存为...", (s, e) => SaveAs()),
                new Separator(),
                UiTheme.MenuItem("放大 10%", (s, e) => SetZoom(_zoom + 0.1)),
                UiTheme.MenuItem("缩小 10%", (s, e) => SetZoom(_zoom - 0.1)),
                UiTheme.MenuItem("重置缩放", (s, e) => SetZoom(1.0)),
                UiTheme.MenuItem("不透明度 80%", (s, e) => Opacity = 0.8),
                UiTheme.MenuItem("不透明度 60%", (s, e) => Opacity = 0.6),
                UiTheme.MenuItem("不透明度 40%", (s, e) => Opacity = 0.4),
                UiTheme.MenuItem("不透明度 100%", (s, e) => Opacity = 1.0),
                UiTheme.MenuItem("锁定（点击穿透）", (s, e) => SetLocked(true)),
                UiTheme.MenuItem("解锁", (s, e) => SetLocked(false)),
                new Separator(),
                UiTheme.MenuItem("关闭贴图", (s, e) => Close()));
            ContextMenu = menu;
            _border.ContextMenu = menu;

            MouseLeftButtonDown += (s, e) =>
            {
                if (_locked)
                    return;
                Activate();
                if (e.ClickCount == 2 && _doubleClickCloses)
                {
                    Close();
                    e.Handled = true;
                    return;
                }
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); }
                    catch { /* ignored */ }
                }
            };
            PreviewMouseWheel += (s, e) =>
            {
                if (_locked)
                    return;
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    Opacity = Clamp(Opacity + (e.Delta > 0 ? 0.1 : -0.1), 0.2, 1.0);
                }
                else
                {
                    SetZoom(_zoom + (e.Delta > 0 ? 0.1 : -0.1));
                }
                e.Handled = true;
            };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape || e.Key == Key.Delete)
                {
                    Close();
                    e.Handled = true;
                }
            };
            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.MarkToolWindow(hwnd);
            };
            Loaded += (s, e) => Activate();
        }

        public void ApplyInitialFit(double fit)
        {
            if (fit <= 0 || fit >= 1)
                return;
            _baseWidth *= fit;
            _baseHeight *= fit;
            _imageControl.Width = _baseWidth;
            _imageControl.Height = _baseHeight;
            Width = _baseWidth + 4;
            Height = _baseHeight + 4;
        }

        public void SetZoom(double zoom)
        {
            _zoom = Clamp(zoom, 0.2, 5.0);
            Width = _baseWidth * _zoom + 4;
            Height = _baseHeight * _zoom + 4;
            _imageControl.Width = _baseWidth * _zoom;
            _imageControl.Height = _baseHeight * _zoom;
        }

        public void SetLocked(bool locked)
        {
            _locked = locked;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.SetClickThrough(hwnd, locked);
            _border.BorderBrush = new SolidColorBrush(locked
                ? Color.FromArgb(220, 120, 150, 125)
                : Color.FromArgb(220, 223, 208, 188));
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private void CopyImage()
        {
            try
            {
                ImageUtil.CopyToClipboard(_image);
                Toast.Show("已复制贴图到剪贴板");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "复制失败：" + ex.Message, "FreePin",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RecognizeText()
        {
            if (_recognizeText == null)
                return;
            try
            {
                _recognizeText(_image);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "文字识别失败：" + ex.Message, "FreePin",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SaveAs()
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "保存贴图",
                    Filter = "PNG 图片 (*.png)|*.png",
                    DefaultExt = ".png",
                    AddExtension = true,
                    FileName = "FreePin_Pin_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png"
                };
                if (dialog.ShowDialog(this) == true)
                {
                    ImageUtil.SavePng(_image, dialog.FileName);
                    Toast.Show("贴图已保存到  " + dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存失败：" + ex.Message, "FreePin",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
