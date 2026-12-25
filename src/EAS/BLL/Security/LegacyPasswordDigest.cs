using System;
using System.Security.Cryptography;
using System.Text;

namespace EAS.BLL.Security
{
    /// <summary>
    /// 旧版密码摘要的兼容实现。
    /// <para>历史数据中的密码为「GB2312 编码 + 固定后缀 + MD5」后截取中段十六进制，
    /// 新版已改用 PBKDF2；此处仅在老账号首次登录时用于比对，验证通过后即升级为新格式。</para>
    /// <para>新代码不要调用本类，请使用 <see cref="PasswordHasher"/>。</para>
    /// </summary>
    public static class LegacyPasswordDigest
    {
        /// <summary>旧版摘要使用的固定后缀，改动会导致历史账号无法登录。</summary>
        private const string LegacySuffix = "Okra-Remote";

        /// <summary>十六进制摘要总长度。</summary>
        private const int HexLength = 32;

        /// <summary>按指定位数返回旧版摘要（大写十六进制），位数超出 8~32 时按 16 位处理。</summary>
        public static string PasswordMD5(string password, int length = 16)
        {
            int take = length is >= 8 and <= 32 ? length : 16;
            string hex = DigestHex(password + LegacySuffix);
            return hex.Substring((HexLength - take) / 2, take);
        }

        /// <summary>任意字符串的旧版摘要，逻辑与历史实现保持一致（小写）。</summary>
        public static string MyTextMD5(string text, int length)
        {
            string hex = DigestHex(text).ToLowerInvariant();
            if (length is >= 8 and <= 32)
                return hex.Substring((HexLength - length) / 2, length);
            return hex.Substring(12, 8);
        }

        /// <summary>GB2312 编码器缓存（首次使用时解析，失败后不再重试）。</summary>
        private static Encoding _legacyEncoding;

        /// <summary>
        /// 历史摘要使用的编码。
        /// <para>.NET Core 默认不带代码页实现，直接 <c>Encoding.GetEncoding("GB2312")</c> 在非 Windows
        /// 或精简运行时上会抛 ArgumentException —— 那不是“密码错误”，而是登录流程直接崩溃，
        /// 所以这里先注册代码页提供程序，再退化为 UTF-8。</para>
        /// <para>纯 ASCII 口令（学号 / 工号，占历史账号的绝大多数）在两种编码下字节完全一致，
        /// 退化不影响可比对性；含中文的口令在老系统上本就不可能存在。</para>
        /// </summary>
        private static Encoding LegacyEncoding
        {
            get
            {
                if (_legacyEncoding != null) return _legacyEncoding;
                try
                {
                    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                    _legacyEncoding = Encoding.GetEncoding("GB2312");
                }
                catch (Exception)
                {
                    _legacyEncoding = new UTF8Encoding(false);
                }
                return _legacyEncoding;
            }
        }

        /// <summary>GB2312 编码后取 MD5，返回 32 位大写十六进制。</summary>
        private static string DigestHex(string source)
        {
            byte[] raw = LegacyEncoding.GetBytes(source);
            byte[] digest = MD5.HashData(raw);
            return Convert.ToHexString(digest);
        }
    }
}
