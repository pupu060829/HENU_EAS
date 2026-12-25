using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Rules;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员-排课管理（UI 层，业务逻辑在 ScheduleService）。</summary>
    public partial class AdminSchedulePage : UserControl
    {
        private static readonly string[] WeekNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public AdminSchedulePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "新增排课", OnAdd);
                UiHelper.AddButton(ToolbarPanel, "修改排课", OnEdit);
                UiHelper.AddButton(ToolbarPanel, "删除排课", OnDelete);
                UiHelper.AddButton(ToolbarPanel, "自动排课", OnAuto);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                MainListView.MouseDoubleClick += (a, b) => OnEdit();
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = ScheduleService.ListAll();
                foreach (var r in rows) r["WEEKDAY"] = AcademicRules.WeekText(r["WEEKDAY"]);
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "SCHEDULE_ID", 0 }, { "COURSE_NAME", 170 }, { "TEACHER_NAME", 100 },
                        { "SEMESTER", 110 }, { "WEEKDAY", 70 }, { "START_SECTION", 90 },
                        { "END_SECTION", 90 }, { "WEEKS", 100 }, { "CLASSROOM", 140 }
                    }, "暂无排课记录");
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private static string OfferText(Dictionary<string, object> offer)
            => UiHelper.S(offer["COURSE_NAME"]) + "-" + UiHelper.S(offer["TEACHER_NAME"]) + "(" + UiHelper.S(offer["OFFER_ID"]) + ")";

        private static int WeekdayIndex(string name)
        {
            for (int i = 0; i < WeekNames.Length; i++) if (WeekNames[i] == name) return i + 1;
            return 1;
        }

        private static List<string> OfferOptions(Dictionary<string, string> map)
        {
            map.Clear();
            var options = new List<string>();
            foreach (var o in ScheduleService.ListActiveOffers())
            {
                string text = OfferText(o);
                if (map.ContainsKey(text)) continue;
                options.Add(text); map[text] = UiHelper.S(o["OFFER_ID"]);
            }
            return options;
        }

        private void OnAdd()
        {
            var map = new Dictionary<string, string>();
            var options = OfferOptions(map);
            if (options.Count == 0) { UiHelper.Info("暂无“进行中”的开课记录，无法排课"); return; }
            var v = UiHelper.Input("新增排课",
                DialogField.Combo("offer", "开课", options[0], options),
                DialogField.Combo("weekday", "星期", "周一", WeekNames),
                DialogField.Text("start", "开始节次", "1"),
                DialogField.Text("end", "结束节次", "2"),
                DialogField.Text("weeks", "周次", "1-16"),
                DialogField.Text("room", "教室", "", false));
            if (v == null) return;
            string offerId;
            if (!map.TryGetValue(v["offer"], out offerId)) { UiHelper.Info("请选择开课记录"); return; }
            int weekday = WeekdayIndex(v["weekday"]);
            int start, end;
            if (!int.TryParse((v["start"] ?? "").Trim(), out start) || start < 1 || start > 12 ||
                !int.TryParse((v["end"] ?? "").Trim(), out end) || end < 1 || end > 12)
            { UiHelper.Error("节次必须是 1-12 之间的整数"); return; }
            if (start > end) { UiHelper.Error("开始节次不能大于结束节次"); return; }
            string room = (v["room"] ?? "").Trim();
            var offer = ScheduleService.GetOfferForSchedule(offerId);
            if (offer == null) { UiHelper.Info("开课记录不存在，请刷新后重试"); return; }
            if (room.Length == 0) room = UiHelper.S(offer["CLASS_LOCATION"]).Trim();
            Show(ScheduleService.Add(offerId, weekday, start, end, (v["weeks"] ?? "").Trim(), room));
        }

        private void OnEdit()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要修改的排课记录"); return; }
            string scheduleId = UiHelper.S(row["SCHEDULE_ID"]);
            var info = ScheduleService.GetSchedule(scheduleId);
            if (info == null) { UiHelper.Info("排课记录不存在，请刷新后重试"); Refresh(); return; }

            string offerId = UiHelper.S(info["OFFER_ID"]);
            var map = new Dictionary<string, string>();
            var options = OfferOptions(map);
            var current = CourseService.GetOffer(offerId);
            string currentText = current == null
                ? offerId
                : UiHelper.S(current["COURSE_NAME"]) + "-" + UiHelper.S(current["TEACHER_NAME"]) + "(" + offerId + ")";
            if (!map.ContainsKey(currentText)) { options.Insert(0, currentText); map[currentText] = offerId; }

            var v = UiHelper.Input("修改排课 - " + UiHelper.S(row["COURSE_NAME"]),
                DialogField.Combo("offer", "开课", currentText, options),
                DialogField.Combo("weekday", "星期", AcademicRules.WeekText(info["WEEKDAY"]), WeekNames),
                DialogField.Text("start", "开始节次", UiHelper.S(info["START_SECTION"])),
                DialogField.Text("end", "结束节次", UiHelper.S(info["END_SECTION"])),
                DialogField.Text("weeks", "周次", UiHelper.S(info["WEEKS"])),
                DialogField.Text("room", "教室", UiHelper.S(info["CLASSROOM"]), false));
            if (v == null) return;
            string newOfferId;
            if (!map.TryGetValue(v["offer"], out newOfferId)) newOfferId = offerId;
            int weekday = WeekdayIndex(v["weekday"]);
            int start, end;
            if (!int.TryParse((v["start"] ?? "").Trim(), out start) || start < 1 || start > 12 ||
                !int.TryParse((v["end"] ?? "").Trim(), out end) || end < 1 || end > 12)
            { UiHelper.Error("节次必须是 1-12 之间的整数"); return; }
            if (start > end) { UiHelper.Error("开始节次不能大于结束节次"); return; }
            Show(ScheduleService.Update(scheduleId, newOfferId, weekday, start, end,
                (v["weeks"] ?? "").Trim(), (v["room"] ?? "").Trim()));
        }

        private void OnDelete()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的排课记录"); return; }
            if (!UiHelper.Confirm("确定删除《" + UiHelper.S(row["COURSE_NAME"]) + "》" +
                                    UiHelper.S(row["WEEKDAY"]) + " " + UiHelper.S(row["START_SECTION"]) +
                                    "-" + UiHelper.S(row["END_SECTION"]) + "节 的排课吗？")) return;
            Show(ScheduleService.Delete(UiHelper.S(row["SCHEDULE_ID"]), UiHelper.S(row["COURSE_NAME"])));
        }

        private void OnAuto()
        {
            var result = ScheduleService.AutoSchedule();
            string summary = "自动排课完成：成功 " + result.OkCount + " 门，失败 " + result.Fails.Count + " 门。";
            if (result.Fails.Count > 0)
                UiHelper.Detail("自动排课结果", summary + "\n\n未排成功的课程：\n" + string.Join("\n", result.Fails));
            else
                UiHelper.Info(summary);
            Refresh();
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message, "时间冲突");
            Refresh();
        }
    }
}
