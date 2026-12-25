using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Shared
{
    /// <summary>
    /// 通知公告：按当前登录角色展示全站公告与定向公告，支持关键字检索与详情查看。
    /// </summary>
    public partial class NoticePage : UserControl
    {
        private TextBox _keyword;

        public NoticePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox { Width = 160, Height = 28, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "查看详情", ShowDetail);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                MainListView.MouseDoubleClick += (a, b) => ShowDetail();
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                string role = u == null ? "STUDENT" : UiHelper.S(u.Role);
                string k = _keyword == null ? "" : (_keyword.Text ?? "").Trim();

                var rows = NoticeService.ListForRole(role, k);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "NOTICE_ID", 0 }, { "TITLE", 280 }, { "NOTICE_TYPE", 80 },
                        { "TARGET_ROLE", 100 }, { "PUBLISH_NAME", 110 },
                        { "IS_TOP", 70 }, { "CREATE_TIME", 160 }
                    }, "暂无公告", 100);
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;

                StatusText.Text = "共 " + rows.Count + " 条公告";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条公告"); return; }

            var n = NoticeService.Get(UiHelper.S(row["NOTICE_ID"]));
            if (n == null) { UiHelper.Info("公告不存在或已被删除"); return; }

            string text = "标题：" + UiHelper.S(n["TITLE"]) +
                          "\n类型：" + UiHelper.S(n["NOTICE_TYPE"]) +
                          "\n接收对象：" + UiHelper.S(n["TARGET_ROLE"]) +
                          "\n发布人：" + UiHelper.S(n["PUBLISH_NAME"]) +
                          "\n发布时间：" + UiHelper.S(n["CREATE_TIME"]) +
                          "\n\n" + UiHelper.S(n["CONTENT"]);
            UiHelper.Detail("公告详情 - " + UiHelper.S(n["TITLE"]), text);
        }
    }
}
