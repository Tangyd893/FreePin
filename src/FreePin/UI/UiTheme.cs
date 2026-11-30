using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using FreePin.Imaging;
using FreePin.Native;
using WpfBorder = System.Windows.Controls.Border;
using WpfButton = System.Windows.Controls.Button;
using WpfContentPresenter = System.Windows.Controls.ContentPresenter;
using WpfControl = System.Windows.Controls.Control;

namespace FreePin.UI
{
    public sealed class UiThemeOption
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public Color Background { get; set; }
        public Color Panel { get; set; }
        public Color PanelHover { get; set; }
        public Color PanelPressed { get; set; }
        public Color Border { get; set; }
        public Color Foreground { get; set; }
        public Color Muted { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentPressed { get; set; }
        public Color AccentSoft { get; set; }
        public Color Danger { get; set; }
        public Color CanvasBackground { get; set; }
        public Color CanvasBorder { get; set; }
        public Color PaperText { get; set; }

        public override string ToString()
        {
            return Name ?? Id ?? string.Empty;
        }
    }

    public static class UiTheme
    {
        public const string DefaultThemeId = "sand";

        public static readonly UiThemeOption[] Options =
        {
            new UiThemeOption
            {
                Id = "sand", Name = "燕麦沙",
                Background = C(246, 241, 231), Panel = C(252, 248, 240),
                PanelHover = C(238, 231, 218), PanelPressed = C(228, 219, 204),
                Border = C(222, 210, 193), Foreground = C(46, 42, 36), Muted = C(113, 102, 88),
                Accent = C(95, 122, 98), AccentHover = C(76, 99, 79), AccentPressed = C(61, 82, 64),
                AccentSoft = C(230, 237, 226), Danger = C(176, 71, 59),
                CanvasBackground = C(36, 42, 38), CanvasBorder = C(70, 82, 74), PaperText = C(255, 252, 246)
            },
            new UiThemeOption
            {
                Id = "terracotta", Name = "陶土棕",
                Background = C(247, 241, 230), Panel = C(255, 251, 243),
                PanelHover = C(239, 228, 212), PanelPressed = C(226, 211, 192),
                Border = C(223, 208, 188), Foreground = C(47, 42, 37), Muted = C(111, 98, 85),
                Accent = C(180, 78, 50), AccentHover = C(154, 63, 39), AccentPressed = C(126, 49, 30),
                AccentSoft = C(241, 217, 206), Danger = C(169, 67, 54),
                CanvasBackground = C(35, 32, 28), CanvasBorder = C(59, 52, 44), PaperText = C(255, 249, 240)
            },
            new UiThemeOption
            {
                Id = "ocean", Name = "湖蓝灰",
                Background = C(244, 240, 232), Panel = C(252, 249, 243),
                PanelHover = C(235, 231, 222), PanelPressed = C(224, 220, 210),
                Border = C(216, 211, 199), Foreground = C(40, 44, 46), Muted = C(101, 108, 110),
                Accent = C(63, 107, 133), AccentHover = C(52, 89, 111), AccentPressed = C(43, 74, 92),
                AccentSoft = C(220, 233, 239), Danger = C(177, 78, 69),
                CanvasBackground = C(34, 42, 47), CanvasBorder = C(63, 79, 88), PaperText = C(250, 253, 255)
            },
            new UiThemeOption
            {
                Id = "plum", Name = "梅子紫",
                Background = C(246, 240, 238), Panel = C(252, 247, 244),
                PanelHover = C(237, 228, 225), PanelPressed = C(226, 215, 212),
                Border = C(218, 205, 201), Foreground = C(46, 40, 42), Muted = C(112, 99, 102),
                Accent = C(125, 83, 104), AccentHover = C(105, 67, 85), AccentPressed = C(88, 55, 72),
                AccentSoft = C(239, 224, 231), Danger = C(178, 73, 62),
                CanvasBackground = C(43, 35, 40), CanvasBorder = C(82, 65, 74), PaperText = C(255, 249, 252)
            },
            new UiThemeOption
            {
                Id = "forest", Name = "松林绿",
                Background = C(243, 241, 233), Panel = C(250, 249, 242),
                PanelHover = C(233, 232, 221), PanelPressed = C(222, 221, 209),
                Border = C(212, 210, 197), Foreground = C(40, 44, 39), Muted = C(99, 106, 96),
                Accent = C(78, 107, 80), AccentHover = C(62, 87, 64), AccentPressed = C(49, 71, 52),
                AccentSoft = C(224, 233, 223), Danger = C(172, 74, 60),
                CanvasBackground = C(35, 42, 35), CanvasBorder = C(65, 80, 66), PaperText = C(251, 255, 248)
            }
        };

