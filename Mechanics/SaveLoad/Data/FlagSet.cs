using System.Collections.Generic;

namespace ECS_Base.Mechanics.SaveLoad.Data
{
    /// <summary>
    /// Named one-way world flags ("chest opened", "wall blown", "boss beaten"), kept in a save. Keys are free-form
    /// strings; <see cref="Key"/> builds the usual "kind:place:x,y" shape.
    /// </summary>
    public sealed class FlagSet
    {
        public HashSet<string> Flags { get; set; } = new HashSet<string>();

        public bool Has(string flag) => flag != null && Flags.Contains(flag);
        /// <summary>Sets the flag; true if it was not set before.</summary>
        public bool Set(string flag) => flag != null && Flags.Add(flag);
        public int Count => Flags.Count;

        public static string Key(string kind, string place, int x, int y) => $"{kind}:{place}:{x},{y}";
    }
}
