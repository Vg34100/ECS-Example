using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// EXPERT MODE numbers (round 2, after the ending): the remix layered over every mission build. Untuned beyond a
    /// couple of hidden playtests; change them here.
    /// </summary>
    public static class StoryExpertTuning
    {
        /// <summary>EXPERT's color (briefing tag, HUD title, menus).</summary>
        public static readonly Color Accent = new Color(255, 120, 96);
        /// <summary>Elite rim (gold) drawn on the elites' outline.</summary>
        public static readonly Color EliteRim = new Color(255, 206, 92);

        /// <summary>Tighter pars: Expert par time = par time x this; Expert par score = par score x <see cref="ParScoreScale"/>.</summary>
        public const float ParTimeScale = .8f, ParScoreScale = 1.2f;

        /// <summary>Every Nth plain hostile a mission spawns becomes an ELITE.</summary>
        public const int EliteEvery = 4;
        public const float EliteHealthScale = 2f;
        public const float EliteOutline = 3.5f;
        /// <summary>Every Nth plain hostile brings a REINFORCEMENT of a harder role (from <see cref="Reinforcements"/>).</summary>
        public const int ReinforceEvery = 5;
        /// <summary>Reinforcements appear this far from the hostile they follow (px), inside the sector.</summary>
        public const float ReinforceOffset = 46f;
        /// <summary>At most this many reinforcements alive at once (a long mission must not snowball).</summary>
        public const int MaxLiveReinforcements = 6;

        /// <summary>Harder roles per act (cycled in order).</summary>
        public static ArenaEnemyRole[] Reinforcements(int act) => act switch
        {
            1 => new[] { ArenaEnemyRole.Hunter, ArenaEnemyRole.Splitter, ArenaEnemyRole.Sprayer },
            2 => new[] { ArenaEnemyRole.Charger, ArenaEnemyRole.Rayer, ArenaEnemyRole.Splitter, ArenaEnemyRole.Bomber },
            _ => new[] { ArenaEnemyRole.Rayer, ArenaEnemyRole.Charger, ArenaEnemyRole.Sprayer, ArenaEnemyRole.Orbiter },
        };

        /// <summary>Boss recipes in EXPERT: quicker steps, one more shot per volley, faster shots, one closing phase where allowed.</summary>
        public static readonly BossPatternRemixSettings BossRemix = new()
        {
            TimeScale = .82f, ExtraShots = 1, ShotSpeedScale = 1.12f, AddClosingPhase = true, ClosingPhaseName = "EXPERT", ClosingExtraShots = 2,
        };

        /// <summary>
        /// Bosses whose EXPERT version is a remix (matched by recipe name start): the Story's own bosses with no HARD MODE
        /// recipe (THE WATCHER, ECHO), and THE KING, which the normal Story already fights in HARD MODE. Every other boss
        /// spawned through ArenaBossSystem.SpawnBoss simply uses its HARD MODE version. Health scale applies to the body.
        /// </summary>
        public static readonly (string recipePrefix, float healthScale)[] Remixed =
        {
            ("THE WATCHER", 1.35f),
            ("ECHO", 1.3f),
            ("THE KING", 1.15f),
        };
    }
}
