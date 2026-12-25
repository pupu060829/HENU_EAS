using System;
using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>考试安排数据访问。</summary>
    public sealed class ExamRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListAll()
            => Q(@"SELECT EXAM_ID, COURSE_NAME, EXAM_TYPE,
                          IFNULL(STUDENT_NO,'') AS STUDENT_NO,
                          DATE_FORMAT(EXAM_DATE,'%Y-%m-%d') AS EXAM_DATE,
                          TIME_FORMAT(START_TIME,'%H:%i') AS START_TIME,
                          TIME_FORMAT(END_TIME,'%H:%i') AS END_TIME,
                          CLASSROOM, INVIGILATOR_NAME, STATUS
                   FROM exam_arrangement ORDER BY EXAM_DATE, START_TIME");

        public static Dictionary<string, object> Get(string id)
            => Q1("SELECT * FROM exam_arrangement WHERE EXAM_ID=@id", P("@id", id));

        /// <summary>该开课是否已安排正式考试（缓考记录不算），用于判断“能不能缓考”。</summary>
        public static bool HasExam(string offerId)
            => Count(@"SELECT COUNT(*) FROM exam_arrangement
                       WHERE OFFER_ID=@o AND EXAM_TYPE<>'缓考'", P("@o", offerId)) > 0;

        public static List<Dictionary<string, object>> ListByDate(string date)
            => Q("SELECT * FROM exam_arrangement WHERE EXAM_DATE=@d", P("@d", date));

        /// <summary>该生在该开课上是否已有缓考安排（按人判重，提交申请与审批各用一次）。</summary>
        public static bool HasDefer(string offerId, string studentNo)
            => Count(@"SELECT COUNT(*) FROM exam_arrangement
                       WHERE OFFER_ID=@o AND STUDENT_NO=@s AND EXAM_TYPE='缓考'",
                P("@o", offerId), P("@s", studentNo)) > 0;

        /// <summary>
        /// 学生本人的考试：整课统一安排的考试（STUDENT_NO 为空）+ 本人被批准的个人考试（缓考/补考）。
        /// <para>必须带 STUDENT_NO 条件，否则同课其他学生的缓考记录会出现在每个选了这门课的学生课表里。</para>
        /// <para>缓考通过后原期末考试仍然存在（整课记录不能按人删），必须回填“已缓考”说明，
        /// 否则学生会看到同一门课两条考试、且不知道该去考哪一场。</para>
        /// </summary>
        public static List<Dictionary<string, object>> ListMyExams(string studentNo)
            => Q(@"SELECT e.EXAM_TYPE, e.COURSE_NAME, e.STUDENT_NO,
                          DATE_FORMAT(e.EXAM_DATE,'%Y-%m-%d') AS EXAM_DATE,
                          DATE_FORMAT(e.START_TIME,'%H:%i') AS START_TIME,
                          DATE_FORMAT(e.END_TIME,'%H:%i') AS END_TIME,
                          e.CLASSROOM, e.INVIGILATOR_NAME, e.STATUS,
                          CASE
                            WHEN e.EXAM_TYPE='缓考' AND IFNULL(e.CLASSROOM,'')=''
                                 THEN '个人缓考，考场待教务处安排'
                            WHEN e.EXAM_TYPE='缓考' THEN '个人缓考，按本场参加'
                            WHEN EXISTS(SELECT 1 FROM exam_arrangement d
                                         WHERE d.OFFER_ID=e.OFFER_ID AND d.STUDENT_NO=@s
                                           AND d.EXAM_TYPE='缓考')
                                 THEN '已缓考，改按本人的缓考安排参加'
                            ELSE ''
                          END AS EXAM_NOTE
                   FROM exam_arrangement e
                   JOIN student_selection x ON e.OFFER_ID=x.OFFER_ID
                        AND x.STUDENT_NO=@s AND x.STATUS='已选'
                   WHERE e.STUDENT_NO IS NULL OR e.STUDENT_NO=@s
                   ORDER BY e.EXAM_DATE, e.START_TIME", P("@s", studentNo));

        public static List<Dictionary<string, object>> ListMyInvigilation(string teacherId)
            => Q(@"SELECT EXAM_TYPE, COURSE_NAME, IFNULL(STUDENT_NO,'') AS STUDENT_NO,
                          DATE_FORMAT(EXAM_DATE,'%Y-%m-%d') AS EXAM_DATE,
                          TIME_FORMAT(START_TIME,'%H:%i') AS START_TIME,
                          TIME_FORMAT(END_TIME,'%H:%i') AS END_TIME,
                          CLASSROOM, INVIGILATOR_NAME, STATUS
                   FROM exam_arrangement
                   WHERE FIND_IN_SET(@t, REPLACE(INVIGILATOR_ID,'，',',')) > 0
                   ORDER BY EXAM_DATE, START_TIME", P("@t", teacherId));

        public static Dictionary<string, object> GetName(string id)
            => Q1("SELECT TEACHER_NAME FROM teacher_info WHERE TEACHER_ID=@id", P("@id", id));

        public static void Insert(string id, string offerId, string courseId, string courseName, string type,
            string date, string start, string end, string room, string invIds, string invNames)
        {
            Exec(@"INSERT INTO exam_arrangement (EXAM_ID,OFFER_ID,COURSE_ID,COURSE_NAME,EXAM_TYPE,EXAM_DATE,START_TIME,END_TIME,CLASSROOM,INVIGILATOR_ID,INVIGILATOR_NAME,STATUS)
                   VALUES(@id,@o,@cid,@cname,@type,@date,@st,@et,@room,@iid,@iname,'已发布')",
                P("@id", id), P("@o", offerId), P("@cid", courseId), P("@cname", courseName), P("@type", type),
                P("@date", date), P("@st", start), P("@et", end), P("@room", room), P("@iid", invIds), P("@iname", invNames));
        }

        public static int Update(string id, string offerId, string courseId, string courseName, string type,
            string date, string start, string end, string room, string invIds, string invNames)
        {
            return Exec(@"UPDATE exam_arrangement
                          SET OFFER_ID=@o, COURSE_ID=@cid, COURSE_NAME=@cname, EXAM_TYPE=@type, EXAM_DATE=@date,
                              START_TIME=@st, END_TIME=@et, CLASSROOM=@room, INVIGILATOR_ID=@iid, INVIGILATOR_NAME=@iname
                          WHERE EXAM_ID=@id",
                P("@o", offerId), P("@cid", courseId), P("@cname", courseName), P("@type", type),
                P("@date", date), P("@st", start), P("@et", end), P("@room", room), P("@iid", invIds),
                P("@iname", invNames), P("@id", id));
        }

        public static int Delete(string id)
            => Exec("DELETE FROM exam_arrangement WHERE EXAM_ID=@id", P("@id", id));

        public static int SetStatus(string id, string status)
            => Exec("UPDATE exam_arrangement SET STATUS=@st WHERE EXAM_ID=@id",
                P("@st", status), P("@id", id));

        // ---------------- 缓考联动（事务内）----------------
        /// <summary>取该开课最近一次非缓考的考试安排，作为缓考记录的复制来源。</summary>
        public static Dictionary<string, object> GetOriginalForDefer(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, @"SELECT EXAM_ID,EXAM_TYPE,EXAM_DATE,START_TIME,END_TIME,CLASSROOM,
                                 INVIGILATOR_ID,INVIGILATOR_NAME
                          FROM exam_arrangement
                          WHERE OFFER_ID=@o AND EXAM_TYPE<>'缓考'
                          ORDER BY EXAM_DATE DESC LIMIT 1", P("@o", offerId));

        /// <summary>该生在该开课上是否已生成缓考安排（按人判重，不同学生互不影响）。</summary>
        public static Dictionary<string, object> GetDefer(MySqlConnection c, MySqlTransaction t,
            string offerId, string studentNo)
            => Q1(c, t, @"SELECT EXAM_ID, EXAM_DATE FROM exam_arrangement
                          WHERE OFFER_ID=@o AND STUDENT_NO=@s AND EXAM_TYPE='缓考' LIMIT 1",
                P("@o", offerId), P("@s", studentNo));

        /// <summary>某开课下全部缓考记录（教务处查看本课缓考名单）。</summary>
        public static List<Dictionary<string, object>> ListDefersByOffer(MySqlConnection c, MySqlTransaction t,
            string offerId)
            => Q(c, t, @"SELECT EXAM_ID, STUDENT_NO, EXAM_DATE, START_TIME, END_TIME, CLASSROOM, STATUS
                         FROM exam_arrangement WHERE OFFER_ID=@o AND EXAM_TYPE='缓考'
                         ORDER BY STUDENT_NO", P("@o", offerId));

        public static void InsertDefer(MySqlConnection c, MySqlTransaction t, string id, string offerId,
            string courseId, string courseName, string studentNo, DateTime examDate, string startTime,
            string endTime, string room, string invIds, string invNames, string status)
            => Exec(c, t, @"INSERT INTO exam_arrangement
                              (EXAM_ID,OFFER_ID,COURSE_ID,COURSE_NAME,EXAM_TYPE,STUDENT_NO,EXAM_DATE,START_TIME,
                               END_TIME,CLASSROOM,INVIGILATOR_ID,INVIGILATOR_NAME,STATUS)
                            VALUES(@id,@o,@cid,@cname,'缓考',@sno,@date,@st,@et,@room,@iid,@iname,@status)",
                P("@id", id), P("@o", offerId), P("@cid", courseId), P("@cname", courseName),
                P("@sno", studentNo), P("@date", examDate), P("@st", startTime), P("@et", endTime),
                P("@room", string.IsNullOrEmpty(room) ? null : room),
                P("@iid", string.IsNullOrEmpty(invIds) ? null : invIds),
                P("@iname", string.IsNullOrEmpty(invNames) ? null : invNames),
                P("@status", status));
    }
}
