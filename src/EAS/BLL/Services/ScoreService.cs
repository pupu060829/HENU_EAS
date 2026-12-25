using System.Collections.Generic;
using EAS.BLL.Rules;
using EAS.DAL;
using EAS.DAL.Repositories;
using EAS.DAL.State;
using MySqlConnector;

namespace EAS.BLL.Services
{
    /// <summary>成绩业务服务：录入/锁定、统计发布、导出、学生查询。</summary>
    public static class ScoreService
    {
        public static List<Dictionary<string, object>> ListSummary() => ScoreRepository.ListSummary();

        public static List<Dictionary<string, object>> ListDetail(string offerId) => ScoreRepository.ListDetail(offerId);

        public static List<Dictionary<string, object>> ListForInput(string offerId) => ScoreRepository.ListForInput(offerId);

        public static List<Dictionary<string, object>> ListForExport(string offerId) => ScoreRepository.ListForExport(offerId);

        public static List<Dictionary<string, object>> ListMyScores(string studentNo)
        {
            AccessControl.ThrowIfNotSelf("查看本人成绩", studentNo, AccessControl.Admin);
            return ScoreRepository.ListMyScores(studentNo);
        }

        public static List<Dictionary<string, object>> ListMyOffers(string teacherId, bool activeOnly)
        {
            AccessControl.ThrowIfNotSelf("查看本人授课课程", teacherId, AccessControl.Admin);
            return CourseRepository.ListOffersByTeacher(teacherId, activeOnly);
        }

        public static Dictionary<string, object> GetOfferForScore(string id) => CourseRepository.GetOfferForScore(id);

        public static bool IsSelected(string offerId, string studentNo) => SelectionRepository.IsSelected(offerId, studentNo);

        /// <summary>录入或修改成绩。返回带提示的结果。</summary>
        public static ServiceResult SaveScore(string offerId, string studentNo, decimal daily, decimal mid,
            decimal last, string teacherId, string scoreIndex)
        {
            // 准入：录分只属于任课教师本人，管理员可代办。
            // teacherId 由界面传入，因此既要判角色，也要判“这个工号是不是当前登录人”。
            ServiceResult deny =
                AccessControl.Require("录入成绩", AccessControl.Teacher, AccessControl.Admin) ??
                AccessControl.RequireSelf("录入成绩", teacherId, AccessControl.Admin);
            if (deny != null) return deny;

            // 分项成绩的取值范围是业务规则，不能只靠界面输入框把关：
            // 服务层不拦截时，150 分会被照算成总评并写进库（CalcGpa 还会把它截断到 5.0），数据就脏了。
            if (daily < 0m || daily > 100m || mid < 0m || mid > 100m || last < 0m || last > 100m)
                return ServiceResult.Fail("各项成绩必须在 0-100 之间（当前：平时 " + daily +
                                          "，期中 " + mid + "，期末 " + last + "）。");

            var offer = CourseRepository.GetOfferForScore(offerId);
            if (offer == null) return ServiceResult.Fail("开课记录不存在或已删除");
            if (ValueHelper.S(offer["TEACHER_ID"]) != teacherId) return ServiceResult.Fail("只能为本人授课的开课录入成绩。");
            if (ValueHelper.S(offer["STATUS"]) != "进行中")
                return ServiceResult.Fail("该开课当前状态为【" + ValueHelper.S(offer["STATUS"]) + "】，只有“进行中”的课程可以录入成绩。");

            decimal total = AcademicRules.CalcTotal(daily, mid, last);
            decimal gpa = AcademicRules.CalcGpa(total);
            bool passed = total >= 60m;
            decimal credit = passed ? ValueHelper.Dec(offer["CREDIT"]) : 0m;
            string courseId = ValueHelper.S(offer["COURSE_ID"]);
            string courseName = ValueHelper.S(offer["COURSE_NAME"]);

            if (string.IsNullOrEmpty(scoreIndex))
            {
                if (!SelectionRepository.IsSelected(offerId, studentNo))
                    return ServiceResult.Fail("该学生未选修本开课，不能录入成绩。");

                // 业务上的唯一身份是 (开课, 学生)，不是界面传进来的 scoreIndex。
                // 页面持有的是打开时的快照：学生换了窗口、或两位教师同时录同一个班，
                // scoreIndex 为空并不代表库里没有记录，直接 Insert 就会写出第二条成绩，
                // 之后 ListMyScores / 统计 / 学分累计全部按两条重复计算。
                var existing = ScoreRepository.GetByOfferStudent(offerId, studentNo);
                if (existing != null)
                {
                    string existId = ValueHelper.S(existing["SCORE_INDEX"]);
                    int retry = ScoreRepository.Update(existId, daily, mid, last, total, gpa, credit, passed, teacherId);
                    if (retry == 0)
                        return ServiceResult.Fail("该学生在本开课已有成绩，且已锁定或已由教务处发布，不能重复录入。\n如需更正请联系教务处。");
                }
                else
                {
                    try
                    {
                        ScoreRepository.Insert(AppState.NewLongId(), studentNo, offerId, courseId, courseName,
                            daily, mid, last, total, credit, gpa, passed, teacherId);
                    }
                    catch (MySqlException ex) when (ex.Number == 1062)
                    {
                        // 唯一键兜底：并发写入时后到者必然撞键，给出可读提示而不是抛出原始异常
                        return ServiceResult.Fail("该学生在本开课的成绩刚刚已被录入（可能是另一窗口），请刷新后重试。");
                    }
                }
            }
            else
            {
                int affected = ScoreRepository.Update(scoreIndex, daily, mid, last, total, gpa, credit, passed, teacherId);
                if (affected == 0)
                    return ServiceResult.Fail("保存失败：该成绩已被提交锁定、已被教务处发布，或不属于本人录入，不能修改。\n如需更正请联系教务处。");
            }

            SystemRepository.Log("成绩录入", studentNo, "《" + courseName + "》学生 " + studentNo +
                " 平时" + daily + " 期中" + mid + " 期末" + last + "，总评" + total + "，绩点" + gpa +
                (passed ? "（及格）" : "（不及格）"));
            return ServiceResult.Ok("成绩已保存：总评 " + total + "，绩点 " + gpa + (passed ? "（及格）" : "（不及格）"));
        }

