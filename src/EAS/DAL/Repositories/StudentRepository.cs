using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>学生档案与学籍数据访问。</summary>
    public sealed class StudentRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListBrief(string keyword)
        {
            string sql = @"SELECT STUDENT_NO, STUDENT_NAME, SEX, MAJOR_NAME, SYSTEM_NAME, GRADE, CLASS_NAME,
                                  STUDENT_LEVEL, PHONE, STATUS, ID
                           FROM student_info WHERE DELSTATUS='0'";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (STUDENT_NO LIKE @k OR STUDENT_NAME LIKE @k OR CLASS_NAME LIKE @k)";
                return Q(sql + " ORDER BY GRADE DESC, STUDENT_NO", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY GRADE DESC, STUDENT_NO");
        }

        public static List<Dictionary<string, object>> ListArchive(string keyword)
        {
            string sql = @"SELECT STUDENT_NO, STUDENT_NAME, SEX, MAJOR_NAME, SYSTEM_NAME, GRADE, CLASS_NAME, STUDENT_LEVEL,
                                  POLITICS, NATION, DATE_FORMAT(BIRTHDAY,'%Y-%m-%d') AS BIRTHDAY, ID_CARD, PHONE, EMAIL, ADDRESS,
                                  DATE_FORMAT(ENROLLMENT_DATE,'%Y-%m-%d') AS ENROLLMENT_DATE, STATUS, ID
                           FROM student_info WHERE DELSTATUS='0'";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (STUDENT_NO LIKE @k OR STUDENT_NAME LIKE @k OR CLASS_NAME LIKE @k OR MAJOR_NAME LIKE @k)";
                return Q(sql + " ORDER BY STUDENT_NO", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY STUDENT_NO");
        }

        public static Dictionary<string, object> GetByNo(string no)
            => Q1("SELECT * FROM student_info WHERE STUDENT_NO=@n", P("@n", no));

        public static Dictionary<string, object> GetById(string id)
            => Q1("SELECT * FROM student_info WHERE ID=@id AND (DELSTATUS IS NULL OR DELSTATUS<>'1')", P("@id", id));

        public static Dictionary<string, object> GetByIdAny(string id)
            => Q1("SELECT * FROM student_info WHERE ID=@id", P("@id", id));

        public static int CountByNo(string no)
            => Count("SELECT COUNT(*) FROM student_info WHERE STUDENT_NO=@n", P("@n", no));

        public static void Insert(MySqlConnection c, MySqlTransaction t, string id, string no, string name,
            string sex, string major, string dept, string grade, string cls, string level,
            string phone, string email, string enroll, string status)
        {
            Exec(c, t, @"INSERT INTO student_info
                          (ID,STUDENT_NAME,STUDENT_NO,SEX,MAJOR_NAME,SYSTEM_NAME,GRADE,CLASS_NAME,
                           STUDENT_LEVEL,PHONE,EMAIL,ENROLLMENT_DATE,STATUS,DELSTATUS)
                          VALUES(@id,@name,@no,@sex,@major,@dept,@grade,@class,@level,@phone,@email,@enroll,@status,'0')",
                P("@id", id), P("@name", name), P("@no", no), P("@sex", sex), P("@major", major),
                P("@dept", dept), P("@grade", grade), P("@class", cls), P("@level", level),
                P("@phone", phone), P("@email", email),
                P("@enroll", string.IsNullOrEmpty(enroll) ? null : enroll), P("@status", status));
        }

        public static int Update(string no, string name, string sex, string major, string dept, string grade,
            string cls, string level, string phone, string email, string enroll, string status)
        {
            return Exec(@"UPDATE student_info SET STUDENT_NAME=@name,SEX=@sex,MAJOR_NAME=@major,SYSTEM_NAME=@dept,
                                 GRADE=@grade,CLASS_NAME=@class,STUDENT_LEVEL=@level,PHONE=@phone,EMAIL=@email,
                                 ENROLLMENT_DATE=@enroll,STATUS=@status WHERE STUDENT_NO=@no",
                P("@name", name), P("@sex", sex), P("@major", major), P("@dept", dept), P("@grade", grade),
                P("@class", cls), P("@level", level), P("@phone", phone), P("@email", email),
                P("@enroll", string.IsNullOrEmpty(enroll) ? null : enroll), P("@status", status), P("@no", no));
        }

        public static int LogicalDelete(MySqlConnection c, MySqlTransaction t, string no)
            => Exec(c, t, "UPDATE student_info SET DELSTATUS='1' WHERE STUDENT_NO=@no", P("@no", no));

        public static int SetStatus(MySqlConnection c, MySqlTransaction t, string id, string status)
            => Exec(c, t, "UPDATE student_info SET STATUS=@s WHERE ID=@id", P("@s", status), P("@id", id));

        public static int UpdateContact(string id, string phone, string email, string address)
            => Exec("UPDATE student_info SET PHONE=@p, EMAIL=@e, ADDRESS=@a WHERE ID=@id",
                P("@p", phone), P("@e", email), P("@a", address), P("@id", id));

        public static void InsertStatusChange(MySqlConnection c, MySqlTransaction t, string changeId,
            string studentNo, string oldStatus, string newStatus, string note, string opId, string opName)
        {
            Exec(c, t, @"INSERT INTO student_status_change
                          (CHANGE_ID,STUDENT_NO,OLD_STATUS,NEW_STATUS,CHANGE_TYPE,CHANGE_NOTE,OPERATOR_ID,OPERATOR_NAME,CHANGE_TIME)
                          VALUES(@id,@no,@old,@new,'学籍异动',@note,@opid,@opname,NOW())",
                P("@id", changeId), P("@no", studentNo), P("@old", oldStatus), P("@new", newStatus),
                P("@note", string.IsNullOrEmpty(note) ? null : note), P("@opid", opId), P("@opname", opName));
        }
    }
}