        public static UiThemeOption Current { get; private set; } = Options[0];
        public static string CurrentId { get { return Current.Id; } }
        public static IReadOnlyList<UiThemeOption> ThemeOptions { get { return Options; } }

        public static Color Background { get { return Current.Background; } }
        public static Color Panel { get { return Current.Panel; } }
        public static Color PanelHover { get { return Current.PanelHover; } }
        public static Color Border { get { return Current.Border; } }
        public static Color Foreground { get { return Current.Foreground; } }
        public static Color Muted { get { return Current.Muted; } }
        public static Color Accent { get { return Current.Accent; } }
        public static Color AccentHover { get { return Current.AccentHover; } }
        public static Color AccentSoft { get { return Current.AccentSoft; } }
        public static Color Danger { get { return Current.Danger; } }
        public static Color CanvasBackground { get { return Current.CanvasBackground; } }
        public static Color CanvasBorder { get { return Current.CanvasBorder; } }
        public static Color PaperText { get { return Current.PaperText; } }

        public static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI");
        public static readonly FontFamily GlyphFont = new FontFamily("Segoe UI Symbol");

        public static event EventHandler ThemeChanged;

        public static bool IsValidTheme(string id)
        {
            return Find(id) != null;
        }

        public static UiThemeOption Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;
            return Options.FirstOrDefault(option => string.Equals(option.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static string NormalizeId(string id)
        {
            UiThemeOption found = Find(id);
            return found != null ? found.Id : DefaultThemeId;
        }

        public static void Apply(string id)
        {
            UiThemeOption selected = Find(id) ?? Options[0];
            Current = selected;
            if (ThemeChanged != null)
                ThemeChanged(null, EventArgs.Empty);
        }

        private static Color C(byte r, byte g, byte b)
        {
            return Color.FromRgb(r, g, b);
        }

        public static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public static Button Button(string text, string toolTip, RoutedEventHandler click, bool accent = false)
        {
            var button = new Button
            {
                Content = text,
                ToolTip = toolTip,
                Padding = new Thickness(11, 6, 11, 6),
                Margin = new Thickness(3, 0, 3, 0),
                Background = Brush(accent ? Accent : Panel),
                Foreground = Brush(accent ? PaperText : Foreground),
                BorderBrush = Brush(accent ? Accent : Border),
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontFamily = UiFont,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Style = CreateButtonStyle(accent, false)
            };
            AutomationProperties.SetName(button, text ?? string.Empty);
            if (click != null)
                button.Click += click;
            return button;
        }

        public static Button ToolButton(string glyph, string toolTip, RoutedEventHandler click)
        {
            var button = new Button
            {
                Content = glyph,
                ToolTip = toolTip,
                Width = 32,
                Height = 30,
                Margin = new Thickness(1, 0, 1, 0),
                Background = Brush(Panel),
                Foreground = Brush(Foreground),
                BorderBrush = Brush(Border),
                BorderThickness = new Thickness(1),
                FontSize = 16,
                FontFamily = GlyphFont,
                Cursor = Cursors.Hand,
                Padding = new Thickness(0),
                Style = CreateButtonStyle(false, true)
            };
            AutomationProperties.SetName(button, toolTip ?? string.Empty);
            if (click != null)
                button.Click += click;
            return button;
        }

        public static TextBlock Text(string text, double size = 13, Color? color = null, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                FontFamily = UiFont,
                Foreground = Brush(color ?? Foreground),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static Border Card(UIElement child)
        {
            return new Border
            {
                Background = Brush(Panel),
                BorderBrush = Brush(Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                Child = child,
                SnapsToDevicePixels = true
            };
        }

        public static MenuItem MenuItem(string header, RoutedEventHandler click)
        {
            var item = new MenuItem
            {
                Header = header,
                FontFamily = UiFont,
                Foreground = Brush(Foreground)
            };
            if (click != null)
                item.Click += click;
            return item;
        }

        public static ContextMenu ContextMenu(params UIElement[] items)
        {
            var menu = new ContextMenu();
            foreach (UIElement item in items)
                menu.Items.Add(item);
            StyleContextMenu(menu);
            return menu;
        }

        public static void StyleContextMenu(ContextMenu menu)
        {
            if (menu == null)
                return;
            menu.Background = Brush(Panel);
            menu.Foreground = Brush(Foreground);
            menu.BorderBrush = Brush(Border);
            menu.FontFamily = UiFont;
            menu.Padding = new Thickness(4);
        }

        public static void ApplyWindow(Window window)
        {
            if (window == null)
                return;
            window.FontFamily = UiFont;
            window.Foreground = Brush(Foreground);
            window.Background = Brush(Background);
            ApplyWindowIcon(window);
        }

        /// <summary>
        /// Shows a window and makes sure it is actually in front. Plain
        /// Activate() is often ignored right after the capture overlay closes
        /// (the previous foreground window has been restored by then), which left
        /// the OCR / long capture result windows hidden behind other apps.
        /// </summary>
        public static void ShowInFront(Window window)
        {
            if (window == null)
                return;

            try
            {
                window.Show();
                window.Activate();

                IntPtr handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                if (handle != IntPtr.Zero && NativeMethods.SetForegroundWindow(handle))
                    return;

                // The brief topmost toggle is the reliable fallback when Windows
                // refuses the foreground switch.
                bool topmost = window.Topmost;
                window.Topmost = true;
                window.Topmost = topmost;
                window.Activate();
            }
            catch (Exception ex)
            {
                Services.Log.Warn("窗口置前失败: " + ex.Message);
            }
        }

        public static void ApplyWindowIcon(Window window)
        {
            if (window == null)
                return;
            try
            {
                var icon = ImageUtil.LoadIconSource();
                if (icon != null)
                    window.Icon = icon;
            }
            catch
            {
                // The icon is cosmetic; never fail window creation because of it.
            }
        }

        public static void SetSelected(Button button, bool selected)
        {
            if (button == null)
                return;
            button.Style = CreateButtonStyle(selected, true);
            button.Background = Brush(selected ? Accent : Panel);
            button.BorderBrush = Brush(selected ? AccentHover : Border);
            button.Foreground = Brush(selected ? PaperText : Foreground);
        }

        private static Style CreateButtonStyle(bool accent, bool tool)
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, UiFont));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));

