using System;
using System.Collections.Generic;
using EAS.BLL.Rules;
using EAS.DAL;
using EAS.DAL.Repositories;
using EAS.DAL.State;
using MySqlConnector;

namespace EAS.BLL.Services
{
    /// <summary>申请审批业务服务：审批联动、学生/教师申请提交。</summary>
    public static class ApplicationService
    {
        public static List<Dictionary<string, object>> ListByStatus(string status)
            => ApplicationRepository.ListByStatus(status);

        public static List<Dictionary<string, object>> ListByApplicant(string applicantId, string role, string appType)
        {
            AccessControl.ThrowIfNotSelf("查看本人申请记录", applicantId, AccessControl.Admin);
            return ApplicationRepository.ListByApplicant(applicantId, role, appType);
        }

        public static List<Dictionary<string, object>> ListTeacherApplications(string teacherId)
            => ApplicationRepository.ListTeacherApplications(teacherId);

        public static Dictionary<string, object> Get(string id) => ApplicationRepository.Get(id);

        public static Dictionary<string, object> GetDetail(string id) => ApplicationRepository.GetDetail(id);

        public static int CountPending(string applicantId, string role, string appType, string offerId)
            => ApplicationRepository.CountPending(applicantId, role, appType, offerId);

        public static List<Dictionary<string, object>> ListFailedCourses(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人不及格课程", studentNo, AccessControl.Admin);
            return ScoreRepository.ListFailedCourses(studentNo);
        }

        public static List<Dictionary<string, object>> ListCoursesWithExam(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人已排考课程", studentNo, AccessControl.Admin);
            return ScoreRepository.ListCoursesWithExam(studentNo);
        }

        public static List<Dictionary<string, object>> ListMySelectedCourses(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人已选课程", studentNo, AccessControl.Admin);
            return SelectionRepository.ListMyActive(studentNo);
        }

        /// <summary>
        /// 该生是否已取得某课程的学分：成绩通过，或已批准免修。
        /// <para>免修记录已从成绩表迁出，只看 score_info 会把“已免修”判成“未修读”，
        /// 免修条件提示与重修资格都会跟着出错。</para>
        /// </summary>
        public static int CountPassedCourse(string studentNo, string courseName)
        {
            int passed = ScoreRepository.CountPassedCourse(studentNo, courseName);
            if (passed > 0) return passed;
            return ExemptionRepository.CountByCourseName(studentNo, courseName);
        }

        /// <summary>审批结果。</summary>
        public sealed class ApproveOutcome
        {
            public bool Handled;
            public string Extra = "";
        }

        /// <summary>
        /// 审批（通过 / 驳回）。
        /// <para>审批不只是把 APP_STATUS 改成“已通过”：通过时必须把申请落到业务数据上，
        /// 否则会出现“界面提示审批成功、课表 / 成绩 / 考试却没变”的假成功。
        /// 联动动作做不下去时抛异常，由事务边界整体回滚，界面呈现为“审批失败 + 原因”。</para>
        /// </summary>
        public static ApproveOutcome Approve(string appId, bool pass, string note)
        {
            // 审批是教务权限：不在页面判断，服务层直接拒绝非管理员
            AccessControl.ThrowIfNot("审批申请", AccessControl.Admin);

            var app = ApplicationRepository.Get(appId);
            if (app == null) return new ApproveOutcome { Handled = false };

            var u = AppState.CurrentLoginUser;
            string approverId = u == null ? "" : u.UserId;
            string approverName = u == null ? "" : u.RealName;
            string appType = ValueHelper.S(app["APP_TYPE"]);
            string applicantId = ValueHelper.S(app["APPLICANT_ID"]);
            var outcome = new ApproveOutcome();

            DbClient.InTransaction((conn, tx) =>
            {
                int affected = ApplicationRepository.ApproveTx(conn, tx, appId, pass ? "已通过" : "已驳回",
                    approverId, approverName, note);
                if (affected == 0) return;          // 已被他人处理，空操作提交
                outcome.Handled = true;

                // 先做业务联动，再落通知与日志；三者同事务，任何一步失败一起回滚
                string extra = "";
                if (pass)
                {
                    switch (appType)
                    {
                        case "调课":
                            extra = ApplyReschedule(conn, tx, app);
                            break;
                        case "停课":
                            extra = NotifyOfferStudents(conn, tx, app, "停课通知",
                                "《" + ValueHelper.S(app["COURSE_NAME"]) + "》的停课申请已通过，请留意补课安排。");
                            break;
                        case "重修":
                            extra = ApplyRetake(conn, tx, app, applicantId);
                            break;
                        case "免修":
                            extra = ApplyExemption(conn, tx, app, applicantId, approverId);
                            break;
                        case "缓考":
                            extra = ApplyDeferExam(conn, tx, app);
                            break;
                        default:
                            extra = "；该申请类型无联动动作";
                            break;
                    }
                }
                outcome.Extra = extra;

                SystemRepository.Notify(conn, tx, applicantId, "申请审批结果",
                    "您提交的「" + appType + "」申请" + (pass ? "已通过" : "已驳回") + "。审批意见：" + note, "审批");

                SystemRepository.Log(conn, tx, pass ? "审批通过" : "审批驳回", appId,
                    "申请 " + appId + "（" + appType + "，" + applicantId + "）" +
                    (pass ? "已通过" : "已驳回") + "，意见：" + note + extra);
            });

            return outcome;
        }

