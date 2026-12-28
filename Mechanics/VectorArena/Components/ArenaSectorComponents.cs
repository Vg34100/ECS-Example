using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>Where a sector's walls are: Open (none or not built), Rising (outlines, turning solid), Up, Lowered (boss fight).</summary>
    public enum ArenaSectorPhase { Open, Rising, Up, Lowered }

    /// <summary>vr2 sectors: the run's applied sector (on the run entity). Applied -1 = nothing yet.</summary>
    public struct ArenaSectorStateComponent
    {
        public int Applied;
        public ArenaSectorPhase Phase;
        public float Timer, Duration;
        public float StrikeTimer;
        public bool Transition;
        public ArenaSectorStateComponent(int applied) { Applied = applied; Phase = ArenaSectorPhase.Open; Timer = 0f; Duration = 0f; StrikeTimer = 0f; Transition = false; }
    }

    /// <summary>A wall raised by the current sector.</summary>
    public struct ArenaSectorWallComponent { public int Sector; public ArenaSectorWallComponent(int sector) { Sector = sector; } }
    /// <summary>A sector hazard entity (laser) removed with the walls.</summary>
    public struct ArenaSectorHazardComponent { }

    /// <summary>BOMBARD: a strike falling on <see cref="Center"/> after its warning.</summary>
    public struct ArenaSectorStrikeComponent
    {
        public Vector2 Center;
        public float Remaining, Warning, Radius;
        public ArenaSectorStrikeComponent(Vector2 center, float warning, float radius) { Center = center; Remaining = warning; Warning = warning; Radius = radius; }
    }

    /// <summary>The shared darkness (sector BLACKOUT, event BLACKOUT): who wants it on, and whether the ship's light was ours.</summary>
    public struct ArenaDarknessOwnersComponent
    {
        public bool Sector, Event, AddedShipLight;
    }

    /// <summary>The run's current event and its bookkeeping (on the run entity).</summary>
    public struct ArenaRunEventStateComponent
    {
        public int SeenWave;
        /// <summary>The event running this wave (-1 none) and the wave it runs on.</summary>
        public int Active, ActiveWave;
        public string LastId;
        public int LastWave;
        public int ForcedElites, EliteHuntKilled;
        public bool BountyPending, BountyClaimed;
        public ArenaRunEventStateComponent(int unused) { SeenWave = 0; Active = -1; ActiveWave = -1; LastId = null; LastWave = -1; ForcedElites = 0; EliteHuntKilled = 0; BountyPending = false; BountyClaimed = false; }
    }

    /// <summary>Extra score earned this run by events, bounties and elites (added to the run's score).</summary>
    public struct ArenaRunExtrasComponent { public float BonusScore; }

    /// <summary>The BOUNTY target.</summary>
    public struct ArenaBountyComponent { }

    /// <summary>A queue of announcements (sector, event, new contact) shown one after another as a title card.</summary>
    public sealed class ArenaAnnouncementQueue
    {
        public readonly Queue<ArenaAnnouncement> Pending = new();
        public ArenaAnnouncement Current;
        public float Time;
    }

    public sealed class ArenaAnnouncement
    {
        public string Kicker = "", Title = "", Subtitle = "";
        public Color Accent = Color.White;
        public float Seconds = 2.6f;
    }

    public struct ArenaAnnouncerComponent
    {
        public ArenaAnnouncementQueue Queue;
        public ArenaAnnouncerComponent(ArenaAnnouncementQueue queue) { Queue = queue; }
    }
}
