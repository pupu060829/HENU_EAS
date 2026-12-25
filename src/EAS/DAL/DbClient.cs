using System;
using System.Collections.Generic;
using MySqlConnector;
using EAS.DAL.State;

namespace EAS.DAL
{
    /// <summary>
    /// 数据库访问入口。
    /// <para>所有 SQL 均由调用方以参数化形式传入，本类只负责连接的创建与释放、
    /// 参数的绑定、结果集的物化以及事务边界的控制。</para>
    /// <para>约定：一次调用一个连接，连接不跨调用复用；需要多语句原子执行时使用
    /// <see cref="InTransaction(Action{MySqlConnection, MySqlTransaction})"/>。</para>
    /// </summary>
    public sealed class DbClient
    {
        private DbClient() { }

        // ---------------------------------------------------------------- 基础设施

        /// <summary>
        /// 当前连接串。会话中没有时回落到配置文件；都没有则抛异常。
        /// 连接串的解析只在这里做一处，备份/导出等基础设施统一复用。
        /// </summary>
        public static string ConnectionString
        {
            get
            {
                string cs = AppState.DbConnectInfo;
                if (string.IsNullOrWhiteSpace(cs))
                    throw new InvalidOperationException("数据库连接尚未配置，请先在连接设置中填写服务器信息。");
                return cs;
            }
        }

        /// <summary>按当前连接串打开一个新连接。连接串缺失时立即失败，避免抛出难以定位的驱动异常。</summary>
        private static MySqlConnection OpenConnection()
        {
            var conn = new MySqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        /// <summary>
        /// 对外开放的连接（备份、导出等需要流式读大结果集，不能走物化查询）。
        /// 调用方负责释放；连接生命周期同一次备份动作。
        /// </summary>
        public static MySqlConnection Open() => OpenConnection();

        /// <summary>创建命令并绑定参数；不传事务时自动使用连接级命令。</summary>
        private static MySqlCommand Prepare(MySqlConnection conn, MySqlTransaction tx,
            string sql, MySqlParameter[] pars)
        {
            var cmd = tx == null ? new MySqlCommand(sql, conn) : new MySqlCommand(sql, conn, tx);
            if (pars != null && pars.Length > 0)
                cmd.Parameters.AddRange(pars);
            return cmd;
        }

        /// <summary>把当前结果集读成字典列表；列名重复时后者覆盖前者。</summary>
        private static List<Dictionary<string, object>> Materialize(MySqlDataReader reader)
        {
            var rows = new List<Dictionary<string, object>>();
            var names = new string[reader.FieldCount];
            for (int i = 0; i < names.Length; i++) names[i] = reader.GetName(i);

            while (reader.Read())
            {
                var row = new Dictionary<string, object>(names.Length);
                for (int i = 0; i < names.Length; i++)
                    row[names[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }

        // ---------------------------------------------------------------- 参数与查询

        /// <summary>构造一个可空参数。value 为 null 时写入 SQL NULL。</summary>
        public static MySqlParameter P(string name, object value)
            => new MySqlParameter(name, value ?? DBNull.Value);

        /// <summary>查询并返回全部行。</summary>
        public static List<Dictionary<string, object>> Query(string sql, params MySqlParameter[] pars)
        {
            using (var conn = OpenConnection())
            using (var cmd = Prepare(conn, null, sql, pars))
            using (var reader = cmd.ExecuteReader())
                return Materialize(reader);
        }

        /// <summary>查询首行；无数据返回 null。</summary>
        public static Dictionary<string, object> QueryOne(string sql, params MySqlParameter[] pars)
        {
            var rows = Query(sql, pars);
            return rows.Count == 0 ? null : rows[0];
        }

        /// <summary>查询单个值，用于 COUNT / MAX / SUM 之类。</summary>
        public static object QueryScalar(string sql, params MySqlParameter[] pars)
        {
            using (var conn = OpenConnection())
            using (var cmd = Prepare(conn, null, sql, pars))
                return cmd.ExecuteScalar();
        }

        /// <summary>执行写操作，返回受影响行数。</summary>
        public static int Execute(string sql, params MySqlParameter[] pars)
        {
            using (var conn = OpenConnection())
            using (var cmd = Prepare(conn, null, sql, pars))
                return cmd.ExecuteNonQuery();
        }

        /// <summary>标量结果大于 0 时返回 true。</summary>
        public static bool Exists(string sql, params MySqlParameter[] pars)
        {
            object v = QueryScalar(sql, pars);
            return v != null && v != DBNull.Value && Convert.ToInt64(v) > 0;
        }

        // ---------------------------------------------------------------- 事务

        /// <summary>
        /// 在一个事务内执行动作。动作内抛出任何异常都会整体回滚，并把原异常继续上抛。
        /// </summary>
        public static void InTransaction(Action<MySqlConnection, MySqlTransaction> work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            InTransaction<object>((conn, tx) => { work(conn, tx); return null; });
        }

        /// <summary>在一个事务内执行并返回结果；异常时回滚。</summary>
        public static T InTransaction<T>(Func<MySqlConnection, MySqlTransaction, T> work)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));

            using (var conn = OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    T result = work(conn, tx);
                    tx.Commit();
                    return result;
                }
                catch
                {
                    try { tx.Rollback(); } catch { /* 回滚失败必须保留原始异常 */ }
                    throw;
                }
            }
        }

        /// <summary>事务内查询。</summary>
        public static List<Dictionary<string, object>> Query(MySqlConnection conn, MySqlTransaction tx,
            string sql, params MySqlParameter[] pars)
        {
            using (var cmd = Prepare(conn, tx, sql, pars))
            using (var reader = cmd.ExecuteReader())
                return Materialize(reader);
        }

        /// <summary>事务内查询首行。</summary>
        public static Dictionary<string, object> QueryOne(MySqlConnection conn, MySqlTransaction tx,
            string sql, params MySqlParameter[] pars)
        {
            var rows = Query(conn, tx, sql, pars);
            return rows.Count == 0 ? null : rows[0];
        }

        /// <summary>事务内标量查询。</summary>
        public static object QueryScalar(MySqlConnection conn, MySqlTransaction tx,
            string sql, params MySqlParameter[] pars)
        {
            using (var cmd = Prepare(conn, tx, sql, pars))
                return cmd.ExecuteScalar();
        }

        /// <summary>事务内写入。</summary>
        public static int Exec(MySqlConnection conn, MySqlTransaction tx,
            string sql, params MySqlParameter[] pars)
        {
            using (var cmd = Prepare(conn, tx, sql, pars))
                return cmd.ExecuteNonQuery();
        }
    }
}