            var border = new FrameworkElementFactory(typeof(WpfBorder), "bd");
            border.SetValue(WpfBorder.CornerRadiusProperty, new CornerRadius(tool ? 6 : 7));
            border.SetValue(WpfBorder.SnapsToDevicePixelsProperty, true);
            border.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            border.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            border.SetBinding(WpfBorder.BackgroundProperty, TemplatedBinding("Background"));
            border.SetBinding(WpfBorder.BorderBrushProperty, TemplatedBinding("BorderBrush"));
            border.SetBinding(WpfBorder.BorderThicknessProperty, TemplatedBinding("BorderThickness"));
            border.SetBinding(WpfBorder.PaddingProperty, TemplatedBinding("Padding"));

            var presenter = new FrameworkElementFactory(typeof(WpfContentPresenter), "content");
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(WpfContentPresenter.RecognizesAccessKeyProperty, true);
            presenter.SetBinding(WpfContentPresenter.ContentProperty, TemplatedBinding("Content"));
            presenter.SetBinding(WpfContentPresenter.ContentTemplateProperty, TemplatedBinding("ContentTemplate"));
            border.AppendChild(presenter);

            var template = new ControlTemplate(typeof(WpfButton)) { VisualTree = border };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(WpfBorder.BackgroundProperty,
                Brush(accent ? AccentHover : PanelHover), "bd"));
            template.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(WpfBorder.BackgroundProperty,
                Brush(accent ? Current.AccentPressed : Current.PanelPressed), "bd"));
            template.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55, "bd"));
            template.Triggers.Add(disabled);

            var focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focused.Setters.Add(new Setter(WpfBorder.BorderBrushProperty, Brush(accent ? Accent : AccentHover), "bd"));
            template.Triggers.Add(focused);

            style.Setters.Add(new Setter(WpfControl.TemplateProperty, template));
            return style;
        }

        private static Binding TemplatedBinding(string path)
        {
            return new Binding(path) { RelativeSource = RelativeSource.TemplatedParent };
        }
    }
}
