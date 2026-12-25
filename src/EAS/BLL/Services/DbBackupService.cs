using EAS.DAL;
using EAS.DAL.Configuration;
using EAS.DAL.State;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using MySqlConnector;

namespace EAS.BLL.Services
{
    /// <summary>
    /// 数据库备份与恢复（对应 SRS 4.2(6) 可靠性要求）
    ///  - 备份优先调用 mysqldump，找不到时回退到内置导出（<see cref="DbExporter"/>）
    ///  - 恢复前自动做一次安全备份，任何异常都回滚提示
    ///  - 备份目录、mysqldump 路径等偏好写入配置项
    /// <para>本类只做"选引擎、编排顺序、读写配置、报进度"；具体如何把库写成 SQL 由 DAL 负责。</para>
    /// </summary>
    public static class DbBackupService
    {
        /// <summary>备份文件默认目录：程序目录\backup</summary>
        public static string DefaultBackupDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup"); }
        }

        /// <summary>当前使用的备份目录（可在界面中修改，写入配置项 BackupDirectory）</summary>
        public static string BackupDir
        {
            get
            {
                string dir = SystemService.Config("BackupDirectory", "");
                if (string.IsNullOrWhiteSpace(dir)) dir = DefaultBackupDir;
                try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
                catch { dir = DefaultBackupDir; try { Directory.CreateDirectory(dir); } catch { } }
                return dir;
            }
            set
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                if (!Directory.Exists(value)) Directory.CreateDirectory(value);
                SystemService.SetConfig("BackupDirectory", value);
            }
        }

        // ---------------- 连接串拆解 ----------------
        /// <summary>把当前连接串拆成 mysqldump 需要的各项；会话里没有时先从配置加载。</summary>
        private static MySqlConnectionStringBuilder Builder()
        {
            string info = AppState.DbConnectInfo;
            if (string.IsNullOrWhiteSpace(info))
            {
                DatabaseConfig.Load();
                info = AppState.DbConnectInfo;
            }
            if (string.IsNullOrWhiteSpace(info))
                throw new InvalidOperationException("尚未配置数据库连接，请先在“系统设置”中完成配置。");
            return new MySqlConnectionStringBuilder(info);
        }

        /// <summary>数据库名</summary>
        public static string DatabaseName
        {
            get { try { return Builder().Database; } catch { return ""; } }
        }

        // ---------------- mysqldump 探测 ----------------
        /// <summary>查找 mysqldump.exe；找不到返回 null</summary>
        public static string FindMysqldump()
        {
            // 1) 配置项显式指定
            string cfg = SystemService.Config("MysqldumpPath", "");
            if (!string.IsNullOrWhiteSpace(cfg) && File.Exists(cfg)) return cfg;

            // 2) PATH 中查找
            try
            {
                string pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (string d in pathVar.Split(Path.PathSeparator))
                {
                    if (string.IsNullOrWhiteSpace(d)) continue;
                    foreach (string exe in new[] { "mysqldump.exe", "mysqldump" })
                    {
                        try
                        {
                            string f = Path.Combine(d.Trim('"'), exe);
                            if (File.Exists(f)) return f;
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // 3) 常见安装位置
            var candidates = new List<string>();
            try
            {
                string pf   = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                foreach (string root in new[] { pf, pf86 })
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    string mysqlRoot = Path.Combine(root, "MySQL");
                    if (Directory.Exists(mysqlRoot))
                    {
                        try
                        {
                            foreach (string sub in Directory.GetDirectories(mysqlRoot))
                                candidates.Add(Path.Combine(sub, "bin", "mysqldump.exe"));
                        }
                        catch { }
                    }
                    candidates.Add(Path.Combine(root, "MySQL", "MySQL Server 8.0", "bin", "mysqldump.exe"));
                }
                foreach (string drive in new[] { "C:\\", "D:\\", "E:\\" })
                {
                    candidates.Add(drive + @"xampp\mysql\bin\mysqldump.exe");
                    candidates.Add(drive + @"wamp64\bin\mysql\mysql8.0.31\bin\mysqldump.exe");
                    candidates.Add(drive + @"phpstudy_pro\Extensions\MySQL8.0.12\bin\mysqldump.exe");
                }
            }
            catch { }

            foreach (string c in candidates)
            {
                try { if (File.Exists(c)) return c; }
                catch { }
            }
            return null;
        }

        /// <summary>是否有可用的 mysqldump</summary>
        public static bool HasMysqldump { get { return FindMysqldump() != null; } }

        // ---------------- 备份 ----------------
        /// <summary>
        /// 执行备份。返回生成的文件全路径。progress 回调用于界面刷新（文本）。
        /// </summary>
        public static string Backup(string targetFile, Action<string> progress = null)
        {
            if (string.IsNullOrWhiteSpace(targetFile))
                throw new ArgumentException("备份文件路径不能为空");

            string dir = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string dump = FindMysqldump();
            if (dump != null)
            {
                Report(progress, "正在调用 mysqldump 导出（引擎：mysqldump）…");
                RunMysqldump(dump, targetFile);
                if (!File.Exists(targetFile) || new FileInfo(targetFile).Length == 0)
                    throw new InvalidOperationException("mysqldump 未生成有效文件，请检查账号权限。");
                return targetFile;
            }

            Report(progress, "未找到 mysqldump，改用内置导出（逐表生成 SQL）…");
            DbExporter.Export(targetFile, progress);
            return targetFile;
        }

        private static void Report(Action<string> progress, string msg)
        {
            if (progress != null) progress(msg);
        }

        /// <summary>调用 mysqldump，密码通过临时 defaults 文件传入，避免出现在命令行/PID 中</summary>
        private static void RunMysqldump(string exe, string targetFile)
        {
            var b = Builder();
            string cnf = Path.Combine(Path.GetTempPath(), "srs_backup_" + Guid.NewGuid().ToString("N") + ".cnf");
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("[client]");
                sb.AppendLine("host=" + b.Server);
                sb.AppendLine("port=" + b.Port);
                sb.AppendLine("user=" + b.UserID);
                sb.AppendLine("password=\"" + (b.Password ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
                sb.AppendLine("default-character-set=utf8mb4");
                File.WriteAllText(cnf, sb.ToString(), new UTF8Encoding(false));

                var psi = new ProcessStartInfo
                {
                    FileName               = exe,
                    UseShellExecute        = false,
                    CreateNoWindow         = true,
                    RedirectStandardError  = true
                };
                psi.ArgumentList.Add("--defaults-extra-file=" + cnf);
                psi.ArgumentList.Add("--single-transaction");
                psi.ArgumentList.Add("--routines");
                psi.ArgumentList.Add("--triggers");
                psi.ArgumentList.Add("--events");
                psi.ArgumentList.Add("--default-character-set=utf8mb4");
                psi.ArgumentList.Add("--hex-blob");   // 二进制列转 0x.. 十六进制，避免按文本读取时被编码损坏
                psi.ArgumentList.Add("--skip-comments");
                psi.ArgumentList.Add("--databases");
                psi.ArgumentList.Add(b.Database);
                psi.ArgumentList.Add("--result-file=" + targetFile);

                using (var p = Process.Start(psi))
                {
                    string err = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(30 * 60 * 1000))
                    {
                        try { p.Kill(); } catch { }
                        throw new TimeoutException("mysqldump 执行超过 30 分钟，已中止。");
                    }
                    if (p.ExitCode != 0)
                        throw new InvalidOperationException("mysqldump 执行失败（退出码 " + p.ExitCode + "）：" + err.Trim());
                    if (!string.IsNullOrWhiteSpace(err))
                    {
                        // mysqldump 对部分权限不足会输出警告但成功，忽略
                    }
                }
            }
            finally
            {
                try { if (File.Exists(cnf)) File.Delete(cnf); } catch { }
            }
        }

        // ---------------- 备份列表 ----------------
        public static List<BackupFileInfo> ListBackups()
        {
            var list = new List<BackupFileInfo>();
            string dir = BackupDir;
            if (!Directory.Exists(dir)) return list;

            foreach (string f in Directory.GetFiles(dir, "*.sql"))
            {
                try
                {
                    var fi = new FileInfo(f);
                    string engine = DbExporter.DetectEngine(f);
                    if (fi.Name.StartsWith("auto_", StringComparison.OrdinalIgnoreCase))
                        engine = engine + "·自动";

                    list.Add(new BackupFileInfo
                    {
                        FileName   = fi.Name,
                        FullPath   = fi.FullName,
                        Size       = fi.Length,
                        CreateTime = fi.CreationTime,
                        Engine     = engine
                    });
                }
                catch { }
            }
            list.Sort((a, c) => c.CreateTime.CompareTo(a.CreateTime));
            return list;
        }

        /// <summary>生成建议文件名：edu_20261110_203015.sql</summary>
        public static string SuggestFileName(string prefix = "edu")
        {
            return prefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".sql";
        }

        // ---------------- 恢复 ----------------
        /// <summary>
        /// 恢复数据库。会先自动备份当前库到 auto_before_restore_*.sql。
        /// 返回自动备份文件路径（供界面提示）。
        /// </summary>
        public static string Restore(string backupFile, Action<string> progress = null)
        {
            if (string.IsNullOrWhiteSpace(backupFile) || !File.Exists(backupFile))
                throw new FileNotFoundException("备份文件不存在：" + backupFile);

            var fi = new FileInfo(backupFile);
            if (fi.Length == 0) throw new InvalidOperationException("备份文件为空，无法恢复。");

            // 1) 恢复前自动备份（安全网）
            string autoFile = Path.Combine(BackupDir, "auto_" + SuggestFileName("before_restore"));
            if (progress != null) progress("正在创建恢复前安全备份…");
            Backup(autoFile, progress);

            // 2) 执行脚本
            if (progress != null) progress("正在执行备份脚本，请勿关闭程序…");
            string script = File.ReadAllText(backupFile, new UTF8Encoding(false));

            using (var conn = DbClient.Open())
            {
                SqlScriptRunner.Execute(conn, script, timeoutSeconds: 3600);
            }
            return autoFile;
        }

        /// <summary>删除备份文件</summary>
        public static void DeleteBackup(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath)) return;
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
    }
}
