using System;
using System.Collections.Generic;
using System.IO;

namespace ECS_Base.Mechanics.SaveLoad
{
    /// <summary>
    /// Crash- and corruption-safe save files.
    /// Write: to "x.tmp", then swap it in, keeping the previous good file as "x.bak".
    /// Read: if "x" can't be parsed it is set aside as "x.corrupt-&lt;time&gt;" (never overwritten),
    /// then "x.bak" is tried. Every recovery is recorded in <see cref="Notices"/> so the game can tell the player.
    /// </summary>
    public static class SafeSaveFile
    {
        private static readonly List<string> _notices = new List<string>();

        /// <summary>Human-readable notes about recovered or lost saves since the last <see cref="TakeNotices"/>.</summary>
        public static IReadOnlyList<string> Notices => _notices;

        public static string[] TakeNotices()
        {
            var taken = _notices.ToArray();
            _notices.Clear();
            return taken;
        }

        public static void Write(string path, string contents)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, contents);
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak", ignoreMetadataErrors: true);
            else
                File.Move(temp, path);
        }

        /// <summary>
        /// Reads and parses <paramref name="path"/>, falling back to its backup.
        /// Returns false when neither exists or both are unreadable (caller uses defaults).
        /// <paramref name="parse"/> should throw (or return null) on bad data.
        /// </summary>
        public static bool TryRead<T>(string path, Func<string, T> parse, out T value)
        {
            value = default;
            bool mainExisted = File.Exists(path);
            if (mainExisted && TryParse(path, parse, out value)) return true;

            string label = Path.GetFileName(path);
            if (mainExisted) Quarantine(path);

            string backup = path + ".bak";
            if (File.Exists(backup) && TryParse(backup, parse, out value))
            {
                if (mainExisted) _notices.Add($"{label} was damaged. Restored the previous save.");
                return true;
            }
            if (mainExisted) _notices.Add($"{label} was damaged and had no usable backup. It was kept aside; starting fresh.");
            return false;
        }

        private static bool TryParse<T>(string file, Func<string, T> parse, out T value)
        {
            try
            {
                value = parse(File.ReadAllText(file));
                return value != null;
            }
            catch
            {
                value = default;
                return false;
            }
        }

        private static void Quarantine(string path)
        {
            try
            {
                string target = $"{path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Move(path, target);
                Console.WriteLine($"[save] {Path.GetFileName(path)} could not be read; kept as {Path.GetFileName(target)}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[save] could not set aside damaged {path}: {ex.Message}");
            }
        }
    }
}
