using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 学生选课：时间冲突校验、容量校验、满员进入候补队列。
    /// </summary>
    public partial class StudentSelectCoursePage : UserControl
    {
        private TextBox _keyword;

        public StudentSelectCoursePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox { Width = 160, Height = 28, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "选课", OnSelect);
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
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可进行选课"; return; }

                string k = _keyword == null ? "" : (_keyword.Text ?? "").Trim();
                var rows = SelectionService.ListAvailable(u.UserId, k);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "OFFER_ID", 0 }, { "COURSE_ID", 80 }, { "COURSE_NAME", 150 },
                        { "TEACHER_NAME", 90 }, { "CREDIT", 60 }, { "MAX_STUDENTS", 60 },
                        { "ENROLLED", 70 }, { "REMAIN", 60 }, { "TIME_INFO", 220 }, { "MY_STATUS", 70 }
                    },
                    "暂无可选课程", 100);
                if (MainListView.View is GridView gv && gv.Columns.Count > 0) gv.Columns[0].Width = 0;

                StatusText.Text = (SystemService.SelectionOpen() ? "选课开放中：" : "选课已关闭：") +
                                  "共 " + rows.Count + " 门课程";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void OnSelect()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要选的课程"); return; }
            if (!SystemService.SelectionOpen()) { UiHelper.Info("当前不在选课开放时间，无法选课"); return; }

            var u = AppState.CurrentLoginUser;
            if (u == null || u.Role != "STUDENT") { UiHelper.Info("仅学生可选课"); return; }

            string offerId = UiHelper.S(row["OFFER_ID"]);
            string status = UiHelper.S(row["MY_STATUS"]);
            if (status == "已选") { UiHelper.Info("您已经选过这门课程了"); return; }
            if (status == "候补") { UiHelper.Info("该课程已满，您已在候补队列中"); return; }

            // 选课为多表联动（占名额 + 写选课记录 + 写日志），整体事务由 SelectionService 编排（BR-54）
            var outcome = SelectionService.Select(u.UserId, offerId);
            if (!outcome.Success)
            {
                UiHelper.Info(outcome.Message);
                return;
            }

            if (outcome.Kind == "FULL")
            {
                string pos = outcome.Message.Split('|')[1];
                UiHelper.Info("该课程已满员，您已进入候补队列，当前排在第 " + pos + " 位。\n如有学生退课，系统将按顺序自动补选并通知您。");
            }
            else
            {
                UiHelper.Info("选课成功！");
            }
            Refresh();
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一门课程"); return; }
            string offerId = UiHelper.S(row["OFFER_ID"]);
            var o = SelectionService.GetOfferDetail(offerId);
            if (o == null) return;
            string text = "课程名称：" + UiHelper.S(o["COURSE_NAME"]) + "\n课程号：" + UiHelper.S(o["COURSE_ID"]) +
                          "\n学期：" + UiHelper.S(o["SEMESTER"]) + "\n授课教师：" + UiHelper.S(o["TEACHER_NAME"]) +
                          "\n学分：" + UiHelper.S(o["CREDIT"]) + "\n容量：" + UiHelper.S(o["MAX_STUDENTS"]) +
                          "，已选：" + UiHelper.S(o["ENROLLED"]) + "\n状态：" + UiHelper.S(o["STATUS"]) +
                          "\n上课安排：\n" + UiHelper.S(o["SCHEDULE_DETAIL"]);
            UiHelper.Detail("课程详情 - " + UiHelper.S(o["COURSE_NAME"]), text);
        }
    }
}
