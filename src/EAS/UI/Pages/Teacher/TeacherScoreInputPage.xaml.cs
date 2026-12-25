using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 成绩录入提交（UI 层）：按开课加载选课学生，录入平时/期中/期末成绩。
    /// 开课校验、总评/绩点计算、建库与锁定均由 ScoreService 承担。
    /// </summary>
    public partial class TeacherScoreInputPage : UserControl
    {
        private ComboBox _offerCombo;
        private bool _suspend;

        private class OfferItem
        {
            public string OFFER_ID { get; set; }
            public string COURSE_NAME { get; set; }
            public string SEMESTER { get; set; }

            public override string ToString()
            {
                return (COURSE_NAME ?? "") + "-" + (SEMESTER ?? "") + "(" + (OFFER_ID ?? "") + ")";
            }
        }

        public TeacherScoreInputPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _offerCombo = new ComboBox
                {
                    Width = 260,
                    Height = 28,
                    Margin = new Thickness(6, 0, 6, 0),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                _offerCombo.SelectionChanged += (a, b) => { if (!_suspend) LoadStudents(); };
                ToolbarPanel.Children.Add(_offerCombo);

                UiHelper.AddButton(ToolbarPanel, "加载学生", LoadStudents);
                UiHelper.AddButton(ToolbarPanel, "录入/修改成绩", OnEditScore);
                UiHelper.AddButton(ToolbarPanel, "提交锁定", OnLock);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                LoadOffers();
                LoadStudents();
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void LoadOffers()
        {
            var u = AppState.CurrentLoginUser;
            if (u == null) { StatusText.Text = "请先登录"; return; }

            string keep = SelectedOfferId();
            var list = new List<OfferItem>();
            var rows = ScoreService.ListMyOffers(u.UserId, true);
            foreach (var r in rows)
            {
                list.Add(new OfferItem
                {
                    OFFER_ID = UiHelper.S(r["OFFER_ID"]),
                    COURSE_NAME = UiHelper.S(r["COURSE_NAME"]),
                    SEMESTER = UiHelper.S(r["SEMESTER"])
                });
            }

            _suspend = true;
            _offerCombo.ItemsSource = list;
            if (list.Count == 0)
            {
                _offerCombo.SelectedIndex = -1;
            }
            else
            {
                int idx = list.FindIndex(x => x.OFFER_ID == keep);
                _offerCombo.SelectedIndex = idx >= 0 ? idx : 0;
            }
            _suspend = false;
        }

        private string SelectedOfferId()
        {
            if (_offerCombo == null) return "";
            var item = _offerCombo.SelectedItem as OfferItem;
            return item == null ? "" : item.OFFER_ID;
        }

        private void LoadStudents()
        {
            try
            {
                string offerId = SelectedOfferId();
                if (offerId.Length == 0)
                {
                    UiHelper.Fill(MainListView, StatusText, new List<Dictionary<string, object>>(),
                        new Dictionary<string, int>(), "请选择开课", 100);
                    StatusText.Text = "请选择要录入成绩的开课";
                    return;
                }

                var rows = ScoreService.ListForInput(offerId);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "STUDENT_NO", 100 }, { "STUDENT_NAME", 90 }, { "DAILY_SCORE", 75 },
                        { "MID_SCORE", 75 }, { "LAST_SCORE", 75 }, { "TOTAL_SCORE", 85 },
                        { "GPA_POINT", 70 }, { "IS_PASSED", 80 }, { "IS_PUBLISHED", 80 },
                        { "IS_LOCKED", 80 }, { "SCORE_INDEX", 0 }
                    },
                    "该开课暂无已选学生", 90);

                int done = rows.Count(x => UiHelper.S(x["SCORE_INDEX"]).Length > 0);
                StatusText.Text = "应录 " + rows.Count + " 人，已录 " + done + " 人，未录 " + (rows.Count - done) + " 人";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载成绩失败：" + ex.Message;
            }
        }

        private void OnEditScore()
        {
            string offerId = SelectedOfferId();
            if (offerId.Length == 0) { UiHelper.Info("请先选择开课"); return; }

            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一名学生"); return; }
            if (UiHelper.S(row["IS_LOCKED"]) == "是")
            {
                UiHelper.Info("该学生成绩已提交锁定，不能修改。如需更正请联系教务处。", "成绩已锁定");
                return;
            }
            if (UiHelper.S(row["IS_PUBLISHED"]) == "是")
            {
                UiHelper.Info("该学生成绩已由教务处发布，不能修改。如需更正请联系教务处。", "成绩已发布");
                return;
            }

            string studentNo = UiHelper.S(row["STUDENT_NO"]);
            var v = UiHelper.Input("录入成绩 - " + UiHelper.S(row["STUDENT_NAME"]) + "（" + studentNo + "）",
                DialogField.Text("DAILY", "平时成绩（0-100）", UiHelper.S(row["DAILY_SCORE"])),
                DialogField.Text("MID", "期中成绩（0-100）", UiHelper.S(row["MID_SCORE"])),
                DialogField.Text("LAST", "期末成绩（0-100）", UiHelper.S(row["LAST_SCORE"])));
            if (v == null) return;

            decimal daily, mid, last;
            if (!TryScore(v["DAILY"], "平时成绩", out daily)) return;
            if (!TryScore(v["MID"], "期中成绩", out mid)) return;
            if (!TryScore(v["LAST"], "期末成绩", out last)) return;

            var u = AppState.CurrentLoginUser;
            if (u == null) { UiHelper.Info("请先登录"); return; }

            string scoreIndex = UiHelper.S(row["SCORE_INDEX"]);
            var r = ScoreService.SaveScore(offerId, studentNo, daily, mid, last, u.UserId, scoreIndex);
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            LoadStudents();
        }

        private void OnLock()
        {
            string offerId = SelectedOfferId();
            if (offerId.Length == 0) { UiHelper.Info("请先选择开课"); return; }
            var u = AppState.CurrentLoginUser;
            if (u == null) { UiHelper.Info("请先登录"); return; }

            int pending = ScoreService.CountMyPendingLock(offerId, u.UserId);
            if (pending == 0) { UiHelper.Info("该开课没有待锁定的成绩"); return; }
            if (!UiHelper.Confirm("确定提交并锁定 " + pending + " 条成绩吗？\n锁定后需由教务处处理才能修改。", "提交成绩")) return;

            var r = ScoreService.LockScores(offerId, u.UserId);
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Info(r.Message);
            LoadStudents();
        }

        private static bool TryScore(string text, string label, out decimal value)
        {
            value = 0m;
            string raw = (text ?? "").Trim();
            if (raw.Length == 0)
            {
                UiHelper.Error(label + "不能为空。");
                return false;
            }
            if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
            {
                UiHelper.Error(label + "必须是数字。");
                return false;
            }
            if (value < 0m || value > 100m)
            {
                UiHelper.Error(label + "必须在 0-100 之间。");
                return false;
            }
            if (decimal.Round(value, 2) != value)
            {
                UiHelper.Error(label + "最多保留两位小数。");
                return false;
            }
            return true;
        }
    }
}
