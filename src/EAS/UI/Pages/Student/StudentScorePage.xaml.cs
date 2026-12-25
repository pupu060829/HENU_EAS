using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 成绩查询：仅展示已发布成绩，并统计加权平均分、平均学分绩点与已获学分。
    /// </summary>
    public partial class StudentScorePage : UserControl
    {
        private List<Dictionary<string, object>> _rows = new List<Dictionary<string, object>>();

        public StudentScorePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "成绩统计", ShowStatistics);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人成绩"; return; }

                _rows = ScoreService.ListMyScores(u.UserId);

                UiHelper.Fill(MainListView, StatusText, _rows,
                    new Dictionary<string, int>
                    {
                        { "COURSE_ID", 80 }, { "COURSE_NAME", 160 }, { "CREDIT", 60 },
                        { "DAILY_SCORE", 70 }, { "MID_SCORE", 70 }, { "LAST_SCORE", 70 },
                        { "TOTAL_SCORE", 70 }, { "GPA_POINT", 60 }, { "IS_PASSED", 70 },
                        { "INPUT_TIME", 150 }
                    }, "暂无已发布成绩", 100);

                int count = 0, exemptCount = 0;
                decimal creditSum = 0m, weightedScore = 0m, weightedGpa = 0m, earned = 0m;
                // 同一课程重修后会有两条成绩，统计必须按课程去重，否则门数与学分都会翻倍
                var merged = MergeByCourse(_rows);
                foreach (var r in merged)
                {
                    decimal credit = UiHelper.Dec(r["CREDIT"]);

                    // 免修：没有分数也不计绩点，但学分照算。不计入加权平均的分母，
                    // 否则一门没考过的课会把平均分算低。
                    if (UiHelper.I(r["IS_EXEMPT"]) == 1)
                    {
                        count++;
                        exemptCount++;
                        earned += credit;
                        continue;
                    }

                    if (r["TOTAL_SCORE"] == null) continue;
                    count++;
                    decimal total = UiHelper.Dec(r["TOTAL_SCORE"]);
                    decimal gpa = UiHelper.Dec(r["GPA_POINT"]);
                    creditSum += credit;
                    weightedScore += total * credit;
                    weightedGpa += gpa * credit;
                    if (total >= 60m) earned += credit;
                }

                string avgScore = creditSum > 0 ? (weightedScore / creditSum).ToString("0.00") : "-";
                string avgGpa = creditSum > 0 ? (weightedGpa / creditSum).ToString("0.00") : "-";
                StatusText.Text = "已修 " + count + " 门" +
                                  (exemptCount > 0 ? "（含免修 " + exemptCount + " 门）" : "") +
                                  "，加权平均分 " + avgScore +
                                  "，平均学分绩点 " + avgGpa + "，已获学分 " + earned.ToString("0.0");
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void ShowStatistics()
        {
            int count = 0, failCount = 0, exemptCount = 0;
            decimal creditSum = 0m, weightedScore = 0m, weightedGpa = 0m, earned = 0m;
            var failed = new StringBuilder();
            var exempt = new StringBuilder();

            foreach (var r in MergeByCourse(_rows))
            {
                decimal credit = UiHelper.Dec(r["CREDIT"]);

                if (UiHelper.I(r["IS_EXEMPT"]) == 1)
                {
                    count++;
                    exemptCount++;
                    earned += credit;
                    exempt.AppendLine("  " + UiHelper.S(r["COURSE_NAME"]) + "（" + UiHelper.S(r["COURSE_ID"]) +
                                      "）免修，学分 " + credit.ToString("0.0"));
                    continue;
                }

                if (r["TOTAL_SCORE"] == null) continue;
                count++;
                decimal total = UiHelper.Dec(r["TOTAL_SCORE"]);
                decimal gpa = UiHelper.Dec(r["GPA_POINT"]);
                creditSum += credit;
                weightedScore += total * credit;
                weightedGpa += gpa * credit;

                if (total >= 60m)
                {
                    earned += credit;
                }
                else
                {
                    failCount++;
                    failed.AppendLine("  " + UiHelper.S(r["COURSE_NAME"]) + "（" + UiHelper.S(r["COURSE_ID"]) +
                                      "）总评 " + total.ToString("0.0") + "，学分 " + credit.ToString("0.0"));
                }
            }

            var text = new StringBuilder();
            text.AppendLine("成绩统计（仅统计已发布且有总评的成绩；同一课程多次修读按一条计，取通过或最高分）");
            text.AppendLine();
            text.AppendLine("已修课程：" + count + " 门");
            text.AppendLine("加权平均分：" + (creditSum > 0 ? (weightedScore / creditSum).ToString("0.00") : "-"));
            text.AppendLine("平均学分绩点：" + (creditSum > 0 ? (weightedGpa / creditSum).ToString("0.00") : "-"));
            text.AppendLine("已获学分：" + earned.ToString("0.0") +
                            (exemptCount > 0 ? "（含免修 " + exemptCount + " 门）" : ""));
            text.AppendLine("不及格课程：" + failCount + " 门");
            if (exemptCount > 0)
            {
                text.AppendLine();
                text.AppendLine("免修课程（无分数，不计入加权平均）：");
                text.Append(exempt.ToString());
            }
            text.AppendLine();
            if (failCount == 0)
            {
                text.AppendLine("无不及格课程，请继续保持。");
            }
            else
            {
                text.AppendLine("不及格课程清单：");
                text.Append(failed.ToString());
            }

            UiHelper.Detail("成绩统计", text.ToString());
        }

        /// <summary>
        /// 同一课程多次修读（重修）只留一条用于统计：免修优先，其次通过，最后总评高者。
        /// <para>列表本身仍显示全部记录，学生能看到自己的修读历史；只有统计口径去重。</para>
        /// </summary>
        private static List<Dictionary<string, object>> MergeByCourse(List<Dictionary<string, object>> rows)
        {
            var map = new Dictionary<string, Dictionary<string, object>>();
            foreach (var r in rows)
            {
                string key = UiHelper.S(r["COURSE_ID"]);
                if (key.Length == 0) key = UiHelper.S(r["COURSE_NAME"]);
                if (key.Length == 0) continue;

                Dictionary<string, object> keep;
                if (!map.TryGetValue(key, out keep) || Better(r, keep)) map[key] = r;
            }
            return new List<Dictionary<string, object>>(map.Values);
        }

        /// <summary>a 是否比 b 更适合作为该课程的代表记录。</summary>
        private static bool Better(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            int ea = UiHelper.I(a["IS_EXEMPT"]), eb = UiHelper.I(b["IS_EXEMPT"]);
            if (ea != eb) return ea > eb;                 // 免修：学分已认定，优先
            bool pa = IsPass(a), pb = IsPass(b);
            if (pa != pb) return pa;                      // 通过优先于不及格
            return UiHelper.Dec(a["TOTAL_SCORE"]) > UiHelper.Dec(b["TOTAL_SCORE"]);
        }

        /// <summary>IS_PASSED 在成绩表里是 0/1，在免修合并行里是文字，两种都要认。</summary>
        private static bool IsPass(Dictionary<string, object> r)
        {
            if (UiHelper.I(r["IS_PASSED"]) == 1) return true;
            return UiHelper.S(r["IS_PASSED"]).Contains("通过");
        }
    }
}
