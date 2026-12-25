using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 学生退课（UI 层）：校验选课开关，业务由 SelectionService.Drop 编排（释放名额 + 候补补位 + 通知 + 日志）。
    /// </summary>
    public partial class StudentDropCoursePage : UserControl
    {
        public StudentDropCoursePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "退课", OnDrop);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人选课"; return; }

                var rows = SelectionService.ListMyActive(u.UserId);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "OFFER_ID", 0 }, { "COURSE_ID", 80 }, { "COURSE_NAME", 160 },
                        { "TEACHER_NAME", 90 }, { "CREDIT", 60 }, { "STATUS", 70 },
                        { "TIME_INFO", 220 }, { "SELECT_TIME", 150 }
                    }, "暂无选课记录", 100);
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;

                StatusText.Text = "选课" + (SystemService.SelectionOpen() ? "开放中" : "已关闭") +
                                  "，可退选记录 " + rows.Count + " 条";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void OnDrop()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要退选的课程"); return; }
            if (!SystemService.SelectionOpen()) { UiHelper.Info("当前不在选课开放时间，不允许退课"); return; }

            string offerId = UiHelper.S(row["OFFER_ID"]);
            string courseName = UiHelper.S(row["COURSE_NAME"]);
            string status = UiHelper.S(row["STATUS"]);
            if (!UiHelper.Confirm("确定退选《" + courseName + "》吗？", "退课确认")) return;

            var u = AppState.CurrentLoginUser;
            if (u == null || u.Role != "STUDENT") { UiHelper.Info("仅学生可退课"); return; }

            var r = SelectionService.Drop(u.UserId, offerId, courseName, status);
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }
    }
}
