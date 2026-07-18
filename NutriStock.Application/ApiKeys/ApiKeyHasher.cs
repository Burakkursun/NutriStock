using System;
using System.Security.Cryptography;
using System.Text;

namespace NutriStock.Application.ApiKeys
{
    // Faz 4E — API anahtarı üretme/doğrulama. Ham anahtar biçimi:
    //   nsk_<prefix8hex>.<secret40hex>
    // Yalnız gizli kısmın SHA-256 özeti saklanır (parola gibi).
    public static class ApiKeyHasher
    {
        public static (string rawKey, string prefix, string secretHash) Generate()
        {
            var prefix = "nsk_" + RandomHex(4);   // nsk_ + 8 hex
            var secret = RandomHex(20);            // 40 hex
            var raw = prefix + "." + secret;
            return (raw, prefix, Sha256(secret));
        }

        // "nsk_ab12cd34.xxxx" → (prefix, secret). Geçersizse null.
        public static (string prefix, string secret)? Parse(string? rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey)) return null;
            var dot = rawKey.IndexOf('.');
            if (dot <= 0 || dot >= rawKey.Length - 1) return null;
            return (rawKey.Substring(0, dot), rawKey.Substring(dot + 1));
        }

        public static string Sha256(string s)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
        }

        public static bool Verify(string secret, string storedHash)
        {
            var computed = Sha256(secret);
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(computed),
                Encoding.UTF8.GetBytes(storedHash ?? string.Empty));
        }

        private static string RandomHex(int bytes)
        {
            var buf = RandomNumberGenerator.GetBytes(bytes);
            var sb = new StringBuilder(bytes * 2);
            foreach (var b in buf) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
