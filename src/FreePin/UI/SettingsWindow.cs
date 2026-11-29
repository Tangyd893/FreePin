using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FreePin.Imaging;
using FreePin.Models;
using FreePin.Services;

namespace FreePin.UI
{
    public sealed class SettingsWindow : Window
    {
        private readonly AppSettings _draft;
        private readonly Func<AppSettings, string> _save;
        private readonly Dictionary<HotkeyAction, CheckBox> _hotkeyChecks =
            new Dictionary<HotkeyAction, CheckBox>();
        private readonly Dictionary<HotkeyAction, Button> _hotkeyButtons =
            new Dictionary<HotkeyAction, Button>();
        private readonly TextBlock _status;
        private readonly TextBox _days;
        private readonly TextBox _maxCount;
        private readonly TextBox _path;
        private readonly CheckBox _cacheEnabled;
        private readonly CheckBox _rememberCaptureStyle;
        private readonly CheckBox _smartSelection;
        private readonly CheckBox _pinDoubleClickCloses;
        private readonly CheckBox _startWithWindows;
        private ComboBox _themeBox;
        private TextBox _outputPath;
        private ComboBox _outputFormat;
        private CheckBox _outputAsk;
        private TextBox _outputQuality;
        private Button _exitKeyButton;
        private Slider _dimSlider;
        private TextBlock _dimValue;
        private System.Windows.Shapes.Rectangle _dimPreviewShade;
        private HotkeyAction? _captureAction;
        private bool _capturingExitKey;

        public SettingsWindow(AppSettings draft, Func<AppSettings, string> save)
        {
            _draft = draft ?? throw new ArgumentNullException(nameof(draft));
            _save = save;
            _draft.EnsureDefaults();

            Title = "FreePin - 设置";
            Width = 650;
            Height = 760;
            MinWidth = 580;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // Normal tool windows stay discoverable in the taskbar instead of
            // becoming invisible tray-only dialogs.
            ShowInTaskbar = true;
            UiTheme.ApplyWindow(this);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20)
            };
            var content = new StackPanel();

            var title = UiTheme.Text("设置", 22, null, true);
            content.Children.Add(title);
            var subtitle = UiTheme.Text("所有设置保存在本机，不上传任何数据。", 12, UiTheme.Muted);
            subtitle.Margin = new Thickness(0, 3, 0, 16);
            content.Children.Add(subtitle);

            content.Children.Add(SectionTitle("外观"));
            var themeRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var themeLabel = UiTheme.Text("主题色", 13, UiTheme.Foreground);
            themeRow.Children.Add(themeLabel);
            _themeBox = new ComboBox
            {
                ItemsSource = UiTheme.ThemeOptions,
                DisplayMemberPath = "Name",
                SelectedValuePath = "Id",
                SelectedValue = UiTheme.NormalizeId(_draft.ThemeId),
                Width = 180,
                Height = 30,
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(_themeBox, 1);
            themeRow.Children.Add(_themeBox);
            content.Children.Add(themeRow);

            var swatches = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (UiThemeOption option in UiTheme.ThemeOptions)
            {
                UiThemeOption captured = option;
                var chip = new Border
                {
                    Width = 54,
                    Height = 34,
                    Margin = new Thickness(0, 0, 8, 0),
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(string.Equals(option.Id, _draft.ThemeId, StringComparison.OrdinalIgnoreCase) ? 2 : 1),
                    BorderBrush = UiTheme.Brush(string.Equals(option.Id, _draft.ThemeId, StringComparison.OrdinalIgnoreCase) ? UiTheme.Accent : UiTheme.Border),
                    Background = UiTheme.Brush(option.Background),
                    ToolTip = option.Name,
                    Cursor = Cursors.Hand
                };
                var dot = new System.Windows.Shapes.Ellipse
                {
                    Width = 12,
                    Height = 12,
                    Fill = UiTheme.Brush(option.Accent),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                chip.Child = dot;
                chip.MouseLeftButtonDown += (s, e) =>
                {
                    _themeBox.SelectedValue = captured.Id;
                    foreach (object child in swatches.Children)
                    {
                        var other = child as Border;
                        if (other != null)
                            other.BorderThickness = new Thickness(1);
                    }
                    chip.BorderThickness = new Thickness(2);
                    chip.BorderBrush = UiTheme.Brush(UiTheme.Accent);
                };
                swatches.Children.Add(chip);
            }
            content.Children.Add(swatches);
            var themeHint = UiTheme.Text("默认燕麦沙，另外提供陶土棕、湖蓝灰、梅子紫、松林绿；保存后应用到新窗口。",
                12, UiTheme.Muted);
            themeHint.TextWrapping = TextWrapping.Wrap;
            themeHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(themeHint);

            content.Children.Add(SectionTitle("启动"));
            _startWithWindows = new CheckBox
            {
                Content = "开机自启动",
                IsChecked = _draft.StartWithWindows,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 0, 0, 6)
            };
            content.Children.Add(_startWithWindows);
            var startupHint = UiTheme.Text("登录 Windows 后自动在托盘运行；仅当前用户，不需要管理员权限。",
                12, UiTheme.Muted);
            startupHint.TextWrapping = TextWrapping.Wrap;
            startupHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(startupHint);

            content.Children.Add(SectionTitle("截图标注"));
            _rememberCaptureStyle = new CheckBox
            {
                Content = "记住上次使用的颜色和笔触大小",
                IsChecked = _draft.RememberCaptureStyle,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 0, 0, 6)
            };
            content.Children.Add(_rememberCaptureStyle);
            var styleHint = UiTheme.Text("关闭后每次截图恢复默认颜色和 3 px 笔触；开启后沿用上一次截图设置。",
                12, UiTheme.Muted);
            styleHint.TextWrapping = TextWrapping.Wrap;
            styleHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(styleHint);

