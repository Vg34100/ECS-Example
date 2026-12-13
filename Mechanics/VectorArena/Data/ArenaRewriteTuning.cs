using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>What a rewritten enemy does for you (see <see cref="ArenaRewriteTuning.Fit"/>).</summary>
    public enum ArenaRewriteFit
    {
        /// <summary>Keeps its recipe as is; only its side changes.</summary>
        Works,
        /// <summary>Keeps its recipe with a change so it plays fairly on your side.</summary>
        Adapted,
        /// <summary>Cannot be rewritten.</summary>
        Excluded
    }

    /// <summary>
    /// Hook REWRITE (2026-12-05): hold REWRITE (R / pad X) next to an enemy to switch it to your side. In the Arcade it is
    /// off unless switched on in the sandbox (HOOKS page), on the Arcade loadout (H / Y cycles), or by an autoplay scenario
    /// (hook:rewrite). In Story it is always on from the M1 handover (StoryRewrite). Every number REWRITE uses lives here.
    /// </summary>
    public static class ArenaRewriteTuning
    {
        // ---------------- the channel ----------------
        /// <summary>Lock-on range, centre to centre (the ship is 28 px, a Chaser 24: about three bodies apart).</summary>
        public const float Range = 110f;
        /// <summary>Drifting past this cancels (a little slack over the lock-on range so a strafing target does not drop at once).</summary>
        public const float BreakRange = 130f;
        /// <summary>The ship moves at this share of its speed while a channel is locked on.</summary>
        public const float MoveMultiplier = .5f;

        /// <summary>
        /// Health rule: any enemy can be rewritten, but the channel takes longer the healthier it is:
        /// <c>MinSeconds + (MaxSeconds - MinSeconds) * health fraction</c>. A Chaser or Seeker has 2 HP and dies to one
        /// primary shot, so a "below 35%" threshold would make them impossible to rewrite (and a "hit recently" window is
        /// invisible). With the scaled time every enemy is a choice: commit to the full 1.6 s next to a healthy one, or
        /// soften it first (without killing it) and rewrite it in under a second. The segmented ring shows the time.
        /// </summary>
        public const float MinSeconds = .5f, MaxSeconds = 1.6f;
        public static float ChannelSeconds(float healthFraction) =>
            MinSeconds + (MaxSeconds - MinSeconds) * MathHelper.Clamp(healthFraction, 0f, 1f);

        // ---------------- allies ----------------
        /// <summary>
        /// At most this many rewritten units at once; a new rewrite replaces the oldest. Each Sweeper end is a unit, so a
        /// rewritten pair takes two of the three slots (2026-12-06 tuning: three ally lanes fenced the whole arena off).
        /// A pair still switches together and goes together.
        /// </summary>
        public const int MaxAllies = 3;
        /// <summary>
        /// Allies wear out: a rewritten unit is repaired to full health, then loses all of it over this many seconds
        /// (enemy hits take it faster). Lasting until killed would make anchored allies (Turret, Walls, Sweeper) permanent,
        /// since enemies rarely kill them, and a cap full of permanent allies is a build you set once. Wearing out keeps
        /// REWRITE a verb you use every 10-20 s; the pips under an ally show what is left.
        /// </summary>
        public const float AllySeconds = 25f;
        /// <summary>
        /// A rewritten unit is rebuilt tougher: max health x this. At x1 (first footage) every enemy in reach turned on the
        /// new ally (it is closer than you) and 2 HP Chasers/Seekers lasted about a second, Tanks 5-8 s: allies were
        /// decoys, not fighters.
        /// </summary>
        public const float AllyHealthMultiplier = 3f;
        /// <summary>
        /// ...and never below this (2026-12-06): a 2 HP Chaser/Seeker was rebuilt with only 6 and lasted ~3-7 s. Wearing
        /// out still takes <see cref="AllySeconds"/> (the decay rate scales with the rebuilt health).
        /// </summary>
        public const float AllyMinHealth = 9f;
        /// <summary>
        /// Who hunts allies (2026-12-06; generic <c>SecondaryTargetComponent</c>): an enemy only turns on an ally that
        /// is hunting it or within this distance; otherwise it keeps coming for you. Before, every enemy retargeted the
        /// ally (it was closer than you) and small allies died in 2-4 s.
        /// </summary>
        public const float AllyNoticeRange = 90f;
        /// <summary>Score for each completed rewrite (added to the style bonus, like CLOSE THE SHAPE's).</summary>
        public const float RewriteScore = 50f;
        /// <summary>
        /// Allies flash briefly when hit (and are protected meanwhile) so enemy beams do not melt them in one frame.
        /// .2 s until 2026-12-06; .4 s so a Sprayer fan or a beam sweep costs one hit, not three.
        /// </summary>
        public const float AllyHitInvulnerable = .4f;
        /// <summary>Ramming: allies deal this to an enemy they touch (a Chaser/Seeker dies), at most once per interval...</summary>
        public const float AllyContactDamage = 2f;
        public const float AllyClashInterval = .5f;
        /// <summary>...and take the enemy's own contact damage back (ArenaCombatSystem.ContactDamage: 1, Tanks and bosses 2)...</summary>
        public const bool AllyTakesContactDamage = true;
        /// <summary>
        /// ...times this (2026-12-06): at full body damage a rewritten Chaser ramming a Tank traded 1 for 2 every half
        /// second and was gone in about 3 s. At half it trades evenly and can bring a Tank down before it wears out.
        /// </summary>
        public const float AllyBodyDamageTaken = .5f;
        /// <summary>
        /// Enemy Sweeper lanes hurt allies at this share (2026-12-06): allies chase straight across lanes, and in the
        /// second footage lanes did more than half of all damage allies took (a Sprayer burned out in 2.9 s).
        /// </summary>
        public const float AllyBeamDamageTaken = .3f;
        /// <summary>A rewritten Shielder guards you: hits on you are cut to this share (as an enemy its ward takes none at all).</summary>
        public const float ShielderWardMultiplier = .5f;
        /// <summary>
        /// A rewritten Sweeper pair's beam: damage per frame on enemies (6 per second at 60 fps; enemy lanes do 1 per frame
        /// but the player has i-frames). Kept as is on 2026-12-06: the problem was three lanes at once, which the slot rule
        /// (<see cref="MaxAllies"/>) fixes; one lane costing two thirds of your allies should still feel like a wall.
        /// </summary>
        public const float SweeperAllyBeamDamage = .1f;

        // ---------------- presentation ----------------
        /// <summary>The player's palette: allies are drawn as a dark core with this outline (enemies are solid colour).</summary>
        public static readonly Color AllyColor = new Color(120, 232, 255);
        public static readonly Color AllyCore = new Color(14, 30, 40);
        public const int ChannelSegments = 8;
        public const float ChannelRingRadiusPad = 10f;
        /// <summary>Health pips under an ally (life left).</summary>
        public const int LifePips = 5;
        public const float BurstSeconds = .5f;
        /// <summary>Completion: the target flashes white, then cyan, then settles to the ally core (seconds of ally age).</summary>
        public const float FlashWhiteSeconds = .06f, FlashCyanSeconds = .16f, FlashSettleSeconds = .3f;
        /// <summary>A tiny freeze when a rewrite lands (rate-limited like kills, so it never stutters a fight).</summary>
        public const float CompleteStop = .035f, CompleteStopGap = .3f;
        /// <summary>An ally breaking down: its outline's edges fly apart (no fade-out ring).</summary>
        public const float ShatterSeconds = .38f, ShatterDistance = 30f;
        /// <summary>The key prompt next to the nearest rewritable enemy in range.</summary>
        public const float PromptTextScale = .6f;

        // ---------------- Story (Act I, 2026-12-12) ----------------
        /// <summary>M1: the damaged Chaser NOVA points you at waits at this share of its health (a ~.8 s channel).</summary>
        public const float WaitingShapeHealth = .3f;
        /// <summary>M4 RESCUE: captives sit in their cage at this share of their health (quick to free).</summary>
        public const float CaptiveHealth = .35f;
        /// <summary>A cage's side for a body of this size (the square drawn round a captive).</summary>
        public static float CageSize(Vector2 body) => System.Math.Max(body.X, body.Y) + 22f;
        /// <summary>
        /// M5: damage per second a rewritten shield pylon's beam deals the Watcher. It is the shield's own power turned
        /// round, so it burns through the shell even while the other pylon still shields it. 3/s barely moved the bar in
        /// footage (2026-12-12); at 12/s two beams take 24 HP a second: a 550 HP Watcher loses ~45% in 10 s (700 on the
        /// rescue route: ~35%). A strong option, still not required (you can break the pylons and shoot).
        /// </summary>
        public const float PylonBeamDamagePerSecond = 12f;

        // ---------------- Story (Act II, 2026-12-12) ----------------
        /// <summary>
        /// Divider pieces of at most this many segments (half of its 30) can be rewritten, whole, for one slot, once it
        /// has split ("turn the halves on each other"). A 15-segment half takes 1.6 + 14 x 0.15 = 3.7 s to channel.
        /// </summary>
        public const int DividerPieceMaxSegments = 15;
        /// <summary>M10: a piece's channel takes this much longer per segment after the head.</summary>
        public const float DividerSecondsPerSegment = .15f;
        /// <summary>Channel seconds for rewritable objects: a gate generator, a hazard laser's emitter, an anchor node.</summary>
        public const float GateSeconds = 1.2f, LaserSeconds = 1f, AnchorSeconds = 1.4f, AnchorUnitSeconds = 1.6f, ClusterSeconds = 1.5f;
        /// <summary>M6: rewritten units carry light in the dark (radius, intensity).</summary>
        public const float AllyLightRadius = 150f, AllyLightIntensity = .9f;
        /// <summary>M8: ECHO's finishing channel (its recipe's RewriteFinishSeconds; long, under its final volley).</summary>
        public const float EchoFinishSeconds = 3f;
        /// <summary>M9: tiles within this many tiles (Chebyshev) of a rewritten anchor never fall (a 5x5 block).</summary>
        public const int AnchorHoldTiles = 2;
        /// <summary>A rewritten hazard laser burns enemies it crosses while on (per second; boss segments too).</summary>
        public const float RewrittenLaserDamagePerSecond = 14f;
        /// <summary>A rewritten egg cluster hatches allied Seekers: this many, this far apart, each lasting this long.</summary>
        public const int ClusterHatches = 3;
        public const float ClusterHatchInterval = 1.4f, ClusterAllySeconds = 8f;

        // ---------------- Story (Act III, 2026-12-12) ----------------
        /// <summary>
        /// The Chorus writes back (generic RewriteCasterComponent). A caster locks the nearest of your allies within
        /// <see cref="CasterRange"/>, fills for <see cref="CasterSeconds"/> (a magenta segmented ring round the ally and a
        /// dashed tether to the caster), and the ally switches back. One hit on the caster breaks it; then it rests
        /// <see cref="CasterCooldown"/> s (also after a completion). 2.4 s is time to notice, turn and land one shot;
        /// a Shooter caster keeps its distance (~200 px) so the 260 px reach covers allies fighting near you.
        /// </summary>
        public const float CasterRange = 260f, CasterBreakRange = 330f, CasterSeconds = 2.4f, CasterCooldown = 3.5f, CasterFirstDelay = 1.5f;
        /// <summary>The Chorus core in SPLIT: reaches the whole hall, a little slower to land, longer rest.</summary>
        public const float ChorusCasterRange = 900f, ChorusCasterSeconds = 3f, ChorusCasterCooldown = 4.5f;
        /// <summary>The Chorus's colour for its channel and for an ally written back.</summary>
        public static readonly Color ChorusColor = new Color(236, 92, 214);
        /// <summary>M13: the role that carries a caster (a Shooter: keeps range, so it channels from behind its friends).</summary>
        public const ArenaEnemyRole CasterRole = ArenaEnemyRole.Shooter;
        /// <summary>M11: the real False Mind refuses REWRITE: the channel breaks after this long (clones take <see cref="CloneSeconds"/>).</summary>
        public const float RejectAfter = .55f, CloneSeconds = .7f;
        /// <summary>M11: a rewritten clone lunges into the real Mind for this share of its max health (never the last hit).</summary>
        public const float CloneStrikeShare = .08f;
        /// <summary>M12: living allied hatchlings from rewritten clusters at once (they ride free of the ally cap: they are brief).</summary>
        public const int ClusterAllyCap = 4;
        /// <summary>M14: a rewritten guard shoves every closing wall back out this far (half a step), once.</summary>
        public const int GuardPushX = 70, GuardPushY = 50;
        /// <summary>M15 RING: a rewritten fragment's channel, and its dash into the ring.</summary>
        public const float FragmentSeconds = .9f, FragmentStrikeSpeed = 520f;
        /// <summary>
        /// M15: the Chorus's finishing channel (its recipe's RewriteFinishSeconds), under the CHOIR's last song. ECHO's is 3 s;
        /// letting go or drifting out of reach resets it, like ECHO's (being hit does not).
        /// </summary>
        public const float ChorusFinishSeconds = 5f;

        /// <summary>
        /// Per role: what REWRITE makes of it (also the table in the report). Recipes keep running; Allegiance swaps the
        /// factions in them.
        /// </summary>
        public static ArenaRewriteFit Fit(ArenaEnemyRole role) => role switch
        {
            ArenaEnemyRole.Chaser => ArenaRewriteFit.Works,     // chases enemies, rams them
            ArenaEnemyRole.Seeker => ArenaRewriteFit.Works,     // same, faster
            ArenaEnemyRole.Tank => ArenaRewriteFit.Works,       // slow 15 HP rammer: a moving wall
            ArenaEnemyRole.Shooter => ArenaRewriteFit.Works,    // keeps range from enemies, shoots them
            ArenaEnemyRole.Hunter => ArenaRewriteFit.Works,     // long-range sniper for you
            ArenaEnemyRole.Sprayer => ArenaRewriteFit.Works,    // chases and sprays enemies
            ArenaEnemyRole.Turret => ArenaRewriteFit.Works,     // fixed gun covering a spot
            ArenaEnemyRole.Charger => ArenaRewriteFit.Works,    // leaps at enemies
            ArenaEnemyRole.Bomber => ArenaRewriteFit.Works,     // runs at enemies, its burst is yours
            ArenaEnemyRole.Walls => ArenaRewriteFit.Works,      // radial bursts are yours
            ArenaEnemyRole.Rayer => ArenaRewriteFit.Works,      // beams enemies
            ArenaEnemyRole.Orbiter => ArenaRewriteFit.Works,    // circles an enemy, closing in, rams it
            ArenaEnemyRole.Warder => ArenaRewriteFit.Works,     // follows you, halves damage to you and allies in its field
            ArenaEnemyRole.Splitter => ArenaRewriteFit.Adapted, // rams; does not split when it dies (children would be enemies)
            ArenaEnemyRole.Shielder => ArenaRewriteFit.Adapted, // escorts you; halves hits instead of blocking them all
            ArenaEnemyRole.Sweeper => ArenaRewriteFit.Adapted,  // both ends switch together (two of the three slots); beam burns enemies, weaker
            ArenaEnemyRole.Spikes => ArenaRewriteFit.Excluded,  // a hazard, not a unit: shots bat it around, and yours pass allies
            _ => ArenaRewriteFit.Excluded
        };
    }
}
