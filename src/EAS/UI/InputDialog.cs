using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EAS.UI
{
    /// <summary>输入对话框中的一个字段</summary>
    public class DialogField
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Value { get; set; } = "";
        public string Kind { get; set; } = "text"; // text / multiline / combo / date
        public bool Required { get; set; } = true;
        public List<string> Options { get; set; } = new List<string>();

        public static DialogField Text(string key, string label, string value = "", bool required = true)
        {
            return new DialogField { Key = key, Label = label, Value = value ?? "", Required = required };
        }

        public static DialogField Multiline(string key, string label, string value = "", bool required = true)
        {
            return new DialogField { Key = key, Label = label, Value = value ?? "", Required = required, Kind = "multiline" };
        }

        public static DialogField Combo(string key, string label, string value, IEnumerable<string> options, bool required = true)
        {
            return new DialogField
            {
                Key = key,
                Label = label,
                Value = value ?? "",
                Required = required,
                Kind = "combo",
                Options = (options ?? new string[0]).ToList()
            };
        }

        public static DialogField Date(string key, string label, string value = "", bool required = true)
        {
            return new DialogField { Key = key, Label = label, Value = value ?? "", Required = required, Kind = "date" };
        }
    }

    /// <summary>
    /// 通用录入窗口：根据 DialogField 集合动态生成表单，避免每个模块重复写 XAML。
    /// </summary>
    public class InputDialog : Window
    {
        private readonly List<DialogField> _fields;
        private readonly Dictionary<string, FrameworkElement> _inputs = new Dictionary<string, FrameworkElement>();

        public Dictionary<string, string> Values { get; private set; } = new Dictionary<string, string>();

        public InputDialog(string title, IEnumerable<DialogField> fields)
        {
            _fields = (fields ?? new DialogField[0]).ToList();

            Title = title;
            Width = 480;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 720;
            var ownerWindow = Application.Current == null ? null : Application.Current.MainWindow;
            if (ownerWindow != null && ownerWindow.IsVisible)
            {
                Owner = ownerWindow;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            Background = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 13;
            ShowInTaskbar = false;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var panel = new StackPanel { Margin = new Thickness(24, 18, 24, 6) };
            foreach (var f in _fields)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = f.Label + (f.Required ? " *" : ""),
                    Margin = new Thickness(0, 8, 0, 4),
                    Foreground = new SolidColorBrush(Color.FromRgb(85, 85, 85))
                });
                var input = BuildInput(f);
                _inputs[f.Key] = input;
                panel.Children.Add(input);
            }

            var scroll = new ScrollViewer
            {
                Content = panel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 580
            };
            Grid.SetRow(scroll, 0);
            root.Children.Add(scroll);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(24, 10, 24, 16)
            };
            var ok = new Button { Content = "确定", Width = 84, Height = 32, Margin = new Thickness(0, 0, 10, 0) };
            ok.Click += Ok_Click;
            var cancel = new Button { Content = "取消", Width = 84, Height = 32 };
            cancel.Click += (s, e) => { DialogResult = false; Close(); };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            Grid.SetRow(buttons, 1);
            root.Children.Add(buttons);

            Content = root;
        }

        private FrameworkElement BuildInput(DialogField f)
        {
            if (f.Kind == "combo")
            {
                var cb = new ComboBox
                {
                    ItemsSource = f.Options,
                    Height = 30,
                    Padding = new Thickness(4, 2, 4, 2)
                };
                int idx = f.Options.IndexOf(f.Value);
                cb.SelectedIndex = idx >= 0 ? idx : (f.Options.Count > 0 ? 0 : -1);
                return cb;
            }
            if (f.Kind == "date")
            {
                var dp = new DatePicker { Height = 30 };
                DateTime d;
                if (DateTime.TryParse(f.Value, out d)) dp.SelectedDate = d;
                return dp;
            }
            if (f.Kind == "multiline")
            {
                return new TextBox
                {
                    Text = f.Value,
                    Height = 86,
                    AcceptsReturn = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Padding = new Thickness(6, 4, 6, 4)
                };
            }
            return new TextBox { Text = f.Value, Height = 30, Padding = new Thickness(6, 4, 6, 4) };
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Values = new Dictionary<string, string>();
            foreach (var f in _fields)
            {
                FrameworkElement el = _inputs[f.Key];
                string value = "";
                if (el is ComboBox cb) value = cb.SelectedItem == null ? "" : cb.SelectedItem.ToString();
                else if (el is DatePicker dp) value = dp.SelectedDate.HasValue ? dp.SelectedDate.Value.ToString("yyyy-MM-dd") : "";
                else if (el is TextBox tb) value = (tb.Text ?? "").Trim();

                if (f.Required && string.IsNullOrWhiteSpace(value))
                {
                    MessageBox.Show("请填写：" + f.Label, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Values[f.Key] = value;
            }
            DialogResult = true;
            Close();
        }
    }

    /// <summary>只读详情窗口（公告内容、申请详情等）</summary>
    public class DetailDialog : Window
    {
        public DetailDialog(string title, string content)
        {
            Title = title;
            Width = 580;
            Height = 480;
            var ownerWindow = Application.Current == null ? null : Application.Current.MainWindow;
            if (ownerWindow != null && ownerWindow.IsVisible)
            {
                Owner = ownerWindow;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            Background = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            ShowInTaskbar = false;

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var box = new TextBox
            {
                Text = content ?? "",
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(221, 221, 221)),
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                Padding = new Thickness(10),
                FontSize = 13
            };
            Grid.SetRow(box, 0);
            root.Children.Add(box);

            var close = new Button
            {
                Content = "关闭",
                Width = 84,
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            close.Click += (s, e) => Close();
            Grid.SetRow(close, 1);
            root.Children.Add(close);

            Content = root;
        }
    }
}
