using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 成绩导出：按本人所授开课查看成绩，并导出 UTF-8（含 BOM）CSV 文件。
    /// </summary>
    public partial class TeacherScoreExportPage : UserControl
    {
        private ComboBox _offerCombo;
        private bool _suspend;
        private List<Dictionary<string, object>> _rows = new List<Dictionary<string, object>>();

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

        public TeacherScoreExportPage()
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
                _offerCombo.SelectionChanged += (a, b) => { if (!_suspend) LoadScores(); };
                ToolbarPanel.Children.Add(_offerCombo);

                UiHelper.AddButton(ToolbarPanel, "加载成绩", LoadScores);
                UiHelper.AddButton(ToolbarPanel, "导出CSV", OnExport);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                LoadOffers();
                LoadScores();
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
            var rows = CourseService.ListOffersByTeacher(u.UserId);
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

        private void LoadScores()
        {
            try
            {
                string offerId = SelectedOfferId();
                if (offerId.Length == 0)
                {
                    _rows = new List<Dictionary<string, object>>();
                    UiHelper.Fill(MainListView, StatusText, _rows, new Dictionary<string, int>(), "请选择开课", 100);
                    StatusText.Text = "请选择要导出成绩的开课";
                    return;
                }

                _rows = ScoreService.ListForExport(offerId);

                UiHelper.Fill(MainListView, StatusText, _rows,
                    new Dictionary<string, int>
                    {
                        { "STUDENT_NO", 110 }, { "STUDENT_NAME", 90 }, { "DAILY_SCORE", 80 },
                        { "MID_SCORE", 80 }, { "LAST_SCORE", 80 }, { "TOTAL_SCORE", 90 },
                        { "GPA_POINT", 80 }, { "IS_PASSED", 80 }, { "IS_PUBLISHED", 80 }
                    },
                    "该开课暂无学生成绩", 90);

                StatusText.Text = "开课 " + offerId + "：共 " + _rows.Count + " 条成绩记录";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载成绩失败：" + ex.Message;
            }
        }

        private void OnExport()
        {
            var item = _offerCombo.SelectedItem as OfferItem;
            if (item == null) { UiHelper.Info("请先选择开课"); return; }
            if (_rows.Count == 0) { UiHelper.Info("没有可导出的成绩数据"); return; }

            var dlg = new SaveFileDialog
            {
                Title = "导出成绩",
                Filter = "CSV 文件|*.csv",
                FileName = SafeName(item.COURSE_NAME) + "_成绩.csv"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("学号,姓名,平时,期中,期末,总评,绩点,是否通过,是否发布");
                foreach (var r in _rows)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        Csv(UiHelper.S(r["STUDENT_NO"])),
                        Csv(UiHelper.S(r["STUDENT_NAME"])),
                        Csv(UiHelper.S(r["DAILY_SCORE"])),
                        Csv(UiHelper.S(r["MID_SCORE"])),
                        Csv(UiHelper.S(r["LAST_SCORE"])),
                        Csv(UiHelper.S(r["TOTAL_SCORE"])),
                        Csv(UiHelper.S(r["GPA_POINT"])),
                        Csv(UiHelper.S(r["IS_PASSED"])),
                        Csv(UiHelper.S(r["IS_PUBLISHED"]))
                    }));
                }

                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                SystemService.Log("成绩导出", "", "导出《" + item.COURSE_NAME + "》成绩 " + _rows.Count + " 条到 " + dlg.FileName);
                UiHelper.Info("导出成功：\n" + dlg.FileName + "\n共 " + _rows.Count + " 条记录", "导出成绩");
            }
            catch (Exception ex)
            {
                UiHelper.Error("导出失败：" + ex.Message);
            }
        }

        private static string Csv(string value)
        {
            string s = value ?? "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private static string SafeName(string name)
        {
            string n = string.IsNullOrWhiteSpace(name) ? "成绩" : name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return n;
        }
    }
}
