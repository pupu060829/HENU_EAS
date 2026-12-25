using System;
using System.Collections.Generic;
using EAS.BLL.Rules;
using EAS.DAL;
using EAS.DAL.Repositories;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>排课业务服务：手工/自动排课、冲突检测、课表生成。</summary>
    public static class ScheduleService
    {
        public static List<Dictionary<string, object>> ListAll()
        {
            AccessControl.ThrowIfNot("查看排课管理", AccessControl.Admin);
            return ScheduleRepository.ListAll();
        }

        public static List<Dictionary<string, object>> ListActiveOffers()
        {
            AccessControl.ThrowIfNot("查看待排课开课", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.ListActiveOffers();
        }

        public static Dictionary<string, object> GetSchedule(string id)
        {
            AccessControl.ThrowIfNot("查看排课记录", AccessControl.Admin);
            return ScheduleRepository.Get(id);
        }

        public static Dictionary<string, object> GetOfferForSchedule(string id)
        {
            AccessControl.ThrowIfNot("查看开课排课信息", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.GetOfferForSchedule(id);
        }

        private static string Conflict(string offerId, int weekday, int start, int end,
            string weeks, string room, string excludeId)
        {
            var offerRow = CourseRepository.GetOffer(offerId);
            string semester = offerRow == null ? "" : ValueHelper.S(offerRow["SEMESTER"]);
            var all = ScheduleRepository.ListForConflict(semester);
            return AcademicRules.CheckTeacherRoomConflict(offerId, weekday, start, end, weeks, room, excludeId, offerRow, all);
        }

        public static ServiceResult Add(string offerId, int weekday, int start, int end, string weeks, string room)
        {
            ServiceResult deny = AccessControl.Require("新增排课", AccessControl.Admin);
            if (deny != null) return deny;

            if (start > end) return ServiceResult.Fail("开始节次不能大于结束节次");

            string conflict = Conflict(offerId, weekday, start, end, weeks, room, null);
            if (conflict != null) return ServiceResult.Fail("排课失败：" + conflict);

            ScheduleRepository.Insert(AppState.NewLongId(), offerId, weekday, start, end, weeks, room);
            if (!string.IsNullOrEmpty(room)) ScheduleRepository.FillClassLocation(offerId, room);

            var offer = CourseRepository.GetOfferForSchedule(offerId);
            string courseName = offer == null ? "" : ValueHelper.S(offer["COURSE_NAME"]);
            SystemRepository.Log("新增排课", "《" + courseName + "》" + AcademicRules.WeekText(weekday) +
                " " + start + "-" + end + "节 " + weeks + "周 教室 " + room);
            return ServiceResult.Ok("排课成功");
        }

        public static ServiceResult Update(string id, string offerId, int weekday, int start, int end, string weeks, string room)
        {
            ServiceResult deny = AccessControl.Require("修改排课", AccessControl.Admin);
            if (deny != null) return deny;

            if (start > end) return ServiceResult.Fail("开始节次不能大于结束节次");

            string conflict = Conflict(offerId, weekday, start, end, weeks, room, id);
            if (conflict != null) return ServiceResult.Fail("修改失败：" + conflict);

            ScheduleRepository.Update(id, offerId, weekday, start, end, weeks, room);
            SystemRepository.Log("修改排课", "排课编号 " + id + "，" + AcademicRules.WeekText(weekday) +
                " " + start + "-" + end + "节 " + weeks + "周 教室 " + room);
            return ServiceResult.Ok("排课信息已保存");
        }

        public static ServiceResult Delete(string id, string courseName)
        {
            ServiceResult deny = AccessControl.Require("删除排课", AccessControl.Admin);
            if (deny != null) return deny;

            ScheduleRepository.Delete(id);
            SystemRepository.Log("删除排课", "排课编号 " + id + "，课程 " + courseName);
            return ServiceResult.Ok("排课已删除");
        }

        /// <summary>自动排课结果。</summary>
        public sealed class AutoResult
        {
            public int OkCount;
            public List<string> Fails = new List<string>();
        }

        public static AutoResult AutoSchedule()
        {
            AccessControl.ThrowIfNot("自动排课", AccessControl.Admin);

            var offers = CourseRepository.GetOfferIdsWithoutSchedule();
            var result = new AutoResult();

            foreach (var o in offers)
            {
                string offerId = ValueHelper.S(o["OFFER_ID"]);
                string courseName = ValueHelper.S(o["COURSE_NAME"]);
                string room = ValueHelper.S(o["CLASS_LOCATION"]).Trim();
                bool done = false;

                for (int weekday = 1; weekday <= 5 && !done; weekday++)
                {
                    for (int start = 1; start <= 11 && !done; start += 2)
                    {
                        int end = start + 1;
                        string conflict = Conflict(offerId, weekday, start, end, "1-16", room, null);
                        if (conflict != null) continue;
                        try
                        {
                            ScheduleRepository.InsertAuto(AppState.NewLongId(), offerId, weekday, start, end, room);
                            result.OkCount++;
                            done = true;
                        }
                        catch (Exception ex)
                        {
                            result.Fails.Add(courseName + "（" + offerId + "）：写入失败 - " + ex.Message);
                            done = true;
                        }
                    }
                }
                if (!done) result.Fails.Add(courseName + "（" + offerId + "）：周一至周五 1-12 节均无可用时间");
            }

            string summary = "自动排课完成：成功 " + result.OkCount + " 门，失败 " + result.Fails.Count + " 门。";
            SystemRepository.Log("自动排课", summary + (result.Fails.Count > 0 ? "未成功：" + string.Join("；", result.Fails) : ""));
            return result;
        }

        // ---------------- 课表 ----------------
        public static List<Dictionary<string, object>> StudentTimetableRows(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人课表", studentNo, AccessControl.Admin);
            return ScheduleRepository.ListForStudent(studentNo);
        }

        public static int CountStudentCourses(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人在修门数", studentNo, AccessControl.Admin);
            return SelectionRepository.CountActiveCourses(studentNo);
        }

        public static List<Dictionary<string, object>> TeacherTimetableRows(string teacherId)
        {
            AccessControl.ThrowIfNotSelf("查看本人课表", teacherId, AccessControl.Admin);
            return ScheduleRepository.ListForTeacher(teacherId);
        }
    }
}
