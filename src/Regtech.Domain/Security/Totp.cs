using System;
using System.Security.Cryptography;
using System.Text;

namespace Regtech.Domain.Security
{
    /// <summary>
    /// Time-based one-time passwords (RFC 6238, HMAC-SHA1, 30-second steps, 6 digits), the parameters every common
    /// authenticator app uses. Pure: the caller supplies the time and remembers the last accepted step (replay protection).
    /// </summary>
    public static class Totp
    {
        public const int StepSeconds = 30;
        public const int Digits = 6;
        public const int KeyBytes = 20;

        /// <summary>Steps accepted either side of the current one, for clock drift between the server and the phone.</summary>
        public const int AllowedDriftSteps = 1;

        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static byte[] NewKey()
        {
            var key = new byte[KeyBytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
            return key;
        }

        public static long TimeStep(DateTime utc)
        {
            if (utc.Kind != DateTimeKind.Utc) throw new ArgumentException("UTC time required.", nameof(utc));
            return (long)Math.Floor((utc - Epoch).TotalSeconds / StepSeconds);
        }

        /// <summary>The code for a time step, with the given number of digits (6 normally; 8 for the RFC test vectors).</summary>
        public static string Code(byte[] key, long step, int digits = Digits)
        {
            if (key == null || key.Length == 0) throw new ArgumentException("A key is required.", nameof(key));
            if (digits < 6 || digits > 8) throw new ArgumentOutOfRangeException(nameof(digits));

            var counter = new byte[8];
            for (var i = 7; i >= 0; i--)
            {
                counter[i] = (byte)(step & 0xFF);
                step >>= 8;
            }

            byte[] hash;
            using (var hmac = new HMACSHA1(key)) hash = hmac.ComputeHash(counter);

            var offset = hash[hash.Length - 1] & 0x0F;
            var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
            var modulus = 1;
            for (var i = 0; i < digits; i++) modulus *= 10;
            return (binary % modulus).ToString().PadLeft(digits, '0');
        }

        /// <summary>
        /// Checks a code against the steps around <paramref name="utc"/>. Returns the matching step, or null.
        /// A step at or before <paramref name="lastAcceptedStep"/> is never accepted again (a code works once).
        /// </summary>
        public static long? Verify(byte[] key, string code, DateTime utc, long? lastAcceptedStep)
        {
            code = Normalise(code);
            if (code == null || code.Length != Digits) return null;

            var current = TimeStep(utc);
            for (var step = current - AllowedDriftSteps; step <= current + AllowedDriftSteps; step++)
            {
                if (lastAcceptedStep.HasValue && step <= lastAcceptedStep.Value) continue;
                if (FixedTimeEquals(Code(key, step), code)) return step;
            }
            return null;
        }

        /// <summary>The otpauth URI that authenticator apps accept (manual entry or a QR code made by the user's own tool).</summary>
        public static string ProvisioningUri(string issuer, string account, byte[] key)
        {
            var label = Uri.EscapeDataString(issuer) + ":" + Uri.EscapeDataString(account);
            return "otpauth://totp/" + label + "?secret=" + Base32.Encode(key) + "&issuer=" + Uri.EscapeDataString(issuer) +
                "&algorithm=SHA1&digits=" + Digits + "&period=" + StepSeconds;
        }

        /// <summary>Digits only, spaces and dashes removed; null if anything else is present.</summary>
        public static string Normalise(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var sb = new StringBuilder(code.Length);
            foreach (var c in code)
            {
                if (c == ' ' || c == '-') continue;
                if (c < '0' || c > '9') return null;
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }

    /// <summary>RFC 4648 Base32 without padding, as used in otpauth URIs.</summary>
    public static class Base32
    {
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public static string Encode(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var sb = new StringBuilder((data.Length * 8 + 4) / 5);
            int buffer = 0, bits = 0;
            foreach (var b in data)
            {
                buffer = ((buffer << 8) | b) & 0xFFFF;
                bits += 8;
                while (bits >= 5)
                {
                    sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }
            if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        public static byte[] Decode(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            text = text.Replace(" ", "").TrimEnd('=').ToUpperInvariant();
            var output = new byte[text.Length * 5 / 8];
            int buffer = 0, bits = 0, index = 0;
            foreach (var c in text)
            {
                var value = Alphabet.IndexOf(c);
                if (value < 0) throw new FormatException("Not a Base32 string.");
                buffer = ((buffer << 5) | value) & 0xFFFF;
                bits += 5;
                if (bits >= 8)
                {
                    output[index++] = (byte)((buffer >> (bits - 8)) & 0xFF);
                    bits -= 8;
                }
            }
            return output;
        }
    }
}
