using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>登录账号数据访问。</summary>
    public sealed class UserRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> FindByLogin(string login, string preferRole)
        {
            return Q(@"SELECT * FROM user_account WHERE login_name=@login AND status=1
                       ORDER BY (UPPER(role)=@role) DESC", P("@login", login), P("@role", preferRole));
        }

        public static bool ExistsLogin(string login)
        {
            return Exists("SELECT COUNT(*) FROM user_account WHERE login_name=@login", P("@login", login));
        }

        public static bool HasLoginOrId(string value)
        {
            return Exists("SELECT COUNT(*) FROM user_account WHERE login_name=@n OR user_id=@n", P("@n", value));
        }

        public static Dictionary<string, object> GetPassword(string userId)
        {
            return Q1("SELECT password FROM user_account WHERE user_id=@uid", P("@uid", userId));
        }

        public static int UpdatePassword(string userId, string hash)
        {
            return Exec("UPDATE user_account SET password=@p WHERE user_id=@uid", P("@p", hash), P("@uid", userId));
        }

        public static int UpdatePassword(MySqlConnection c, MySqlTransaction t, string userId, string hash)
        {
            return Exec(c, t, "UPDATE user_account SET password=@p WHERE user_id=@uid", P("@p", hash), P("@uid", userId));
        }

        public static int SetStatus(string userId, int status)
        {
            return Exec("UPDATE user_account SET status=@s WHERE user_id=@uid", P("@s", status), P("@uid", userId));
        }

        public static int SetStatus(MySqlConnection c, MySqlTransaction t, string userId, int status)
        {
            return Exec(c, t, "UPDATE user_account SET status=@s WHERE user_id=@uid", P("@s", status), P("@uid", userId));
        }

        public static int UpdateRealName(string userId, string name)
        {
            return Exec("UPDATE user_account SET real_name=@n WHERE user_id=@uid", P("@n", name), P("@uid", userId));
        }

        public static int UpdateRealName(MySqlConnection c, MySqlTransaction t, string userId, string name)
        {
            return Exec(c, t, "UPDATE user_account SET real_name=@n WHERE user_id=@uid", P("@n", name), P("@uid", userId));
        }

        public static void Insert(string userId, string login, string hash, string role, string realName, string refId)
        {
            Exec(@"INSERT INTO user_account (user_id,login_name,password,role,real_name,ref_id,status)
                   VALUES(@uid,@login,@pwd,@role,@name,@ref,1)",
                P("@uid", userId), P("@login", login), P("@pwd", hash), P("@role", role),
                P("@name", realName), P("@ref", refId));
        }

        public static void Insert(MySqlConnection c, MySqlTransaction t, string userId, string login,
            string hash, string role, string realName, string refId)
        {
            Exec(c, t, @"INSERT INTO user_account (user_id,login_name,password,role,real_name,ref_id,status)
                          VALUES(@uid,@login,@pwd,@role,@name,@ref,1)",
                P("@uid", userId), P("@login", login), P("@pwd", hash), P("@role", role),
                P("@name", realName), P("@ref", refId));
        }

        /// <summary>
        /// 取某角色的全部账号 ID。列别名统一为小写 user_id（与表定义一致）——
        /// 结果集字典按 SQL 里写的列名做键，大小写不一致会导致调用方取值为空或抛异常。
        /// </summary>
        public static List<Dictionary<string, object>> ListRoleUserIds(string role, bool activeOnly = false)
        {
            string sql = activeOnly
                ? "SELECT user_id FROM user_account WHERE role=@r AND status=1"
                : "SELECT user_id FROM user_account WHERE role=@r";
            return Q(sql, P("@r", role));
        }

        // ---------------- 登录失败锁定 ----------------
        // 纯靠日志记录失败次数等于没有防线：攻击者离线爆破时根本不会产生业务数据，
        // 日志也不参与判定。计数必须落在账号行上，并配一个到期时间。

        /// <summary>该登录名剩余锁定分钟数；未锁定返回 0。</summary>
        public static int LockRemainMinutes(string login)
            => Count(@"SELECT IFNULL(CEIL(TIMESTAMPDIFF(SECOND,NOW(),LOCK_UNTIL)/60.0),0)
                       FROM user_account
                       WHERE login_name=@l AND LOCK_UNTIL IS NOT NULL AND LOCK_UNTIL>NOW()",
                P("@l", login));

        /// <summary>连续失败次数 +1；达到阈值时写入 LOCK_UNTIL 并把计数清零。</summary>
        public static void RecordLoginFail(string login, int maxFail, int lockMinutes)
        {
            Exec("UPDATE user_account SET FAIL_COUNT=IFNULL(FAIL_COUNT,0)+1 WHERE login_name=@l", P("@l", login));
            Exec(@"UPDATE user_account
                      SET LOCK_UNTIL=TIMESTAMPADD(MINUTE,@m,NOW()), FAIL_COUNT=0
                    WHERE login_name=@l AND IFNULL(FAIL_COUNT,0)>=@max",
                P("@l", login), P("@m", lockMinutes), P("@max", maxFail));
        }

        /// <summary>登录成功后清空失败计数与锁定状态。</summary>
        public static void ResetLoginFail(string login)
            => Exec("UPDATE user_account SET FAIL_COUNT=0, LOCK_UNTIL=NULL WHERE login_name=@l", P("@l", login));

        /// <summary>当前失败次数（未达阈值时用于提示“还可尝试 N 次”）。</summary>
        public static int LoginFailCount(string login)
            => Count("SELECT IFNULL(MAX(FAIL_COUNT),0) FROM user_account WHERE login_name=@l", P("@l", login));
    }
}
