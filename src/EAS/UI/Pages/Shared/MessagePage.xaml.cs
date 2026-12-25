using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Shared
{
    /// <summary>消息中心：接收成绩发布、审批结果、调停课等系统推送</summary>
    public partial class MessagePage : UserControl
    {
        public MessagePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "查看详情", ViewSelected);
                UiHelper.AddButton(ToolbarPanel, "标记已读", MarkRead);
                UiHelper.AddButton(ToolbarPanel, "全部已读", MarkAllRead);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null) return;
                var rows = SystemService.ListMessages(u.UserId);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int> { { "MSG_ID", 0 }, { "TITLE", 220 }, { "CONTENT", 300 }, { "MSG_TYPE", 90 }, { "IS_READ", 70 }, { "CREATE_TIME", 150 } },
                    "暂无消息", 120);
                // 隐藏编号列
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void ViewSelected()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条消息"); return; }
            UiHelper.Detail(UiHelper.S(row["TITLE"]),
                "类型：" + UiHelper.S(row["MSG_TYPE"]) + "\n时间：" + UiHelper.S(row["CREATE_TIME"]) +
                "\n\n" + UiHelper.S(row["CONTENT"]));
            MarkRead(row);
            Refresh();
        }

        private void MarkRead()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条消息"); return; }
            MarkRead(row);
            Refresh();
        }

        private void MarkRead(Dictionary<string, object> row)
        {
            if (UiHelper.S(row["IS_READ"]) == "未读")
            {
                SystemService.MarkRead(UiHelper.S(row["MSG_ID"]));
            }
        }

        private void MarkAllRead()
        {
            var u = AppState.CurrentLoginUser;
            var r = SystemService.MarkAllRead(u.UserId);
            UiHelper.Info(r.Message);
            Refresh();
        }

        private void MainListView_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ViewSelected();
        }
    }
}
