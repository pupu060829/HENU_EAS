using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 调停课申请（UI 层）：教师提交调课 / 停课申请，业务由 ApplicationService 编排。
    /// </summary>
    public partial class TeacherApplicationPage : UserControl
    {
        public TeacherApplicationPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "提交申请", OnSubmit);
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
                if (u == null) { StatusText.Text = "请先登录"; return; }

                var rows = ApplicationService.ListTeacherApplications(u.UserId);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "APP_ID", 0 }, { "APP_TYPE", 75 }, { "ADJUST_SCOPE", 80 }, { "COURSE_NAME", 160 },
                        { "ORIGIN_TIME", 130 }, { "NEW_TIME", 130 },
                        { "REASON", 260 }, { "APP_STATUS", 85 }, { "APPROVER_NAME", 95 },
                        { "APPROVE_NOTE", 200 }, { "APPROVE_TIME", 150 }, { "CREATE_TIME", 150 }
                    },
                    "暂无调停课申请", 110);

                if (rows.Count == 0) StatusText.Text = "暂无调停课申请";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void OnSubmit()
        {
            var u = AppState.CurrentLoginUser;
            if (u == null) { UiHelper.Info("请先登录"); return; }

            try
            {
                var offers = CourseService.ListOffersByTeacher(u.UserId);
                if (offers.Count == 0) { UiHelper.Info("您当前没有可申请调停课的开课记录"); return; }

                var options = new List<string>();
                foreach (var o in offers)
                    options.Add(UiHelper.S(o["OFFER_ID"]) + "|" + UiHelper.S(o["COURSE_ID"]) + "|" + UiHelper.S(o["COURSE_NAME"]));

                var v = UiHelper.Input("提交调停课申请",
                    DialogField.Combo("TYPE", "申请类型", "调课", new[] { "调课", "停课" }),
                    DialogField.Combo("COURSE", "申请课程", options[0], options),
                    DialogField.Combo("SCOPE", "调整范围（单次课=只调这一节，整条=此后都改）",
                        "整条排课", new[] { "整条排课", "单次课" }),
                    DialogField.Text("ORIGIN", "原上课时间（如 2024-11-20 10:00，单次调课必填）", "", false),
                    DialogField.Text("NEW", "调整后时间（如 2024-11-22 14:00）", "", false),
                    DialogField.Multiline("REASON", "申请理由"));
                if (v == null) return;

                string type = v["TYPE"];
                string[] parts = (v["COURSE"] ?? "").Split('|');
                if (parts.Length < 3)
                {
                    UiHelper.Error("课程信息解析失败，请刷新后重试");
                    return;
                }
                string offerId = parts[0].Trim();
                string courseId = parts[1].Trim();
                string courseName = parts[2].Trim();
                string reason = v["REASON"];

                DateTime originTime, newTime;
                DateTime? origin = DateTime.TryParse((v["ORIGIN"] ?? "").Trim(), out originTime) ? (DateTime?)originTime : null;
                DateTime? newer = DateTime.TryParse((v["NEW"] ?? "").Trim(), out newTime) ? (DateTime?)newTime : null;

                string scope = type == "调课" ? v["SCOPE"] : "";

                var r = ApplicationService.SubmitTeacherApplication(
                    type, offerId, courseId, courseName, reason, origin, newer, u.RealName, u.UserId, scope);
                if (string.IsNullOrEmpty(r.Title)) UiHelper.Info(r.Message);
                else UiHelper.Info(r.Message, r.Title);
                Refresh();
            }
            catch (Exception ex)
            {
                UiHelper.Error("提交申请失败：" + ex.Message);
            }
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条申请"); return; }

            string text = "申请编号：" + UiHelper.S(row["APP_ID"]) +
                          "\n申请类型：" + UiHelper.S(row["APP_TYPE"]) +
                          "\n调整范围：" + (UiHelper.S(row.ContainsKey("ADJUST_SCOPE") ? row["ADJUST_SCOPE"] : null).Length == 0
                              ? "-" : UiHelper.S(row["ADJUST_SCOPE"])) +
                          "\n申请课程：" + UiHelper.S(row["COURSE_NAME"]) +
                          "\n原上课时间：" + (UiHelper.S(row.ContainsKey("ORIGIN_TIME") ? row["ORIGIN_TIME"] : null).Length == 0 ? "-" : UiHelper.S(row["ORIGIN_TIME"])) +
                          "\n调整后时间：" + (UiHelper.S(row.ContainsKey("NEW_TIME") ? row["NEW_TIME"] : null).Length == 0 ? "-" : UiHelper.S(row["NEW_TIME"])) +
                          "\n审批状态：" + UiHelper.S(row["APP_STATUS"]) +
                          "\n申请人：" + AppState.CurrentLoginUser?.RealName +
                          "\n申请时间：" + UiHelper.S(row["CREATE_TIME"]) +
                          "\n审批人：" + UiHelper.S(row["APPROVER_NAME"]) +
                          "\n审批时间：" + UiHelper.S(row["APPROVE_TIME"]) +
                          "\n审批意见：" + UiHelper.S(row["APPROVE_NOTE"]) +
                          "\n\n申请理由：\n" + UiHelper.S(row["REASON"]);
            UiHelper.Detail("调停课申请详情 - " + UiHelper.S(row["APP_TYPE"]), text);
        }
    }
}
