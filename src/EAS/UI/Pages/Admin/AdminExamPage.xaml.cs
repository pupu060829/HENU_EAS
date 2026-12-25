using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员考试安排（UI 层，业务逻辑在 ExamService）。</summary>
    public partial class AdminExamPage : UserControl
    {
        private static readonly string[] ExamTypes = { "期末", "期中", "补考", "缓考" };
        private readonly Dictionary<string, string> _displayToOffer = new Dictionary<string, string>();
        private readonly Dictionary<string, Dictionary<string, object>> _offerRows = new Dictionary<string, Dictionary<string, object>>();

        public AdminExamPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "新增考试", AddExam);
                UiHelper.AddButton(ToolbarPanel, "编辑考试", EditExam);
                UiHelper.AddButton(ToolbarPanel, "确认缓考安排", ConfirmDefer);
                UiHelper.AddButton(ToolbarPanel, "删除考试", DeleteExam);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = ExamService.ListAll();
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "EXAM_ID", 0 }, { "COURSE_NAME", 160 }, { "EXAM_TYPE", 70 },
                        { "STUDENT_NO", 100 },
                        { "EXAM_DATE", 100 }, { "START_TIME", 80 }, { "END_TIME", 80 },
                        { "CLASSROOM", 120 }, { "INVIGILATOR_NAME", 150 }, { "STATUS", 70 }
                    }, "暂无考试安排", 110);
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private List<string> LoadOffers(string extraOfferId)
        {
            _displayToOffer.Clear();
            _offerRows.Clear();
            var displays = new List<string>();
            foreach (var r in ExamService.ListOffersForExam(extraOfferId))
            {
                string id = UiHelper.S(r["OFFER_ID"]);
                string display = UiHelper.S(r["COURSE_NAME"]) + "-" + UiHelper.S(r["TEACHER_NAME"]) + "(" + id + ")";
                while (_displayToOffer.ContainsKey(display)) display += " ";
                _displayToOffer[display] = id;
                _offerRows[id] = r;
                displays.Add(display);
            }
            return displays;
        }

        private string DisplayOf(string offerId)
        {
            foreach (var kv in _displayToOffer) if (kv.Value == offerId) return kv.Key;
            return null;
        }

        private static string DateText(object v)
        {
            if (v is DateTime) return ((DateTime)v).ToString("yyyy-MM-dd");
            string s = UiHelper.S(v);
            return s.Length >= 10 ? s.Substring(0, 10) : s;
        }
        private static string TimeText(object v)
        {
            if (v is TimeSpan) return ((TimeSpan)v).ToString(@"hh\:mm");
            string s = UiHelper.S(v);
            return s.Length >= 5 ? s.Substring(0, 5) : s;
        }

        private static DialogField[] BuildFields(List<string> displays, string offerDisplay, string type,
            string date, string start, string end, string room, string invigilators)
            => new[]
            {
                DialogField.Combo("offer", "开课", offerDisplay, displays),
                DialogField.Combo("type", "考试类型", type, ExamTypes),
                DialogField.Date("date", "考试日期", date),
                DialogField.Text("start", "开始时间（HH:mm）", start),
                DialogField.Text("end", "结束时间（HH:mm）", end),
                DialogField.Text("room", "教室", room),
                DialogField.Text("invs", "监考教师编号（英文逗号分隔）", invigilators, false)
            };

        private void AddExam()
        {
            try
            {
                var displays = LoadOffers(null);
                if (displays.Count == 0) { UiHelper.Info("暂无可安排考试的开课记录"); return; }
                var values = UiHelper.Input("新增考试安排",
                    BuildFields(displays, displays[0], "期末", DateTime.Today.ToString("yyyy-MM-dd"), "08:00", "10:00", "", ""));
                if (values == null) return;
                SaveExam(null, values);
            }
            catch (Exception ex) { UiHelper.Error("新增失败：" + ex.Message); }
        }

        private void EditExam()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要编辑的考试"); return; }
            string examId = UiHelper.S(row["EXAM_ID"]);
            try
            {
                var exam = ExamService.Get(examId);
                if (exam == null) { UiHelper.Info("考试记录不存在"); return; }
                string offerId = UiHelper.S(exam["OFFER_ID"]);
                var displays = LoadOffers(offerId);
                if (!string.IsNullOrEmpty(offerId) && !_offerRows.ContainsKey(offerId))
                {
                    _offerRows[offerId] = new Dictionary<string, object>
                    {
                        { "OFFER_ID", offerId }, { "COURSE_ID", UiHelper.S(exam["COURSE_ID"]) },
                        { "COURSE_NAME", UiHelper.S(exam["COURSE_NAME"]) }, { "TEACHER_NAME", "" }
                    };
                    string display = UiHelper.S(exam["COURSE_NAME"]) + "-(" + offerId + ")";
                    _displayToOffer[display] = offerId;
                    displays.Add(display);
                }
                string offerDisplay = DisplayOf(offerId) ?? (displays.Count > 0 ? displays[0] : null);
                var values = UiHelper.Input("编辑考试安排",
                    BuildFields(displays, offerDisplay, UiHelper.S(exam["EXAM_TYPE"]),
                        DateText(exam["EXAM_DATE"]), TimeText(exam["START_TIME"]),
                        TimeText(exam["END_TIME"]), UiHelper.S(exam["CLASSROOM"]),
                        UiHelper.S(exam["INVIGILATOR_ID"]).Replace("，", ",")));
                if (values == null) return;
                SaveExam(examId, values);
            }
            catch (Exception ex) { UiHelper.Error("编辑失败：" + ex.Message); }
        }

        private void SaveExam(string examId, Dictionary<string, string> values)
        {
            string offerId;
            if (!_displayToOffer.TryGetValue(values["offer"], out offerId) || offerId == null)
            { UiHelper.Error("请选择开课记录"); return; }
            Show(ExamService.Save(examId, offerId, values["type"], values["date"], values["start"],
                values["end"], (values["room"] ?? "").Trim(), values["invs"]));
        }

        /// <summary>确认个人缓考的考场与监考，状态由“待安排”转“已发布”并通知学生。</summary>
        private void ConfirmDefer()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条缓考安排"); return; }
            string id = UiHelper.S(row["EXAM_ID"]);
            try
            {
                if (!UiHelper.Confirm("确认该缓考安排的考场与监考，并通知学生？\n\n《" +
                    UiHelper.S(row["COURSE_NAME"]) + "》 " + UiHelper.S(row["EXAM_DATE"]) + " " +
                    UiHelper.S(row["START_TIME"]) + "-" + UiHelper.S(row["END_TIME"]) +
                    "，考场 " + UiHelper.S(row["CLASSROOM"]) + "，监考 " + UiHelper.S(row["INVIGILATOR_NAME"])))
                    return;
                Show(ExamService.ConfirmDefer(id));
            }
            catch (Exception ex) { UiHelper.Error("确认失败：" + ex.Message); }
        }

        private void DeleteExam(){
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的考试"); return; }
            string id = UiHelper.S(row["EXAM_ID"]);
            string name = UiHelper.S(row["COURSE_NAME"]);
            if (!UiHelper.Confirm("确定删除《" + name + "》的考试安排吗？")) return;
            try { Show(ExamService.Delete(id, name)); }
            catch (Exception ex) { UiHelper.Error("删除失败：" + ex.Message); }
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message, "考试冲突");
            Refresh();
        }
    }
}
