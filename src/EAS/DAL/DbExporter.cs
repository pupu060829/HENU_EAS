using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MySqlConnector;
using EAS.DAL.Configuration;
using EAS.DAL.State;

namespace EAS.DAL
{
    /// <summary>
    /// 内置导出：不依赖 mysqldump，逐表导出建表语句与数据。
    /// <para>职责边界：只负责"把整个库写成一份 .sql 文件"，以及识别本类产出的文件格式；
    /// 何时备份、存到哪个目录、用 mysqldump 还是内置导出，均由 BLL 的 DbBackupService 决定。</para>
    /// </summary>
    public static class DbExporter
    {
        /// <summary>导出整库到 targetFile。progress 回调用于界面刷新（文本）。</summary>
        public static void Export(string targetFile, Action<string> progress)
        {
            // 会话里还没有连接串时先读配置兜底（与拆分前的行为一致，避免备份早于登录时直接失败）
            if (string.IsNullOrWhiteSpace(AppState.DbConnectInfo)) DatabaseConfig.Load();

            string db = new MySqlConnectionStringBuilder(DbClient.ConnectionString).Database;

            using (var conn = DbClient.Open())
            {
                var tables = new List<string>();
                using (var cmd = new MySqlCommand("SHOW FULL TABLES WHERE Table_type='BASE TABLE'", conn))
                using (var rd = cmd.ExecuteReader())
                    while (rd.Read()) tables.Add(rd.GetString(0));

                using (var fs = new FileStream(targetFile, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    w.WriteLine("-- 教务管理系统 数据库备份（内置导出）");
                    w.WriteLine("-- 生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    w.WriteLine("-- 数据库：" + db + "，共 " + tables.Count + " 张表");
                    w.WriteLine();
                    w.WriteLine("SET NAMES utf8mb4;");
                    w.WriteLine("SET FOREIGN_KEY_CHECKS=0;");
                    w.WriteLine();

                    int idx = 0;
                    foreach (string table in tables)
                    {
                        idx++;
                        Report(progress, "正在导出 [" + idx + "/" + tables.Count + "] " + table);

                        // 建表语句
                        string ddl = null;
                        using (var cmd = new MySqlCommand("SHOW CREATE TABLE `" + table.Replace("`", "``") + "`", conn))
                        using (var rd = cmd.ExecuteReader())
                            if (rd.Read()) ddl = rd.GetString(1);

                        w.WriteLine("-- ---------------------------- " + table + " ----------------------------");
                        w.WriteLine("DROP TABLE IF EXISTS `" + table + "`;");
                        if (ddl != null)
                        {
                            string d = ddl.Replace("CREATE TABLE `" + table + "`",
                                                   "CREATE TABLE IF NOT EXISTS `" + table + "`");
                            w.WriteLine(d + ";");
                        }
                        w.WriteLine();

                        // 数据
                        ExportRows(conn, table, w, progress);
                    }

                    w.WriteLine("SET FOREIGN_KEY_CHECKS=1;");
                    w.Flush();
                }
            }
        }

        private static void Report(Action<string> progress, string msg)
        {
            if (progress != null) progress(msg);
        }

        /// <summary>按批导出一张表的数据为 INSERT</summary>
        private static void ExportRows(MySqlConnection conn, string table, StreamWriter w, Action<string> progress)
        {
            string sql = "SELECT * FROM `" + table.Replace("`", "``") + "`";
            long total = 0;
            try
            {
                using (var c2 = new MySqlCommand("SELECT COUNT(*) FROM `" + table.Replace("`", "``") + "`", conn))
                    total = Convert.ToInt64(c2.ExecuteScalar());
            }
            catch { }

            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.CommandTimeout = 600;
                using (var rd = cmd.ExecuteReader())
                {
                    if (!rd.HasRows) { w.WriteLine("-- （空表）"); w.WriteLine(); return; }

                    var cols = new List<string>();
                    for (int i = 0; i < rd.FieldCount; i++) cols.Add("`" + rd.GetName(i).Replace("`", "``") + "`");
                    string head = "INSERT INTO `" + table.Replace("`", "``") + "` (" + string.Join(",", cols) + ") VALUES";

                    var rows = new List<string>();
                    long n = 0;
                    while (rd.Read())
                    {
                        var vals = new string[rd.FieldCount];
                        for (int i = 0; i < rd.FieldCount; i++) vals[i] = Literal(rd.GetValue(i));
                        rows.Add("(" + string.Join(",", vals) + ")");
                        n++;

                        // 每 200 行落一次盘，避免大表占用过多内存
                        if (rows.Count >= 200)
                        {
                            w.WriteLine(head);
                            w.WriteLine(string.Join(",\r\n", rows) + ";");
                            rows.Clear();
                        }
                        if (n % 5000 == 0)
                            Report(progress, "   " + table + " 已导出 " + n + (total > 0 ? " / " + total : "") + " 行");
                    }
                    if (rows.Count > 0)
                    {
                        w.WriteLine(head);
                        w.WriteLine(string.Join(",\r\n", rows) + ";");
                    }
                }
            }
            w.WriteLine();
        }

        /// <summary>把 ADO.NET 值转成 SQL 字面量</summary>
        private static string Literal(object v)
        {
            if (v == null || v == DBNull.Value) return "NULL";

            var bs = v as byte[];
            if (bs != null)
            {
                if (bs.Length == 0) return "''";
                var hex = new StringBuilder(bs.Length * 2 + 2);
                hex.Append("0x");
                foreach (byte x in bs) hex.Append(x.ToString("X2"));
                return hex.ToString();
            }
            if (v is DateTime) return "'" + ((DateTime)v).ToString("yyyy-MM-dd HH:mm:ss") + "'";
            if (v is TimeSpan) return "'" + ((TimeSpan)v).ToString() + "'";
            if (v is bool)     return ((bool)v) ? "1" : "0";
            if (v is sbyte || v is byte || v is short || v is ushort || v is int ||
                v is uint || v is long || v is ulong || v is float || v is double || v is decimal)
                return Convert.ToString(v, CultureInfo.InvariantCulture);

            string s = v.ToString();
            return "'" + s.Replace("\\", "\\\\")
                         .Replace("'", "''")
                         .Replace("\0", "\\0")
                         .Replace("\r", "\\r")
                         .Replace("\n", "\\n")
                         .Replace("\x1a", "\\Z") + "'";
        }

        /// <summary>读文件首行判断备份引擎（本类产出 / mysqldump）</summary>
        public static string DetectEngine(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var rd = new StreamReader(fs, Encoding.UTF8, true))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        string line = rd.ReadLine();
                        if (line == null) break;
                        if (line.Contains("内置导出")) return "内置导出";
                        if (line.Contains("MySQL dump") || line.Contains("mysqldump")) return "mysqldump";
                    }
                }
            }
            catch { }
            return "mysqldump";
        }
    }
}
