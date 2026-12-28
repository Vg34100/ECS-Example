using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>Where the run is on the finish line.</summary>
    public enum ArenaFinaleStage
    {
        /// <summary>Normal waves (no final fight running).</summary>
        None,
        /// <summary>The final boss is up.</summary>
        Fighting,
        /// <summary>The final boss is down; the wreck plays out before the panel.</summary>
        Defeated,
        /// <summary>RUN COMPLETE panel.</summary>
        Victory,
        /// <summary>CASH OUT or LOOP cards.</summary>
        Choice,
        /// <summary>Pick 1 of 3 loop modifiers.</summary>
        Pick,
        /// <summary>CASH OUT chosen: the run is over (results screen).</summary>
        CashedOut,
    }

    /// <summary>The run's finish-line state (on the run entity; Arcade modes with a finale only).</summary>
    public struct ArenaFinaleRunComponent
    {
        public ArenaFinaleStage Stage;
        public float StageTimer;
        /// <summary>Final bosses beaten this run (the loop being played is LoopsCompleted + 1).</summary>
        public int LoopsCompleted;
        /// <summary>Picked loop modifiers, 4 bits per modifier (ArenaLoopModifiers).</summary>
        public ulong Stacks;
        /// <summary>The live final fight.</summary>
        public int FinalBossId;
        public ArenaBossKind FinalKind;
        public bool FinalIsSecret;
        /// <summary>The wave the current final fight started on (it never spawns twice for one wave).</summary>
        public int FinalWaveSpawned;
        /// <summary>Repair capsules collected before this loop started, and waves really played in it (secret rule).</summary>
        public int CapsulesAtLoopStart;
        public int WavesPlayedThisLoop;
        public int LastWaveSeen;
        public bool HintShownThisLoop;
        /// <summary>CORE the run's beaten final bosses pay at settle (before multipliers).</summary>
        public int BankedCompletionCore;
        /// <summary>Selection on the CHOICE / PICK cards.</summary>
        public int Selection;
        /// <summary>The 3 loop modifiers on offer (indices; -1 = none).</summary>
        public int OfferA, OfferB, OfferC;
        /// <summary>Banner on screen: text, sub line, seconds left.</summary>
        public string Banner, BannerSub;
        public float BannerTimer;
        public Color BannerColor;
        /// <summary>Radio line on screen (secret hint): seconds left.</summary>
        public float RadioTimer;
        /// <summary>Forced next final boss (footage / tests); null = roll.</summary>
        public ArenaBossKind? ForcedFinal;
        /// <summary>The run's VOLTAGE tier was completed by the last final fight (results line).</summary>
        public bool TierCompletedNow;

        public static ArenaFinaleRunComponent Fresh() => new() { Stage = ArenaFinaleStage.None, OfferA = -1, OfferB = -1, OfferC = -1, BannerColor = Color.White };

        public readonly int[] Offers()
        {
            var list = new System.Collections.Generic.List<int>(3);
            foreach (int offer in new[] { OfferA, OfferB, OfferC }) if (offer >= 0) list.Add(offer);
            return list.ToArray();
        }

        public readonly bool IsModal => Stage is ArenaFinaleStage.Victory or ArenaFinaleStage.Choice or ArenaFinaleStage.Pick;
    }

    /// <summary>Marks the finale's menu entity (CASH OUT / LOOP and modifier cards).</summary>
    public struct ArenaFinaleMenuComponent { }

    /// <summary>A part of THE ARCHITECT. Its behavior is in ArenaArchitectSystem.</summary>
    public enum ArchitectPart { LeftHand, RightHand, MidHand, Eye, Core }

    public enum ArchitectHandMode { Idle, Hover, Lock, Slam, Return, Severed }

    public struct ArenaArchitectPartComponent
    {
        public ArchitectPart Part;
        public ArchitectHandMode Mode;
        public float Timer;
        public Vector2 Target, From;
        public ArenaArchitectPartComponent(ArchitectPart part) { Part = part; Mode = ArchitectHandMode.Idle; Timer = 0f; Target = Vector2.Zero; From = Vector2.Zero; }
        public readonly bool IsHand => Part is ArchitectPart.LeftHand or ArchitectPart.RightHand or ArchitectPart.MidHand;
    }

    /// <summary>THE ARCHITECT's controller state (the controller is the boss: name, bar, recipe; parts carry the health).</summary>
    public struct ArenaArchitectComponent
    {
        public int Twist;
        public float Rise;
        public int Phase; // 0 rise/hands, 1 eye, 2 core
        public int NextHand;
        public Vector2 LastLeft, LastRight, LastMid;
        public int LeftId, RightId, MidId, EyeId, CoreId;
        public int CrossTurn;
        public int FoldId;
    }

    /// <summary>A destroyed ARCHITECT hand, lying in the arena for a few seconds: REWRITE it and it fights for you.</summary>
    public struct ArenaSeveredHandComponent
    {
        public float Remaining;
        public ArenaSeveredHandComponent(float seconds) { Remaining = seconds; }
    }

    public enum FirewallSocket { Eye, Mouth, Turret }

    /// <summary>A socket on THE FIREWALL (eye, mouth, turret).</summary>
    public struct ArenaFirewallSocketComponent
    {
        public FirewallSocket Socket;
        public int WallId;
        public ArenaFirewallSocketComponent(FirewallSocket socket, int wallId) { Socket = socket; WallId = wallId; }
    }

    /// <summary>THE FIREWALL's controller state.</summary>
    public struct ArenaFirewallComponent
    {
        public int Twist;
        public int Phase;
        public int WallId, SecondWallId, WrapId;
        public int Beams;
    }

    /// <summary>A wall entity of THE FIREWALL (drawn as a band of code).</summary>
    public struct ArenaFirewallWallComponent
    {
        public int ControllerId;
        public bool Second;
    }

    /// <summary>THE PRISM QUEEN's state.</summary>
    public struct ArenaPrismQueenComponent
    {
        public int Twist;
        public int Volleys;
        public float Hue;
        /// <summary>Where the current dash started (its trail of lances is laid along it).</summary>
        public Vector2 DashFrom;
    }

    /// <summary>Marks the ARCHITECT's folding walls (a ShrinkingBounds entity the finale owns and removes).</summary>
    public struct ArenaFinaleBoundsComponent { }

    /// <summary>An enemy shot drawn in its own color (PRISM QUEEN rainbow) instead of the usual red.</summary>
    public struct ArenaShotTintComponent
    {
        public Color Color;
        public ArenaShotTintComponent(Color color) { Color = color; }
    }

    /// <summary>A new enemy already had the loop modifiers applied (once).</summary>
    public struct ArenaLoopScaledComponent { }

    /// <summary>Marker for worlds with no finale menu (the headless simulator): RUN COMPLETE cashes out on its own.</summary>
    public struct ArenaFinaleAutoCashOutComponent { }
}
