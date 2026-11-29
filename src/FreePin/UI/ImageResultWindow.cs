using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FreePin.Imaging;

namespace FreePin.UI
{
    public sealed class ImageResultWindow : Window
    {
        private readonly BitmapSource _image;

        public ImageResultWindow(BitmapSource image, Action<BitmapSource> save,
            Action<BitmapSource> saveAs, Action<BitmapSource> pin, Action<BitmapSource> recognize)
        {
            _image = image ?? throw new ArgumentNullException(nameof(image));
            Title = "FreePin - 长截图结果";
            Width = 960;
            Height = 700;
            MinWidth = 560;
            MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            UiTheme.ApplyWindow(this);

            var root = new DockPanel { LastChildFill = true };
            var footer = new Border
            {
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(12, 8, 12, 8)
            };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(UiTheme.Button("复制到剪贴板", "复制长截图", (s, e) => CopyImage()));
            buttons.Children.Add(UiTheme.Button("保存", "保存长截图到默认位置", (s, e) =>
            {
                if (save != null) save(_image);
            }));
            buttons.Children.Add(UiTheme.Button("另存为", "选择位置保存长截图", (s, e) =>
            {
                if (saveAs != null) saveAs(_image);
            }));
            buttons.Children.Add(UiTheme.Button("贴图", "将长截图贴到桌面", (s, e) =>
            {
                if (pin != null) pin(_image);
            }));
            buttons.Children.Add(UiTheme.Button("文字识别", "识别长截图中的文字", (s, e) =>
            {
                if (recognize != null) recognize(_image);
            }));
            buttons.Children.Add(UiTheme.Button("关闭", "关闭结果窗口", (s, e) => Close(), true));
            footer.Child = buttons;
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var preview = new Image
            {
                Source = image,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(16)
            };
            RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
            var scroll = new ScrollViewer
            {
                Content = preview,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = UiTheme.Brush(UiTheme.CanvasBackground)
            };
            root.Children.Add(scroll);
            Content = root;
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };
            Loaded += (s, e) => Activate();
        }

        private void CopyImage()
        {
            try
            {
                ImageUtil.CopyToClipboard(_image);
                Toast.Show("已复制到剪贴板");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "复制失败：" + ex.Message, "FreePin",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
