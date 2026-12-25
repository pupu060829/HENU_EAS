using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 我的课程：已选课程的教学信息（课程类型、学时、教材、教师、上课时间），支持关键字检索与详情查看。
    /// </summary>
    public partial class StudentCourseInfoPage : UserControl
    {
        private TextBox _keyword;

        public StudentCourseInfoPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox { Width = 160, Height = 28, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "课程详情", ShowDetail);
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
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人课程信息"; return; }

                string k = _keyword == null ? "" : (_keyword.Text ?? "").Trim();
                var rows = CourseService.ListCoursesForStudent(u.UserId, k);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "COURSE_ID", 80 }, { "COURSE_NAME", 150 }, { "COURSE_TYPE", 80 },
                        { "CREDIT", 60 }, { "TOTAL_HOURS", 70 }, { "THEORY_HOURS", 70 },
                        { "PRACTICE_HOURS", 70 }, { "TEXTBOOK", 200 }, { "TEACHER_NAME", 90 },
                        { "TIME_INFO", 200 }
                    }, "暂无已选课程", 100);

                StatusText.Text = "已选课程 " + rows.Count + " 门";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一门课程"); return; }

            string courseId = UiHelper.S(row["COURSE_ID"]);
            var c = CourseService.GetCourseDetailForStudent(courseId);
            if (c == null) { UiHelper.Info("未找到该课程的基础信息"); return; }

            string text = "课程号：" + UiHelper.S(c["COURSE_ID"]) +
                          "\n课程名称：" + UiHelper.S(c["COURSE_NAME"]) +
                          "\n课程类型：" + UiHelper.S(c["COURSE_TYPE"]) +
                          "\n学分：" + UiHelper.S(c["CREDIT"]) +
                          "\n总学时：" + UiHelper.S(c["TOTAL_HOURS"]) +
                          "\n理论学时：" + UiHelper.S(c["THEORY_HOURS"]) +
                          "\n实践学时：" + UiHelper.S(c["PRACTICE_HOURS"]) +
                          "\n教材：" + UiHelper.S(c["TEXTBOOK"]) +
                          "\n开课教师及学期：" + UiHelper.S(c["OFFER_INFO"]) +
                          "\n\n上课安排：\n" + UiHelper.S(c["SCHEDULE_DETAIL"]);
            UiHelper.Detail("课程详情 - " + UiHelper.S(c["COURSE_NAME"]), text);
        }
    }
}
