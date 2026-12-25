using EAS.DAL.State;
using System;

namespace EAS.DAL.Configuration
{
    /// <summary>
    /// 数据库配置的运行时门面：负责加载、缓存并把连接串写入 AppState。
    /// 程序启动、登录前置检查与连接设置页均通过本类访问配置。
    /// </summary>
    public static class DatabaseConfig
    {
        /// <summary>当前生效的配置快照。</summary>
        public static DbSettings Current { get; private set; }

        /// <summary>
        /// 加载配置文件并刷新连接串。
        /// 配置文件不存在时写入默认值，保证后续流程拿得到可用连接串。
        /// </summary>
        public static void Load()
        {
            var cfg = DbSettings.Load(AppState.DbPath);

            if (cfg == null)
            {
                cfg = DbSettings.CreateDefault();
                try { cfg.Save(AppState.DbPath); } catch { }
            }

            Current = cfg;
            AppState.DbConnectInfo = cfg.BuildConnectionString();
        }

        /// <summary>保存新配置并立即生效（连接设置页使用）。</summary>
        public static void Apply(DbSettings cfg)
        {
            Current = cfg;
            cfg.Save(AppState.DbPath);
            AppState.DbConnectInfo = cfg.BuildConnectionString();
        }
    }
}