        // ---------------------------------------------------------------- 审批联动：调课

        /// <summary>
        /// 调课：把该开课的排课记录迁移到“调整后时间”对应的星期与节次。
        /// <para>course_schedule 以“周次区间 + 星期 + 节次”描述固定时段，所以调课的落地语义是
        /// “该课程自调整后固定在新的星期 / 节次上课”，周次与教室保持不变。</para>
        /// </summary>
        private static string ApplyReschedule(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app)
        {
            string offerId = ValueHelper.S(app["OFFER_ID"]);
            string courseName = ValueHelper.S(app["COURSE_NAME"]);

            if (offerId.Length == 0)
                throw new InvalidOperationException("该调课申请缺少开课编号，无法修改课表，请驳回后由教师重新提交。");

            object raw = app["NEW_TIME"];
            if (raw == null || raw == DBNull.Value)
                throw new InvalidOperationException("该调课申请未填写“调整后时间”，无法修改课表。");

            DateTime newTime = Convert.ToDateTime(raw);
            var schedules = ScheduleRepository.ListForAdjust(conn, tx, offerId);
            if (schedules.Count == 0)
                throw new InvalidOperationException("《" + courseName + "》尚未排课，无法应用调课结果。" +
                                                    "请先在“排课管理”中为该开课排课，再回来审批。");

            // 一门课可能一周排多次：优先调整与“原上课时间”同一星期的那一条，找不到才退回第一条
            Dictionary<string, object> target = schedules[0];
            object rawOrigin = app["ORIGIN_TIME"];
            if (rawOrigin != null && rawOrigin != DBNull.Value)
            {
                int originWeekday = AcademicRules.WeekdayOf(Convert.ToDateTime(rawOrigin));
                foreach (var s in schedules)
                {
                    if (ValueHelper.I(s["WEEKDAY"]) == originWeekday) { target = s; break; }
                }
            }

            int weekday = AcademicRules.WeekdayOf(newTime);
            int startSection = AcademicRules.StartSectionOfTime(newTime);
            if (startSection == 0)
                throw new InvalidOperationException(
                    "“调整后时间” " + newTime.ToString("yyyy-MM-dd HH:mm") + " 不落在任何节次时段内，无法确定上课节次。\n" +
                    "可用的节次时段：" + AcademicRules.SectionRangeText() + "。");

            // 沿用原排课的节数（多数课程为 2 节），只替换起点
            int span = ValueHelper.I(target["END_SECTION"]) - ValueHelper.I(target["START_SECTION"]);
            if (span < 1) span = 1;
            int endSection = startSection + span;

            // 调整范围：整条排课（此后固定在新时段）还是单次课（只这一次，其余周次不变）
            if (ValueHelper.S(app["ADJUST_SCOPE"]) == "单次课")
                return ApplySingleReschedule(conn, tx, app, target, newTime, weekday, startSection, endSection);

            // 换时段后不能与教师的其它课、或同一教室的其它课撞车
            string weeks = ValueHelper.S(target["WEEKS"]);
            var offerInfo = ApplicationRepository.GetOfferForRetake(conn, tx, offerId);
            var allSchedules = ScheduleRepository.ListForConflict(SystemRepository.CurrentSemester());
            string conflict = AcademicRules.CheckTeacherRoomConflict(offerId, weekday, startSection, endSection,
                weeks, ValueHelper.S(target["CLASSROOM"]), ValueHelper.S(target["SCHEDULE_ID"]),
                offerInfo, allSchedules);
            if (conflict != null)
                throw new InvalidOperationException("调整后的时段存在冲突，调课未生效：" + conflict +
                                                    "\n请与任课教师协商其他时间后重新申请。");

            int n = ScheduleRepository.RescheduleOne(conn, tx, ValueHelper.S(target["SCHEDULE_ID"]),
                weekday, startSection, endSection);
            if (n == 0)
                throw new InvalidOperationException("课表更新失败：《" + courseName + "》的排课记录不存在，请重试。");

            string newSlot = AcademicRules.WeekText(weekday) + " 第 " + startSection + "-" + endSection + " 节";
            return "；课表已调整为" + newSlot +
                   NotifyOfferStudents(conn, tx, app, "调课通知",
                       "《" + courseName + "》上课时间已调整为" + newSlot + "，请查看最新课表。");
        }

