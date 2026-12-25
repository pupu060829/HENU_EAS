using System;
using System.Collections.Generic;
using EAS.BLL.Rules;
using EAS.DAL;
using EAS.DAL.Repositories;
using EAS.DAL.State;
using MySqlConnector;

namespace EAS.BLL.Services
{
    /// <summary>
    /// 选课业务服务：选课/退课（含行锁、名额占用、候补补位）、强制退课、选课查询。
    /// 所有多表原子操作编排于此，UI 不接触事务细节。
    /// </summary>
    public static class SelectionService
    {
        public static List<Dictionary<string, object>> ListAll(string keyword)
            => SelectionRepository.ListAll(keyword);

        public static List<Dictionary<string, object>> ListAvailable(string studentNo, string keyword)
        {
            AccessControl.ThrowIfNotSelf("查看可选课程", studentNo, AccessControl.Admin);
            return SelectionRepository.ListAvailable(studentNo, SystemRepository.CurrentSemester(), keyword);
        }

        public static List<Dictionary<string, object>> ListMyActive(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人选课", studentNo, AccessControl.Admin);
            return SelectionRepository.ListMyActive(studentNo);
        }

        public static List<Dictionary<string, object>> ListMyAll(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人选课记录", studentNo, AccessControl.Admin);
            return SelectionRepository.ListMyAll(studentNo);
        }

        public static Dictionary<string, object> GetOfferDetail(string offerId)
            => SelectionRepository.GetOfferDetail(offerId);

        /// <summary>选课结果：Success 表示事务完成；Kind=OK/FULL/FAIL，携带提示消息。</summary>
        public sealed class SelectOutcome
        {
            public bool Success;
            public string Kind;
            public string Message;
        }

        public static SelectOutcome Select(string studentNo, string offerId)
        {
            // 准入判定在服务层：studentNo 只是“为谁选课”，不是通行证。
            // 学生只能为自己选课，管理员可代办；其余身份一律拒绝。
            ServiceResult deny =
                AccessControl.Require("选课", AccessControl.Student, AccessControl.Admin) ??
                AccessControl.RequireSelf("选课", studentNo, AccessControl.Admin);
            if (deny != null)
                return new SelectOutcome { Success = false, Kind = "FAIL", Message = deny.Message };

            // 选课开关是业务规则，必须在服务层兜底：页面上的判断只是提示，
            // 任何绕过界面的调用（批处理、后续接口）都不应越过关闭状态的选课窗口。
            if (!SystemRepository.SelectionOpen())
                return new SelectOutcome { Success = false, Kind = "FAIL", Message = "当前不在选课开放时间，无法选课" };

            string message = "";
            string kind = "FAIL";
            bool success;

            try
            {
                success = DbClient.InTransaction((conn, tx) =>
                {
                    var offer = SelectionRepository.LockOffer(conn, tx, offerId);
                    if (offer == null) { message = "开课记录不存在或已删除"; return false; }
                    if (ValueHelper.S(offer["STATUS"]) != "进行中")
                    {
                        message = "该开课当前状态为【" + ValueHelper.S(offer["STATUS"]) + "】，不在选课范围内";
                        return false;
                    }
                    string semester = ValueHelper.S(offer["SEMESTER"]);
                    if (semester != SystemRepository.CurrentSemester())
                    {
                        message = "该开课不属于当前学期（" + SystemRepository.CurrentSemester() + "），无法选课";
                        return false;
                    }

                    var target = ScheduleRepository.GetOfferSchedule(offerId);
                    var mine = SelectionRepository.GetMySelectionsForConflict(conn, tx, studentNo);
                    string conflict = AcademicRules.EvaluateStudentConflict(target, mine);
                    if (conflict != null) { message = "选课失败：" + conflict; return false; }

                    var old = SelectionRepository.GetExistingSelection(conn, tx, studentNo, offerId);
                    if (old != null && ValueHelper.S(old["STATUS"]) == "已选")
                    {
                        message = "您已经选过这门课程了";
                        return false;
                    }

                    string courseId = ValueHelper.S(offer["COURSE_ID"]);
                    string courseName = ValueHelper.S(offer["COURSE_NAME"]);
                    string teacherId = ValueHelper.S(offer["TEACHER_ID"]);

                    int seat = SelectionRepository.TakeSeat(conn, tx, offerId);
                    if (seat == 0)
                    {
                        if (old == null)
                            SelectionRepository.InsertSelection(conn, tx, AppState.NewLongId(), studentNo, offerId,
                                courseId, courseName, teacherId, "候补");
                        else
                            SelectionRepository.UpdateSelectionStatus(conn, tx, ValueHelper.S(old["SELECT_ID"]), "候补");

                        int pos = SelectionRepository.CountWaitlist(conn, tx, offerId);
                        SystemRepository.Log(conn, tx, "选课候补", offerId,
                            "课程 " + courseName + " 已满，进入候补队列（第 " + pos + " 位）");
                        message = "FULL|" + pos + "|" + courseName;
                        kind = "FULL";
                        return true;
                    }

                    if (old == null)
                        SelectionRepository.InsertSelection(conn, tx, AppState.NewLongId(), studentNo, offerId,
                            courseId, courseName, teacherId, "已选");
                    else
                        SelectionRepository.UpdateSelectionStatus(conn, tx, ValueHelper.S(old["SELECT_ID"]), "已选");

                    SystemRepository.Log(conn, tx, "选课", offerId, "选修课程 " + courseName + "（" + offerId + "）");
                    message = "OK|0|" + courseName;
                    kind = "OK";
                    return true;
                });
            }
            catch (Exception ex)
            {
                return new SelectOutcome { Success = false, Kind = "FAIL", Message = "选课失败：" + ex.Message };
            }

            return new SelectOutcome { Success = success, Kind = kind, Message = message };
        }

