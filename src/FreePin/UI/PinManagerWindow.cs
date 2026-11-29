using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace FreePin.UI
{
    public sealed class PinManagerWindow : Window
    {
        private readonly StackPanel _list = new StackPanel();
        private readonly TextBlock _empty = new TextBlock
        {
            Text = "当前没有贴图。按 Ctrl+2 或从截图工具条贴图。",
            Foreground = UiTheme.Brush(UiTheme.Muted),
            Margin = new Thickness(0, 18, 0, 0)
        };

        public PinManagerWindow(IList<PinWindow> pins)
        {
            Title = "FreePin - 贴图管理";
            Width = 560;
            Height = 440;
            MinWidth = 420;
            MinHeight = 260;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            UiTheme.ApplyWindow(this);

            var root = new DockPanel { LastChildFill = true };
            var header = new Border
            {
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 14, 18, 12)
            };
            var title = new TextBlock
            {
                Text = "贴图管理",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.Brush(UiTheme.Foreground)
            };
            header.Child = title;
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var close = UiTheme.Button("关闭", "关闭贴图管理", (s, e) => Close(), true);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(18, 10, 18, 12);
            DockPanel.SetDock(close, Dock.Bottom);
            root.Children.Add(close);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(18, 8, 18, 0)
            };
            _list.Children.Add(_empty);
            scroll.Content = _list;
            root.Children.Add(scroll);
            Content = root;
            Refresh(pins);
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape) Close();
            };
        }

        public void Refresh(IList<PinWindow> pins)
        {
            _list.Children.Clear();
            if (pins == null || pins.Count == 0)
            {
                _list.Children.Add(_empty);
                return;
            }

            foreach (PinWindow pin in pins)
            {
                var row = new Border
                {
                    Background = UiTheme.Brush(UiTheme.Panel),
                    BorderBrush = UiTheme.Brush(UiTheme.Border),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 4, 0, 4)
                };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var label = new TextBlock
                {
                    Text = (pin.IsLocked ? "已锁定 · " : "贴图 · ") + pin.Source.PixelWidth + " × " + pin.Source.PixelHeight,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = UiTheme.Brush(UiTheme.Foreground)
                };
                Grid.SetColumn(label, 0);
                grid.Children.Add(label);

                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                buttons.Children.Add(UiTheme.Button("定位", "激活这个贴图", (s, e) =>
                {
                    pin.Activate();
                    pin.Topmost = true;
                }));
                buttons.Children.Add(UiTheme.Button(pin.IsLocked ? "解锁" : "锁定",
                    "锁定后点击穿透，避免挡住操作", (s, e) =>
                    {
                        pin.SetLocked(!pin.IsLocked);
                        Refresh(pins);
                    }));
                buttons.Children.Add(UiTheme.Button("关闭", "关闭这个贴图", (s, e) =>
                {
                    pin.Close();
                    Refresh(pins);
                }));
                Grid.SetColumn(buttons, 1);
                grid.Children.Add(buttons);
                row.Child = grid;
                _list.Children.Add(row);
            }
        }
    }
}
