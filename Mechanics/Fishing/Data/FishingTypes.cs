using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Fishing.Data
{
    /// <summary>
    /// How one kind of fish behaves on the line. Pure numbers; the game owns names, coins, where and when it bites.
    /// </summary>
    public sealed class FishSpecies
    {
        public string Id = "";
        /// <summary>0..1: how hard its bursts pull (tension rise and line pulled out).</summary>
        public float Strength = .4f;
        /// <summary>Average bursts per second while hooked.</summary>
        public float BurstsPerSecond = .35f;
        /// <summary>How long one burst lasts (s).</summary>
        public float BurstSeconds = .9f;
        /// <summary>Size range (game units, e.g. cm); the shadow scales with it.</summary>
        public float MinSize = 10f, MaxSize = 20f;
        /// <summary>Swim speed (px/s) while approaching; wandering is slower.</summary>
        public float Speed = 40f;
        /// <summary>0..1: shy fish notice the lure from closer and need a twitch to come.</summary>
        public float Wariness = .3f;
        /// <summary>Seconds to strike after the real bite.</summary>
        public float HookWindow = .6f;
    }

    /// <summary>One entry of the pool a spot can spawn: a species and its weight (rarity).</summary>
    public readonly struct FishPoolEntry
    {
        public readonly FishSpecies Species;
        public readonly float Weight;
        public FishPoolEntry(FishSpecies species, float weight) { Species = species; Weight = weight; }
    }

    /// <summary>
    /// The water a session fishes in, side view (x right, y down): a box from <see cref="Left"/> to <see cref="Right"/>,
    /// surface at <see cref="Surface"/>, floor at <see cref="Bottom"/>. <see cref="Contains"/> narrows it to the real
    /// water (rocks inside the box); <see cref="Blocked"/> stops the lure in flight (walls, ground). Both optional.
    /// </summary>
    public sealed class FishingWater
    {
        public float Left, Right, Surface, Bottom;
        public Func<Vector2, bool> Contains;
        public Func<Vector2, bool> Blocked;

        public bool IsWater(Vector2 p) =>
            p.X >= Left && p.X <= Right && p.Y >= Surface && p.Y <= Bottom && (Contains == null || Contains(p));

        public bool IsBlocked(Vector2 p) => Blocked != null && Blocked(p);
    }

    /// <summary>Numbers for one session (gear changes some of them). Defaults are tuned for 32 px tiles at zoom 2.</summary>
    public sealed class FishingTuning
    {
        // Cast.
        /// <summary>Seconds for the power meter to go from empty to full (it then swings back).</summary>
        public float ChargeSeconds = 1.1f;
        public float AimMinDegrees = 10f, AimMaxDegrees = 65f, AimStartDegrees = 35f, AimDegreesPerSecond = 55f;
        public float CastMinSpeed = 110f, CastMaxSpeed = 330f, Gravity = 420f;
        public float MaxFlightSeconds = 4f;

        // Waiting.
        /// <summary>A strike with nothing biting pulls the lure this far toward you (and wakes up fish around it).</summary>
        public float TwitchDistance = 22f;
        public float NoticeRadius = 110f;
        /// <summary>Fish keep within this far under the surface (so their shadows show).</summary>
        public float MaxDepth = 80f;
        /// <summary>A twitch makes fish notice from this many times the radius.</summary>
        public float TwitchNoticeScale = 1.7f;
        /// <summary>Chance per second that a fish in range starts coming (so they don't all rush in).</summary>
        public float NoticePerSecond = 2f;
        public float BiteDistance = 7f;
        public int MinNibbles = 1, MaxNibbles = 3;
        public float NibbleGapMin = .55f, NibbleGapMax = 1.1f;
        /// <summary>After a fish flees it ignores the lure this long.</summary>
        public float FleeIgnoreSeconds = 5f;
        public int FishCount = 4;
        /// <summary>A caught or escaped fish is replaced after this long.</summary>
        public float RespawnSeconds = 4f;

        // Fight.
        public float ReelSpeed = 55f;
        public float StartTension = .35f;
        public float TensionReel = .42f;
        public float TensionBurstReeling = 1.1f;
        public float TensionBurstIdle = .32f;
        public float TensionDecay = .55f;
        /// <summary>Divides every tension rise (a stronger line).</summary>
        public float LineStrength = 1f;
        public float SnapSeconds = .45f;
        public float SlackLevel = .1f, SlackSeconds = 2.3f;
        public float BurstTellSeconds = .45f;
        /// <summary>px/s a burst at strength 1 pulls the fish away.</summary>
        public float BurstPull = 70f;
        public float CatchDistance = 12f;
    }

    public enum FishingState : byte { Aiming, Charging, Flying, Waiting, Hooked, Caught, Lost }

    public enum FishingLoss : byte { None, MissedWater, Snapped, Escaped }

    public enum FishMood : byte { Wander, Approach, Nibble, Bite, Flee, Hooked, Gone }

    public enum FightPhase : byte { Calm, Tell, Burst }

    /// <summary>What happened during the last <see cref="FishingSession.Step"/> (for sounds and pop-up text).</summary>
    [Flags]
    public enum FishingEvents
    {
        None = 0,
        Cast = 1, Splash = 2, MissedWater = 4, Twitch = 8, ReeledIn = 16,
        Nibble = 32, Bite = 64, TooEarly = 128, TooLate = 256, Hooked = 512,
        BurstTell = 1024, Burst = 2048, Snapped = 4096, Escaped = 8192, Caught = 16384,
    }

    /// <summary>One fish shadow in the water.</summary>
    public sealed class FishShadow
    {
        public FishSpecies Species;
        public Vector2 Position, Target;
        public float Size;
        public FishMood Mood;
        public float Timer, Ignore;
        public int NibblesLeft;
        /// <summary>-1 left, 1 right (for drawing).</summary>
        public int Facing = 1;
        /// <summary>0..1 where its size sits in its species range (bigger shadow).</summary>
        public float SizeT;
    }
}
