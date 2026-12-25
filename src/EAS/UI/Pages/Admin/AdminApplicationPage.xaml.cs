using System;
using System.Windows;
using System.Collections.Generic;
using System.Text;
using System.Windows.Controls;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员申请审批（UI 层，业务逻辑在 ApplicationService）。</summary>
    public partial class AdminApplicationPage : UserControl
    {
        private ComboBox _statusFilter;

        public AdminApplicationPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _statusFilter = new ComboBox
                {
                    Width = 110, Height = 28, Margin = new Thickness(6, 0, 6, 0),
                    ItemsSource = new[] { "全部", "待审批", "已通过", "已驳回" }
                };
                _statusFilter.SelectedIndex = 0;
                ToolbarPanel.Children.Add(_statusFilter);
                _statusFilter.SelectionChanged += (a, b) => Refresh();
                UiHelper.AddButton(ToolbarPanel, "通过", () => Approve(true));
                UiHelper.AddButton(ToolbarPanel, "驳回", () => Approve(false));
                UiHelper.AddButton(ToolbarPanel, "查看详情", ShowDetail);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                string status = _statusFilter == null ? "全部" : UiHelper.S(_statusFilter.SelectedItem);
                var rows = ApplicationService.ListByStatus(status);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "APP_ID", 0 }, { "APPLICANT_NAME", 90 }, { "APPLICANT_ROLE", 90 },
                        { "APP_TYPE", 70 }, { "COURSE_NAME", 150 }, { "REASON", 240 },
                        { "APP_STATUS", 70 }, { "APPROVER_NAME", 90 }, { "APPROVE_NOTE", 150 },
                        { "APPROVE_TIME", 140 }, { "CREATE_TIME", 140 }
                    }, "暂无申请记录", 100);
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private void Approve(bool pass)
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条申请记录"); return; }
            if (UiHelper.S(row["APP_STATUS"]) != "待审批") { UiHelper.Info("只能审批“待审批”状态的申请"); return; }
            string appId = UiHelper.S(row["APP_ID"]);

            var values = UiHelper.Input(pass ? "通过申请" : "驳回申请",
                DialogField.Multiline("note", "审批意见", pass ? "同意" : "", true));
            if (values == null) return;
            string note = (values["note"] ?? "").Trim();
            if (note.Length == 0) { UiHelper.Info("请填写审批意见。"); return; }
            if (!UiHelper.Confirm("确定" + (pass ? "通过" : "驳回") + "该申请吗？\n\n申请人：" +
                                    UiHelper.S(row["APPLICANT_NAME"]) + "\n类型：" + UiHelper.S(row["APP_TYPE"]) +
                                    "\n课程：" + UiHelper.S(row["COURSE_NAME"]) +
                                    "\n\n审批结果提交后不可修改。", pass ? "确认通过" : "确认驳回")) return;

            try
            {
                var outcome = ApplicationService.Approve(appId, pass, note);
                Refresh();
                if (!outcome.Handled) { UiHelper.Info("该申请已被处理，请刷新后查看"); return; }

                // Extra 以“；”分隔各条联动结果，逐条换行显示，便于核对到底改动了哪些业务数据
                string detail = (outcome.Extra ?? "").Replace("；", "\n· ");
                UiHelper.Info((pass ? "申请已通过" : "申请已驳回") + detail);
            }
            catch (Exception ex) { UiHelper.Error("审批失败：" + ex.Message); }
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条申请记录"); return; }
            try
            {
                var app = ApplicationService.GetDetail(UiHelper.S(row["APP_ID"]));
                if (app == null) { UiHelper.Info("申请记录不存在"); return; }
                string role = UiHelper.S(app["APPLICANT_ROLE"]);
                if (role == "STUDENT") role = "学生"; else if (role == "TEACHER") role = "教师";

                var sb = new StringBuilder();
                sb.AppendLine("申请编号：" + UiHelper.S(app["APP_ID"]));
                sb.AppendLine("申请人：" + UiHelper.S(app["APPLICANT_NAME"]) + "（" + role + "，" + UiHelper.S(app["APPLICANT_ID"]) + "）");
                sb.AppendLine("申请类型：" + UiHelper.S(app["APP_TYPE"]));
                sb.AppendLine("课程：" + UiHelper.S(app["COURSE_NAME"]) + "（" + UiHelper.S(app["COURSE_ID"]) + "）");
                sb.AppendLine("开课编号：" + UiHelper.S(app["OFFER_ID"]));
                if (role == "教师" && (UiHelper.S(app["APP_TYPE"]) == "调课" || UiHelper.S(app["APP_TYPE"]) == "停课"))
                {
                    sb.AppendLine("原上课时间：" + (UiHelper.S(app["ORIGIN_TIME"]).Length == 0 ? "未填写" : UiHelper.S(app["ORIGIN_TIME"])));
                    sb.AppendLine("调整后时间：" + (UiHelper.S(app["NEW_TIME"]).Length == 0 ? "未填写" : UiHelper.S(app["NEW_TIME"])));
                }
                sb.AppendLine("申请时间：" + UiHelper.S(app["CREATE_TIME"]));
                sb.AppendLine("当前状态：" + UiHelper.S(app["APP_STATUS"]));
                sb.AppendLine("附件：" + (UiHelper.S(app["ATTACHMENT"]).Length == 0 ? "无" : UiHelper.S(app["ATTACHMENT"])));
                sb.AppendLine();
                sb.AppendLine("申请理由：");
                sb.AppendLine(UiHelper.S(app["REASON"]));
                sb.AppendLine();
                sb.AppendLine("审批人：" + UiHelper.S(app["APPROVER_NAME"]));
                sb.AppendLine("审批时间：" + UiHelper.S(app["APPROVE_TIME"]));
                sb.AppendLine("审批意见：" + UiHelper.S(app["APPROVE_NOTE"]));
                UiHelper.Detail("申请详情 - " + UiHelper.S(app["APP_TYPE"]), sb.ToString());
            }
            catch (Exception ex) { UiHelper.Error("查询失败：" + ex.Message); }
        }
    }
}
