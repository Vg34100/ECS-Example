using System;
using System.Globalization;

namespace ECS_Base.Mechanics.RunModes.Data
{
    /// <summary>
    /// A short code for a seeded run's result that people can paste to compare ("261227-48210-W14-NDL-7K3Q"): the day
    /// (yymmdd), the score, the wave, a short tag the game picks (a ship) and a 4-character check so a typo or a casual
    /// edit shows. Offline and not secure: it proves nothing to a determined cheat, it only keeps honest comparisons tidy.
    /// </summary>
    public static class RunShareCode
    {
        private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // no 0/O, 1/I

        public static string Encode(int day, int score, int wave, string tag, string salt = "")
        {
            string body = Body(day, score, wave, tag);
            return body + "-" + Check(body, salt);
        }

        /// <summary>Reads a code back; false when it is malformed or its check does not match.</summary>
        public static bool TryDecode(string code, out int day, out int score, out int wave, out string tag, string salt = "")
        {
            day = 0; score = 0; wave = 0; tag = "";
            if (string.IsNullOrWhiteSpace(code)) return false;
            var parts = code.Trim().ToUpperInvariant().Split('-');
            if (parts.Length != 5 || parts[0].Length != 6 || parts[2].Length < 2 || parts[2][0] != 'W') return false;
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int yymmdd)) return false;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out score)) return false;
            if (!int.TryParse(parts[2].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out wave)) return false;
            tag = parts[3];
            day = 20000000 + yymmdd;
            string body = Body(day, score, wave, tag);
            return Check(body, salt) == parts[4];
        }

        private static string Body(int day, int score, int wave, string tag)
        {
            string shortTag = Tag(tag);
            return $"{day % 1000000:000000}-{Math.Max(0, score)}-W{Math.Max(0, wave)}-{shortTag}";
        }

        /// <summary>The tag as it appears in a code: up to three letters or digits, upper case ("X" when empty).</summary>
        public static string Tag(string tag)
        {
            var chars = new System.Text.StringBuilder();
            foreach (char c in (tag ?? "").ToUpperInvariant())
                if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') { chars.Append(c); if (chars.Length == 3) break; }
            return chars.Length == 0 ? "X" : chars.ToString();
        }

        private static string Check(string body, string salt)
        {
            int hash = DateSeed.Seed(DateSeed.StableHash(body), DateSeed.StableHash(salt ?? ""));
            var chars = new char[4];
            for (int i = 0; i < 4; i++) { chars[i] = Alphabet[hash & 31]; hash >>= 5; }
            return new string(chars);
        }
    }
}
