using EAS.DAL.Configuration;

namespace EAS.BLL.Services
{
    /// <summary>
    /// 连接参数：界面与持久化之间的契约。
    /// 界面只认这个类，不接触 DAL 的配置实现（<c>DbSettings</c> / <c>DatabaseConfig</c>）。
    /// </summary>
    public sealed class ConnectionSettings
    {
        public string Host     { get; set; }
        public string Port     { get; set; }
        public string User     { get; set; }
        public string Password { get; set; }
        public string Database { get; set; }

        /// <summary>默认值（与首次启动写入的配置一致）。</summary>
        public static ConnectionSettings Default() => From(DbSettings.CreateDefault());

        internal static ConnectionSettings From(DbSettings s)
        {
            if (s == null) return null;
            return new ConnectionSettings
            {
                Host     = s.Host,
                Port     = s.Port,
                User     = s.User,
                Password = s.Password,
                Database = s.Database,
            };
        }

        internal DbSettings ToDbSettings() => new DbSettings
        {
            Host     = Host ?? "",
            Port     = Port ?? "",
            User     = User ?? "",
            Password = Password ?? "",
            Database = Database ?? "",
        };
    }

    /// <summary>
    /// 连接设置的读写门面（对应登录页与"服务器设置"面板）。
    /// 负责：加载配置到会话、保存新配置并即时生效；文件格式与连接串拼装由 DAL 负责。
    /// </summary>
    public static class ConnectionSettingService
    {
        /// <summary>加载配置文件并返回可用配置；文件缺失时按默认值补齐（与原来 DatabaseConfig.Load 行为一致）。</summary>
        public static ConnectionSettings Load()
        {
            DatabaseConfig.Load();
            return ConnectionSettings.From(DatabaseConfig.Current) ?? ConnectionSettings.Default();
        }

        /// <summary>保存并立即生效（连接串写回会话，下次取连接即用新配置）。</summary>
        public static void Save(ConnectionSettings settings)
        {
            DatabaseConfig.Apply((settings ?? ConnectionSettings.Default()).ToDbSettings());
        }
    }
}
