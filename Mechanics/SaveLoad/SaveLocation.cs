using System;
using System.IO;

namespace ECS_Base.Mechanics.SaveLoad
{
    /// <summary>
    /// Folder every prototype saves into. Defaults to %LOCALAPPDATA%\ECS-Base; autoplay points it at a
    /// throwaway copy so playtests never touch real saves. Set it before the game starts.
    /// </summary>
    public static class SaveLocation
    {
        public static readonly string Default = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ECS-Base");

        public static string Root { get; set; } = Default;

        public static string File(string name) => Path.Combine(Root, name);
    }
}
