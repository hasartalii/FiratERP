using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FiratERP.Core.Logic
{
    /// <summary>
    /// Zaman tabanlı tek kullanımlık kod (RFC 6238: SHA-1, 30 saniye, 6 hane). Microsoft Authenticator ve
    /// aynı standardı kullanan diğer doğrulama uygulamalarıyla çalışır; internet bağlantısı gerekmez.
    /// </summary>
    public static class Totp
    {
        public const int StepSeconds = 30;
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public static string NewSecret() => ToBase32(RandomNumberGenerator.GetBytes(20));
        public static long StepOf(DateTime utc) => (long)Math.Floor((utc - DateTime.UnixEpoch).TotalSeconds) / StepSeconds;
        public static int SecondsLeft(DateTime utc) => StepSeconds - (int)((long)(utc - DateTime.UnixEpoch).TotalSeconds % StepSeconds);

        public static string Code(byte[] key, long step, int digits = 6)
        {
            var msg = BitConverter.GetBytes(step); if (BitConverter.IsLittleEndian) Array.Reverse(msg);
            var h = HMACSHA1.HashData(key, msg); int o = h[^1] & 15, v = (h[o] & 127) << 24 | h[o + 1] << 16 | h[o + 2] << 8 | h[o + 3];
            return (v % (int)Math.Pow(10, digits)).ToString().PadLeft(digits, '0');
        }

        /// <summary>Kodu doğrular. Saat farkı için bir önceki ve bir sonraki adım da kabul edilir; kullanılmış adım (lastStep ve öncesi) reddedilir. Geçersizse null.</summary>
        public static long? Verify(string secret, string code, DateTime utc, long lastStep)
        {
            code = new string((code ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray()); if (code.Length != 6 || !code.All(char.IsAsciiDigit)) return null; var key = FromBase32(secret); long now = StepOf(utc), found = -1;
            for (long s = now - 1; s <= now + 1; s++) if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(key, s)), Encoding.ASCII.GetBytes(code)) && s > lastStep) found = s;
            return found < 0 ? null : found;
        }

        /// <summary>Doğrulama uygulamasının QR koddan okuduğu adres.</summary>
        public static string Uri(string issuer, string account, string secret) => $"otpauth://totp/{System.Uri.EscapeDataString(issuer)}:{System.Uri.EscapeDataString(account)}?secret={secret}&issuer={System.Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period={StepSeconds}";

        public static string ToBase32(byte[] data)
        {
            var b = new StringBuilder(); int buf = 0, bits = 0; foreach (var x in data) { buf = buf << 8 | x; bits += 8; while (bits >= 5) { b.Append(Alphabet[buf >> bits - 5 & 31]); bits -= 5; } buf &= (1 << bits) - 1; }
            if (bits > 0) b.Append(Alphabet[buf << 5 - bits & 31]); return b.ToString();
        }
        public static byte[] FromBase32(string s)
        {
            var o = new List<byte>(); int buf = 0, bits = 0; foreach (var c in s.ToUpperInvariant()) { int v = Alphabet.IndexOf(c); if (v < 0) continue; buf = buf << 5 | v; bits += 5; if (bits >= 8) { o.Add((byte)(buf >> bits - 8)); bits -= 8; } buf &= (1 << bits) - 1; }
            return o.ToArray();
        }
    }

    /// <summary>Doğrulama uygulaması eşleştirmelerinin saklandığı yer.</summary>
    public interface ITwoFactorStore
    {
        bool IsEnrolled(string userId);
        string? SecretOf(string userId);
        long LastStepOf(string userId);
        void SaveLastStep(string userId, long step);
        /// <summary>Eşleştirmeyi kaydeder; kurtarma kodları yalnız özet olarak tutulur.</summary>
        void Enroll(string userId, string secret, long step, IReadOnlyList<string> recoveryCodes);
        /// <summary>Kurtarma kodunu harcar. Geçerliyse true.</summary>
        bool UseRecovery(string userId, string code);
    }
}
