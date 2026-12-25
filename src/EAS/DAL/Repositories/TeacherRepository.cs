using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>教师档案数据访问。</summary>
    public sealed class TeacherRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListBrief(string keyword)
        {
            string sql = @"SELECT TEACHER_ID, TEACHER_NAME, TEACHER_SEX, TITLE AS TITLE_CN, DEPARTMENT, PHONE, EMAIL, TEACHER_NOTE
                           FROM teacher_info WHERE DELSTATUS='0'";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (TEACHER_ID LIKE @k OR TEACHER_NAME LIKE @k OR DEPARTMENT LIKE @k)";
                return Q(sql + " ORDER BY TEACHER_ID", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY TEACHER_ID");
        }

        public static List<Dictionary<string, object>> ListOptions()
            => Q("SELECT TEACHER_ID,TEACHER_NAME FROM teacher_info WHERE DELSTATUS='0' ORDER BY TEACHER_ID");

        public static Dictionary<string, object> GetById(string id)
            => Q1("SELECT * FROM teacher_info WHERE TEACHER_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetName(string id)
            => Q1("SELECT TEACHER_NAME FROM teacher_info WHERE TEACHER_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetSelf(string id)
            => Q1(@"SELECT TEACHER_ID, TEACHER_NAME, TEACHER_SEX, TITLE, DEPARTMENT, PHONE, EMAIL, TEACHER_NOTE
                    FROM teacher_info WHERE TEACHER_ID=@t", P("@t", id));

        public static Dictionary<string, object> GetContact(string id)
            => Q1("SELECT PHONE, EMAIL, TEACHER_NOTE FROM teacher_info WHERE TEACHER_ID=@t", P("@t", id));

        public static int CountById(string id)
            => Count("SELECT COUNT(*) FROM teacher_info WHERE TEACHER_ID=@n", P("@n", id));

        public static int CountRelatedOffers(string id)
            => Count("SELECT COUNT(*) FROM course_offering WHERE TEACHER_ID=@id AND DELSTATUS='0'", P("@id", id));

        public static void Insert(MySqlConnection c, MySqlTransaction t, string id, string name,
            string sex, string title, string dept, string phone, string email, string note)
        {
            Exec(c, t, @"INSERT INTO teacher_info
                          (TEACHER_ID,TEACHER_NAME,TEACHER_SEX,TITLE,DEPARTMENT,PHONE,EMAIL,TEACHER_NOTE,DELSTATUS)
                          VALUES(@id,@name,@sex,@title,@dept,@phone,@email,@note,'0')",
                P("@id", id), P("@name", name), P("@sex", sex), P("@title", title), P("@dept", dept),
                P("@phone", phone), P("@email", email), P("@note", note));
        }

        public static int Update(string id, string name, string sex, string title, string dept,
            string phone, string email, string note)
        {
            return Exec(@"UPDATE teacher_info SET TEACHER_NAME=@name,TEACHER_SEX=@sex,TITLE=@title,DEPARTMENT=@dept,
                                 PHONE=@phone,EMAIL=@email,TEACHER_NOTE=@note WHERE TEACHER_ID=@id",
                P("@name", name), P("@sex", sex), P("@title", title), P("@dept", dept),
                P("@phone", phone), P("@email", email), P("@note", note), P("@id", id));
        }

        public static int LogicalDelete(MySqlConnection c, MySqlTransaction t, string id)
            => Exec(c, t, "UPDATE teacher_info SET DELSTATUS='1' WHERE TEACHER_ID=@id", P("@id", id));

        public static int UpdateContact(string id, string phone, string email, string note)
            => Exec("UPDATE teacher_info SET PHONE=@p, EMAIL=@e, TEACHER_NOTE=@n WHERE TEACHER_ID=@t",
                P("@p", phone), P("@e", email), P("@n", note), P("@t", id));
    }
}
