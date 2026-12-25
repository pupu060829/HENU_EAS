using System;
using System.Collections.Generic;
using System.Linq;
using EAS.BLL.Rules;
using EAS.DAL;
using EAS.DAL.Repositories;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>考试业务服务：考试安排增删改、冲突与学期校验、学生/监考查询。</summary>
    public static class ExamService
    {
        public static List<Dictionary<string, object>> ListAll() => ExamRepository.ListAll();

        public static Dictionary<string, object> Get(string id) => ExamRepository.Get(id);

        public static List<Dictionary<string, object>> ListOffersForExam(string extraOfferId)
            => CourseRepository.ListOffersForExam(extraOfferId);

        public static List<Dictionary<string, object>> ListMyExams(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人考试安排", studentNo, AccessControl.Admin);
            return ExamRepository.ListMyExams(studentNo);
        }

        public static List<Dictionary<string, object>> ListMyInvigilation(string teacherId)
        {
            AccessControl.ThrowIfNotSelf("查看本人监考安排", teacherId, AccessControl.Admin);
            return ExamRepository.ListMyInvigilation(teacherId);
        }

        /// <summary>保存考试安排（新增或编辑），含全部业务校验。</summary>
        public static ServiceResult Save(string examId, string offerId, string type, string date,
            string start, string end, string room, string invigilatorInput)
        {
            // 排考是教务权限
            ServiceResult deny = AccessControl.Require("安排考试", AccessControl.Admin);
            if (deny != null) return deny;

            DateTime examDate;
            if (!DateTime.TryParse(date, out examDate)) return ServiceResult.Fail("考试日期格式不正确");
            TimeSpan st, et;
            if (!TimeSpan.TryParse(start, out st)) return ServiceResult.Fail("开始时间格式不正确，请使用 HH:mm");
            if (!TimeSpan.TryParse(end, out et)) return ServiceResult.Fail("结束时间格式不正确，请使用 HH:mm");
            if (st >= et) return ServiceResult.Fail("开始时间必须早于结束时间");
            if (string.IsNullOrEmpty(offerId)) return ServiceResult.Fail("请选择开课记录");

            var offer = CourseRepository.GetOffer(offerId);
            string courseId = offer == null ? "" : ValueHelper.S(offer["COURSE_ID"]);
            string courseName = offer == null ? "" : ValueHelper.S(offer["COURSE_NAME"]);

            // 个人缓考记录（带 STUDENT_NO）不能在这里被改成整课考试：
            // 改类型或换开课都会让一条“某个人的缓考”变成“全班都看到的考试”。
            if (!string.IsNullOrEmpty(examId))
            {
                var old = ExamRepository.Get(examId);
                if (old != null && ValueHelper.S(old["STUDENT_NO"]).Length > 0 &&
                    (type != ValueHelper.S(old["EXAM_TYPE"]) || offerId != ValueHelper.S(old["OFFER_ID"])))
                    return ServiceResult.Fail("这是学生个人的" + ValueHelper.S(old["EXAM_TYPE"]) + "安排（学号 " +
                        ValueHelper.S(old["STUDENT_NO"]) + "），只能修改日期、时段、考场与监考，" +
                        "不能改考试类型或开课记录。");
            }

            // BR-35：考试日期必须在学期范围内
            string semester = offer == null ? "" : ValueHelper.S(offer["SEMESTER"]);
            DateTime semStart, semEnd;
            if (AcademicRules.TryParseSemesterRange(semester, out semStart, out semEnd))
            {
                if (examDate.Date < semStart.Date || examDate.Date > semEnd.Date)
                    return ServiceResult.Fail("考试日期 " + examDate.ToString("yyyy-MM-dd") + " 不在该开课学期【" + semester +
                        "】范围内（" + semStart.ToString("yyyy-MM-dd") + " 至 " + semEnd.ToString("yyyy-MM-dd") + "），请重新选择日期。");
            }

            string[] teacherIds = (invigilatorInput ?? "").Replace("，", ",")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            string startText = st.ToString(@"hh\:mm");
            string endText = et.ToString(@"hh\:mm");

            string conflict = AcademicRules.CheckExamConflict(examDate.ToString("yyyy-MM-dd"),
                startText, endText, room, teacherIds, ExamRepository.ListByDate(examDate.ToString("yyyy-MM-dd")), examId);
            if (conflict != null) return ServiceResult.Fail(conflict);

            var names = new List<string>();
            foreach (var id in teacherIds)
            {
                var t = ExamRepository.GetName(id);
                names.Add(t == null ? id : ValueHelper.S(t["TEACHER_NAME"]));
            }
            string invigilatorIds = string.Join(",", teacherIds);
            string invigilatorNames = string.Join("、", names);

            if (string.IsNullOrEmpty(examId))
            {
                ExamRepository.Insert(AppState.NewLongId(), offerId, courseId, courseName, type,
                    examDate.ToString("yyyy-MM-dd"), startText, endText, room, invigilatorIds, invigilatorNames);
                SystemRepository.Log("新增考试", "课程《" + courseName + "》" + type + "考试 " +
                    examDate.ToString("yyyy-MM-dd") + " " + startText + "-" + endText + "，教室 " + room);
                return ServiceResult.Ok("考试安排已新增");
            }
            else
            {
                ExamRepository.Update(examId, offerId, courseId, courseName, type,
                    examDate.ToString("yyyy-MM-dd"), startText, endText, room, invigilatorIds, invigilatorNames);
                SystemRepository.Log("编辑考试", "考试 " + examId + "（《" + courseName + "》）调整为 " +
                    examDate.ToString("yyyy-MM-dd") + " " + startText + "-" + endText + "，教室 " + room);
                return ServiceResult.Ok("考试安排已更新");
            }
        }

        public static ServiceResult Delete(string id, string courseName)
        {
            ServiceResult deny = AccessControl.Require("删除考试安排", AccessControl.Admin);
            if (deny != null) return deny;

            ExamRepository.Delete(id);
            SystemRepository.Log("删除考试", "删除考试 " + id + "（《" + courseName + "》）");
            return ServiceResult.Ok("考试安排已删除");
        }

        /// <summary>
        /// 确认个人缓考的考场与监考，状态由“待安排”转为“已发布”。
        /// <para>缓考由审批自动生成，生成时考场与监考都留空（同课多人缓考若都占原教室会互相判冲突），
        /// 由教务处在确认这一步指定。没有这一步，记录会永远停在“待安排”，学生看到的时间/考场也就一直是空的。</para>
        /// </summary>
        public static ServiceResult ConfirmDefer(string examId)
        {
            ServiceResult deny = AccessControl.Require("确认缓考安排", AccessControl.Admin);
            if (deny != null) return deny;

            var exam = ExamRepository.Get(examId);
            if (exam == null) return ServiceResult.Fail("考试记录不存在");
            if (ValueHelper.S(exam["EXAM_TYPE"]) != "缓考")
                return ServiceResult.Fail("只有个人缓考安排需要确认，整课考试请直接编辑发布。");
            if (ValueHelper.S(exam["STATUS"]) == "已发布")
                return ServiceResult.Fail("该缓考安排已确认发布，无需重复操作。");
            if (ValueHelper.S(exam["CLASSROOM"]).Length == 0)
                return ServiceResult.Fail("请先在“编辑考试”中填入考场，再确认安排。");
            if (ValueHelper.S(exam["INVIGILATOR_ID"]).Length == 0)
                return ServiceResult.Fail("缓考通常单独指派监考，请先在“编辑考试”中填入监考教师，再确认安排。");

            string when = DateText(exam["EXAM_DATE"]) + " " +
                          TimeText(exam["START_TIME"]) + "-" + TimeText(exam["END_TIME"]);

            ExamRepository.SetStatus(examId, "已发布");
            SystemRepository.Notify(ValueHelper.S(exam["STUDENT_NO"]), "缓考安排已确认",
                "《" + ValueHelper.S(exam["COURSE_NAME"]) + "》缓考定于 " + when +
                "，考场 " + ValueHelper.S(exam["CLASSROOM"]) + "，请携带证件按时参加。", "考试");
            SystemRepository.Log("确认缓考安排", "缓考 " + examId + "（学生 " +
                ValueHelper.S(exam["STUDENT_NO"]) + "，《" + ValueHelper.S(exam["COURSE_NAME"]) + "》）" + when);
            return ServiceResult.Ok("缓考安排已确认并通知学生：" + when + " " +
                ValueHelper.S(exam["CLASSROOM"]));
        }

        /// <summary>DATE 列转 yyyy-MM-dd（驱动可能给 DateTime / string，统一成界面口径）。</summary>
        private static string DateText(object v)
        {
            if (v is DateTime) return ((DateTime)v).ToString("yyyy-MM-dd");
            DateTime d;
            return DateTime.TryParse(ValueHelper.S(v), out d) ? d.ToString("yyyy-MM-dd") : ValueHelper.S(v);
        }

        /// <summary>TIME 列转 HH:mm（驱动可能给 TimeSpan / DateTime / string）。</summary>
        private static string TimeText(object v)
        {
            if (v is TimeSpan) return ((TimeSpan)v).ToString(@"hh\:mm");
            if (v is DateTime) return ((DateTime)v).ToString("HH:mm");
            TimeSpan ts;
            return TimeSpan.TryParse(ValueHelper.S(v), out ts) ? ts.ToString(@"hh\:mm") : ValueHelper.S(v);
        }

        /// <summary>学生考试冲突检测（同日时间段重叠）。</summary>
        public static List<string> FindConflicts(List<Dictionary<string, object>> rows)
        {
            var list = new List<string>();
            for (int i = 0; i < rows.Count; i++)
            {
                for (int j = i + 1; j < rows.Count; j++)
                {
                    if (!Overlap(rows[i], rows[j])) continue;
                    list.Add(string.Format("《{0}》（{1} {2}-{3}） 与 《{4}》（{1} {5}-{6}）时间重叠",
                        ValueHelper.S(rows[i]["COURSE_NAME"]), ValueHelper.S(rows[i]["EXAM_DATE"]),
                        ValueHelper.S(rows[i]["START_TIME"]), ValueHelper.S(rows[i]["END_TIME"]),
                        ValueHelper.S(rows[j]["COURSE_NAME"]),
                        ValueHelper.S(rows[j]["START_TIME"]), ValueHelper.S(rows[j]["END_TIME"])));
                }
            }
            return list;
        }

        private static bool Overlap(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            if (ValueHelper.S(a["EXAM_DATE"]) != ValueHelper.S(b["EXAM_DATE"])) return false;
            TimeSpan s1, e1, s2, e2;
            if (!TimeSpan.TryParse(ValueHelper.S(a["START_TIME"]), out s1)) return false;
            if (!TimeSpan.TryParse(ValueHelper.S(a["END_TIME"]), out e1)) return false;
            if (!TimeSpan.TryParse(ValueHelper.S(b["START_TIME"]), out s2)) return false;
            if (!TimeSpan.TryParse(ValueHelper.S(b["END_TIME"]), out e2)) return false;
            return s1 < e2 && s2 < e1;
        }
    }
}
