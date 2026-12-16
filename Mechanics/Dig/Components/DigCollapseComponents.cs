using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// A prop (prison-issue steel strut) standing in air column <see cref="X"/> from row <see cref="Top"/> to
    /// <see cref="Bottom"/>: its foot presses the floor cells under it, its head plate the ceiling cells over it, and
    /// the stress pass treats the head as resting on whatever holds the foot. Not solid (you walk through it).
    /// Breaks when its floor or ceiling is dug away, in a blast, under a falling slab, or after enemies chew on it.
    /// </summary>
    public struct DigSupportComponent
    {
        public int X;
        /// <summary>First air row under the ceiling (the ceiling cell is Top - 1).</summary>
        public int Top;
        /// <summary>Last air row over the floor (the floor cell is Bottom + 1).</summary>
        public int Bottom;
        public float Health;
        /// <summary>Seconds since it went up (art: the head plate settles).</summary>
        public float Age;

        public DigSupportComponent(int x, int top, int bottom, float health)
        {
            X = x;
            Top = top;
            Bottom = bottom;
            Health = health;
            Age = 0f;
        }
    }

    /// <summary>One entity per run: the cave-in state (DigCollapse). The class instance is shared by every copy.</summary>
    public struct DigCollapseComponent
    {
        public DigCollapseState State;

        public DigCollapseComponent(DigCollapseState state) { State = state; }
    }

    /// <summary>Cells that are cracking and will fall together (DigCollapse pending groups).</summary>
    public sealed class DigPendingCollapse
    {
        public readonly List<int> Cells = new List<int>();
        public float Start;
        public float LastAdd;
        public float FireAt;
        public bool Loose;
        /// <summary>Warning multiplier from the material (crystal snaps sooner).</summary>
        public float WarningScale = 1f;
        public bool Creaked;
        public bool Blasted;
        public float BlastFireAt;
        /// <summary>A bomb brought this down (it was in a blast's reach): the slab's outline flickers before it drops (DigBombRenderSystem).</summary>
        public bool FromBlast;

        public float Progress(float now) => FireAt <= Start ? 1f : System.Math.Clamp((now - Start) / (FireAt - Start), 0f, 1f);
    }

    /// <summary>
    /// Per-map stress bookkeeping. <see cref="Stress"/> per cell: 255 air, 254 solid with no support path, else the
    /// sideways distance (px) to the nearest grounded column. <see cref="Baseline"/>: the stress a cell had when the
    /// map was made (it holds up to that; 0 for rubble and anything a bomb shook). <see cref="Flags"/>:
    /// <see cref="Loose"/> (rubble that fell and landed: weaker), <see cref="Shaken"/> (fractured by a bomb: its span is
    /// cut to <see cref="Data.DigStressTable.BlastSpanScale"/>).
    /// </summary>
    public sealed class DigCollapseState
    {
        public const byte Air = 255, Unsupported = 254;
        public const byte Loose = 2;
        public const byte Shaken = 4;

        /// <summary>The map these arrays belong to (a new map array = start over).</summary>
        public byte[] Cells;
        public int Width, Height;
        public byte[] Stress;
        public byte[] Flags;
        public byte[] Baseline;
        public bool Initialized;
        /// <summary>LOAD-BEARING rock (the hook). Off = the simple "enough solid neighbours" rule, still with falling bodies.</summary>
        public bool LoadBearing = true;
        public float Time;
        public readonly List<DigPendingCollapse> Pending = new List<DigPendingCollapse>();
        public readonly Dictionary<int, DigPendingCollapse> Owner = new Dictionary<int, DigPendingCollapse>();
        public readonly HashSet<int> SeenExplosions = new HashSet<int>();
        /// <summary>Recent blasts (centre, reach, time): new failing groups in reach are marked <see cref="DigPendingCollapse.FromBlast"/>.</summary>
        public readonly List<(Microsoft.Xna.Framework.Vector2 Center, float Radius, float Time)> RecentBlasts = new();
        /// <summary>Cells the last tick's stress pass looked at (0 = nothing changed: a still map costs nothing).</summary>
        public int LastRecomputeCells;
        public int BodiesSpawned;
        public int CollapsesFired;
        /// <summary>Windows recomputed per tick at most (the rest wait for the next tick).</summary>
        public int MaxWindowsPerTick = 8;

        public bool IsPending(int index) => Owner.ContainsKey(index);
    }

    /// <summary>Session choice for the LOAD-BEARING hook, kept by the config across the per-screen world rebuilds (F7, scenario stress:off).</summary>
    public sealed class DigCollapsePreference
    {
        public bool LoadBearing = true;
    }
}
