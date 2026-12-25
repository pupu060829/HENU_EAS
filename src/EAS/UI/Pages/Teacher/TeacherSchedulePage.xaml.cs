using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 教师课表：12 个节次 × 周一至周日 的网格视图，展示本人授课安排。
    /// </summary>
    public partial class TeacherSchedulePage : UserControl
    {
        private static readonly string[] Days = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public TeacherSchedulePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null) { StatusText.Text = "请先登录"; return; }

                var data = ScheduleService.TeacherTimetableRows(u.UserId);

                // 统计信息
                var offerHours = new Dictionary<string, int>();
                var semesters = new List<string>();
                foreach (var r in data)
                {
                    string oid = UiHelper.S(r["OFFER_ID"]);
                    if (oid.Length > 0 && !offerHours.ContainsKey(oid)) offerHours[oid] = UiHelper.I(r["TOTAL_HOURS"]);
                    string sem = UiHelper.S(r["SEMESTER"]);
                    if (sem.Length > 0 && !semesters.Contains(sem)) semesters.Add(sem);
                }

                // 按“节次|星期”聚合课程文本
                var cells = new Dictionary<string, List<string>>();
                var exceptionNotes = new List<string>();
                foreach (var r in data)
                {
                    int weekday = UiHelper.I(r["WEEKDAY"]);
                    if (weekday < 1 || weekday > 7) continue;

                    int start = UiHelper.I(r["START_SECTION"]);
                    int end = UiHelper.I(r["END_SECTION"]);
                    if (start < 1) start = 1;
                    if (start > 12) start = 12;
                    if (end < start) end = start;
                    if (end > 12) end = 12;

                    string text = UiHelper.S(r["COURSE_NAME"]);
                    string room = UiHelper.S(r["CLASSROOM"]).Trim();
                    if (room.Length > 0) text += "(" + room + ")";

                    // 单次调整（调课/停课）不改固定时段，只在单元格上打 ※，明细放状态栏
                    string exc = UiHelper.S(r["EXCEPTION_TEXT"]).Trim();
                    if (exc.Length > 0)
                    {
                        text += " ※";
                        if (!exceptionNotes.Contains(exc)) exceptionNotes.Add(exc);
                    }

                    for (int sec = start; sec <= end; sec++)
                    {
                        string key = sec + "|" + weekday;
                        List<string> list;
                        if (!cells.TryGetValue(key, out list)) { list = new List<string>(); cells[key] = list; }
                        if (!list.Contains(text)) list.Add(text);
                    }
                }

                var rows = new List<Dictionary<string, object>>();
                for (int sec = 1; sec <= 12; sec++)
                {
                    var row = new Dictionary<string, object>();
                    row["节次"] = "第" + sec + "节";
                    for (int d = 1; d <= 7; d++)
                    {
                        List<string> list;
                        row[Days[d - 1]] = cells.TryGetValue(sec + "|" + d, out list) ? string.Join(" / ", list) : "";
                    }
                    rows.Add(row);
                }

                var widths = new Dictionary<string, int> { { "节次", 80 } };
                foreach (var d in Days) widths[d] = 120;

                UiHelper.Fill(MainListView, StatusText, rows, widths, "暂无课表安排", 120);

                if (data.Count == 0)
                {
                    StatusText.Text = "暂无课表安排";
                    return;
                }
                string semText = semesters.Count == 0 ? SystemService.CurrentSemester() : string.Join("、", semesters);
                string status = "学期：" + semText + "　授课：" + offerHours.Count + " 门　总课时：" +
                                offerHours.Values.Sum() + " 学时";
                if (exceptionNotes.Count > 0)
                    status += "　※ 单次调整：" + string.Join("；", exceptionNotes);
                StatusText.Text = status;
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }
    }
}
