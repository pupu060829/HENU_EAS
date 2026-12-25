using System;
using System.IO;

namespace EAS.DAL.State
{
    /// <summary>当前登录会话的用户快照。登录成功后由登录页写入，主窗口与各业务页只读。</summary>
    public sealed class CurrentUser
    {
        public string UserId    { get; set; }
        public string LoginName { get; set; }
        public string Role      { get; set; }
        public string RealName  { get; set; }
        public string RefId     { get; set; }

        public override string ToString() => RealName + "(" + LoginName + ") - " + Role;
    }

    /// <summary>
    /// 进程级应用状态：数据库连接串、当前用户、启动阶段的开关标志。
    /// 仅在启动与登录阶段写入，业务页面只读取。
    /// </summary>
    public static class AppState
    {
        /// <summary>配置文件所在目录（相对于程序运行目录）。</summary>
        public const string ConfigFolder = "config";

        /// <summary>数据库配置文件完整路径。</summary>
        public static string DbPath { get; set; } =
            Path.Combine(Directory.GetCurrentDirectory(), ConfigFolder, "db_config.json");

        /// <summary>当前生效的 MySQL 连接串，由配置读取或连接设置页写入。</summary>
        public static string DbConnectInfo { get; set; }

        /// <summary>当前登录用户；未登录时为 null。</summary>
        public static CurrentUser CurrentLoginUser { get; set; }

        /// <summary>连接设置页是否已在本次会话中弹出过。</summary>
        public static bool DatabaseInfoShowStatus { get; set; }

        /// <summary>连接设置页强制显示标志。</summary>
        public static bool ServerSetPlanShow { get; set; }

        /// <summary>生成 8 位大写短标识，用于业务主键。</summary>
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();

        /// <summary>生成 32 位大写长标识。</summary>
        public static string NewLongId() => Guid.NewGuid().ToString("N").ToUpperInvariant();
    }
}
