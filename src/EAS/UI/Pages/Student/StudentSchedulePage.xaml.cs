using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 我的课表：12 节课 × 周一至周日网格，同一单元格多门课程用“ / ”连接。
    /// </summary>
    public partial class StudentSchedulePage : UserControl
    {
        private static readonly string[] Days = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public StudentSchedulePage()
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
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人课表"; return; }

                var rows = ScheduleService.StudentTimetableRows(u.UserId);

                var grid = new List<Dictionary<string, object>>();
                for (int i = 1; i <= 12; i++)
                {
                    var line = new Dictionary<string, object>();
                    line["SECTION"] = "第" + i + "节";
                    foreach (var d in Days) line[d] = "";
                    grid.Add(line);
                }

                var exceptionNotes = new List<string>();
                foreach (var r in rows)
                {
                    int weekday = UiHelper.I(r["WEEKDAY"]);
                    if (weekday < 1 || weekday > 7) continue;
                    int from = UiHelper.I(r["START_SECTION"]);
                    int to = UiHelper.I(r["END_SECTION"]);
                    if (from < 1) from = 1;
                    if (to > 12) to = 12;

                    // 单次调整（调课/停课）不改固定时段，只在单元格上打 ※，明细放状态栏
                    string exc = UiHelper.S(r["EXCEPTION_TEXT"]).Trim();
                    string cell = UiHelper.S(r["COURSE_NAME"]) + "(" + UiHelper.S(r["CLASSROOM"]) + ")" +
                                  (exc.Length > 0 ? " ※" : "");
                    if (exc.Length > 0 && !exceptionNotes.Contains(exc)) exceptionNotes.Add(exc);

                    for (int i = from; i <= to; i++)
                    {
                        var line = grid[i - 1];
                        string key = Days[weekday - 1];
                        string old = UiHelper.S(line[key]);
                        line[key] = old.Length == 0 ? cell : old + " / " + cell;
                    }
                }

                var widths = new Dictionary<string, int> { { "SECTION", 80 } };
                foreach (var d in Days) widths[d] = 120;
                UiHelper.Fill(MainListView, StatusText, grid, widths, "暂无课表", 120);

                int count = ScheduleService.CountStudentCourses(u.UserId);
                string status = "当前学期：" + SystemService.CurrentSemester() + "，已选课程 " + count + " 门";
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
