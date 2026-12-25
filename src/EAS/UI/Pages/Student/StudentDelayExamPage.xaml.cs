using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 缓考申请（UI 层）：从本人已选且已排考课程中提交申请，业务由 ApplicationService 编排。
    /// </summary>
    public partial class StudentDelayExamPage : UserControl
    {
        private const string AppType = "缓考";

        public StudentDelayExamPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "提交申请", OnSubmit);
                UiHelper.AddButton(ToolbarPanel, "查看详情", ShowDetail);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可提交缓考申请"; return; }

                var rows = ApplicationService.ListByApplicant(u.UserId, "STUDENT", AppType);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "APP_ID", 0 }, { "COURSE_NAME", 150 }, { "REASON", 240 },
                        { "APP_STATUS", 80 }, { "APPROVER_NAME", 90 }, { "APPROVE_NOTE", 200 },
                        { "APPROVE_TIME", 150 }, { "CREATE_TIME", 150 }
                    }, "暂无缓考申请", 100);
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;

                int pending = 0;
                foreach (var r in rows)
                    if (UiHelper.S(r["APP_STATUS"]) == "待审批") pending++;
                StatusText.Text = "共 " + rows.Count + " 条缓考申请，其中待审批 " + pending + " 条";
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

            List<Dictionary<string, object>> courses;
            try
            {
                // 前置条件：必须是本人已选、且该课程已安排考试（BR-39）
                courses = ApplicationService.ListCoursesWithExam(u.UserId);
            }
            catch (Exception ex)
            {
                UiHelper.Error("读取选课信息失败：" + ex.Message);
                return;
            }

            if (courses.Count == 0)
            {
                UiHelper.Info("您没有“已选且已安排考试”的课程，无法申请缓考。\n（缓考只针对已排考的课程，请先在【考试安排】中确认考试信息）",
                                "不满足申请条件");
                return;
            }

            var options = new List<string>();
            foreach (var c in courses)
                options.Add(UiHelper.S(c["OFFER_ID"]) + "|" + UiHelper.S(c["COURSE_ID"]) + "|" + UiHelper.S(c["COURSE_NAME"]));

            var vals = UiHelper.Input("申请缓考",
                DialogField.Combo("COURSE", "缓考课程", options[0], options),
                DialogField.Multiline("REASON", "申请理由"));
            if (vals == null) return;

            string[] parts = UiHelper.S(vals["COURSE"]).Split('|');
            string offerId = parts.Length > 0 ? parts[0].Trim() : "";
            string courseId = parts.Length > 1 ? parts[1].Trim() : "";
            string courseName = parts.Length > 2 ? parts[2].Trim() : "";
            string reason = UiHelper.S(vals["REASON"]);

            var r = ApplicationService.SubmitStudentApplication(AppType, offerId, courseId, courseName, reason);
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条缓考申请"); return; }

            var a = ApplicationService.Get(UiHelper.S(row["APP_ID"]));
            if (a == null) { UiHelper.Info("申请记录不存在"); return; }

            string text = "申请编号：" + UiHelper.S(a["APP_ID"]) +
                          "\n申请类型：" + UiHelper.S(a["APP_TYPE"]) +
                          "\n申请课程：" + UiHelper.S(a["COURSE_NAME"]) + "（" + UiHelper.S(a["COURSE_ID"]) + "）" +
                          "\n申请理由：" + UiHelper.S(a["REASON"]) +
                          "\n申请时间：" + UiHelper.S(a["CREATE_TIME"]) +
                          "\n审批状态：" + UiHelper.S(a["APP_STATUS"]) +
                          "\n审批人：" + UiHelper.S(a["APPROVER_NAME"]) +
                          "\n审批意见：" + UiHelper.S(a["APPROVE_NOTE"]) +
                          "\n审批时间：" + UiHelper.S(a["APPROVE_TIME"]);
            UiHelper.Detail("缓考申请详情", text);
        }
    }
}
