using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>课程库与开课数据访问。</summary>
    public sealed class CourseRepository : RepositoryBase
    {
        // ---------------- 课程库 ----------------
        public static List<Dictionary<string, object>> ListPool(string keyword)
        {
            string sql = @"SELECT COURSE_ID, COURSE_NAME, COURSE_TYPE, CREDIT, TOTAL_HOURS, THEORY_HOURS, PRACTICE_HOURS, TEXTBOOK
                           FROM course_pool WHERE DELSTATUS='0'";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (COURSE_ID LIKE @k OR COURSE_NAME LIKE @k OR TEXTBOOK LIKE @k)";
                return Q(sql + " ORDER BY COURSE_ID", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY COURSE_ID");
        }

        public static List<Dictionary<string, object>> ListPoolOptions()
            => Q("SELECT COURSE_ID,COURSE_NAME FROM course_pool WHERE DELSTATUS='0' ORDER BY COURSE_ID");

        public static Dictionary<string, object> GetPoolById(string id)
            => Q1("SELECT * FROM course_pool WHERE COURSE_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetPoolBrief(string id)
            => Q1("SELECT COURSE_NAME,CREDIT FROM course_pool WHERE COURSE_ID=@id", P("@id", id));

        public static int CountPoolById(string id)
            => Count("SELECT COUNT(*) FROM course_pool WHERE COURSE_ID=@id", P("@id", id));

        public static int CountPoolRefs(string id)
            => Count("SELECT COUNT(*) FROM course_offering WHERE COURSE_ID=@id", P("@id", id));

        public static void InsertPool(string id, string name, string type, decimal credit,
            int total, int theory, int practice, string textbook)
        {
            Exec(@"INSERT INTO course_pool
                    (COURSE_ID,COURSE_NAME,COURSE_TYPE,CREDIT,TOTAL_HOURS,THEORY_HOURS,PRACTICE_HOURS,TEXTBOOK,DELSTATUS)
                    VALUES(@id,@name,@type,@credit,@total,@theory,@practice,@textbook,'0')",
                P("@id", id), P("@name", name), P("@type", type), P("@credit", credit), P("@total", total),
                P("@theory", theory), P("@practice", practice), P("@textbook", textbook));
        }

        public static int UpdatePool(string id, string name, string type, decimal credit,
            int total, int theory, int practice, string textbook)
        {
            return Exec(@"UPDATE course_pool SET COURSE_NAME=@name,COURSE_TYPE=@type,CREDIT=@credit,TOTAL_HOURS=@total,
                                 THEORY_HOURS=@theory,PRACTICE_HOURS=@practice,TEXTBOOK=@textbook WHERE COURSE_ID=@id",
                P("@name", name), P("@type", type), P("@credit", credit), P("@total", total),
                P("@theory", theory), P("@practice", practice), P("@textbook", textbook), P("@id", id));
        }

        public static int LogicalDeletePool(string id)
            => Exec("UPDATE course_pool SET DELSTATUS='1' WHERE COURSE_ID=@id", P("@id", id));

        // ---------------- 开课 ----------------
        public static List<Dictionary<string, object>> ListOffers()
        {
            return Q(@"SELECT o.OFFER_ID, o.COURSE_ID, o.COURSE_NAME, o.SEMESTER, o.TEACHER_NAME, o.CREDIT,
                              o.MAX_STUDENTS, o.ENROLLED, o.CLASS_LOCATION, o.STATUS
                       FROM course_offering o WHERE o.DELSTATUS='0'
                       ORDER BY o.SEMESTER DESC, o.COURSE_ID");
        }

        public static List<Dictionary<string, object>> ListActiveOffers()
            => Q(@"SELECT OFFER_ID,COURSE_NAME,TEACHER_NAME,CLASS_LOCATION
                   FROM course_offering WHERE STATUS='进行中' AND DELSTATUS='0' ORDER BY COURSE_ID");

        public static List<Dictionary<string, object>> ListOffersForExam(string extraOfferId)
            => Q(@"SELECT OFFER_ID,COURSE_ID,COURSE_NAME,TEACHER_NAME FROM course_offering
                   WHERE DELSTATUS='0' AND (STATUS='进行中' OR OFFER_ID=@o) ORDER BY COURSE_ID",
                P("@o", extraOfferId ?? ""));

        public static List<Dictionary<string, object>> ListOffersByTeacher(string teacherId, bool activeOnly)
        {
            string where = activeOnly
                ? "TEACHER_ID=@t AND DELSTATUS='0' AND STATUS='进行中'"
                : "TEACHER_ID=@t AND DELSTATUS='0'";
            return Q($"SELECT OFFER_ID, COURSE_NAME, SEMESTER FROM course_offering WHERE {where} ORDER BY SEMESTER DESC, COURSE_ID",
                P("@t", teacherId));
        }

        public static List<Dictionary<string, object>> ListOffersByTeacherFull(string teacherId)
            => Q(@"SELECT OFFER_ID, COURSE_ID, COURSE_NAME, SEMESTER FROM course_offering
                   WHERE TEACHER_ID=@t AND DELSTATUS='0' ORDER BY SEMESTER DESC, COURSE_ID", P("@t", teacherId));

        public static Dictionary<string, object> GetOffer(string id)
            => Q1("SELECT * FROM course_offering WHERE OFFER_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetOfferForSchedule(string id)
            => Q1("SELECT COURSE_NAME,CLASS_LOCATION FROM course_offering WHERE OFFER_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetOfferSemester(string id)
            => Q1("SELECT SEMESTER FROM course_offering WHERE OFFER_ID=@o", P("@o", id));

        public static Dictionary<string, object> GetOfferForScore(string id)
            => Q1(@"SELECT COURSE_ID, COURSE_NAME, CREDIT, SEMESTER, STATUS, TEACHER_ID
                    FROM course_offering WHERE OFFER_ID=@o AND DELSTATUS='0'", P("@o", id));

        public static List<Dictionary<string, object>> GetOfferIdsWithoutSchedule()
            => Q(@"SELECT o.OFFER_ID,o.COURSE_NAME,o.TEACHER_NAME,o.CLASS_LOCATION
                   FROM course_offering o WHERE o.STATUS='进行中' AND o.DELSTATUS='0'
                     AND NOT EXISTS (SELECT 1 FROM course_schedule s WHERE s.OFFER_ID=o.OFFER_ID)
                   ORDER BY o.COURSE_ID");

        public static int CountOfferDuplicate(string courseId, string semester)
            => Count("SELECT COUNT(*) FROM course_offering WHERE COURSE_ID=@c AND SEMESTER=@s AND DELSTATUS='0'",
                P("@c", courseId), P("@s", semester));

        public static void InsertOffer(string id, string courseId, string courseName, string semester,
            string teacherId, string teacherName, int max, decimal credit, string room, string status)
        {
            Exec(@"INSERT INTO course_offering
                    (OFFER_ID,COURSE_ID,COURSE_NAME,SEMESTER,TEACHER_ID,TEACHER_NAME,MAX_STUDENTS,ENROLLED,
                     CREDIT,CLASS_LOCATION,STATUS,DELSTATUS)
                    VALUES(@id,@cid,@cname,@sem,@tid,@tname,@max,0,@credit,@room,@status,'0')",
                P("@id", id), P("@cid", courseId), P("@cname", courseName), P("@sem", semester),
                P("@tid", string.IsNullOrEmpty(teacherId) ? null : teacherId),
                P("@tname", string.IsNullOrEmpty(teacherName) ? null : teacherName),
                P("@max", max), P("@credit", credit), P("@room", room), P("@status", status));
        }

        public static int UpdateOffer(string id, string teacherId, string teacherName, int max, string room)
            => Exec(@"UPDATE course_offering SET TEACHER_ID=@tid,TEACHER_NAME=@tname,MAX_STUDENTS=@max,CLASS_LOCATION=@room
                      WHERE OFFER_ID=@id",
                P("@tid", string.IsNullOrEmpty(teacherId) ? null : teacherId),
                P("@tname", string.IsNullOrEmpty(teacherName) ? null : teacherName),
                P("@max", max), P("@room", room), P("@id", id));

        public static int TransitionStatus(string id, string from, string to)
            => Exec("UPDATE course_offering SET STATUS=@to WHERE OFFER_ID=@id AND STATUS=@from",
                P("@to", to), P("@id", id), P("@from", from));

        public static int LogicalDeleteOffer(string id)
            => Exec("UPDATE course_offering SET DELSTATUS='1' WHERE OFFER_ID=@id", P("@id", id));

        public static int CountSchedules(string offerId)
            => Count("SELECT COUNT(*) FROM course_schedule WHERE OFFER_ID=@id", P("@id", offerId));

        public static int CountSelections(string offerId)
            => Count("SELECT COUNT(*) FROM student_selection WHERE OFFER_ID=@id", P("@id", offerId));
    }
}
