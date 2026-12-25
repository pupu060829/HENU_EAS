using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using EAS.DAL;

namespace EAS.UI
{
    /// <summary>
    /// 纯表示层辅助：控件构造、列表渲染、对话框。
    /// 本类不含任何 SQL、数据访问或业务规则——那些职责分别位于 DAL/ 与 BLL/ 层。
    /// </summary>
    public static class UiHelper
    {
        // ---------------- 取值（供界面显示格式化）----------------
        public static Dictionary<string, object> Selected(ListView lv)
            => lv == null ? null : lv.SelectedItem as Dictionary<string, object>;

        public static string S(object o) => ValueHelper.S(o);
        public static int I(object o) => ValueHelper.I(o);
        public static decimal Dec(object o) => ValueHelper.Dec(o);
        public static bool B(object o) => ValueHelper.B(o);

        // ---------------- 工具栏 / 列表 ----------------
        public static Button AddButton(Panel panel, string text, System.Action click)
        {
            var b = new Button
            {
                Content = text,
                Margin = new Thickness(6, 0, 6, 0),
                Padding = new Thickness(10, 4, 10, 4)
            };
            try
            {
                var style = Application.Current.TryFindResource("MaterialDesignFlatButton") as Style;
                if (style != null) b.Style = style;
            }
            catch { }
            b.Click += (s, e) => click();
            panel.Children.Add(b);
            return b;
        }

        public static void Fill(ListView lv, TextBlock status, List<Dictionary<string, object>> rows,
            int width = 140, string empty = "暂无数据")
            => Fill(lv, status, rows, new Dictionary<string, int>(), empty, width);

        public static void Fill(ListView lv, TextBlock status, List<Dictionary<string, object>> rows,
            Dictionary<string, int> widths, string empty = "暂无数据", int defaultWidth = 140)
        {
            var gv = new GridView();
            if (rows != null && rows.Count > 0)
            {
                foreach (var k in rows[0].Keys)
                {
                    int w = widths != null && widths.ContainsKey(k) ? widths[k] : defaultWidth;

                    // 显式给 0 的列保持隐藏（各页面用 Columns[0].Width = 0 隐藏主键列）
                    if (w == 0)
                    {
                        gv.Columns.Add(new GridViewColumn
                        {
                            Header = GridColumnHelper.Get(k),
                            DisplayMemberBinding = new Binding("[" + k + "]"),
                            Width = 0
                        });
                        continue;
                    }

                    // 其余列交给 GridView 自动定宽（Width=NaN）：
                    // 表头按真实字体和模板内边距计算，单元格按内容计算，任何一类都不会被截断。
                    gv.Columns.Add(new GridViewColumn
                    {
                        Header = GridColumnHelper.Get(k),
                        DisplayMemberBinding = new Binding("[" + k + "]"),
                        Width = double.NaN
                    });
                }
                lv.View = gv;
                lv.ItemsSource = rows;
                status.Text = "共 " + rows.Count + " 条记录";
            }
            else
            {
                lv.View = gv;
                lv.ItemsSource = null;
                status.Text = empty;
            }
        }

        // ---------------- 对话框 ----------------
        public static Dictionary<string, string> Input(string title, params DialogField[] fields)
        {
            var dlg = new InputDialog(title, fields);
            return dlg.ShowDialog() == true ? dlg.Values : null;
        }

        public static void Detail(string title, string content) => new DetailDialog(title, content).ShowDialog();

        public static bool Confirm(string message, string title = "确认")
            => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        public static void Info(string message, string title = "提示")
            => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

        public static void Error(string message, string title = "错误")
            => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
