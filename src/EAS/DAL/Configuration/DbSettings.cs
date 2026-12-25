using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MySqlConnector;

namespace EAS.DAL.Configuration
{
    /// <summary>
    /// 数据库连接配置，与 config/db_config.json 一一对应。
    /// 键名沿用既有配置文件，升级后无需重填。
    /// </summary>
    public sealed record DbSettings
    {
        [JsonPropertyName("ServerAddress")]
        public string Host { get; init; } = "localhost";

        [JsonPropertyName("ServerPort")]
        public string Port { get; init; } = "3306";

        [JsonPropertyName("DbUser")]
        public string User { get; init; } = "root";

        [JsonPropertyName("DbPassword")]
        public string Password { get; init; } = "";

        [JsonPropertyName("DbName")]
        public string Database { get; init; } = "educational_sys";

        /// <summary>出厂默认值，首次启动时落盘。</summary>
        public static DbSettings CreateDefault() => new DbSettings();

        /// <summary>按当前字段拼装 MySQL 连接串。</summary>
        public string BuildConnectionString()
        {
            var b = new MySqlConnectionStringBuilder
            {
                Server = string.IsNullOrWhiteSpace(Host) ? "localhost" : Host.Trim(),
                Port = uint.TryParse(Port, out var p) ? p : 3306u,
                UserID = User ?? string.Empty,
                Password = Password ?? string.Empty,
                Database = Database ?? string.Empty,
                CharacterSet = "utf8mb4"
            };
            return b.ConnectionString;
        }

        /// <summary>读取配置；文件缺失、为空或格式错误时返回 null。</summary>
        public static DbSettings Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonSerializer.Deserialize<DbSettings>(json);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>写入配置，目录不存在时自动创建。</summary>
        public void Save(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var opt = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(path, JsonSerializer.Serialize(this, opt));
        }
    }
}
