using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using FreePin.Native;
using FreePin.Services;

namespace FreePin.UI
{
    /// <summary>
    /// Lightweight, non-activating feedback banner. It is deliberately short
    /// lived: copy/save feedback must never become another window that sticks
    /// above every app.
    /// </summary>
    public static class Toast
    {
        private static ToastWindow _current;

        public static void Show(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            Application app = Application.Current;
            if (app == null)
                return;

            if (!app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke(new Action(() => Show(message)));
                return;
            }

            try
            {
                if (_current != null)
                {
                    _current.Close();
                    _current = null;
                }

                _current = new ToastWindow(message);
                _current.Closed += (s, e) =>
                {
                    if (ReferenceEquals(_current, s))
                        _current = null;
                };
                _current.Show();
            }
            catch (Exception ex)
            {
                Log.Error("显示反馈提示失败", ex);
            }
        }
    }

    public sealed class ToastWindow : Window
    {
        public ToastWindow(string message)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = true;

            var icon = new TextBlock
            {
                Text = "\u2713",
                Foreground = new SolidColorBrush(Color.FromRgb(116, 210, 150)),
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var text = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
                MaxWidth = 700,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(icon);
            row.Children.Add(text);

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(242, 27, 27, 29)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(180, 86, 86, 84)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(16, 10, 18, 10),
                Child = row,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 3,
                    Opacity = 0.28,
                    Color = Colors.Black
                }
            };

            Content = border;
            Opacity = 0;

            Loaded += (s, e) => Play();
            SourceInitialized += (s, e) =>
            {
                try
                {
                    IntPtr handle = new WindowInteropHelper(this).Handle;
                    NativeMethods.MarkToolWindow(handle);
                }
                catch (Exception ex)
                {
                    Log.Warn("设置反馈提示窗口样式失败: " + ex.Message);
                }
            };
        }

        private void Play()
        {
            UpdateLayout();

            Rect work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - ActualWidth) / 2;
            Top = work.Top + 18;

            var offset = new TranslateTransform(0, -10);
            if (Content is Border border)
                border.RenderTransform = offset;

            BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            offset.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(170))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
                fade.Completed += (s2, e2) => Close();
                BeginAnimation(OpacityProperty, fade);
            };
            timer.Start();
        }
    }
}