        /// <summary>
        /// 单次调课：只在某一天把这次课挪走，固定时段（course_schedule）不动。
        /// <para>固定时段模型表达不了“第 5 周换一次时间”，强行改主表会把整学期都搬走。
        /// 所以另建 schedule_exception 记录例外，由它叠加在固定时段之上：
        /// 课表仍显示原时段，但会带一句“11-20 调至 11-22 第5-6节”。</para>
        /// </summary>
        private static string ApplySingleReschedule(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app, Dictionary<string, object> target,
            DateTime newTime, int weekday, int startSection, int endSection)
        {
            string offerId = ValueHelper.S(app["OFFER_ID"]);
            string courseName = ValueHelper.S(app["COURSE_NAME"]);
            string scheduleId = ValueHelper.S(target["SCHEDULE_ID"]);
            string classroom = ValueHelper.S(target["CLASSROOM"]);

            object rawOrigin = app["ORIGIN_TIME"];
            if (rawOrigin == null || rawOrigin == DBNull.Value)
                throw new InvalidOperationException("单次调课必须填写“原上课时间”，用于确定调整的是哪一次课。");

            DateTime originTime = Convert.ToDateTime(rawOrigin);
            DateTime originDate = originTime.Date;
            DateTime newDate = newTime.Date;

            // 1) 与固定排课比：调到的那个星期/节次是否已被别的课长期占用
            string weeks = ValueHelper.S(target["WEEKS"]);
            var offerInfo = ApplicationRepository.GetOfferForRetake(conn, tx, offerId);
            var allSchedules = ScheduleRepository.ListForConflict(SystemRepository.CurrentSemester());
            string conflict = AcademicRules.CheckTeacherRoomConflict(offerId, weekday, startSection, endSection,
                weeks, classroom, scheduleId, offerInfo, allSchedules);
            if (conflict != null)
                throw new InvalidOperationException("调整后的时段与固定排课冲突，单次调课未生效：" + conflict +
                                                    "\n请与任课教师协商其他时间后重新申请。");

            // 2) 与其它单次例外比：同一天的补课可能已经占用了这个时段
            string teacherId = offerInfo == null ? "" : ValueHelper.S(offerInfo["TEACHER_ID"]);
            var exists = ScheduleRepository.ListExceptionConflicts(conn, tx, newDate, startSection, endSection, scheduleId);
            foreach (var e in exists)
            {
                if (teacherId.Length > 0 &&
                    string.Equals(ValueHelper.S(e["TEACHER_ID"]), teacherId, StringComparison.Ordinal))
                    throw new InvalidOperationException("调整后的时段已被单次调整占用：" +
                        ValueHelper.S(e["TEACHER_NAME"]) + " 的《" + ValueHelper.S(e["COURSE_NAME"]) +
                        "》已在 " + newDate.ToString("yyyy-MM-dd") + " 该时段补课。");

                if (classroom.Length > 0 &&
                    string.Equals(ValueHelper.S(e["NEW_ROOM"]).Trim(), classroom.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("调整后的教室已被占用：" + classroom + " 在 " +
                        newDate.ToString("yyyy-MM-dd") + " 该时段有《" + ValueHelper.S(e["COURSE_NAME"]) + "》的单次调整。");
            }

            ScheduleRepository.UpsertException(conn, tx, AppState.NewLongId(), scheduleId, offerId, "调课",
                originDate, AcademicRules.WeekdayOf(originTime),
                ValueHelper.I(target["START_SECTION"]), ValueHelper.I(target["END_SECTION"]),
                newDate, weekday, startSection, endSection, classroom,
                ValueHelper.S(app["APP_ID"]), "单次调课");

            string newSlot = AcademicRules.WeekText(weekday) + " 第 " + startSection + "-" + endSection + " 节";
            string msg = "《" + courseName + "》" + originDate.ToString("yyyy-MM-dd") +
                         " 的课调整至 " + newDate.ToString("yyyy-MM-dd") + " " + newSlot +
                         "，其余周次的上课时间不变。";

            return "；已登记单次调课：" + originDate.ToString("MM-dd") + " → " +
                   newDate.ToString("MM-dd") + " 第 " + startSection + "-" + endSection + " 节（固定时段不变）" +
                   NotifyOfferStudents(conn, tx, app, "调课通知", msg);
        }

        /// <summary>给该开课的全部在册学生发站内消息，返回可写入日志的说明。</summary>
        private static string NotifyOfferStudents(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app, string title, string content)
        {
            string offerId = ValueHelper.S(app["OFFER_ID"]);
            if (offerId.Length == 0) return "";

            var students = ApplicationRepository.ListStudentsOfOffer(conn, tx, offerId);
            foreach (var item in students)
                SystemRepository.Notify(conn, tx, ValueHelper.S(item["STUDENT_NO"]), title, content, "调停课");

            return "；已通知 " + students.Count + " 名选课学生";
        }

        // ---------------------------------------------------------------- 审批联动：重修

        /// <summary>
        /// 重修：在本学期该课程的开课下恢复或补建选课记录。
        /// <para>定位键是“课程号 + 当前学期 + 进行中”，不能用申请里那条旧开课编号——
        /// 旧开课已结课，而成绩录入要求 STATUS='进行中'，挂在那里永远录不进分。</para>
        /// </summary>
        private static string ApplyRetake(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app, string studentNo)
        {
            if (studentNo.Length == 0)
                throw new InvalidOperationException("重修申请缺少申请人学号，无法恢复选课。");

            string courseId = ValueHelper.S(app["COURSE_ID"]);
            string courseName = ValueHelper.S(app["COURSE_NAME"]);

            if (courseId.Length == 0)
            {
                var src = ApplicationRepository.GetOfferForRetake(conn, tx, ValueHelper.S(app["OFFER_ID"]));
                if (src != null)
                {
                    courseId = ValueHelper.S(src["COURSE_ID"]);
                    if (courseName.Length == 0) courseName = ValueHelper.S(src["COURSE_NAME"]);
                }
            }
            if (courseId.Length == 0)
                throw new InvalidOperationException("该重修申请缺少课程号，无法定位本学期的开课记录。");

            string semester = SystemRepository.CurrentSemester();
            var offer = ApplicationRepository.FindRetakeOffer(conn, tx, courseId, semester);
            if (offer == null)
                throw new InvalidOperationException(
                    "本学期（" + semester + "）没有《" + courseName + "》（课程号 " + courseId + "）的进行中开课，" +
                    "重修选课无法建立。\n请先在“开课管理”中开设该课程并审核为“进行中”，再重新审批。");

            string targetOfferId = ValueHelper.S(offer["OFFER_ID"]);
            string targetName = ValueHelper.S(offer["COURSE_NAME"]);
            if (targetName.Length > 0) courseName = targetName;

            var old = ApplicationRepository.LockRetakeSelection(conn, tx, studentNo, targetOfferId);
            if (old != null && ValueHelper.S(old["STATUS"]) == "已选")
                return "；本学期已有该课程选课记录，未重复添加";

            if (ApplicationRepository.TakeSeat(conn, tx, targetOfferId) == 0)
                throw new InvalidOperationException("《" + courseName + "》本学期开课（" + targetOfferId +
                                                    "）已满员，重修选课未能建立。请先扩容，再重新审批。");

            if (old != null)
            {
                ApplicationRepository.RestoreSelection(conn, tx, ValueHelper.S(old["SELECT_ID"]));
                return "；已在本学期开课 " + targetOfferId + " 上恢复选课记录";
            }

            ApplicationRepository.InsertSelection(conn, tx, AppState.NewLongId(), studentNo, targetOfferId,
                courseId, courseName, ValueHelper.S(offer["TEACHER_ID"]));
            return "；已在本学期开课 " + targetOfferId + " 上建立选课记录";
        }

        // ---------------------------------------------------------------- 审批联动：免修

        /// <summary>
        /// 免修：写入一条“通过 + 学分、无分数”的成绩记录，学生成绩单立即生效。
        /// 该记录置为已发布且已锁定，避免教师端在成绩录入页把它当成待录成绩改写。
        /// </summary>
        private static string ApplyExemption(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app, string studentNo, string approverId)
        {
            if (studentNo.Length == 0)
                throw new InvalidOperationException("免修申请缺少申请人学号，无法登记免修学分。");

            string offerId = ValueHelper.S(app["OFFER_ID"]);
            string courseId = ValueHelper.S(app["COURSE_ID"]);
            string courseName = ValueHelper.S(app["COURSE_NAME"]);
            decimal credit = 0m;

            if (offerId.Length > 0)
            {
                var offer = ApplicationRepository.GetOfferForRetake(conn, tx, offerId);
                if (offer != null)
                {
                    if (courseId.Length == 0) courseId = ValueHelper.S(offer["COURSE_ID"]);
                    if (courseName.Length == 0) courseName = ValueHelper.S(offer["COURSE_NAME"]);
                }
                credit = ValueHelper.Dec(ApplicationRepository.GetOfferCredit(conn, tx, offerId));
            }
            if (courseId.Length == 0)
                throw new InvalidOperationException("该免修申请缺少课程号，无法登记免修学分。");

            if (credit <= 0m)
                credit = ValueHelper.Dec(ApplicationRepository.GetCourseCredit(conn, tx, courseId));
            if (credit <= 0m)
                throw new InvalidOperationException("《" + courseName + "》（课程号 " + courseId +
                                                    "）未维护学分，免修无法登记。请先在“课程库”中填写学分，再重新审批。");

            // 判重键是「学生 + 课程号」——免修授予的是这门课的学分，与具体哪一学期的开课无关，
            // 也与 OFFER_ID 是否填写无关（唯一键 uk_exempt_stu_course 由数据库兜底）。
            var exists = ExemptionRepository.Get(conn, tx, studentNo, courseId);
            if (exists != null)
                return "；该生已有《" + courseName + "》的免修记录（" +
                       ValueHelper.Dec(exists["CREDIT"]).ToString("0.0") + " 学分），未重复登记";

            // 已有成绩记录：通过了就不必免修；不及格则与免修冲突，交回管理员判断
            var score = ScoreRepository.GetByStudentCourse(conn, tx, studentNo, courseId);
            if (score != null)
            {
                if (ValueHelper.B(score["IS_PASSED"]))
                    return "；该生已修读并通过《" + courseName + "》，无需免修，未重复登记";

                throw new InvalidOperationException("该生在《" + courseName + "》上已有不及格成绩记录（" +
                                                    ValueHelper.S(score["SCORE_INDEX"]) +
                                                    "），与免修冲突。请先确认该成绩的处理方式，再审批。");
            }

            var approver = AccessControl.Actor;
            ExemptionRepository.Insert(conn, tx, AppState.NewLongId(), studentNo, courseId, courseName,
                offerId, credit, ValueHelper.S(app["APP_ID"]), approverId,
                approver == null ? "" : approver.RealName, "免修审批通过");

            // 免修即不再修读：必须退掉该生在本学期该开课的选课记录。
            // 若保留“已选”，教师端录分名单（按 STATUS='已选' 取）里仍会出现这名已免修的学生，
            // 一旦录了成绩，学分就会在 exemption_info 与 score_info 里各算一次。
            string dropped = DropSelectionForExemption(conn, tx, studentNo, offerId, courseName);

            return "；已登记免修：计 " + credit + " 学分，成绩单记为“通过”" + dropped;
        }

        /// <summary>免修生效后退掉对应选课记录并释放名额（候补按规则顶上）。</summary>
        private static string DropSelectionForExemption(MySqlConnection conn, MySqlTransaction tx,
            string studentNo, string offerId, string courseName)
        {
            if (offerId.Length == 0) return "";

            SelectionRepository.LockOfferById(conn, tx, offerId);
            var sel = SelectionRepository.GetExistingSelection(conn, tx, studentNo, offerId);
            if (sel == null) return "";

            string status = ValueHelper.S(sel["STATUS"]);
            if (status != "已选" && status != "候补") return "";

            if (SelectionRepository.SetStatusByStudentOffer(conn, tx, studentNo, offerId) == 0) return "";

            if (status == "已选") SelectionRepository.ReleaseSeat(conn, tx, offerId);
            SystemRepository.Log(conn, tx, "免修退课", offerId, "免修生效，自动退选《" + courseName + "》");
            SelectionService.PromoteWaitlist(conn, tx, offerId, courseName);
            return "，并已自动退选该课程";
        }

        // ---------------------------------------------------------------- 审批联动：缓考

        /// <summary>
        /// 缓考：按“该生 + 该开课”生成一条 EXAM_TYPE='缓考' 的考试安排，只有申请本人能在“我的考试”中看到。
        /// <para>缓考是个人考试，必须落到 STUDENT_NO；否则同课多人缓考共用一条记录，
        /// 且按 OFFER_ID 关联查询时全课学生都会看到别人的缓考安排。</para>
        /// 日期取原考试后 14 天（缓考 / 补考周的常见安排），状态置“待安排”，由教务处最终确认考场与监考。
        /// </summary>
        private static string ApplyDeferExam(MySqlConnection conn, MySqlTransaction tx,
            Dictionary<string, object> app)
        {
            string offerId = ValueHelper.S(app["OFFER_ID"]);
            string courseId = ValueHelper.S(app["COURSE_ID"]);
            string courseName = ValueHelper.S(app["COURSE_NAME"]);
            string studentNo = ValueHelper.S(app["APPLICANT_ID"]);

            if (offerId.Length == 0)
                throw new InvalidOperationException("缓考申请缺少开课编号，无法生成缓考安排。");
            if (studentNo.Length == 0)
                throw new InvalidOperationException("缓考申请缺少学号，无法确定缓考人，请驳回后由学生重新提交。");

            if (courseId.Length == 0 || courseName.Length == 0)
            {
                var offer = ApplicationRepository.GetOfferForRetake(conn, tx, offerId);
                if (offer != null)
                {
                    if (courseId.Length == 0) courseId = ValueHelper.S(offer["COURSE_ID"]);
                    if (courseName.Length == 0) courseName = ValueHelper.S(offer["COURSE_NAME"]);
                }
            }

            // 缓考的前提是“该生确实选了这门课且这门课有考试”，由服务层判定，不依赖页面过滤
            if (!SelectionRepository.ExistsActive(conn, tx, studentNo, offerId))
                throw new InvalidOperationException("学生 " + studentNo + " 在该课程上没有有效的选课记录，无法生成缓考安排。");

            var origin = ExamRepository.GetOriginalForDefer(conn, tx, offerId);
            if (origin == null)
                throw new InvalidOperationException("《" + courseName + "》尚未安排考试，无从缓考。" +
                                                    "请先在“考试管理”中安排该课程考试，再重新审批。");

            var exists = ExamRepository.GetDefer(conn, tx, offerId, studentNo);
            if (exists != null)
                return "；学生 " + studentNo + " 的缓考安排已存在（" + ValueHelper.S(exists["EXAM_ID"]) + "），未重复生成";

            DateTime examDate = Convert.ToDateTime(origin["EXAM_DATE"]).AddDays(14);
            string startTime = NormalizeTime(origin["START_TIME"], "09:00:00");
            string endTime = NormalizeTime(origin["END_TIME"], "11:00:00");

            // 考场故意不复制原考场：同课多人缓考会全部占住同一间教室，之后教务处改任何一条都会被
            // “教室冲突”挡回来（同一时段同教室已有《本课程》考试）。考场与监考统一在
            // “考试管理 → 确认缓考安排”时按实际人数指定，状态到那一步才从“待安排”转“已发布”。
            string room = "";

            // 缓考人数少、通常单独指派监考，故不继承原考试的监考教师。
            ExamRepository.InsertDefer(conn, tx, AppState.NewLongId(), offerId, courseId, courseName,
                studentNo, examDate, startTime, endTime, room, "", "", "待安排");

            return "；已为学生 " + studentNo + " 生成《" + courseName + "》缓考安排 " +
                   examDate.ToString("yyyy-MM-dd") + " " +
                   startTime.Substring(0, 5) + "-" + endTime.Substring(0, 5) +
                   "（个人缓考，考场与监考待教务处在“确认缓考安排”中指定）";
        }

        /// <summary>把 MySQL TIME 列（TimeSpan / DateTime / string）统一成 HH:mm:ss。</summary>
        private static string NormalizeTime(object value, string fallback)
        {
            if (value == null || value == DBNull.Value) return fallback;
            if (value is TimeSpan) return ((TimeSpan)value).ToString(@"hh\:mm\:ss");
            if (value is DateTime) return ((DateTime)value).ToString("HH:mm:ss");
            string s = value.ToString().Trim();
            if (s.Length == 0) return fallback;
            TimeSpan ts;
            return TimeSpan.TryParse(s, out ts) ? ts.ToString(@"hh\:mm\:ss") : fallback;
        }

        // ---------------------------------------------------------------- 申请提交

        public static ServiceResult SubmitStudentApplication(string appType, string offerId, string courseId,
            string courseName, string reason)
        {
            // 准入：只有学生本人可以提交学生类申请
            ServiceResult deny = AccessControl.Require("提交" + appType + "申请", AccessControl.Student);
            if (deny != null) return deny;

            var u = AccessControl.Actor;
            if (string.IsNullOrEmpty(offerId))
                return ServiceResult.Fail("请先选择要申请的课程。", "信息不完整");

            if (ApplicationRepository.CountPending(u.UserId, "STUDENT", appType, offerId) > 0)
                return ServiceResult.Fail("该课程已有待审批的" + appType + "申请，请勿重复提交");

            // 申请的前置条件属于业务规则，在提交时就判定；
            // 否则申请能提交、审批时才失败，学生要在两轮往返之后才知道自己不符合条件。
            var missing = CheckStudentApplication(appType, u.UserId, offerId, courseId, courseName);
            if (missing != null) return missing;

            DbClient.InTransaction((conn, tx) =>
            {
                ApplicationRepository.InsertStudentApplication(conn, tx, AppState.NewLongId(), u.UserId, u.RealName,
                    appType, offerId, courseId, courseName, reason);
                SystemRepository.Log(conn, tx, "提交" + appType + "申请", offerId, "课程：" + courseName + "，理由：" + reason);
                var admins = UserRepository.ListRoleUserIds("ADMIN", true);
                foreach (var a in admins)
                    SystemRepository.Notify(conn, tx, ValueHelper.S(a["user_id"]), "新的" + appType + "申请",
                        "学生 " + u.RealName + " 提交了《" + courseName + "》" + appType + "申请，请及时审批。", "审批");
            });
            return ServiceResult.Ok(appType + "申请已提交，等待教务审批");
        }

        /// <summary>学生申请的前置条件校验：通过返回 null，不通过返回带原因的失败结果。</summary>
        private static ServiceResult CheckStudentApplication(string appType, string studentNo,
            string offerId, string courseId, string courseName)
        {
            switch (appType)
            {
                case "缓考":
                    if (!SelectionRepository.IsSelected(offerId, studentNo))
                        return ServiceResult.Fail("您未选修该课程，不能申请缓考。", "不满足申请条件");
                    if (!ExamRepository.HasExam(offerId))
                        return ServiceResult.Fail("该课程尚未安排考试，无从缓考。\n请先在【考试安排】中确认考试信息。",
                                                  "不满足申请条件");
                    // 已经批过缓考的课不能再申请一遍：否则申请能提交、审批时才回一句“已存在未重复生成”
                    if (ExamRepository.HasDefer(offerId, studentNo))
                        return ServiceResult.Fail("该课程您已有缓考安排，无需重复申请。\n请到【我的考试】查看缓考时间与考场。",
                                                  "不满足申请条件");
                    return null;

                case "免修":
                    if (!SelectionRepository.IsSelected(offerId, studentNo))
                        return ServiceResult.Fail("您未选修该课程，不能申请免修。", "不满足申请条件");
                    return null;

                case "重修":
                    if (string.IsNullOrEmpty(courseId))
                        return ServiceResult.Fail("重修申请必须指明课程，请重新选择。", "信息不完整");
                    if (!ScoreRepository.HasFailedCourse(studentNo, courseId))
                        return ServiceResult.Fail("您在该课程上没有不及格成绩，不符合重修条件。", "不满足申请条件");
                    // 重修要跟班上课，本学期没开课就无法安排；提交时就说明，避免批到一半才失败
                    if (!ApplicationRepository.HasOpenOffer(courseId, SystemRepository.CurrentSemester()))
                        return ServiceResult.Fail("本学期（" + SystemRepository.CurrentSemester() + "）没有《" +
                            courseName + "》的“进行中”开课，重修无法安排。\n请先联系教务处开设该课程，或下学期再申请。",
                            "不满足申请条件");
                    return null;

                default:
                    return null;
            }
        }

        public static ServiceResult SubmitTeacherApplication(string type, string offerId, string courseId,
            string courseName, string reason, DateTime? originTime, DateTime? newTime, string realName,
            string teacherId, string adjustScope = "整条排课")
        {
            // 准入：教师只能就本人授课的课程提交调停课；管理员可代办
            ServiceResult deny =
                AccessControl.Require("提交" + type + "申请", AccessControl.Teacher, AccessControl.Admin) ??
                AccessControl.RequireSelf("为本人课程提交" + type + "申请", teacherId, AccessControl.Admin);
            if (deny != null) return deny;

            // 调课：两个时间都要填；新时间不得等于原时间、不得早于当前时刻，且必须落在作息表的节次时段内。
            // （原实现要求“调整后时间早于原上课时间”，方向与调课语义相反：只能提前、不能推迟。）
            if (type == "调课")
            {
                if (!newTime.HasValue)
                    return ServiceResult.Fail("调课申请必须填写调整后时间，格式如 2024-11-22 08:00。\n停课申请可不填。", "信息不完整");

                if (!originTime.HasValue)
                {
                    // 单次调课要能定位“哪一次课”，所以原上课时间必填；整条调课按星期定位，可留空
                    if (adjustScope == "单次课")
                        return ServiceResult.Fail("单次调课必须填写“原上课时间”（要调整的那一次课的日期与时间），\n" +
                            "否则无法确定改的是哪一周的课。若想此后都改，请把调整范围选为“整条排课”。", "信息不完整");
                    return ServiceResult.Fail("调课申请必须填写原上课时间，格式如 2024-11-20 08:00。\n停课申请可不填。", "信息不完整");
                }

                if (newTime.Value == originTime.Value)
                    return ServiceResult.Fail("调整后的上课时间与原上课时间相同，无需调课。", "时间无效");

                if (newTime.Value <= DateTime.Now)
                    return ServiceResult.Fail("调整后的上课时间必须晚于当前时间（当前填写：" +
                        newTime.Value.ToString("yyyy-MM-dd HH:mm") + "）。", "时间无效");

                if (AcademicRules.StartSectionOfTime(newTime.Value) == 0)
                    return ServiceResult.Fail("调整后的上课时间必须落在作息表的节次时段内：" +
                        AcademicRules.SectionRangeText() + "。\n当前填写：" +
                        newTime.Value.ToString("yyyy-MM-dd HH:mm") + "。", "时间无效");

            }
            if (type == "调课" && adjustScope != "整条排课" && adjustScope != "单次课")
                return ServiceResult.Fail("调整范围只能是“整条排课”或“单次课”。", "参数无效");
            if (type != "调课") adjustScope = "";

            // 同一课程同类申请待审批时不允许重复提交
            if (!string.IsNullOrEmpty(offerId) &&
                ApplicationRepository.CountPending(teacherId, "TEACHER", type, offerId) > 0)
                return ServiceResult.Fail("该课程已有待审批的" + type + "申请，请等待审批结果");

            DbClient.InTransaction((conn, tx) =>
            {
                ApplicationRepository.InsertTeacherApplication(conn, tx, AppState.NewLongId(), teacherId, realName,
                    type, offerId, courseId, courseName,
                    originTime.HasValue ? (object)originTime.Value : null,
                    newTime.HasValue ? (object)newTime.Value : null, reason, adjustScope);
                SystemRepository.Log(conn, tx, "提交调停课申请", offerId,
                    type + "《" + courseName + "》" +
                    (type == "调课" && originTime.HasValue && newTime.HasValue
                        ? "原时间 " + originTime.Value.ToString("yyyy-MM-dd HH:mm") + " → 调整后 " + newTime.Value.ToString("yyyy-MM-dd HH:mm") +
                          "（" + adjustScope + "）；"
                        : "") + "理由：" + reason);
                var admins = UserRepository.ListRoleUserIds("ADMIN");
                foreach (var a in admins)
                    SystemRepository.Notify(conn, tx, ValueHelper.S(a["user_id"]), "新的调停课申请",
                        realName + " 提交《" + courseName + "》" + type + "申请，请及时审批。", "调停课");
            });
            return ServiceResult.Ok("申请已提交，等待教务处审批");
        }
    }
}
