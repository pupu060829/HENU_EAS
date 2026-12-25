using System;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员通知公告（UI 层，业务逻辑在 NoticeService）。</summary>
    public partial class AdminNoticePage : UserControl
    {
        private static readonly string[] NoticeTypes = { "通知", "公告", "考试", "选课" };
        private static readonly string[] TargetRoles = { "ALL", "STUDENT", "TEACHER", "ADMIN" };

        public AdminNoticePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "发布公告", AddNotice);
                UiHelper.AddButton(ToolbarPanel, "编辑公告", EditNotice);
                UiHelper.AddButton(ToolbarPanel, "删除公告", DeleteNotice);
                UiHelper.AddButton(ToolbarPanel, "查看内容", ShowContent);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = NoticeService.ListAll();
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "NOTICE_ID", 0 }, { "TITLE", 220 }, { "CONTENT", 320 },
                        { "NOTICE_TYPE", 70 }, { "TARGET_ROLE", 80 }, { "PUBLISH_NAME", 100 },
                        { "IS_TOP", 70 }, { "CREATE_TIME", 150 }
                    }, "暂无公告", 120);
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private static DialogField[] BuildFields(string title, string content, string type, string target, string top)
            => new[]
            {
                DialogField.Text("title", "标题", title),
                DialogField.Multiline("content", "内容", content),
                DialogField.Combo("type", "类型", type, NoticeTypes),
                DialogField.Combo("target", "接收对象", target, TargetRoles),
                DialogField.Combo("top", "是否置顶", top, new[] { "是", "否" })
            };

        private void AddNotice()
        {
            var values = UiHelper.Input("发布公告", BuildFields("", "", "通知", "ALL", "否"));
            if (values == null) return;
            Show(NoticeService.Add(values["title"], values["content"], values["type"],
                values["target"], values["top"] == "是" ? 1 : 0));
        }

        private void EditNotice()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条公告"); return; }
            string id = UiHelper.S(row["NOTICE_ID"]);
            string topText = UiHelper.I(row["IS_TOP"]) == 1 ? "是" : "否";
            var values = UiHelper.Input("编辑公告",
                BuildFields(UiHelper.S(row["TITLE"]), UiHelper.S(row["CONTENT"]),
                    UiHelper.S(row["NOTICE_TYPE"]), UiHelper.S(row["TARGET_ROLE"]), topText));
            if (values == null) return;
            Show(NoticeService.Update(id, values["title"], values["content"], values["type"],
                values["target"], values["top"] == "是" ? 1 : 0));
        }

        private void DeleteNotice()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条公告"); return; }
            string id = UiHelper.S(row["NOTICE_ID"]);
            string title = UiHelper.S(row["TITLE"]);
            if (!UiHelper.Confirm("确定删除公告《" + title + "》吗？")) return;
            Show(NoticeService.Delete(id, title));
        }

        private void ShowContent()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条公告"); return; }
            try
            {
                var n = NoticeService.Get(UiHelper.S(row["NOTICE_ID"]));
                if (n == null) { UiHelper.Info("公告不存在"); return; }
                string text = "标题：" + UiHelper.S(n["TITLE"]) +
                              "\n类型：" + UiHelper.S(n["NOTICE_TYPE"]) +
                              "\n接收对象：" + UiHelper.S(n["TARGET_ROLE"]) +
                              "\n发布人：" + UiHelper.S(n["PUBLISH_NAME"]) +
                              "\n是否置顶：" + (UiHelper.I(n["IS_TOP"]) == 1 ? "是" : "否") +
                              "\n发布时间：" + UiHelper.S(n["CREATE_TIME"]) +
                              "\n\n" + UiHelper.S(n["CONTENT"]);
                UiHelper.Detail("公告详情 - " + UiHelper.S(n["TITLE"]), text);
            }
            catch (Exception ex) { UiHelper.Error("查询失败：" + ex.Message); }
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }
    }
}