            _smartSelection = new CheckBox
            {
                Content = "启用智能选区（悬停窗口/控件，单击选中）",
                IsChecked = _draft.SmartSelectionEnabled,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 0, 0, 6)
            };
            content.Children.Add(_smartSelection);
            var smartHint = UiTheme.Text("单击高亮区域直接选中；拖动鼠标仍可自由框选。关闭后只保留自由框选。",
                12, UiTheme.Muted);
            smartHint.TextWrapping = TextWrapping.Wrap;
            smartHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(smartHint);

            content.Children.Add(SectionTitle("截图遮罩"));
            var dimPanel = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            dimPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(152) });
            dimPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var preview = new Border
            {
                Width = 144,
                Height = 144,
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var previewGrid = new Grid();
            var icon = new Image
            {
                Source = ImageUtil.LoadIconSource(),
                Width = 116,
                Height = 116,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            previewGrid.Children.Add(icon);
            _dimPreviewShade = new System.Windows.Shapes.Rectangle
            {
                Fill = Brushes.Black,
                Width = 116,
                Height = 116,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = _draft.CaptureDimOpacity
            };
            previewGrid.Children.Add(_dimPreviewShade);
            preview.Child = previewGrid;
            Grid.SetColumn(preview, 0);
            dimPanel.Children.Add(preview);

            var dimControls = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var dimHeader = new Grid();
            dimHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dimHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dimTitle = UiTheme.Text("遮罩暗度", 13, UiTheme.Foreground);
            dimHeader.Children.Add(dimTitle);
            _dimValue = UiTheme.Text(string.Empty, 12, UiTheme.Muted);
            Grid.SetColumn(_dimValue, 1);
            dimHeader.Children.Add(_dimValue);
            dimControls.Children.Add(dimHeader);

            _dimSlider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = Math.Round(_draft.CaptureDimOpacity * 100),
                Width = 250,
                Margin = new Thickness(0, 8, 0, 6),
                TickFrequency = 5,
                IsSnapToTickEnabled = true,
                TickPlacement = System.Windows.Controls.Primitives.TickPlacement.BottomRight,
                AutoToolTipPlacement = System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _dimSlider.ValueChanged += (s, e) => UpdateDimPreview();
            dimControls.Children.Add(_dimSlider);
            var dimHint = UiTheme.Text("拖动后右侧预览会变化；只有点击“保存”才会应用到下一次截图。",
                12, UiTheme.Muted);
            dimHint.TextWrapping = TextWrapping.Wrap;
            dimControls.Children.Add(dimHint);
            Grid.SetColumn(dimControls, 1);
            dimPanel.Children.Add(dimControls);
            content.Children.Add(dimPanel);
            UpdateDimPreview();

            content.Children.Add(SectionTitle("贴图"));
            _pinDoubleClickCloses = new CheckBox
            {
                Content = "双击贴图窗口关闭",
                IsChecked = _draft.PinDoubleClickCloses,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 0, 0, 6)
            };
            content.Children.Add(_pinDoubleClickCloses);
            var pinHint = UiTheme.Text("关闭后双击只做激活，不会关闭贴图；右键菜单仍可关闭。", 12, UiTheme.Muted);
            pinHint.TextWrapping = TextWrapping.Wrap;
            pinHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(pinHint);

            content.Children.Add(SectionTitle("保存与输出"));
            var outputGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            outputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            outputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < 4; i++)
                outputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _outputPath = AddTextRow(outputGrid, 0, "默认保存位置", _draft.OutputDirectory,
                "截图“保存”的默认目录；也可以设置为每次询问");
            var outputBrowse = UiTheme.Button("浏览...", "选择默认保存目录", (s, e) => BrowseOutputPath());
            Grid.SetRow(outputBrowse, 0);
            Grid.SetColumn(outputBrowse, 2);
            outputGrid.Children.Add(outputBrowse);

            var formatLabel = UiTheme.Text("图片格式", 13, UiTheme.Foreground);
            formatLabel.Margin = new Thickness(0, 6, 8, 6);
            Grid.SetRow(formatLabel, 1);
            outputGrid.Children.Add(formatLabel);
            _outputFormat = new ComboBox
            {
                Width = 140,
                Height = 30,
                Margin = new Thickness(0, 4, 0, 4),
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _outputFormat.Items.Add("PNG");
            _outputFormat.Items.Add("JPEG");
            _outputFormat.Items.Add("BMP");
            string currentFormat = (_draft.OutputFormat ?? "png").ToLowerInvariant();
            _outputFormat.SelectedItem = currentFormat == "jpg" ? "JPEG" : currentFormat == "bmp" ? "BMP" : "PNG";
            Grid.SetRow(_outputFormat, 1);
            Grid.SetColumn(_outputFormat, 1);
            outputGrid.Children.Add(_outputFormat);

            var qualityLabel = UiTheme.Text("JPEG 质量", 13, UiTheme.Foreground);
            qualityLabel.Margin = new Thickness(0, 6, 8, 6);
            Grid.SetRow(qualityLabel, 2);
            outputGrid.Children.Add(qualityLabel);
            _outputQuality = new TextBox
            {
                Text = _draft.OutputJpegQuality.ToString(),
                Width = 80,
                Height = 28,
                Padding = new Thickness(5, 3, 5, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = UiTheme.Brush(UiTheme.Panel),
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                ToolTip = "JPEG 质量，范围 60-100"
            };
            Grid.SetRow(_outputQuality, 2);
            Grid.SetColumn(_outputQuality, 1);
            outputGrid.Children.Add(_outputQuality);

            _outputAsk = new CheckBox
            {
                Content = "每次保存时询问位置",
                IsChecked = _draft.OutputAskEachTime,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 8, 0, 4)
            };
            Grid.SetRow(_outputAsk, 3);
            Grid.SetColumnSpan(_outputAsk, 3);
            outputGrid.Children.Add(_outputAsk);
            content.Children.Add(outputGrid);
            var outputHint = UiTheme.Text("直接保存时写入默认位置；勾选“每次询问”则始终弹出另存为窗口。",
                12, UiTheme.Muted);
            outputHint.TextWrapping = TextWrapping.Wrap;
            outputHint.Margin = new Thickness(0, 0, 0, 14);
            content.Children.Add(outputHint);

            content.Children.Add(SectionTitle("截图缓存"));
            var cachePanel = new StackPanel();
            _cacheEnabled = new CheckBox
            {
                Content = "启用最近截图缓存",
                IsChecked = _draft.CacheEnabled,
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                Margin = new Thickness(0, 0, 0, 10)
            };
            cachePanel.Children.Add(_cacheEnabled);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _days = AddTextRow(grid, 0, "保留天数", _draft.CacheRetentionDays.ToString(),
                "超过天数的缓存会被自动清理");
            _maxCount = AddTextRow(grid, 1, "最多保留", _draft.CacheMaxCount.ToString(),
                "最多保留的图片数量");
            _path = AddTextRow(grid, 2, "缓存位置", _draft.CachePath, "图片缓存的保存目录");
            var browse = UiTheme.Button("浏览...", "选择缓存目录", (s, e) => BrowsePath());
            Grid.SetRow(browse, 2);
            Grid.SetColumn(browse, 2);
            grid.Children.Add(browse);
            cachePanel.Children.Add(grid);
            content.Children.Add(cachePanel);

            content.Children.Add(SectionTitle("快捷键"));
            var hint = UiTheme.Text("单个快捷键可以单独启用或停用。点击按键组合后，直接按下新的组合键；冲突会在保存时检查。",
                12, UiTheme.Muted);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 0, 0, 10);
            content.Children.Add(hint);

            var hotkeyGrid = new Grid();
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            AddHotkeyRow(hotkeyGrid, 0, HotkeyAction.Screenshot);
            AddHotkeyRow(hotkeyGrid, 1, HotkeyAction.Fullscreen);
            AddHotkeyRow(hotkeyGrid, 2, HotkeyAction.Pin);
            AddHotkeyRow(hotkeyGrid, 3, HotkeyAction.Cache);
            AddExitKeyRow(hotkeyGrid, 4);
            content.Children.Add(hotkeyGrid);

            var note = UiTheme.Text("建议保留 Ctrl+1 / Ctrl+2 / Ctrl+3；如被其他程序占用，保存时会提示。" +
                                    "退出键只在截图遮罩内生效，默认 Esc；按一次退出键或单击/双击「取消」都可退出。", 12, UiTheme.Muted);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(note);

            scroll.Content = content;
            Grid.SetRow(scroll, 0);
            root.Children.Add(scroll);

            var footer = new Border
            {
                Background = UiTheme.Brush(UiTheme.Panel),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 10, 20, 10)
            };
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _status = UiTheme.Text(string.Empty, 12, UiTheme.Muted);
            _status.TextWrapping = TextWrapping.Wrap;
            footerGrid.Children.Add(_status);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var cancel = UiTheme.Button("取消", "关闭设置", (s, e) => Close());
            buttons.Children.Add(cancel);
            var saveButton = UiTheme.Button("保存", "保存设置并应用快捷键", (s, e) => SaveSettings(), true);
            buttons.Children.Add(saveButton);
            Grid.SetColumn(buttons, 1);
            footerGrid.Children.Add(buttons);
            footer.Child = footerGrid;
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);

            Content = root;
            PreviewKeyDown += OnPreviewKeyDown;
            Closed += (s, e) =>
            {
                _captureAction = null;
                _capturingExitKey = false;
            };
            UpdateHotkeyButtons();
        }

        private static TextBlock SectionTitle(string text)
        {
            TextBlock block = UiTheme.Text(text, 15, null, true);
            block.Margin = new Thickness(0, 18, 0, 8);
            return block;
        }

        private static TextBox AddTextRow(Grid grid, int row, string label, string value, string toolTip)
        {
            var labelBlock = UiTheme.Text(label, 13, UiTheme.Foreground);
            labelBlock.Margin = new Thickness(0, 5, 8, 5);
            Grid.SetRow(labelBlock, row);
            Grid.SetColumn(labelBlock, 0);
            grid.Children.Add(labelBlock);

            var textBox = new TextBox
            {
                Text = value ?? string.Empty,
                ToolTip = toolTip,
                Margin = new Thickness(0, 2, 6, 2),
                Padding = new Thickness(5, 4, 5, 4),
                Background = UiTheme.Brush(UiTheme.Panel),
                Foreground = UiTheme.Brush(UiTheme.Foreground),
                BorderBrush = UiTheme.Brush(UiTheme.Border),
                BorderThickness = new Thickness(1),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(textBox, row);
            Grid.SetColumn(textBox, 1);
            grid.Children.Add(textBox);
            return textBox;
        }

        private void AddHotkeyRow(Grid grid, int row, HotkeyAction action)
        {
            HotkeyBinding binding = HotkeyManager.GetBinding(_draft, action);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var check = new CheckBox
            {
                IsChecked = binding.Enabled,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8, 10, 8),
                ToolTip = "是否启用这个快捷键"
            };
            Grid.SetRow(check, row);
            Grid.SetColumn(check, 0);
            grid.Children.Add(check);
            _hotkeyChecks[action] = check;

            var label = UiTheme.Text(HotkeyManager.GetActionName(action), 13, UiTheme.Foreground);
            label.Margin = new Thickness(0, 8, 8, 8);
            Grid.SetRow(label, row);
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            var button = UiTheme.Button(binding.Display, "点击后按下新的快捷键", (s, e) => BeginCapture(action));
            button.MinWidth = 150;
            Grid.SetRow(button, row);
            Grid.SetColumn(button, 2);
            grid.Children.Add(button);
            _hotkeyButtons[action] = button;
        }

        private void AddExitKeyRow(Grid grid, int row)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = UiTheme.Text("退出截图", 13, UiTheme.Foreground);
            label.Margin = new Thickness(0, 8, 8, 8);
            Grid.SetRow(label, row);
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            _exitKeyButton = UiTheme.Button(_draft.ExitHotkey.Display, "点击后按下截图遮罩的退出键",
                (s, e) => BeginCaptureExit());
            _exitKeyButton.MinWidth = 120;
            panel.Children.Add(_exitKeyButton);
            var reset = UiTheme.Button("默认", "恢复为 Esc", (s, e) =>
            {
                _draft.ExitHotkey = HotkeyBinding.DefaultExit();
                _capturingExitKey = false;
                SetStatus("退出键已恢复为 Esc，保存后生效。");
                UpdateHotkeyButtons();
            });
            reset.Margin = new Thickness(6, 0, 0, 0);
            panel.Children.Add(reset);
            Grid.SetRow(panel, row);
            Grid.SetColumn(panel, 2);
            grid.Children.Add(panel);
        }

        private void BeginCapture(HotkeyAction action)
        {
            _capturingExitKey = false;
            _captureAction = action;
            _status.Text = "请按下新的快捷键组合，Esc 取消。";
            _status.Foreground = UiTheme.Brush(UiTheme.Accent);
            UpdateHotkeyButtons();
            Focus();
        }

        private void BeginCaptureExit()
        {
            _captureAction = null;
            _capturingExitKey = true;
            _status.Text = "请按下截图遮罩的退出键，Esc 取消。";
            _status.Foreground = UiTheme.Brush(UiTheme.Accent);
            UpdateHotkeyButtons();
            Focus();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingExitKey)
            {
                e.Handled = true;
                if (e.Key == Key.Escape)
                {
                    _capturingExitKey = false;
                    SetStatus("已取消退出键修改。");
                    UpdateHotkeyButtons();
                    return;
                }

                Key exitKey = e.Key == Key.System ? e.SystemKey : e.Key;
                HotkeyBinding exitBinding;
                string exitError;
                if (!HotkeyFormatter.TryFromKeyboard(Keyboard.Modifiers, exitKey, out exitBinding, out exitError, true))
                {
                    SetStatus(exitError);
                    return;
                }

                exitBinding.Enabled = true;
                _draft.ExitHotkey = exitBinding;
                _capturingExitKey = false;
                SetStatus("退出键已设置为 " + exitBinding.Display + "，保存后生效。");
                UpdateHotkeyButtons();
                return;
            }

            if (_captureAction == null)
                return;

            e.Handled = true;
            if (e.Key == Key.Escape)
            {
                _captureAction = null;
                SetStatus("已取消快捷键修改。");
                UpdateHotkeyButtons();
                return;
            }

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys modifiers = Keyboard.Modifiers;
            HotkeyBinding binding;
            string error;
            if (!HotkeyFormatter.TryFromKeyboard(modifiers, key, out binding, out error))
            {
                SetStatus(error);
                return;
            }

            binding.Enabled = true;
            HotkeyManager.SetBinding(_draft, _captureAction.Value, binding);
            _captureAction = null;
            SetStatus("已设置为 " + binding.Display + "，保存后生效。");
            UpdateHotkeyButtons();
        }

        private void UpdateHotkeyButtons()
        {
            foreach (var pair in _hotkeyButtons)
            {
                HotkeyBinding binding = HotkeyManager.GetBinding(_draft, pair.Key);
                pair.Value.Content = _captureAction == pair.Key ? "请按快捷键…" : binding.Display;
                pair.Value.IsEnabled = !_capturingExitKey &&
                                       (_captureAction == null || _captureAction == pair.Key);
            }
            if (_exitKeyButton != null)
            {
                _exitKeyButton.Content = _capturingExitKey ? "请按退出键…" : _draft.ExitHotkey.Display;
                _exitKeyButton.IsEnabled = _captureAction == null;
            }
        }

        private void UpdateDimPreview()
        {
            if (_dimSlider == null)
                return;
            int percent = (int)Math.Round(_dimSlider.Value);
            if (_dimPreviewShade != null)
                _dimPreviewShade.Opacity = percent / 100.0;
            if (_dimValue != null)
                _dimValue.Text = percent + "%";
        }

        private void BrowsePath()
        {
            try
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "选择最近截图缓存的保存目录";
                    dialog.SelectedPath = _path.Text;
                    dialog.ShowNewFolderButton = true;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _path.Text = dialog.SelectedPath;
                }
            }
            catch (Exception ex)
            {
                SetStatus("选择目录失败：" + ex.Message);
            }
        }

        private void BrowseOutputPath()
        {
            try
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "选择截图默认保存目录";
                    dialog.SelectedPath = _outputPath.Text;
                    dialog.ShowNewFolderButton = true;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _outputPath.Text = dialog.SelectedPath;
                }
            }
            catch (Exception ex)
            {
                SetStatus("选择目录失败：" + ex.Message);
            }
        }

        private void SaveSettings()
        {
            int days;
            if (!int.TryParse(_days.Text.Trim(), out days) || days < 1 || days > 3650)
            {
                SetStatus("保留天数需要是 1 到 3650 之间的整数。");
                return;
            }

            int maxCount;
            if (!int.TryParse(_maxCount.Text.Trim(), out maxCount) || maxCount < 1 || maxCount > 1000)
            {
                SetStatus("最多保留数量需要是 1 到 1000 之间的整数。");
                return;
            }

            string path = _path.Text.Trim();
            string pathError;
            if (!SettingsService.ValidateCachePath(path, out pathError))
            {
                SetStatus(pathError);
                return;
            }

            string outputPath = _outputPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                SetStatus("请选择默认保存位置。");
                return;
            }

            int jpegQuality;
            if (!int.TryParse(_outputQuality.Text.Trim(), out jpegQuality) || jpegQuality < 60 || jpegQuality > 100)
            {
                SetStatus("JPEG 质量需要是 60 到 100 之间的整数。");
                return;
            }

            _draft.ThemeId = UiTheme.NormalizeId(_themeBox.SelectedValue as string);
            _draft.OutputDirectory = outputPath;
            _draft.OutputAskEachTime = _outputAsk.IsChecked == true;
            string format = (_outputFormat.SelectedItem as string ?? "PNG").ToLowerInvariant();
            _draft.OutputFormat = format == "jpeg" ? "jpg" : format;
            _draft.OutputJpegQuality = jpegQuality;

            _draft.CacheEnabled = _cacheEnabled.IsChecked == true;
            _draft.CacheRetentionDays = days;
            _draft.CacheMaxCount = maxCount;
            _draft.CachePath = path;
            _draft.RememberCaptureStyle = _rememberCaptureStyle.IsChecked == true;
            _draft.SmartSelectionEnabled = _smartSelection.IsChecked == true;
            _draft.PinDoubleClickCloses = _pinDoubleClickCloses.IsChecked == true;
            _draft.StartWithWindows = _startWithWindows.IsChecked == true;
            _draft.CaptureDimOpacity = Math.Max(0, Math.Min(1, _dimSlider.Value / 100.0));

            foreach (var pair in _hotkeyChecks)
                HotkeyManager.GetBinding(_draft, pair.Key).Enabled = pair.Value.IsChecked == true;

            string error = BuildHotkeyError();
            if (error != null)
            {
                SetStatus(error);
                return;
            }

            string saveError = _save(_draft);
            if (saveError != null)
            {
                SetStatus(saveError);
                return;
            }

            DialogResult = true;
            Close();
        }

        private string BuildHotkeyError()
        {
            HotkeyBinding exit = _draft.ExitHotkey;
            if (exit == null || exit.VirtualKey <= 0)
                return "退出键：请先设置一个按键。";

            var seen = new Dictionary<string, HotkeyAction>();
            foreach (HotkeyAction action in new[] { HotkeyAction.Screenshot, HotkeyAction.Fullscreen, HotkeyAction.Pin, HotkeyAction.Cache })
            {
                HotkeyBinding binding = HotkeyManager.GetBinding(_draft, action);
                if (!binding.Enabled)
                    continue;
                if (!binding.IsValid)
                    return HotkeyManager.GetActionName(action) + "：请先设置一个快捷键。";
                string key = binding.Modifiers + ":" + binding.VirtualKey;
                HotkeyAction existing;
                if (seen.TryGetValue(key, out existing))
                {
                    return "快捷键冲突：" + HotkeyManager.GetActionName(existing) + " 和 " +
                           HotkeyManager.GetActionName(action) + " 都使用了 " + binding.Display + "。";
                }
                seen[key] = action;
            }

            string exitKey = exit.Modifiers + ":" + exit.VirtualKey;
            foreach (var pair in seen)
            {
                if (pair.Key == exitKey)
                    return "退出键与快捷键 " + HotkeyManager.GetActionName(pair.Value) + " 冲突，请换一个。";
            }
            return null;
        }

        private void SetStatus(string message)
        {
            _status.Text = message;
            _status.Foreground = UiTheme.Brush(UiTheme.Danger);
        }
    }
}
