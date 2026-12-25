using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>通知公告数据访问。</summary>
    public sealed class NoticeRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListAll()
            => Q(@"SELECT NOTICE_ID, TITLE, CONTENT, NOTICE_TYPE, TARGET_ROLE, PUBLISH_NAME, IS_TOP,
                          DATE_FORMAT(CREATE_TIME,'%Y-%m-%d %H:%i') AS CREATE_TIME
                   FROM notice ORDER BY IS_TOP DESC, CREATE_TIME DESC");

        public static List<Dictionary<string, object>> ListForRole(string role, string keyword)
        {
            string sql = @"SELECT n.NOTICE_ID, n.TITLE, n.NOTICE_TYPE, n.TARGET_ROLE, n.PUBLISH_NAME,
                                  CASE WHEN n.IS_TOP=1 THEN '是' ELSE '否' END AS IS_TOP, n.CREATE_TIME
                           FROM notice n WHERE n.TARGET_ROLE IN ('ALL', @role)";
            var pars = new List<MySqlParameter> { P("@role", role) };
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " AND (n.TITLE LIKE @k OR n.CONTENT LIKE @k)";
                pars.Add(P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY n.IS_TOP DESC, n.CREATE_TIME DESC", pars.ToArray());
        }

        public static Dictionary<string, object> Get(string id)
            => Q1(@"SELECT NOTICE_ID, TITLE, CONTENT, NOTICE_TYPE, TARGET_ROLE, PUBLISH_NAME, IS_TOP,
                           DATE_FORMAT(CREATE_TIME,'%Y-%m-%d %H:%i') AS CREATE_TIME
                    FROM notice WHERE NOTICE_ID=@id", P("@id", id));

        public static Dictionary<string, object> GetAny(string id)
            => Q1("SELECT * FROM notice WHERE NOTICE_ID=@id", P("@id", id));

        public static int Insert(string id, string title, string content, string type, string target,
            string publishBy, string publishName, int top)
            => Exec(@"INSERT INTO notice (NOTICE_ID,TITLE,CONTENT,NOTICE_TYPE,TARGET_ROLE,PUBLISH_BY,PUBLISH_NAME,IS_TOP,CREATE_TIME)
                      VALUES(@id,@title,@content,@type,@target,@by,@name,@top,NOW())",
                P("@id", id), P("@title", title), P("@content", content), P("@type", type),
                P("@target", target), P("@by", publishBy), P("@name", publishName), P("@top", top));

        public static int Update(string id, string title, string content, string type, string target, int top)
            => Exec(@"UPDATE notice SET TITLE=@title, CONTENT=@content, NOTICE_TYPE=@type, TARGET_ROLE=@target, IS_TOP=@top
                      WHERE NOTICE_ID=@id",
                P("@title", title), P("@content", content), P("@type", type), P("@target", target), P("@top", top), P("@id", id));

        public static int Delete(string id)
            => Exec("DELETE FROM notice WHERE NOTICE_ID=@id", P("@id", id));
    }
}
