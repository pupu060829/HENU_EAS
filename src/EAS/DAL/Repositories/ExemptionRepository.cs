using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>
    /// 免修数据访问。
    /// <para>免修没有分数，本质是“准予免修并授予学分”的行政事实，与“修读后取得的成绩”不是一回事，
    /// 因此单独建表而非混在 score_info 里：唯一键 (STUDENT_NO, COURSE_ID) 直接由数据库保证
    /// “同一课程只能免修一次”，也不受 OFFER_ID 为空时唯一约束失效的影响。</para>
    /// </summary>
    public sealed class ExemptionRepository : RepositoryBase
    {
        /// <summary>该生在该课程上是否已有免修记录。</summary>
        public static Dictionary<string, object> Get(MySqlConnection c, MySqlTransaction t,
            string studentNo, string courseId)
            => Q1(c, t, @"SELECT EXEMPT_ID,COURSE_ID,COURSE_NAME,OFFER_ID,CREDIT,EXEMPT_TIME
                          FROM exemption_info WHERE STUDENT_NO=@s AND COURSE_ID=@cid",
                P("@s", studentNo), P("@cid", courseId));

        public static Dictionary<string, object> Get(string studentNo, string courseId)
            => Q1(@"SELECT EXEMPT_ID,COURSE_ID,COURSE_NAME,OFFER_ID,CREDIT,EXEMPT_TIME
                   FROM exemption_info WHERE STUDENT_NO=@s AND COURSE_ID=@cid",
                P("@s", studentNo), P("@cid", courseId));

        /// <summary>登记一条免修（按课程记账，不绑定具体开课）。</summary>
        public static int Insert(MySqlConnection c, MySqlTransaction t, string id, string studentNo,
            string courseId, string courseName, string offerId, decimal credit,
            string appId, string approverId, string approverName, string note)
            => Exec(c, t, @"INSERT INTO exemption_info
                              (EXEMPT_ID,STUDENT_NO,COURSE_ID,COURSE_NAME,OFFER_ID,CREDIT,
                               APP_ID,APPROVER_ID,APPROVER_NAME,EXEMPT_TIME,NOTE)
                            VALUES(@id,@sno,@cid,@cname,@o,@cr,@app,@aid,@an,NOW(),@note)",
                P("@id", id), P("@sno", studentNo), P("@cid", courseId), P("@cname", courseName),
                P("@o", string.IsNullOrEmpty(offerId) ? null : offerId), P("@cr", credit),
                P("@app", string.IsNullOrEmpty(appId) ? null : appId),
                P("@aid", approverId), P("@an", approverName),
                P("@note", string.IsNullOrEmpty(note) ? null : note));

        /// <summary>某生的全部免修记录（成绩单与成绩表合并展示）。</summary>
        public static List<Dictionary<string, object>> ListByStudent(string studentNo)
            => Q(@"SELECT COURSE_ID, COURSE_NAME, CREDIT, EXEMPT_TIME
                   FROM exemption_info WHERE STUDENT_NO=@s ORDER BY EXEMPT_TIME DESC",
                P("@s", studentNo));

        /// <summary>该生是否已通过或有免修（免修等同于取得该课程学分）。</summary>
        public static bool HasExemption(string studentNo, string courseId)
            => Exists("SELECT COUNT(*) FROM exemption_info WHERE STUDENT_NO=@s AND COURSE_ID=@c",
                P("@s", studentNo), P("@c", courseId));

        /// <summary>按课程名统计免修记录数（与 ScoreRepository.CountPassedCourse 口径保持一致）。</summary>
        public static int CountByCourseName(string studentNo, string courseName)
            => Count("SELECT COUNT(*) FROM exemption_info WHERE STUDENT_NO=@s AND COURSE_NAME=@cn",
                P("@s", studentNo), P("@cn", courseName));
    }
}
