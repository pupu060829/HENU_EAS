using System;
using System.Collections.Generic;
using System.Text;
using MySqlConnector;

namespace EAS.DAL
{
    /// <summary>
    /// 逐句执行 .sql 脚本。
    /// <para>按分号切分语句，切分时跳过单引号、双引号、反引号包裹的文本与行注释、块注释，
    /// 因此字段值中出现分号不会把语句切断。</para>
    /// </summary>
    public static class SqlScriptRunner
    {
        /// <summary>执行整段脚本，返回累计受影响行数。</summary>
        public static int Execute(MySqlConnection conn, string script, int timeoutSeconds = 0)
        {
            if (conn == null) throw new ArgumentNullException(nameof(conn));
            if (string.IsNullOrWhiteSpace(script)) return 0;

            var statements = Split(script);
            if (statements.Count == 0) return 0;

            int affected = 0;
            using (var cmd = conn.CreateCommand())
            {
                if (timeoutSeconds > 0) cmd.CommandTimeout = timeoutSeconds;

                foreach (string sql in statements)
                {
                    cmd.CommandText = sql;
                    affected += cmd.ExecuteNonQuery();
                }
            }
            return affected;
        }

        /// <summary>把脚本拆成单条语句，空语句会被丢弃。</summary>
        public static List<string> Split(string script)
        {
            var result = new List<string>();
            var buffer = new StringBuilder();
            bool inSingle = false, inDouble = false, inBacktick = false;
            bool inLineComment = false, inBlockComment = false;

            for (int i = 0; i < script.Length; i++)
            {
                char c = script[i];
                char next = i + 1 < script.Length ? script[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') { inLineComment = false; buffer.Append(c); }
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; buffer.Append("*/"); i++; }
                    else buffer.Append(c);
                    continue;
                }

                if (inSingle)
                {
                    buffer.Append(c);
                    if (c == '\\' && next != '\0') { buffer.Append(next); i++; }
                    else if (c == '\'')
                    {
                        if (next == '\'') { buffer.Append(next); i++; }   // 转义的单引号
                        else inSingle = false;
                    }
                    continue;
                }

                if (inDouble)
                {
                    buffer.Append(c);
                    if (c == '\\' && next != '\0') { buffer.Append(next); i++; }
                    else if (c == '"') inDouble = false;
                    continue;
                }

                if (inBacktick)
                {
                    buffer.Append(c);
                    if (c == '`') inBacktick = false;
                    continue;
                }

                // ---- 普通状态 ----
                if (c == '-' && next == '-' && (i + 2 >= script.Length || char.IsWhiteSpace(script[i + 2])))
                {
                    inLineComment = true; i++; continue;
                }
                if (c == '#') { inLineComment = true; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; buffer.Append("/*"); i++; continue; }

                if (c == '\'') { inSingle = true; buffer.Append(c); continue; }
                if (c == '"')  { inDouble = true; buffer.Append(c); continue; }
                if (c == '`')  { inBacktick = true; buffer.Append(c); continue; }

                if (c == ';')
                {
                    Flush(result, buffer);
                    continue;
                }

                buffer.Append(c);
            }

            Flush(result, buffer);
            return result;
        }

        private static void Flush(List<string> target, StringBuilder buffer)
        {
            string sql = buffer.ToString().Trim();
            buffer.Clear();
            if (sql.Length > 0) target.Add(sql);
        }
    }
}
