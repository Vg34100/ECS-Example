using System.Collections.Generic;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Chapter 1's level list (data in PipLevels.Rows.cs).</summary>
    public static partial class PipLevels
    {
        private static List<PipLevelDef> _all;

        public static IReadOnlyList<PipLevelDef> All
        {
            get
            {
                if (_all != null) return _all;
                var list = Create();
                foreach (var def in list)
                    if (def.Boss) def.Intro = PipStory.BossIntro;
                _all = list;
                return _all;
            }
        }

        /// <summary>Sunstones in the chapter (3 per main, secret and gauntlet level; none in the boss arena, trials or the bonus room).</summary>
        public static int TotalSunstones
        {
            get
            {
                int n = 0;
                foreach (var def in All) n += def.SunstoneCount;
                return n;
            }
        }

        public static PipLevelDef Get(string id)
        {
            foreach (var def in All) if (def.Id == id) return def;
            return null;
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return i;
            return -1;
        }
    }
}
