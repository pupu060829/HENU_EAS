using System;
using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>申请审批数据访问。</summary>
    public sealed class ApplicationRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListByStatus(string status)
        {
            string sql = @"SELECT APP_ID, APPLICANT_NAME, APPLICANT_ROLE, APP_TYPE, COURSE_NAME, REASON, APP_STATUS,
                                  APPROVER_NAME, APPROVE_NOTE,
                                  DATE_FORMAT(APPROVE_TIME,'%Y-%m-%d %H:%i') AS APPROVE_TIME,
                                  DATE_FORMAT(CREATE_TIME,'%Y-%m-%d %H:%i') AS CREATE_TIME
                           FROM application_info";
            if (status == "待审批" || status == "已通过" || status == "已驳回")
            {
                sql += " WHERE APP_STATUS=@st";
                return Q(sql + " ORDER BY CASE APP_STATUS WHEN '待审批' THEN 0 WHEN '已通过' THEN 1 ELSE 2 END, CREATE_TIME DESC",
                    P("@st", status));
            }
            return Q(sql + " ORDER BY CASE APP_STATUS WHEN '待审批' THEN 0 WHEN '已通过' THEN 1 ELSE 2 END, CREATE_TIME DESC");
        }

        public static List<Dictionary<string, object>> ListByApplicant(string applicantId, string role, string appType)
            => Q(@"SELECT APP_ID, COURSE_NAME, REASON, APP_STATUS, APPROVER_NAME, APPROVE_NOTE, APPROVE_TIME, CREATE_TIME
                   FROM application_info WHERE APPLICANT_ID=@s AND APPLICANT_ROLE=@role AND APP_TYPE=@t
                   ORDER BY CREATE_TIME DESC", P("@s", applicantId), P("@role", role), P("@t", appType));

        public static List<Dictionary<string, object>> ListTeacherApplications(string teacherId)
            => Q(@"SELECT APP_ID, APP_TYPE, COURSE_NAME,
                          DATE_FORMAT(ORIGIN_TIME,'%Y-%m-%d %H:%i') AS ORIGIN_TIME,
                          DATE_FORMAT(NEW_TIME,'%Y-%m-%d %H:%i') AS NEW_TIME,
                          IFNULL(ADJUST_SCOPE,'整条排课') AS ADJUST_SCOPE,
                          REASON, APP_STATUS, APPROVER_NAME, APPROVE_NOTE, APPROVE_TIME, CREATE_TIME
                   FROM application_info
                   WHERE APPLICANT_ID=@t AND APPLICANT_ROLE='TEACHER' AND APP_TYPE IN ('调课','停课')
                   ORDER BY CREATE_TIME DESC", P("@t", teacherId));

        public static Dictionary<string, object> Get(string id)
            => Q1("SELECT * FROM application_info WHERE APP_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetDetail(string id)
            => Q1(@"SELECT APP_ID, APPLICANT_ID, APPLICANT_NAME, APPLICANT_ROLE, APP_TYPE, OFFER_ID, COURSE_ID,
                           COURSE_NAME, REASON, ATTACHMENT, APP_STATUS, APPROVER_NAME, APPROVE_NOTE,
                           DATE_FORMAT(ORIGIN_TIME,'%Y-%m-%d %H:%i') AS ORIGIN_TIME,
                           DATE_FORMAT(NEW_TIME,'%Y-%m-%d %H:%i') AS NEW_TIME,
                           DATE_FORMAT(APPROVE_TIME,'%Y-%m-%d %H:%i') AS APPROVE_TIME,
                           DATE_FORMAT(CREATE_TIME,'%Y-%m-%d %H:%i') AS CREATE_TIME
                    FROM application_info WHERE APP_ID=@id", P("@id", id));

        public static int CountPending(string applicantId, string role, string appType, string offerId)
            => Count(@"SELECT COUNT(*) FROM application_info
                       WHERE APPLICANT_ID=@a AND APPLICANT_ROLE=@r AND APP_TYPE=@t
                         AND OFFER_ID=@o AND APP_STATUS='待审批'",
                P("@a", applicantId), P("@r", role), P("@t", appType), P("@o", offerId));

        public static int Approve(string appId, string status, string approverId, string approverName, string note)
            => Exec(@"UPDATE application_info
                      SET APP_STATUS=@st, APPROVER_ID=@aid, APPROVER_NAME=@an, APPROVE_NOTE=@note, APPROVE_TIME=NOW()
                      WHERE APP_ID=@id AND APP_STATUS='待审批'",
                P("@st", status), P("@aid", approverId), P("@an", approverName), P("@note", note), P("@id", appId));

        public static int ApproveTx(MySqlConnection c, MySqlTransaction t, string appId, string status,
            string approverId, string approverName, string note)
            => Exec(c, t, @"UPDATE application_info
                      SET APP_STATUS=@st, APPROVER_ID=@aid, APPROVER_NAME=@an, APPROVE_NOTE=@note, APPROVE_TIME=NOW()
                      WHERE APP_ID=@id AND APP_STATUS='待审批'",
                P("@st", status), P("@aid", approverId), P("@an", approverName), P("@note", note), P("@id", appId));

        public static List<Dictionary<string, object>> ListStudentsOfOffer(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q(c, t, "SELECT STUDENT_NO FROM student_selection WHERE OFFER_ID=@o AND STATUS='已选'", P("@o", offerId));

        // ---------------- 重修选课补建（事务内）----------------
        public static Dictionary<string, object> LockRetakeSelection(MySqlConnection c, MySqlTransaction t, string studentNo, string offerId)
            => Q1(c, t, "SELECT SELECT_ID,STATUS FROM student_selection WHERE STUDENT_NO=@s AND OFFER_ID=@o FOR UPDATE",
                P("@s", studentNo), P("@o", offerId));

        public static Dictionary<string, object> GetOfferForRetake(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q1(c, t, "SELECT COURSE_ID,COURSE_NAME,TEACHER_ID FROM course_offering WHERE OFFER_ID=@o", P("@o", offerId));

        /// <summary>
        /// 按“课程号 + 当前学期 + 进行中”定位重修应挂靠的开课。
        /// 重修必须挂到本学期正在上的那门课，而不是当初不及格的那次开课（那次已结课，录不进成绩）。
        /// </summary>
        public static Dictionary<string, object> FindRetakeOffer(MySqlConnection c, MySqlTransaction t,
            string courseId, string semester)
            => Q1(c, t, @"SELECT OFFER_ID,COURSE_ID,COURSE_NAME,TEACHER_ID,CREDIT,STATUS
                          FROM course_offering
                          WHERE COURSE_ID=@cid AND SEMESTER=@sem
                            AND STATUS='进行中' AND IFNULL(DELSTATUS,'0')='0'
                          ORDER BY OFFER_ID LIMIT 1",
                P("@cid", courseId), P("@sem", semester));

        /// <summary>本学期是否有该课程的“进行中”开课（重修申请的前置条件）。</summary>
        public static bool HasOpenOffer(string courseId, string semester)
            => Count(@"SELECT COUNT(*) FROM course_offering
                       WHERE COURSE_ID=@cid AND SEMESTER=@sem
                         AND STATUS='进行中' AND IFNULL(DELSTATUS,'0')='0'",
                P("@cid", courseId), P("@sem", semester)) > 0;

        /// <summary>开课记录上的学分（免修登记用）。</summary>
        public static object GetOfferCredit(MySqlConnection c, MySqlTransaction t, string offerId)
            => Scalar(c, t, "SELECT CREDIT FROM course_offering WHERE OFFER_ID=@o", P("@o", offerId));

        /// <summary>课程库上的学分（开课未维护学分时的兜底）。</summary>
        public static object GetCourseCredit(MySqlConnection c, MySqlTransaction t, string courseId)
            => Scalar(c, t, "SELECT CREDIT FROM course_pool WHERE COURSE_ID=@c", P("@c", courseId));

        /// <summary>开课记录的默认上课地点（缓考无原考试时兜底）。</summary>
        public static object GetOfferLocation(MySqlConnection c, MySqlTransaction t, string offerId)
            => Scalar(c, t, "SELECT CLASS_LOCATION FROM course_offering WHERE OFFER_ID=@o", P("@o", offerId));

        public static int TakeSeat(MySqlConnection c, MySqlTransaction t, string offerId)
            => Exec(c, t, "UPDATE course_offering SET ENROLLED=ENROLLED+1 WHERE OFFER_ID=@o AND ENROLLED<MAX_STUDENTS", P("@o", offerId));

        public static int RestoreSelection(MySqlConnection c, MySqlTransaction t, string selectId)
            => Exec(c, t, "UPDATE student_selection SET STATUS='已选' WHERE SELECT_ID=@id", P("@id", selectId));

        public static int InsertSelection(MySqlConnection c, MySqlTransaction t, string id, string studentNo,
            string offerId, string courseId, string courseName, string teacherId)
            => Exec(c, t, @"INSERT INTO student_selection (SELECT_ID,STUDENT_NO,OFFER_ID,COURSE_ID,COURSE_NAME,TEACHER_ID,STATUS)
                             VALUES(@id,@s,@o,@cid,@cname,@tid,'已选')",
                P("@id", id), P("@s", studentNo), P("@o", offerId), P("@cid", courseId),
                P("@cname", courseName), P("@tid", teacherId));

        // ---------------- 提交申请 ----------------
        public static void InsertStudentApplication(MySqlConnection c, MySqlTransaction t, string id,
            string studentNo, string realName, string appType, string offerId, string courseId, string courseName, string reason)
        {
            Exec(c, t, @"INSERT INTO application_info
                          (APP_ID,APPLICANT_ID,APPLICANT_NAME,APPLICANT_ROLE,APP_TYPE,
                           OFFER_ID,COURSE_ID,COURSE_NAME,REASON,APP_STATUS,CREATE_TIME)
                          VALUES(@id,@aid,@aname,'STUDENT',@type,@o,@c,@cn,@r,'待审批',NOW())",
                P("@id", id), P("@aid", studentNo), P("@aname", realName), P("@type", appType),
                P("@o", string.IsNullOrEmpty(offerId) ? null : offerId),
                P("@c", string.IsNullOrEmpty(courseId) ? null : courseId),
                P("@cn", string.IsNullOrEmpty(courseName) ? null : courseName), P("@r", reason));
        }

        public static void InsertTeacherApplication(MySqlConnection c, MySqlTransaction t, string id,
            string teacherId, string realName, string appType, string offerId, string courseId, string courseName,
            object originTime, object newTime, string reason, string adjustScope)
        {
            Exec(c, t, @"INSERT INTO application_info
                           (APP_ID,APPLICANT_ID,APPLICANT_NAME,APPLICANT_ROLE,APP_TYPE,
                            OFFER_ID,COURSE_ID,COURSE_NAME,ORIGIN_TIME,NEW_TIME,ADJUST_SCOPE,REASON,APP_STATUS)
                          VALUES(@id,@aid,@aname,'TEACHER',@ty,@o,@cid,@cname,@ot,@nt,@scope,@reason,'待审批')",
                P("@id", id), P("@aid", teacherId), P("@aname", realName), P("@ty", appType),
                P("@o", offerId), P("@cid", courseId), P("@cname", courseName),
                P("@ot", originTime ?? DBNull.Value), P("@nt", newTime ?? DBNull.Value),
                P("@scope", string.IsNullOrEmpty(adjustScope) ? null : adjustScope), P("@reason", reason));
        }
    }
}
