using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员成绩统计与发布（UI 层，业务逻辑在 ScoreService）。</summary>
    public partial class AdminScorePublishPage : UserControl
    {
        private static readonly Dictionary<string, string> ColumnHeaders = new Dictionary<string, string>
        {
            { "SCORE_COUNT", "成绩人数" }, { "AVG_SCORE", "平均分" }, { "MAX_SCORE", "最高分" },
            { "MIN_SCORE", "最低分" }, { "PASS_RATE", "及格率(%)" }, { "PUBLISHED_COUNT", "已发布" },
            { "UNPUBLISHED_COUNT", "未发布" }
        };

        public AdminScorePublishPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "成绩明细", ShowDetail);
                UiHelper.AddButton(ToolbarPanel, "发布成绩", PublishScores);
                UiHelper.AddButton(ToolbarPanel, "撤销发布", RevokeScores);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = ScoreService.ListSummary();
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "OFFER_ID", 0 }, { "COURSE_NAME", 170 }, { "TEACHER_NAME", 90 },
                        { "SEMESTER", 110 }, { "SCORE_COUNT", 80 }, { "AVG_SCORE", 70 },
                        { "MAX_SCORE", 70 }, { "MIN_SCORE", 70 }, { "PASS_RATE", 85 },
                        { "PUBLISHED_COUNT", 70 }, { "UNPUBLISHED_COUNT", 70 }
                    }, "暂无开课记录", 100);
                if (MainListView.View is GridView gv)
                    foreach (var col in gv.Columns)
                    {
                        string header = col.Header as string;
                        if (header != null && ColumnHeaders.ContainsKey(header)) col.Header = ColumnHeaders[header];
                    }
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条开课记录"); return; }
            string offerId = UiHelper.S(row["OFFER_ID"]);
            string courseName = UiHelper.S(row["COURSE_NAME"]);
            try
            {
                var list = ScoreService.ListDetail(offerId);
                if (list.Count == 0) { UiHelper.Info("该开课暂无成绩记录"); return; }
                var sb = new StringBuilder();
                sb.AppendLine("课程：" + courseName + "（" + offerId + "）");
                sb.AppendLine("记录数：" + list.Count);
                sb.AppendLine("学号\t姓名\t总评\t绩点\t结果\t发布状态");
                sb.AppendLine(new string('-', 56));
                foreach (var r in list)
                    sb.AppendLine(UiHelper.S(r["STUDENT_NO"]) + "\t" + UiHelper.S(r["STUDENT_NAME"]) + "\t" +
                                  UiHelper.S(r["TOTAL_SCORE"]) + "\t" + UiHelper.S(r["GPA_POINT"]) + "\t" +
                                  (UiHelper.I(r["IS_PASSED"]) == 1 ? "通过" : "未通过") + "\t" +
                                  (UiHelper.I(r["IS_PUBLISHED"]) == 1 ? "已发布" : "未发布"));
                UiHelper.Detail("成绩明细 - " + courseName, sb.ToString());
            }
            catch (Exception ex) { UiHelper.Error("查询失败：" + ex.Message); }
        }

        private void PublishScores()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条开课记录"); return; }
            string offerId = UiHelper.S(row["OFFER_ID"]);
            string courseName = UiHelper.S(row["COURSE_NAME"]);
            int unlocked = ScoreService.CountUnlocked(offerId);
            if (unlocked > 0 && !UiHelper.Confirm("该开课还有 " + unlocked + " 条成绩未由教师提交锁定。\n仍要发布吗？", "发布确认")) return;
            if (!UiHelper.Confirm("确定发布《" + courseName + "》的全部成绩吗？发布后学生可查询。")) return;
            try { Show(ScoreService.Publish(offerId, courseName)); }
            catch (Exception ex) { UiHelper.Error("发布失败：" + ex.Message); }
        }

        private void RevokeScores()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条开课记录"); return; }
            string offerId = UiHelper.S(row["OFFER_ID"]);
            string courseName = UiHelper.S(row["COURSE_NAME"]);
            if (!UiHelper.Confirm("确定撤销《" + courseName + "》的成绩发布吗？")) return;
            try { Show(ScoreService.Revoke(offerId, courseName)); }
            catch (Exception ex) { UiHelper.Error("撤销失败：" + ex.Message); }
        }

        private void Show(ServiceResult r)
        {
            UiHelper.Info(r.Message, r.Title ?? "提示");
            Refresh();
        }
    }
}
