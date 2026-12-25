using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>选课数据访问。事务内的行锁、名额占用、候补补位所需 SQL 全部集中于此。</summary>
    public sealed class SelectionRepository : RepositoryBase
    {
        // ---------------- 查询 ----------------
        public static List<Dictionary<string, object>> ListAll(string keyword)
        {
            string sql = @"SELECT x.STUDENT_NO, st.STUDENT_NAME, o.COURSE_ID, o.COURSE_NAME, o.TEACHER_NAME, o.CREDIT,
                                  x.STATUS, DATE_FORMAT(x.SELECT_TIME,'%Y-%m-%d %H:%i') AS SELECT_TIME,
                                  x.SELECT_ID, x.OFFER_ID
                           FROM student_selection x
                           JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                           JOIN student_info st ON x.STUDENT_NO=st.STUDENT_NO";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " WHERE (x.STUDENT_NO LIKE @k OR st.STUDENT_NAME LIKE @k OR o.COURSE_NAME LIKE @k OR o.TEACHER_NAME LIKE @k)";
                return Q(sql + " ORDER BY x.SELECT_TIME DESC", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY x.SELECT_TIME DESC");
        }

        public static List<Dictionary<string, object>> ListAvailable(string studentNo, string semester, string keyword)
        {
            string sql = @"
SELECT o.OFFER_ID, o.COURSE_ID, o.COURSE_NAME, o.TEACHER_NAME, o.CREDIT,
       o.MAX_STUDENTS, o.ENROLLED, (o.MAX_STUDENTS-o.ENROLLED) AS REMAIN,
       (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
               s.START_SECTION, '-', s.END_SECTION, '节') SEPARATOR ' / ')
          FROM course_schedule s WHERE s.OFFER_ID=o.OFFER_ID) AS TIME_INFO,
       (SELECT x.STATUS FROM student_selection x
         WHERE x.OFFER_ID=o.OFFER_ID AND x.STUDENT_NO=@s LIMIT 1) AS MY_STATUS
FROM course_offering o
WHERE o.STATUS='进行中' AND o.DELSTATUS='0' AND o.SEMESTER=@sem";
            var pars = new List<MySqlParameter> { P("@s", studentNo), P("@sem", semester) };
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (o.COURSE_NAME LIKE @k OR o.COURSE_ID LIKE @k OR o.TEACHER_NAME LIKE @k)";
                pars.Add(P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY o.COURSE_ID", pars.ToArray());
        }

        public static List<Dictionary<string, object>> ListMyActive(string studentNo)
            => Q(@"SELECT x.OFFER_ID, x.COURSE_ID, x.COURSE_NAME, o.TEACHER_NAME, o.CREDIT, x.STATUS,
                          (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
                                  s.START_SECTION, '-', s.END_SECTION, '节') SEPARATOR ' / ')
                             FROM course_schedule s WHERE s.OFFER_ID=x.OFFER_ID) AS TIME_INFO, x.SELECT_TIME
                   FROM student_selection x JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                   WHERE x.STUDENT_NO=@s AND x.STATUS IN ('已选','候补') ORDER BY x.SELECT_TIME DESC", P("@s", studentNo));

        public static List<Dictionary<string, object>> ListMyAll(string studentNo)
            => Q(@"SELECT x.COURSE_ID, x.COURSE_NAME, o.TEACHER_NAME, o.CREDIT, o.SEMESTER, x.STATUS, x.SELECT_TIME,
                          (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
                                  s.START_SECTION, '-', s.END_SECTION, '节') SEPARATOR ' / ')
                             FROM course_schedule s WHERE s.OFFER_ID=x.OFFER_ID) AS TIME_INFO
                   FROM student_selection x JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                   WHERE x.STUDENT_NO=@s ORDER BY x.SELECT_TIME DESC", P("@s", studentNo));

        public static List<Dictionary<string, object>> ListMyCourses(string studentNo, string keyword)
        {
            string sql = @"SELECT o.COURSE_ID, o.COURSE_NAME, cp.COURSE_TYPE, o.CREDIT, cp.TOTAL_HOURS,
                                  cp.THEORY_HOURS, cp.PRACTICE_HOURS, IFNULL(cp.TEXTBOOK,'') AS TEXTBOOK, o.TEACHER_NAME,
                                  (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
                                          s.START_SECTION, '-', s.END_SECTION, '节') SEPARATOR ' / ')
                                     FROM course_schedule s WHERE s.OFFER_ID=o.OFFER_ID) AS TIME_INFO
                           FROM student_selection x JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                           LEFT JOIN course_pool cp ON o.COURSE_ID=cp.COURSE_ID
                           WHERE x.STUDENT_NO=@s AND x.STATUS='已选'";
            var pars = new List<MySqlParameter> { P("@s", studentNo) };
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (o.COURSE_NAME LIKE @k OR o.TEACHER_NAME LIKE @k)";
                pars.Add(P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY o.COURSE_ID", pars.ToArray());
        }

        public static Dictionary<string, object> GetCourseDetail(string courseId)
            => Q1(@"SELECT cp.COURSE_ID, cp.COURSE_NAME, cp.COURSE_TYPE, cp.CREDIT, cp.TOTAL_HOURS,
                           cp.THEORY_HOURS, cp.PRACTICE_HOURS, cp.TEXTBOOK,
                           (SELECT GROUP_CONCAT(CONCAT(o.TEACHER_NAME,'（',o.SEMESTER,'）') SEPARATOR '；')
                              FROM course_offering o WHERE o.COURSE_ID=cp.COURSE_ID AND o.DELSTATUS='0') AS OFFER_INFO,
                           (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
                                   s.START_SECTION, '-', s.END_SECTION, '节，', s.WEEKS, '周，教室：',
                                   IFNULL(s.CLASSROOM,'待定')) SEPARATOR '\n')
                              FROM course_schedule s JOIN course_offering o2 ON s.OFFER_ID=o2.OFFER_ID
                             WHERE o2.COURSE_ID=cp.COURSE_ID) AS SCHEDULE_DETAIL
                    FROM course_pool cp WHERE cp.COURSE_ID=@c", P("@c", courseId));

        public static Dictionary<string, object> GetOfferDetail(string offerId)
            => Q1(@"SELECT o.*, (SELECT GROUP_CONCAT(CONCAT('周', ELT(s.WEEKDAY,'一','二','三','四','五','六','日'),
                            ' ', s.START_SECTION, '-', s.END_SECTION, '节（', s.WEEKS, '周） 教室：',
                            IFNULL(s.CLASSROOM, o.CLASS_LOCATION)) SEPARATOR '\n')
                        FROM course_schedule s WHERE s.OFFER_ID=o.OFFER_ID) AS SCHEDULE_DETAIL
                      FROM course_offering o WHERE o.OFFER_ID=@o", P("@o", offerId));

        // ---------------- 事务内原语 ----------------
        public static Dictionary<string, object> LockOffer(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, @"SELECT MAX_STUDENTS,ENROLLED,COURSE_NAME,COURSE_ID,TEACHER_ID,SEMESTER,STATUS
                          FROM course_offering WHERE OFFER_ID=@o AND DELSTATUS='0' FOR UPDATE", P("@o", offerId));

        public static List<Dictionary<string, object>> GetMySelectionsForConflict(MySqlConnection c, MySqlTransaction t, string studentNo)
            => Q(c, t, @"SELECT s.WEEKDAY,s.START_SECTION,s.END_SECTION,s.WEEKS,o.COURSE_NAME,o.TEACHER_NAME
                          FROM student_selection x JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                          JOIN course_schedule s ON s.OFFER_ID=o.OFFER_ID
                          WHERE x.STUDENT_NO=@s AND x.STATUS='已选' AND o.DELSTATUS='0'", P("@s", studentNo));

        public static Dictionary<string, object> GetExistingSelection(MySqlConnection c, MySqlTransaction t, string studentNo, string offerId)
            => Q1(c, t, "SELECT SELECT_ID,STATUS FROM student_selection WHERE STUDENT_NO=@s AND OFFER_ID=@o FOR UPDATE",
                P("@s", studentNo), P("@o", offerId));

        public static int TakeSeat(MySqlConnection c, MySqlTransaction t, string offerId)
            => Exec(c, t, "UPDATE course_offering SET ENROLLED=ENROLLED+1 WHERE OFFER_ID=@o AND ENROLLED<MAX_STUDENTS", P("@o", offerId));

        public static int ReleaseSeat(MySqlConnection c, MySqlTransaction t, string offerId)
            => Exec(c, t, "UPDATE course_offering SET ENROLLED=GREATEST(ENROLLED-1,0) WHERE OFFER_ID=@o", P("@o", offerId));

        public static int IncreaseSeat(MySqlConnection c, MySqlTransaction t, string offerId)
            => Exec(c, t, "UPDATE course_offering SET ENROLLED=ENROLLED+1 WHERE OFFER_ID=@o", P("@o", offerId));

        public static int InsertSelection(MySqlConnection c, MySqlTransaction t, string id, string studentNo,
            string offerId, string courseId, string courseName, string teacherId, string status)
            => Exec(c, t, @"INSERT INTO student_selection (SELECT_ID,STUDENT_NO,OFFER_ID,COURSE_ID,COURSE_NAME,TEACHER_ID,STATUS)
                             VALUES(@id,@s,@o,@cid,@cname,@tid,@status)",
                P("@id", id), P("@s", studentNo), P("@o", offerId), P("@cid", courseId),
                P("@cname", courseName), P("@tid", teacherId), P("@status", status));

        public static int UpdateSelectionStatus(MySqlConnection c, MySqlTransaction t, string selectId, string status)
            => Exec(c, t, "UPDATE student_selection SET STATUS=@st, SELECT_TIME=NOW() WHERE SELECT_ID=@id",
                P("@st", status), P("@id", selectId));

        public static int UpdateSelectionStatusOnly(MySqlConnection c, MySqlTransaction t, string selectId, string status)
            => Exec(c, t, "UPDATE student_selection SET STATUS=@st WHERE SELECT_ID=@id", P("@st", status), P("@id", selectId));

        public static Dictionary<string, object> GetNextWaitlist(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, @"SELECT SELECT_ID,STUDENT_NO FROM student_selection
                          WHERE OFFER_ID=@o AND STATUS='候补' ORDER BY SELECT_TIME ASC, SELECT_ID ASC LIMIT 1", P("@o", offerId));

        public static int CountWaitlist(MySqlConnection c, MySqlTransaction t, string offerId)
            => Count(c, t, "SELECT COUNT(*) FROM student_selection WHERE OFFER_ID=@o AND STATUS='候补'", P("@o", offerId));

        public static int SetStatusByStudentOffer(MySqlConnection c, MySqlTransaction t, string studentNo, string offerId)
            => Exec(c, t, "UPDATE student_selection SET STATUS='已退' WHERE STUDENT_NO=@s AND OFFER_ID=@o AND STATUS IN ('已选','候补')",
                P("@s", studentNo), P("@o", offerId));

        public static Dictionary<string, object> GetBySelectIdForUpdate(MySqlConnection c, MySqlTransaction t, string selectId)
            => Q1(c, t, "SELECT SELECT_ID,STUDENT_NO,OFFER_ID,STATUS FROM student_selection WHERE SELECT_ID=@id FOR UPDATE",
                P("@id", selectId));

        public static int UpdateStatusBySelectIdForce(MySqlConnection c, MySqlTransaction t, string selectId)
            => Exec(c, t, "UPDATE student_selection SET STATUS='已退' WHERE SELECT_ID=@id AND STATUS IN ('已选','候补')", P("@id", selectId));

        public static Dictionary<string, object> LockOfferById(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, "SELECT OFFER_ID FROM course_offering WHERE OFFER_ID=@o FOR UPDATE", P("@o", offerId));

        public static Dictionary<string, object> LockOfferForPromote(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, "SELECT MAX_STUDENTS,ENROLLED FROM course_offering WHERE OFFER_ID=@o FOR UPDATE", P("@o", offerId));

        public static bool IsSelected(string offerId, string studentNo)
            => Exists("SELECT COUNT(*) FROM student_selection WHERE OFFER_ID=@o AND STUDENT_NO=@s AND STATUS='已选'",
                P("@o", offerId), P("@s", studentNo));

        /// <summary>事务内判断：该生在该开课上是否有有效选课记录（已选或候补）。</summary>
        public static bool ExistsActive(MySqlConnection c, MySqlTransaction t, string studentNo, string offerId)
            => Count(c, t, @"SELECT COUNT(*) FROM student_selection
                             WHERE STUDENT_NO=@s AND OFFER_ID=@o AND STATUS IN ('已选','候补')",
                P("@s", studentNo), P("@o", offerId)) > 0;

        public static int CountActiveCourses(string studentNo)
            => Count("SELECT COUNT(DISTINCT OFFER_ID) FROM student_selection WHERE STUDENT_NO=@s AND STATUS='已选'", P("@s", studentNo));
    }
}
