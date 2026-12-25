using System;
using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL
{
    /// <summary>
    /// 数据访问层基类。所有仓储的访问原语集中于此，业务规则不得下沉到本层。
    /// SQL 以参数化形式由各仓储提供；本类只负责执行与结果集物化。
    /// </summary>
    public abstract class RepositoryBase
    {
        protected static MySqlParameter P(string name, object value) => DbClient.P(name, value);

        protected static List<Dictionary<string, object>> Q(string sql, params MySqlParameter[] pars)
            => DbClient.Query(sql, pars);

        protected static Dictionary<string, object> Q1(string sql, params MySqlParameter[] pars)
            => DbClient.QueryOne(sql, pars);

        protected static object Scalar(string sql, params MySqlParameter[] pars)
            => DbClient.QueryScalar(sql, pars);

        protected static int Exec(string sql, params MySqlParameter[] pars)
            => DbClient.Execute(sql, pars);

        protected static bool Exists(string sql, params MySqlParameter[] pars)
            => DbClient.Exists(sql, pars);

        protected static int Count(string sql, params MySqlParameter[] pars)
        {
            object o = Scalar(sql, pars);
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }

        // ---- 事务内重载（与业务共用同一连接，保证原子性）----
        protected static List<Dictionary<string, object>> Q(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars) => DbClient.Query(c, t, sql, pars);

        protected static Dictionary<string, object> Q1(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars) => DbClient.QueryOne(c, t, sql, pars);

        protected static object Scalar(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars) => DbClient.QueryScalar(c, t, sql, pars);

        protected static int Exec(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars) => DbClient.Exec(c, t, sql, pars);

        protected static bool Exists(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars)
        {
            object o = Scalar(c, t, sql, pars);
            return o != null && o != DBNull.Value && Convert.ToInt64(o) > 0;
        }

        protected static int Count(MySqlConnection c, MySqlTransaction t,
            string sql, params MySqlParameter[] pars)
        {
            object o = Scalar(c, t, sql, pars);
            return o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        }
    }
}