        /// <summary>候补补位：有空位时按先后自动补选并通知（事务内调用）。</summary>
        /// <summary>候补按规则顶上（同程序集内复用：退课、强制退课、免修自动退课）。</summary>
        internal static void PromoteWaitlist(MySqlConnection conn, MySqlTransaction tx, string offerId, string courseName)
        {
            var offer = SelectionRepository.LockOfferForPromote(conn, tx, offerId);
            if (offer == null) return;
            int enrolled = ValueHelper.I(offer["ENROLLED"]);
            int max = ValueHelper.I(offer["MAX_STUDENTS"]);

            while (enrolled < max)
            {
                var next = SelectionRepository.GetNextWaitlist(conn, tx, offerId);
                if (next == null) break;
                string studentNo = ValueHelper.S(next["STUDENT_NO"]);
                SelectionRepository.UpdateSelectionStatusOnly(conn, tx, ValueHelper.S(next["SELECT_ID"]), "已选");
                SelectionRepository.IncreaseSeat(conn, tx, offerId);
                SystemRepository.Notify(conn, tx, studentNo, "候补补选成功",
                    "您候补的课程《" + courseName + "》已有名额空出，系统已为您自动补选成功，请及时查看课表。", "选课");
                SystemRepository.Log(conn, tx, "候补补选", offerId,
                    "退课后自动补选：学号 " + studentNo + " 补选《" + courseName + "》");
                enrolled++;
            }
        }

