using System;
using System.Globalization;

namespace EAS.DAL
{
    /// <summary>跨层共用的值转换工具（表示层与业务层都会用到）。</summary>
    public static class ValueHelper
    {
        public static string S(object o) => o == null || o == DBNull.Value ? "" : o.ToString();

        /// <summary>
        /// 取整数。MySQL 的 TINYINT(1) 会被驱动映射成 bool，直接 ToString 得到 "True"，
        /// 用 int.TryParse 解析会静默返回 0 —— 这里显式处理 bool，避免读到 0 却毫无异常。
        /// </summary>
        public static int I(object o)
        {
            if (o is bool) return (bool)o ? 1 : 0;
            int v;
            return int.TryParse(S(o), out v) ? v : 0;
        }

        public static long L(object o)
        {
            if (o is bool) return (bool)o ? 1L : 0L;
            long v;
            return long.TryParse(S(o), out v) ? v : 0L;
        }

        public static decimal Dec(object o)
        {
            decimal v;
            return decimal.TryParse(S(o), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0m;
        }

        public static bool B(object o)
        {
            int v;
            if (int.TryParse(S(o), out v)) return v != 0;
            bool b;
            return bool.TryParse(S(o), out b) && b;
        }
    }
}
