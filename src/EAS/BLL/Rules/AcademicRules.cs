using System;
using System.Collections.Generic;
using System.Linq;
using EAS.DAL;

namespace EAS.BLL.Rules
{
    /// <summary>
    /// 纯业务规则：无数据库访问、无界面依赖。
    /// 冲突判定、成绩计算、学期/周次解析等可复用的领域规则集中于此。
    /// </summary>
    public static class AcademicRules
    {
        private static readonly string[] WeekNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

        public static string WeekText(object weekday)
        {
            int d = ValueHelper.I(weekday);
            return d >= 1 && d <= 7 ? WeekNames[d - 1] : "周" + ValueHelper.S(weekday);
        }

        public static HashSet<int> ParseWeeks(string weeks)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(weeks)) return set;
            foreach (var partRaw in weeks.Replace("，", ",").Split(','))
            {
                string part = partRaw.Trim();
                if (part.Length == 0) continue;
                int a, b;
                int dash = part.IndexOf('-');
                if (dash > 0)
                {
                    if (int.TryParse(part.Substring(0, dash).Trim(), out a) && int.TryParse(part.Substring(dash + 1).Trim(), out b))
                    {
                        if (a > b) { int t = a; a = b; b = t; }
                        for (int i = a; i <= b; i++) set.Add(i);
                    }
                }
                else if (int.TryParse(part, out a)) set.Add(a);
            }
            return set;
        }

        private static bool WeeksOverlap(string w1, string w2)
        {
            var a = ParseWeeks(w1);
            var b = ParseWeeks(w2);
            if (a.Count == 0 || b.Count == 0) return true;
            return a.Overlaps(b);
        }

        private static bool SectionsOverlap(int s1, int e1, int s2, int e2)
            => s1 <= e2 && s2 <= e1;

        /// <summary>学生选课时间冲突：target 为待选课程排课，mine 为已选课程排课。</summary>
        public static string EvaluateStudentConflict(
            List<Dictionary<string, object>> target, List<Dictionary<string, object>> mine)
        {
            foreach (var t in target)
            {
                foreach (var m in mine)
                {
                    if (ValueHelper.I(t["WEEKDAY"]) == ValueHelper.I(m["WEEKDAY"]) &&
                        SectionsOverlap(ValueHelper.I(t["START_SECTION"]), ValueHelper.I(t["END_SECTION"]),
                                        ValueHelper.I(m["START_SECTION"]), ValueHelper.I(m["END_SECTION"])) &&
                        WeeksOverlap(ValueHelper.S(t["WEEKS"]), ValueHelper.S(m["WEEKS"])))
                    {
                        return string.Format("与《{0}》时间冲突（{1} {2}-{3}节）",
                            ValueHelper.S(m["COURSE_NAME"]), WeekText(m["WEEKDAY"]),
                            ValueHelper.S(m["START_SECTION"]), ValueHelper.S(m["END_SECTION"]));
                    }
                }
            }
            return null;
        }

        /// <summary>教师 / 教室排课冲突；all 为同学期全部排课（含教师、课程信息）。</summary>
        public static string CheckTeacherRoomConflict(string offerId, int weekday, int start, int end,
            string weeks, string classroom, string excludeScheduleId,
            Dictionary<string, object> offer, List<Dictionary<string, object>> all)
        {
            if (start > end) return "开始节次不能大于结束节次";
            if (weekday < 1 || weekday > 7) return "星期必须在 1-7 之间";

            string teacherId = "";
            if (offer != null)
            {
                teacherId = ValueHelper.S(offer["TEACHER_ID"]);
            }

            string room = (classroom ?? "").Trim();
            foreach (var r in all)
            {
                if (!string.IsNullOrEmpty(excludeScheduleId) && ValueHelper.S(r["SCHEDULE_ID"]) == excludeScheduleId) continue;
                if (ValueHelper.I(r["WEEKDAY"]) != weekday) continue;
                if (!SectionsOverlap(start, end, ValueHelper.I(r["START_SECTION"]), ValueHelper.I(r["END_SECTION"]))) continue;
                if (!WeeksOverlap(weeks, ValueHelper.S(r["WEEKS"]))) continue;

                if (!string.IsNullOrEmpty(teacherId) && ValueHelper.S(r["TEACHER_ID"]) == teacherId)
                {
                    return string.Format("教师时间冲突：{0} 在{1} {2}-{3}节已排《{4}》",
                        ValueHelper.S(r["TEACHER_NAME"]), WeekText(weekday),
                        ValueHelper.S(r["START_SECTION"]), ValueHelper.S(r["END_SECTION"]), ValueHelper.S(r["COURSE_NAME"]));
                }
                if (room.Length > 0 && ValueHelper.S(r["CLASSROOM"]).Trim().Equals(room, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format("教室时间冲突：{0} 在{1} {2}-{3}节已被《{4}》占用",
                        room, WeekText(weekday), ValueHelper.S(r["START_SECTION"]), ValueHelper.S(r["END_SECTION"]), ValueHelper.S(r["COURSE_NAME"]));
                }
            }
            return null;
        }

        /// <summary>考试冲突检测（教室、监考教师）；all 为同日考试。</summary>
        public static string CheckExamConflict(string examDate, string startTime, string endTime,
            string classroom, IEnumerable<string> invigilatorIds, List<Dictionary<string, object>> all,
            string excludeExamId = null)
        {
            TimeSpan st, et;
            if (!TimeSpan.TryParse(startTime, out st)) return "开始时间格式不正确";
            if (!TimeSpan.TryParse(endTime, out et)) return "结束时间格式不正确";
            if (st >= et) return "开始时间必须早于结束时间";

            var invs = new HashSet<string>((invigilatorIds ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
            foreach (var r in all)
            {
                if (!string.IsNullOrEmpty(excludeExamId) && ValueHelper.S(r["EXAM_ID"]) == excludeExamId) continue;
                TimeSpan rs, re;
                if (!TimeSpan.TryParse(ValueHelper.S(r["START_TIME"]), out rs)) continue;
                if (!TimeSpan.TryParse(ValueHelper.S(r["END_TIME"]), out re)) continue;
                if (!SectionsOverlap((int)st.TotalMinutes, (int)et.TotalMinutes, (int)rs.TotalMinutes, (int)re.TotalMinutes)) continue;

                if (!string.IsNullOrWhiteSpace(classroom) &&
                    ValueHelper.S(r["CLASSROOM"]).Trim().Equals(classroom.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format("教室冲突：{0} 在 {1} {2}-{3} 已有《{4}》考试",
                        classroom, examDate, ValueHelper.S(r["START_TIME"]), ValueHelper.S(r["END_TIME"]), ValueHelper.S(r["COURSE_NAME"]));
                }
                var otherInvs = ValueHelper.S(r["INVIGILATOR_ID"]).Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim());
                var hit = otherInvs.FirstOrDefault(invs.Contains);
                if (hit != null)
                {
                    return string.Format("监考冲突：教师 {0} 在 {1} {2}-{3} 已有监考任务",
                        ValueHelper.S(r["INVIGILATOR_NAME"]), examDate, ValueHelper.S(r["START_TIME"]), ValueHelper.S(r["END_TIME"]));
                }
            }
            return null;
        }

        /// <summary>把 "2024-2025-1" 解析成学期起止日期。</summary>
        public static bool TryParseSemesterRange(string semester, out DateTime start, out DateTime end)
        {
            start = DateTime.MinValue;
            end = DateTime.MaxValue;
            if (string.IsNullOrWhiteSpace(semester)) return false;
            string[] parts = semester.Replace("－", "-").Split('-');
            if (parts.Length < 3) return false;
            int y1, y2;
            if (!int.TryParse(parts[0].Trim(), out y1)) return false;
            if (!int.TryParse(parts[1].Trim(), out y2)) return false;
            string term = parts[2].Trim();
            try
            {
                if (term == "1") { start = new DateTime(y1, 8, 1); end = new DateTime(y2, 2, 28); return true; }
                if (term == "2") { start = new DateTime(y2, 2, 1); end = new DateTime(y2, 8, 31); return true; }
            }
            catch { return false; }
            return false;
        }

        // ------------------------------------------------------------ 调课：时间 -> 星期 / 节次

        /// <summary>作息表：每个节次区间的起始分钟与节数（1-2 节 08:00-09:40，以此类推）。</summary>
        private static readonly int[] SectionStartMinutes = { 480, 600, 840, 960, 1140 };
        private const int SectionSpanMinutes = 100;   // 一次课 2 节，约 100 分钟

        /// <summary>把日期时间换算成星期（周一=1 … 周日=7），与 course_schedule.WEEKDAY 取值一致。</summary>
        public static int WeekdayOf(DateTime time)
        {
            int d = (int)time.DayOfWeek;          // 周日=0
            return d == 0 ? 7 : d;
        }

        /// <summary>
        /// 把“时:分”映射到起始节次。未落在任何节次区间时返回 0，由调用方给出可读提示。
        /// </summary>
        public static int StartSectionOfTime(DateTime time)
        {
            int m = time.Hour * 60 + time.Minute;
            for (int i = 0; i < SectionStartMinutes.Length; i++)
            {
                if (m >= SectionStartMinutes[i] && m < SectionStartMinutes[i] + SectionSpanMinutes)
                    return i * 2 + 1;             // 1、3、5、7、9
            }
            return 0;
        }

        /// <summary>作息表说明文字，用于提示与日志，避免各处硬编码。</summary>
        public static string SectionRangeText()
            => "08:00-09:40 / 10:00-11:40 / 14:00-15:40 / 16:00-17:40 / 19:00-20:40";

        public static decimal CalcTotal(decimal daily, decimal mid, decimal last)
            => Math.Round(daily * 0.3m + mid * 0.2m + last * 0.5m, 1, MidpointRounding.AwayFromZero);

        public static decimal CalcGpa(decimal total)
        {
            if (total < 60m) return 0m;
            decimal g = (total - 50m) / 10m;
            if (g > 5m) g = 5m;
            return Math.Round(g, 2, MidpointRounding.AwayFromZero);
        }
    }
}
