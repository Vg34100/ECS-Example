using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Components
{
    public struct UplinkZoneComponent
    {
        public string Name;
        public float Radius;
        public float Progress;      // 0 to 100
        public float ChargeRate;    // Progress added per second while player inside
        public float DecayRate;     // Progress lost per second while player outside
        public bool IsCaptured;
        public bool IsActive;
        public float PulseTimer;

        public UplinkZoneComponent(string name, float radius = 95f, float chargeRate = 18f, float decayRate = 6f)
        {
            Name = name;
            Radius = radius;
            Progress = 0f;
            ChargeRate = chargeRate;
            DecayRate = decayRate;
            IsCaptured = false;
            IsActive = true;
            PulseTimer = 0f;
        }
    }

    /// <summary>
    /// A beam between two points that blinks on a cycle: OFF, then a readable WARNING (thin flicker), then ON (hurts).
    /// <see cref="CycleTimer"/> runs 0..<see cref="CycleDuration"/>; ON is the last <see cref="OnDuration"/> seconds,
    /// WARNING the <see cref="WarningDuration"/> before it. CycleDuration 0 = always on.
    /// </summary>
    public struct HazardLaserComponent
    {
        public Vector2 Start;
        public Vector2 End;
        /// <summary>Damage per touch (the victim then gets i-frames, so standing in it costs about this much per second).</summary>
        public float Damage;
        public float Thickness;
        public bool IsActive;
        public bool IsWarning;
        public float SweepSpeed;
        public float SweepTimer;
        public float CycleTimer;
        public float CycleDuration;
        public float OnDuration;
        public float WarningDuration;
        /// <summary>REWRITE (Act II): the beam is yours. It no longer hurts the player and burns enemies it crosses while on.</summary>
        public bool Rewritten;

        public HazardLaserComponent(Vector2 start, Vector2 end, float damage = 1f, float thickness = 4f, float sweepSpeed = 0f,
            float cycleDuration = 0f, float onDuration = 0f, float warningDuration = .6f, float phaseOffset = 0f)
        {
            Start = start;
            End = end;
            Damage = damage;
            Thickness = thickness;
            SweepSpeed = sweepSpeed;
            SweepTimer = 0f;
            CycleDuration = cycleDuration;
            OnDuration = cycleDuration > 0f ? (onDuration > 0f ? Math.Min(onDuration, cycleDuration) : cycleDuration * .45f) : 0f;
            WarningDuration = cycleDuration > 0f ? Math.Min(warningDuration, cycleDuration - OnDuration) : 0f;
            CycleTimer = cycleDuration > 0f ? ((phaseOffset % cycleDuration) + cycleDuration) % cycleDuration : 0f;
            IsActive = cycleDuration <= 0f;
            IsWarning = false;
        }

        /// <summary>Phase for a timer value: (on, warning).</summary>
        public static (bool on, bool warning) Phase(float timer, float cycle, float on, float warning)
        {
            if (cycle <= 0f) return (true, false);
            float onStart = cycle - on;
            if (timer >= onStart) return (true, false);
            return (false, timer >= onStart - warning);
        }
    }

    public struct StoryPlayerStateComponent
    {
        public int Lives;

        public StoryPlayerStateComponent(int initialLives = 3)
        {
            Lives = initialLives;
        }
    }

    public struct ArenaStoryDestructibleNodeComponent
    {
        public int NodeKind; // 0 = Gate Generator, 1 = Carrier Pod, 2 = Sub-Core, 3 = Watcher Shield Pylon
        public int Index;
        public ArenaStoryDestructibleNodeComponent(int kind, int index)
        {
            NodeKind = kind;
            Index = index;
        }
    }

    public struct ArenaStoryCarrierComponent
    {
        public int Index;
        public float SpawnCooldown;
        public ArenaStoryCarrierComponent(int index, float initialCooldown = 3.5f)
        {
            Index = index;
            SpawnCooldown = initialCooldown;
        }
    }

    public struct ArenaStoryBlastGateComponent
    {
        public int GateId;
        public ArenaStoryBlastGateComponent(int gateId)
        {
            GateId = gateId;
        }
    }

    /// <summary>M2: a Shielder posted at a blast gate's generator (the bot and the radio look for it).</summary>
    public struct ArenaStoryGateGuardComponent { }
}
