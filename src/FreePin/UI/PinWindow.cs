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
        private readonly BitmapSource _original;
        private BitmapSource _displayed;
        private readonly Image _imageControl;
        private readonly Border _border;
        private readonly bool _doubleClickCloses;
        private readonly Action<BitmapSource> _recognizeText;
        private readonly double _dpiScale;
        private double _baseWidth;
        private double _baseHeight;
        private double _zoom = 1.0;
        private double _fit = 1.0;
        private int _rotation;
        private bool _flipX;
        private bool _flipY;
        private bool _locked;

        /// <summary>The image as it is currently displayed (rotation/mirror applied).</summary>
        public BitmapSource Source { get { return _displayed; } }
        public int Rotation { get { return _rotation; } }
        public bool IsMirroredHorizontally { get { return _flipX; } }
        public bool IsMirroredVertically { get { return _flipY; } }
        public bool IsLocked { get { return _locked; } }

        public PinWindow(BitmapSource image, double dpiScale, bool doubleClickCloses = true,
            Action<BitmapSource> recognizeText = null)
        {
            _original = image ?? throw new ArgumentNullException(nameof(image));
            _displayed = image;
            _doubleClickCloses = doubleClickCloses;
            _recognizeText = recognizeText;
            _dpiScale = dpiScale <= 0 ? 1 : dpiScale;

            _baseWidth = image.PixelWidth / _dpiScale;
            _baseHeight = image.PixelHeight / _dpiScale;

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
                Source = _displayed,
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
                new Separator(),
                UiTheme.MenuItem("向右旋转 90°  (R)", (s, e) => Rotate(90)),
                UiTheme.MenuItem("向左旋转 90°  (Shift+R)", (s, e) => Rotate(-90)),
                UiTheme.MenuItem("水平镜像  (H)", (s, e) => FlipHorizontal()),
                UiTheme.MenuItem("垂直镜像  (V)", (s, e) => FlipVertical()),
                new Separator(),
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
                    return;
                }

                if (e.Key == Key.R && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0)
                {
                    Rotate((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -90 : 90);
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.H && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0)
                {
                    FlipHorizontal();
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.V && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0)
                {
                    FlipVertical();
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
            _fit = fit;
            UpdateBaseSize();
            ApplyZoomToWindow();
        }

        public void SetZoom(double zoom)
        {
            _zoom = Clamp(zoom, 0.2, 5.0);
            ApplyZoomToWindow();
        }

        /// <summary>
        /// Rotates the pinned image by ±90 degrees around its centre. The pin
        /// keeps its position and zoom, only the width/height swap.
        /// </summary>
        public void Rotate(int degrees)
        {
            if (degrees == 0)
                return;
            if (degrees % 90 != 0)
                degrees = 90 * Math.Sign(degrees);

            int next = ((_rotation + degrees) % 360 + 360) % 360;
            if (next == _rotation)
                return;

            _rotation = next;
            Rebuild(true);
        }

        /// <summary>Mirrors the pin left/right, as seen on screen.</summary>
        public void FlipHorizontal()
        {
            _flipX = !_flipX;
            Rebuild(true);
        }

        /// <summary>Mirrors the pin top/bottom, as seen on screen.</summary>
        public void FlipVertical()
        {
            _flipY = !_flipY;
            Rebuild(true);
        }

        /// <summary>
        /// Recomputes the displayed bitmap from the original with the current
        /// rotation and mirrors. Flips are applied in screen space (after the
        /// rotation), so "水平镜像" always mirrors what the user is looking at,
        /// whatever the rotation is.
        /// </summary>
        private void Rebuild(bool keepCentre)
        {
            double centreX = Left + Width / 2;
            double centreY = Top + Height / 2;

            _displayed = BuildDisplayed();
            _imageControl.Source = _displayed;
            UpdateBaseSize();
            ApplyZoomToWindow();

            if (keepCentre && !double.IsNaN(centreX) && !double.IsNaN(centreY))
            {
                Left = centreX - Width / 2;
                Top = centreY - Height / 2;
                Left = Math.Max(SystemParameters.VirtualScreenLeft,
                    Math.Min(Left, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40));
                Top = Math.Max(SystemParameters.VirtualScreenTop,
                    Math.Min(Top, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40));
            }

            Log.Info("贴图变换：旋转 " + _rotation + "°，水平镜像 " + (_flipX ? "开" : "关") +
                     "，垂直镜像 " + (_flipY ? "开" : "关") + "（" + _displayed.PixelWidth + "×" +
                     _displayed.PixelHeight + "）");
        }

        private BitmapSource BuildDisplayed()
        {
            var group = new TransformGroup();
            if (_rotation % 360 != 0)
                group.Children.Add(new RotateTransform(_rotation));
            if (_flipX || _flipY)
                group.Children.Add(new ScaleTransform(_flipX ? -1 : 1, _flipY ? -1 : 1));

            if (group.Children.Count == 0)
                return _original;

            group.Freeze();
            var transformed = new TransformedBitmap(_original, group);
            transformed.Freeze();
            return transformed;
        }

        private void UpdateBaseSize()
        {
            _baseWidth = _displayed.PixelWidth / _dpiScale * _fit;
            _baseHeight = _displayed.PixelHeight / _dpiScale * _fit;
        }

        private void ApplyZoomToWindow()
        {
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
                ImageUtil.CopyToClipboard(_displayed);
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
                _recognizeText(_displayed);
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
                    ImageUtil.SavePng(_displayed, dialog.FileName);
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
