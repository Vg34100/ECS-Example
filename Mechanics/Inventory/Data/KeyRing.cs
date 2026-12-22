using System.Collections.Generic;

namespace ECS_Base.Mechanics.Inventory.Data
{
    /// <summary>
    /// Dungeon keys: small keys counted per dungeon (used up by locked doors) and one great key flag per dungeon
    /// (opens the boss door, never used up). Plain data: serialize <see cref="Small"/> and <see cref="Great"/>.
    /// </summary>
    public sealed class KeyRing
    {
        public Dictionary<string, int> Small { get; set; } = new Dictionary<string, int>();
        public HashSet<string> Great { get; set; } = new HashSet<string>();

        public int SmallKeys(string dungeon) => dungeon != null && Small.TryGetValue(dungeon, out int n) ? n : 0;
        public void AddSmall(string dungeon, int count = 1) { if (dungeon != null) Small[dungeon] = SmallKeys(dungeon) + count; }

        /// <summary>Uses one small key of <paramref name="dungeon"/>; false when there is none.</summary>
        public bool TryUseSmall(string dungeon)
        {
            int n = SmallKeys(dungeon);
            if (n <= 0) return false;
            Small[dungeon] = n - 1;
            return true;
        }

        public bool HasGreat(string dungeon) => dungeon != null && Great.Contains(dungeon);
        public void AddGreat(string dungeon) { if (dungeon != null) Great.Add(dungeon); }
    }
}