        public static ServiceResult LockScores(string offerId, string teacherId)
        {
            ServiceResult deny =
                AccessControl.Require("提交成绩锁定", AccessControl.Teacher, AccessControl.Admin) ??
                AccessControl.RequireSelf("提交成绩锁定", teacherId, AccessControl.Admin);
            if (deny != null) return deny;

            int pending = ScoreRepository.CountPendingLock(offerId, teacherId);
            if (pending == 0) return ServiceResult.Fail("该开课没有待锁定的成绩");

            int n = ScoreRepository.LockScores(offerId, teacherId);
            if (n == 0) return ServiceResult.Fail("这些成绩已被锁定或已由教务处发布，无需重复提交。");
            SystemRepository.Log("成绩提交锁定", offerId, "开课 " + offerId + " 锁定 " + n + " 条成绩");
            return ServiceResult.Ok("已锁定 " + n + " 条成绩。\n锁定后如需修改，请联系教务处。");
        }

        public static int CountUnlocked(string offerId) => ScoreRepository.CountUnlocked(offerId);

        /// <summary>当前教师在该开课下待锁定的成绩条数（供提交前确认提示）。</summary>
        public static int CountMyPendingLock(string offerId, string teacherId)
            => ScoreRepository.CountPendingLock(offerId, teacherId);

        public static ServiceResult Publish(string offerId, string courseName)
        {
            // 发布 / 撤销发布是教务权限：教师无权自行把成绩放给学生看
            ServiceResult deny = AccessControl.Require("发布成绩", AccessControl.Admin);
            if (deny != null) return deny;

            int published = 0;
            int notified = 0;
            DbClient.InTransaction((conn, tx) =>
            {
                var students = ScoreRepository.ListUnpublishedStudents(conn, tx, offerId);
                published = ScoreRepository.Publish(conn, tx, offerId);
                if (published == 0) return;
                foreach (var s in students)
                {
                    SystemRepository.Notify(conn, tx, ValueHelper.S(s["STUDENT_NO"]), "成绩已发布",
                        "《" + courseName + "》成绩已发布，请登录系统查看。", "成绩");
                    notified++;
                }
                SystemRepository.Log(conn, tx, "发布成绩", offerId,
                    "课程《" + courseName + "》（" + offerId + "）发布成绩 " + published + " 条，通知 " + notified + " 名学生");
            });
            if (published == 0)
                return ServiceResult.Ok("《" + courseName + "》的成绩已全部发布，无需重复发布。", "已发布");
            return ServiceResult.Ok("成绩已发布，共 " + published + " 条记录，已通知 " + notified + " 名学生。");
        }

        public static ServiceResult Revoke(string offerId, string courseName)
        {
            ServiceResult deny = AccessControl.Require("撤销成绩发布", AccessControl.Admin);
            if (deny != null) return deny;

            int n = ScoreRepository.Revoke(offerId);
            SystemRepository.Log("撤销发布", offerId, "课程《" + courseName + "》（" + offerId + "）撤销发布 " + n + " 条成绩");
            return ServiceResult.Ok(n == 0 ? "该开课没有已发布的成绩。" : "已撤销发布，共 " + n + " 条记录");
        }
    }
}
