using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>操作日志（UI 层，数据来自 SystemService）。</summary>
    public partial class AdminLogPage : UserControl
    {
        private TextBox _keyword;

        public AdminLogPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox { Width = 180, Height = 28, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "显示全部", () => { _keyword.Text = ""; Refresh(); });
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                string k = _keyword == null ? "" : _keyword.Text.Trim();
                var rows = SystemService.ListLogs(k);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int> { { "LOG_ID", 0 }, { "USER_NAME", 110 }, { "ROLE", 80 }, { "ACTION", 140 }, { "DETAIL", 420 }, { "CREATE_TIME", 160 } },
                    k.Length > 0 ? "没有匹配的操作日志" : "暂无操作日志", 120);
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }
    }
}
