using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Components
{
    /// <summary>
    /// A route marker the player flies to (FALSE SIGNAL). Reached once the player is inside <see cref="Radius"/>.
    /// <see cref="Genuine"/> = false marks a lure: it looks almost the same, but flickers in the false voice's colour.
    /// </summary>
    public struct StoryWaypointComponent
    {
        public float Radius;
        public bool Reached;
        public bool Genuine;
        public Color Color;
        public StoryWaypointComponent(float radius, bool genuine, Color color) { Radius = radius; Reached = false; Genuine = genuine; Color = color; }
    }

    /// <summary>A nest that keeps hatching enemies near itself while it lives (HIVE egg clusters).</summary>
    public struct StoryNestComponent
    {
        public ArenaEnemyRole Role;
        public int Brood;
        public float Interval;
        public float Timer;
        public StoryNestComponent(ArenaEnemyRole role, int brood, float interval, float firstDelay) { Role = role; Brood = brood; Interval = interval; Timer = firstDelay; }
    }

    /// <summary>One of LAST RELAY's three relays (also carries ArenaStoryRelayComponent and an UplinkZoneComponent).</summary>
    public struct StoryRelayLockComponent
    {
        public int Index;
        /// <summary>The lock has been announced (radio, flash).</summary>
        public bool Locked;
        public StoryRelayLockComponent(int index) { Index = index; Locked = false; }
    }

    /// <summary>LAST RELAY attacker: which relay it is sent against.</summary>
    public struct StoryRelayAssaultComponent
    {
        public int Relay;
        public StoryRelayAssaultComponent(int relay) { Relay = relay; }
    }
}
