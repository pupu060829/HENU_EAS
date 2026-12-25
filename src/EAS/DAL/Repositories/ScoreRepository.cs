using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>成绩数据访问。</summary>
    public sealed class ScoreRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListSummary()
            => Q(@"SELECT o.OFFER_ID, o.COURSE_NAME, o.TEACHER_NAME, o.SEMESTER,
                          COUNT(s.SCORE_INDEX) AS SCORE_COUNT,
                          ROUND(AVG(s.TOTAL_SCORE),1) AS AVG_SCORE,
                          MAX(s.TOTAL_SCORE) AS MAX_SCORE, MIN(s.TOTAL_SCORE) AS MIN_SCORE,
                          CASE WHEN COUNT(s.TOTAL_SCORE)=0 THEN 0
                               ELSE ROUND(SUM(CASE WHEN s.IS_PASSED=1 THEN 1 ELSE 0 END)*100/COUNT(s.TOTAL_SCORE),1) END AS PASS_RATE,
                          SUM(CASE WHEN s.IS_PUBLISHED=1 THEN 1 ELSE 0 END) AS PUBLISHED_COUNT,
                          SUM(CASE WHEN s.IS_PUBLISHED=0 THEN 1 ELSE 0 END) AS UNPUBLISHED_COUNT
                   FROM course_offering o LEFT JOIN score_info s ON s.OFFER_ID=o.OFFER_ID
                   WHERE o.DELSTATUS='0'
                   GROUP BY o.OFFER_ID, o.COURSE_NAME, o.TEACHER_NAME, o.SEMESTER
                   ORDER BY o.SEMESTER DESC, o.COURSE_NAME");

        public static List<Dictionary<string, object>> ListDetail(string offerId)
            => Q(@"SELECT s.STUDENT_NO, st.STUDENT_NAME, s.TOTAL_SCORE, s.GPA_POINT, s.IS_PASSED, s.IS_PUBLISHED
                   FROM score_info s LEFT JOIN student_info st ON s.STUDENT_NO=st.STUDENT_NO
                   WHERE s.OFFER_ID=@o ORDER BY s.STUDENT_NO", P("@o", offerId));

        public static List<Dictionary<string, object>> ListForInput(string offerId)
            => Q(@"SELECT x.STUDENT_NO, st.STUDENT_NAME,
                          sc.DAILY_SCORE, sc.MID_SCORE, sc.LAST_SCORE, sc.TOTAL_SCORE, sc.GPA_POINT,
                          CASE WHEN sc.IS_PASSED=1 THEN '是' WHEN sc.IS_PASSED=0 THEN '否' ELSE '' END AS IS_PASSED,
                          CASE WHEN IFNULL(sc.IS_PUBLISHED,0)=1 THEN '是' ELSE '否' END AS IS_PUBLISHED,
                          CASE WHEN IFNULL(sc.IS_LOCKED,0)=1 THEN '是' ELSE '否' END AS IS_LOCKED,
                          sc.SCORE_INDEX
                   FROM student_selection x JOIN student_info st ON st.STUDENT_NO=x.STUDENT_NO
                   LEFT JOIN score_info sc ON sc.OFFER_ID=x.OFFER_ID AND sc.STUDENT_NO=x.STUDENT_NO
                   WHERE x.OFFER_ID=@o AND x.STATUS='已选' ORDER BY x.STUDENT_NO", P("@o", offerId));

        public static List<Dictionary<string, object>> ListForExport(string offerId)
            => Q(@"SELECT x.STUDENT_NO, st.STUDENT_NAME,
                          sc.DAILY_SCORE, sc.MID_SCORE, sc.LAST_SCORE, sc.TOTAL_SCORE, sc.GPA_POINT,
                          CASE WHEN sc.IS_PASSED=1 THEN '是' WHEN sc.IS_PASSED=0 THEN '否' ELSE '' END AS IS_PASSED,
                          CASE WHEN IFNULL(sc.IS_PUBLISHED,0)=1 THEN '是' ELSE '否' END AS IS_PUBLISHED
                   FROM student_selection x JOIN student_info st ON st.STUDENT_NO=x.STUDENT_NO
                   LEFT JOIN score_info sc ON sc.OFFER_ID=x.OFFER_ID AND sc.STUDENT_NO=x.STUDENT_NO
                   WHERE x.OFFER_ID=@o AND x.STATUS='已选' ORDER BY x.STUDENT_NO", P("@o", offerId));

        /// <summary>
        /// 学生成绩单 = 已发布成绩 ∪ 免修记录。
        /// <para>免修已从 score_info 独立成表，成绩单必须合并两者，否则免修取得的学分在界面上凭空消失。
        /// IS_EXEMPT 标记来源，供统计区分“有分数的课”与“无分数的免修”。</para>
        /// </summary>
        public static List<Dictionary<string, object>> ListMyScores(string studentNo)
            => Q(@"SELECT * FROM (
                     SELECT s.COURSE_ID, s.COURSE_NAME,
                            IFNULL(o.CREDIT, s.CREDIT_SCORE) AS CREDIT,
                            s.DAILY_SCORE, s.MID_SCORE, s.LAST_SCORE, s.TOTAL_SCORE, s.GPA_POINT,
                            CASE WHEN s.IS_PASSED=1 THEN '通过'
                                 WHEN s.IS_PASSED=0 THEN '未通过'
                                 ELSE '-' END AS IS_PASSED,
                            s.INPUT_TIME, 0 AS IS_EXEMPT
                     FROM score_info s LEFT JOIN course_offering o ON s.OFFER_ID=o.OFFER_ID
                     WHERE s.STUDENT_NO=@s AND s.IS_PUBLISHED=1
                     UNION ALL
                     SELECT e.COURSE_ID, e.COURSE_NAME, e.CREDIT,
                            NULL AS DAILY_SCORE, NULL AS MID_SCORE, NULL AS LAST_SCORE,
                            NULL AS TOTAL_SCORE, NULL AS GPA_POINT,
                            '通过（免修）' AS IS_PASSED,
                            e.EXEMPT_TIME AS INPUT_TIME, 1 AS IS_EXEMPT
                     FROM exemption_info e WHERE e.STUDENT_NO=@s
                   ) t ORDER BY INPUT_TIME DESC, COURSE_ID", P("@s", studentNo));

        public static int CountUnlocked(string offerId)
            => Count("SELECT COUNT(*) FROM score_info WHERE OFFER_ID=@o AND IFNULL(IS_LOCKED,0)=0", P("@o", offerId));

        public static int CountPassedCourse(string studentNo, string courseName)
            => Count(@"SELECT COUNT(*) FROM score_info
                       WHERE STUDENT_NO=@s AND COURSE_NAME=@cn AND IFNULL(IS_PASSED,0)=1",
                P("@s", studentNo), P("@cn", courseName));

        public static List<Dictionary<string, object>> ListFailedCourses(string studentNo)
            => Q(@"SELECT OFFER_ID, COURSE_ID, COURSE_NAME FROM score_info
                   WHERE STUDENT_NO=@s AND IS_PASSED=0 GROUP BY OFFER_ID, COURSE_ID, COURSE_NAME ORDER BY COURSE_ID",
                P("@s", studentNo));

        /// <summary>
        /// 可申请缓考的课程：本人已选、该开课已排正式考试，且本人尚未生成缓考安排。
        /// <para>排除已缓考的课是体验要求：放进下拉框再在提交时被拒，等于让学生白填一次。</para>
        /// </summary>
        public static List<Dictionary<string, object>> ListCoursesWithExam(string studentNo)
            => Q(@"SELECT o.OFFER_ID, o.COURSE_ID, o.COURSE_NAME,
                          GROUP_CONCAT(CONCAT(e.EXAM_TYPE,' ', DATE_FORMAT(e.EXAM_DATE,'%Y-%m-%d'),
                                      ' ', TIME_FORMAT(e.START_TIME,'%H:%i')) SEPARATOR '；') AS EXAM_INFO
                   FROM student_selection x JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID
                   JOIN exam_arrangement e ON e.OFFER_ID=x.OFFER_ID
                        AND (e.STUDENT_NO IS NULL OR e.STUDENT_NO=@s)
                   WHERE x.STUDENT_NO=@s AND x.STATUS='已选'
                     AND NOT EXISTS(SELECT 1 FROM exam_arrangement d
                                     WHERE d.OFFER_ID=x.OFFER_ID AND d.STUDENT_NO=@s
                                       AND d.EXAM_TYPE='缓考')
                   GROUP BY o.OFFER_ID, o.COURSE_ID, o.COURSE_NAME ORDER BY o.COURSE_ID", P("@s", studentNo));

        /// <summary>该生在该课程上是否有不及格成绩（重申请的准入条件）。</summary>
        public static bool HasFailedCourse(string studentNo, string courseId)
            => Count(@"SELECT COUNT(*) FROM score_info
                       WHERE STUDENT_NO=@s AND COURSE_ID=@c AND IFNULL(IS_PASSED,0)=0",
                P("@s", studentNo), P("@c", courseId)) > 0;

        public static int Insert(string id, string studentNo, string offerId, string courseId, string courseName,
            decimal daily, decimal mid, decimal last, decimal total, decimal credit, decimal gpa,
            bool passed, string inputBy)
        {
            return Exec(@"INSERT INTO score_info (SCORE_INDEX,STUDENT_NO,OFFER_ID,COURSE_ID,COURSE_NAME,
                                  DAILY_SCORE,MID_SCORE,LAST_SCORE,TOTAL_SCORE,CREDIT_SCORE,GPA_POINT,
                                  IS_PASSED,INPUT_BY,INPUT_TIME,IS_PUBLISHED,IS_LOCKED)
                          VALUES(@id,@sno,@o,@cid,@cname,@d,@m,@l,@total,@cr,@gpa,@pass,@by,NOW(),0,0)",
                P("@id", id), P("@sno", studentNo), P("@o", offerId), P("@cid", courseId), P("@cname", courseName),
                P("@d", daily), P("@m", mid), P("@l", last), P("@total", total), P("@cr", credit),
                P("@gpa", gpa), P("@pass", passed ? 1 : 0), P("@by", inputBy));
        }

        public static int Update(string id, decimal daily, decimal mid, decimal last, decimal total,
            decimal gpa, decimal credit, bool passed, string inputBy)
        {
            return Exec(@"UPDATE score_info SET DAILY_SCORE=@d, MID_SCORE=@m, LAST_SCORE=@l,
                                 TOTAL_SCORE=@total, GPA_POINT=@gpa, CREDIT_SCORE=@cr,
                                 IS_PASSED=@pass, INPUT_BY=@by, INPUT_TIME=NOW()
                          WHERE SCORE_INDEX=@id AND IFNULL(IS_LOCKED,0)=0 AND IFNULL(IS_PUBLISHED,0)=0 AND INPUT_BY=@by",
                P("@d", daily), P("@m", mid), P("@l", last), P("@total", total), P("@gpa", gpa),
                P("@cr", credit), P("@pass", passed ? 1 : 0), P("@by", inputBy), P("@id", id));
        }

        /// <summary>
        /// 按“开课 + 学生”取唯一一条成绩。
        /// <para>学期成绩的业务身份就是这条组合，而不是随机生成的 SCORE_INDEX；
        /// 重复录入必须在这里被识别出来，而不是靠界面上一手交的 scoreIndex 是否为空来判断。</para>
        /// </summary>
        public static Dictionary<string, object> GetByOfferStudent(string offerId, string studentNo)
            => Q1(@"SELECT SCORE_INDEX, DAILY_SCORE, MID_SCORE, LAST_SCORE, TOTAL_SCORE,
                          IS_LOCKED, IS_PUBLISHED, INPUT_BY
                   FROM score_info WHERE OFFER_ID=@o AND STUDENT_NO=@s
                   ORDER BY INPUT_TIME DESC LIMIT 1",
                P("@o", offerId), P("@s", studentNo));

        /// <summary>事务内判断该生在该开课上是否已录成绩（退课前置校验）。</summary>
        public static Dictionary<string, object> GetByOfferStudent(MySqlConnection c, MySqlTransaction t,
            string offerId, string studentNo)
            => Q1(c, t, @"SELECT SCORE_INDEX, TOTAL_SCORE, IS_LOCKED, IS_PUBLISHED
                          FROM score_info WHERE OFFER_ID=@o AND STUDENT_NO=@s LIMIT 1",
                P("@o", offerId), P("@s", studentNo));

        public static int CountPendingLock(string offerId, string teacherId)            => Count("SELECT COUNT(*) FROM score_info WHERE OFFER_ID=@o AND INPUT_BY=@t AND IFNULL(IS_LOCKED,0)=0",
                P("@o", offerId), P("@t", teacherId));

        public static int LockScores(string offerId, string teacherId)
            => Exec("UPDATE score_info SET IS_LOCKED=1 WHERE OFFER_ID=@o AND INPUT_BY=@t AND IFNULL(IS_LOCKED,0)=0 AND IFNULL(IS_PUBLISHED,0)=0",
                P("@o", offerId), P("@t", teacherId));

        public static List<Dictionary<string, object>> ListUnpublishedStudents(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q(c, t, "SELECT DISTINCT STUDENT_NO FROM score_info WHERE OFFER_ID=@o AND IFNULL(IS_PUBLISHED,0)=0", P("@o", offerId));

        public static int Publish(MySqlConnection c, MySqlTransaction t, string offerId)
            => Exec(c, t, "UPDATE score_info SET IS_PUBLISHED=1 WHERE OFFER_ID=@o AND IFNULL(IS_PUBLISHED,0)=0", P("@o", offerId));

        public static int Revoke(string offerId)
            => Exec("UPDATE score_info SET IS_PUBLISHED=0 WHERE OFFER_ID=@o AND IFNULL(IS_PUBLISHED,0)=1", P("@o", offerId));

        // ---------------- 免修联动（事务内）----------------
        /// <summary>该生在该课程上是否已有成绩记录（含历史学期）。</summary>
        public static Dictionary<string, object> GetByStudentCourse(MySqlConnection c, MySqlTransaction t,
            string studentNo, string courseId)
            => Q1(c, t, @"SELECT SCORE_INDEX,OFFER_ID,TOTAL_SCORE,CREDIT_SCORE,IS_PASSED
                          FROM score_info WHERE STUDENT_NO=@s AND COURSE_ID=@cid
                          ORDER BY INPUT_TIME DESC LIMIT 1",
                P("@s", studentNo), P("@cid", courseId));

    }
}
