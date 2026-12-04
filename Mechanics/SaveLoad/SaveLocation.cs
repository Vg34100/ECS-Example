using System;
using System.IO;

namespace ECS_Base.Mechanics.SaveLoad
{
    /// <summary>
    /// Folder the running game saves into. Test-bed prototypes share %LOCALAPPDATA%\ECS-Base; a prototype that is
    /// its own game (GameConfigs.IGameIdentity) gets its own folder via <see cref="UseAppFolder"/>. Autoplay then points
    /// <see cref="Root"/> at a throwaway copy of <see cref="Default"/> so playtests never touch real saves.
    /// Set it before the game starts.
    /// </summary>
    public static class SaveLocation
    {
        public static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static readonly string SharedFolder = Path.Combine(LocalAppData, "ECS-Base");

        /// <summary>The real save folder for this run (before any autoplay sandboxing).</summary>
        public static string Default { get; private set; } = SharedFolder;

        public static string Root { get; set; } = SharedFolder;

        public static string File(string name) => Path.Combine(Root, name);

        /// <summary>
        /// Switches to %LOCALAPPDATA%\<paramref name="folder"/>, first copying <paramref name="legacyFiles"/> over from the
        /// shared ECS-Base folder if the new folder has none of them yet. The old files are left where they were.
        /// </summary>
        public static void UseAppFolder(string folder, string[] legacyFiles)
        {
            string target = Path.Combine(LocalAppData, folder);
            int copied = MigrateLegacy(SharedFolder, target, legacyFiles);
            if (copied > 0) Console.WriteLine($"[save] copied {copied} save file(s) from {SharedFolder} to {target}");
            Default = target;
            Root = target;
        }

        /// <summary>Copies <paramref name="files"/> (and their .bak) from <paramref name="from"/> into <paramref name="to"/>
        /// unless <paramref name="to"/> already has any of them. Returns how many files were copied.</summary>
        public static int MigrateLegacy(string from, string to, string[] files)
        {
            if (files == null || files.Length == 0 || !Directory.Exists(from)) return 0;
            foreach (var name in files)
                if (System.IO.File.Exists(Path.Combine(to, name))) return 0;
            int copied = 0;
            foreach (var name in files)
                foreach (var candidate in new[] { name, name + ".bak" })
                {
                    string source = Path.Combine(from, candidate);
                    if (!System.IO.File.Exists(source)) continue;
                    Directory.CreateDirectory(to);
                    System.IO.File.Copy(source, Path.Combine(to, candidate), overwrite: false);
                    copied++;
                }
            return copied;
        }
    }
}