        public static ServiceResult Drop(string studentNo, string offerId, string courseName, string status)
        {
            ServiceResult deny =
                AccessControl.Require("退课", AccessControl.Student, AccessControl.Admin) ??
                AccessControl.RequireSelf("退课", studentNo, AccessControl.Admin);
            if (deny != null) return deny;

            // 同上：退课窗口由服务层把关，不依赖页面的前置判断
            if (!SystemRepository.SelectionOpen())
                return ServiceResult.Fail("当前不在选课开放时间，不允许退课");

            try
            {
                DbClient.InTransaction((conn, tx) =>
                {
                    SelectionRepository.LockOfferById(conn, tx, offerId);

                    // status 只是界面上的快照，可能是过期数据（例如同一学生在两个窗口操作）。
                    // 是否释放名额必须按库里的真实状态判定，否则 ENROLLED 会与实际人数漂移。
                    var current = SelectionRepository.GetExistingSelection(conn, tx, studentNo, offerId);
                    if (current == null)
                        throw new InvalidOperationException("该课程没有您的选课记录，请刷新后重试。");
                    string realStatus = ValueHelper.S(current["STATUS"]);
                    if (realStatus != "已选" && realStatus != "候补")
                        throw new InvalidOperationException("该选课记录已是退课状态，无需重复退课。");

                    // 已录成绩的课不能退：成绩按 (学生, 开课) 存在成绩表里，退课只改选课状态，
                    // 成绩仍会出现在成绩单与学分统计里，形成“已退课但有成绩”的脏数据。
                    var scored = ScoreRepository.GetByOfferStudent(conn, tx, offerId, studentNo);
                    if (scored != null)
                        throw new InvalidOperationException("该课程已录入成绩（总评 " +
                            ValueHelper.S(scored["TOTAL_SCORE"]) + "），不能退课。\n如需更正成绩或退课，请联系教务处处理。");

                    int affected = SelectionRepository.SetStatusByStudentOffer(conn, tx, studentNo, offerId);
                    if (affected == 0)
                        throw new InvalidOperationException("该选课记录已被处理，请刷新后重试。");
                    if (realStatus == "已选") SelectionRepository.ReleaseSeat(conn, tx, offerId);
                    SystemRepository.Log(conn, tx, "退课", offerId, "退选课程 " + courseName + "（" + offerId + "）");
                    PromoteWaitlist(conn, tx, offerId, courseName);
                });
                return ServiceResult.Ok("退课成功！");
            }
            catch (Exception ex)
            {
                return ServiceResult.Fail("退课失败：" + ex.Message);
            }
        }

        public static ServiceResult ForceDrop(string selectId, string offerId, string studentNo,
            string courseName, string status)
        {
            // 强制退课是管理员权限：教务代学生退课，不受选课窗口限制
            ServiceResult deny = AccessControl.Require("强制退课", AccessControl.Admin);
            if (deny != null) return deny;

            string extra = "";
            try
            {
                DbClient.InTransaction((conn, tx) =>
                {
                    SelectionRepository.LockOfferById(conn, tx, offerId);

                    // 同上：以库里的真实状态为准，界面传入的 status 不作为名额计算的依据
                    var current = SelectionRepository.GetBySelectIdForUpdate(conn, tx, selectId);
                    if (current == null)
                        throw new InvalidOperationException("该选课记录不存在，请刷新后重试。");
                    string realStatus = ValueHelper.S(current["STATUS"]);
                    if (realStatus != "已选" && realStatus != "候补")
                        throw new InvalidOperationException("该选课记录已是退课状态，无需重复操作。");

                    // 管理员可以强退已录成绩的课（退学、转专业等必须能处理），
                    // 但成绩不会跟着消失，必须明确告知，免得以为退课就等于注销成绩。
                    var scored = ScoreRepository.GetByOfferStudent(conn, tx, offerId, studentNo);
                    if (scored != null)
                        extra = "；该课程已有成绩记录（总评 " + ValueHelper.S(scored["TOTAL_SCORE"]) +
                                "），退课后成绩仍保留在成绩单中";

                    int affected = SelectionRepository.UpdateStatusBySelectIdForce(conn, tx, selectId);
                    if (affected == 0)
                        throw new InvalidOperationException("该选课记录已被处理，请刷新后重试。");

                    if (realStatus == "已选")
                    {
                        SelectionRepository.ReleaseSeat(conn, tx, offerId);
                        var next = SelectionRepository.GetNextWaitlist(conn, tx, offerId);
                        if (next != null)
                        {
                            string nextId = ValueHelper.S(next["SELECT_ID"]);
                            string nextStudent = ValueHelper.S(next["STUDENT_NO"]);
                            SelectionRepository.UpdateSelectionStatusOnly(conn, tx, nextId, "已选");
                            SelectionRepository.IncreaseSeat(conn, tx, offerId);
                            SystemRepository.Notify(conn, tx, nextStudent, "候补选课成功",
                                "您候补的《" + courseName + "》已补选成功，请查看最新课表。", "选课");
                            extra += "；候补学生 " + nextStudent + " 已自动补选";
                        }
                    }
                    SystemRepository.Log(conn, tx, "强制退课", studentNo,
                        "学生 " + studentNo + " 退选《" + courseName + "》（" + offerId + "）" + extra);
                });
                return ServiceResult.Ok("强制退课成功" + extra);
            }
            catch (Exception ex)
            {
                return ServiceResult.Fail("强制退课失败：" + ex.Message);
            }
        }
    }
}
