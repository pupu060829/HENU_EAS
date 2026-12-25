using System;
using System.Security.Cryptography;
using System.Text;

namespace EAS.BLL.Security
{
    /// <summary>
    /// 密码哈希（BR-09 / 4.2(4) 加盐哈希要求）
    ///  - 新密码：PBKDF2-HMAC-SHA256，每个用户独立随机盐，10 万次迭代
    ///  - 存储格式：PBKDF2$迭代次数$盐(Base64)$哈希(Base64)
    ///  - 兼容历史数据：老版本 MD5(密码 + 固定盐) 截取 16 位，登录成功时自动升级为新格式
    /// </summary>
    public static class PasswordHasher
    {
        private const string Prefix = "PBKDF2";
        private const int Iterations = 100000;
        private const int SaltSize = 16;   // 128 bit
        private const int KeySize = 32;    // 256 bit

        /// <summary>生成新密码哈希</summary>
        public static string Hash(string password)
        {
            if (password == null) password = "";

            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] key;
            using (var kdf = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                key = kdf.GetBytes(KeySize);
            }

            return Prefix + "$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(key);
        }

        /// <summary>
        /// 校验密码。needUpgrade=true 表示命中的是历史 MD5 密文，调用方应把密文升级为新格式。
        /// </summary>
        public static bool Verify(string stored, string password, out bool needUpgrade)
        {
            needUpgrade = false;
            if (string.IsNullOrEmpty(stored)) return false;
            if (password == null) password = "";

            if (stored.StartsWith(Prefix + "$", StringComparison.Ordinal))
            {
                string[] parts = stored.Split('$');
                if (parts.Length != 4) return false;

                int iterations;
                if (!int.TryParse(parts[1], out iterations) || iterations <= 0) return false;

                byte[] salt, expected;
                try
                {
                    salt = Convert.FromBase64String(parts[2]);
                    expected = Convert.FromBase64String(parts[3]);
                }
                catch
                {
                    return false;
                }

                byte[] actual;
                using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                {
                    actual = kdf.GetBytes(expected.Length);
                }

                return FixedTimeEquals(actual, expected);
            }

            // 历史格式：MD5(密码 + 固定盐) 截取 16 位大写十六进制
            string legacy = LegacyPasswordDigest.PasswordMD5(password);
            if (string.Equals(legacy, stored, StringComparison.OrdinalIgnoreCase))
            {
                needUpgrade = true;
                return true;
            }
            return false;
        }

        /// <summary>是否为历史 MD5 密文</summary>
        public static bool IsLegacy(string stored)
        {
            return !string.IsNullOrEmpty(stored) && !stored.StartsWith(Prefix + "$", StringComparison.Ordinal);
        }

        /// <summary>密码复杂度校验：长度≥8，且同时包含字母与数字</summary>
        public static bool IsComplexEnough(string password, out string message)
        {
            message = null;
            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                message = "新密码长度至少 8 位。";
                return false;
            }

            bool hasLetter = false, hasDigit = false;
            foreach (char c in password)
            {
                if (char.IsLetter(c)) hasLetter = true;
                else if (char.IsDigit(c)) hasDigit = true;
            }

            if (!hasLetter || !hasDigit)
            {
                message = "新密码必须同时包含字母和数字。";
                return false;
            }
            return true;
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
