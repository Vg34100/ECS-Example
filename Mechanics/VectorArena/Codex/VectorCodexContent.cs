using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Economy.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Codex
{
    /// <summary>What a detail panel may look at: the log and the other saves.</summary>
    public sealed class VectorCodexContext
    {
        public CodexLog Log { get; init; } = new CodexLog();
        public ArenaMetaProgressionComponent Meta { get; init; }
        public VectorStorySaveData Story { get; init; } = new VectorStorySaveData();
    }

    /// <summary>One codex entry with VECTOR's look and its detail panel.</summary>
    public sealed class VectorCodexItem
    {
        public CodexEntry Entry { get; init; }
        public UIPreviewShape Shape { get; init; }
        public Color Color { get; init; }
        /// <summary>Shown on the locked detail panel: how to discover it, never what it is.</summary>
        public string LockedHint { get; init; }
        public string LockedKicker { get; init; }
        public Func<VectorCodexContext, UICodexDetail> Describe { get; init; }
    }

    /// <summary>A codex page as VECTOR draws it.</summary>
    public sealed class VectorCodexPage
    {
        public CodexCategory Category { get; init; }
        public UIPreviewShape Shape { get; init; }
        public Color Color { get; init; }
        public IReadOnlyList<VectorCodexItem> Items { get; init; }
    }

    /// <summary>
    /// VECTOR's codex contents: seven pages, every stat read from the game's own tables (archetypes, enemy recipes run on a
    /// scratch world, boss recipes, loadout definitions, tuning constants). Only the flavour text and tips are written here.
    /// </summary>
    public static class VectorCodexContent
    {
        private static readonly Lazy<VectorCodexPage[]> _pages = new(BuildPages);
        private static readonly Lazy<CodexBook> _book = new(() =>
        {
            var book = new CodexBook();
            foreach (var page in Pages) { book.AddCategory(page.Category); foreach (var item in page.Items) book.Add(item.Entry); }
            return book;
        });

        public static IReadOnlyList<VectorCodexPage> Pages => _pages.Value;
        public static CodexBook Book => _book.Value;

        public static VectorCodexItem Find(string id) => Pages.SelectMany(page => page.Items).FirstOrDefault(item => item.Entry.Id == id);

        /// <summary>The detail panel for <paramref name="item"/>: the real thing if discovered, a silhouette and a hint if not.</summary>
        public static UICodexDetail Detail(VectorCodexItem item, VectorCodexContext context)
        {
            if (item == null) return null;
            bool discovered = context.Log.IsDiscovered(item.Entry.Id);
            if (!discovered)
                return new UICodexDetail
                {
                    Discovered = false, Kicker = item.LockedKicker, Name = "???", Summary = item.LockedHint,
                    Shape = item.Shape, Color = item.Color,
                };
            var detail = item.Describe(context);
            detail.Discovered = true;
            if (context.Log.IsNew(item.Entry.Id)) detail.Badges = new[] { "NEW" }.Concat(detail.Badges ?? Array.Empty<string>()).ToArray();
            return detail;
        }

        // ---------------------------------------------------------------- formatting

        internal static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        internal static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        internal static string Sec(float value) => N(value) + " s";
        internal static string Px(float value) => N(value) + " px";
        internal static string Speed(float value) => N(value) + " px/s";
        internal static string Count(double value) => ((long)Math.Round(value)).ToString("N0", CultureInfo.InvariantCulture);
        internal static string Clock(double seconds) => seconds <= 0d ? "NONE" : $"{(int)(seconds / 60d)}:{(int)(seconds % 60d):00}.{(int)(seconds * 10d % 10d)}";

        internal static UIPreviewShape Shape(ArenaGlyphType glyph) => ArenaCombatSystem.ToPreviewShape(glyph);

        // ---------------------------------------------------------------- pages

        private static VectorCodexPage[] BuildPages() => new[]
        {
            Page(VectorCodexIds.Enemies, "ENEMIES", "Every hostile shape, how it moves and how it hits.", UIPreviewShape.Triangle, new Color(241, 102, 115), EnemyItems()),
            Page(VectorCodexIds.Bosses, "BOSSES", "The big ones: phases, Hard Mode and your best kills.", UIPreviewShape.Octagon, new Color(220, 72, 92), BossItems()),
            Page(VectorCodexIds.Weapons, "WEAPONS", "Every weapon form and its real numbers.", UIPreviewShape.Diamond, new Color(146, 218, 246), WeaponItems()),
            Page(VectorCodexIds.Abilities, "ABILITIES", "Ability modules: cooldowns and effects.", UIPreviewShape.Hexagon, new Color(178, 121, 235), AbilityItems()),
            Page(VectorCodexIds.Upgrades, "UPGRADES", "Level-up upgrades, what each rank adds, and their evolutions.", UIPreviewShape.Star, new Color(255, 204, 92), UpgradeItems().Concat(EvolutionItems())),
            Page(VectorCodexIds.Modules, "MODULES", "Arcade meta modules, Story firmware and printer attachments.", UIPreviewShape.RoundedSquare, new Color(157, 226, 213), ModuleItems()),
            Page(VectorCodexIds.Story, "STORY", "NOVA, ECHO, THE CHORUS and the Grid, as you learn them.", UIPreviewShape.Circle, StorySpeaker.Nova.Color, LoreItems()),
        };

        private static VectorCodexPage Page(string id, string title, string summary, UIPreviewShape shape, Color color, IEnumerable<VectorCodexItem> items) => new()
        {
            Category = new CodexCategory { Id = id, Title = title, Summary = summary },
            Shape = shape, Color = color, Items = items.ToList(),
        };

        private static CodexEntry Entry(string id, string category, string name) => new() { Id = id, Category = category, Name = name };

        // ---------------------------------------------------------------- enemies

        /// <summary>A spawned copy of an enemy on a scratch world: its components are the recipe's real numbers.</summary>
        internal sealed class EnemySample
        {
            public World World;
            public Entity Entity;
            public bool Has<T>() where T : struct => World.HasComponent<T>(Entity);
            public T Get<T>() where T : struct => World.GetComponent<T>(Entity);
        }

        private static readonly Dictionary<ArenaEnemyRole, EnemySample> Samples = new();

        internal static EnemySample Sample(ArenaEnemyRole role)
        {
            lock (Samples)
            {
                if (Samples.TryGetValue(role, out var sample)) return sample;
                var world = new World();
                var entity = ArenaRunSystem.SpawnEnemyAt(world, role, Vector2.Zero);
                sample = new EnemySample { World = world, Entity = entity };
                Samples[role] = sample;
                return sample;
            }
        }

        private static readonly Dictionary<ArenaEnemyRole, (string Summary, string Tip)> EnemyText = new()
        {
            [ArenaEnemyRole.Chaser] = ("Pursues the player head on, routing around walls.", "Kite it in a loop and keep firing behind you."),
            [ArenaEnemyRole.Shooter] = ("Keeps its distance, strafes and fires aimed shots after a short glow.", "Move when it glows: the shot is aimed where you were."),
            [ArenaEnemyRole.Tank] = ("Slow, durable close-range bruiser. Its body hits twice as hard.", "Never let it pin you to a wall. Piercing shots chew through it."),
            [ArenaEnemyRole.Seeker] = ("Fast pursuit unit. Splitters break into small Seekers too.", "Pick them off early; in a pack they surround you."),
            [ArenaEnemyRole.Hunter] = ("Long-range sniper: hangs back, then fires a fast heavy shot.", "Close the distance or break its line of sight."),
            [ArenaEnemyRole.Splitter] = ("A big round shell that breaks into small Seekers when destroyed.", "Kill it away from you, then sweep the pieces."),
            [ArenaEnemyRole.Sprayer] = ("Chases while firing small spreads of shots.", "Strafe across the spread, not away from it."),
            [ArenaEnemyRole.Turret] = ("Stationary gun platform with accurate, frequent shots.", "Keep moving sideways; it cannot follow a dash."),
            [ArenaEnemyRole.Charger] = ("Winds up, then leaps at the player. Leaps further when you are close.", "Dash or sidestep when it crouches; punish the landing."),
            [ArenaEnemyRole.Bomber] = ("Arms a fuse near the player, then bursts into a ring of shards.", "Back off when it glows. If it blows itself up, it gives no kill."),
            [ArenaEnemyRole.Walls] = ("A stationary emitter firing bursts in every direction.", "Stand between the lanes of its bursts, or take it out first."),
            [ArenaEnemyRole.Shielder] = ("Shadows one ally and makes it immune until the Shielder dies.", "Shoot the Shielder first; its ward cannot be hurt."),
            [ArenaEnemyRole.Rayer] = ("Slowly charges a long beam along a line, then fires it.", "Its charge line shows the beam. Step off the line."),
            [ArenaEnemyRole.Orbiter] = ("Circles the player, tightening its orbit over time.", "Fire ahead of its path, or dash out of the ring."),
            [ArenaEnemyRole.Warder] = ("Trails a group; enemies inside its field take less damage.", "Kill the Warder and the whole pack softens."),
            [ArenaEnemyRole.Spikes] = ("A heavy hazard that never moves on its own. Your shots knock it around.", "Bat it away from your path, or into other enemies."),
            [ArenaEnemyRole.Sweeper] = ("Edge pairs joined by a beam across the arena. Kill either end to break it.", "Wait for the beam to fade in, then cut one end."),
        };

        /// <summary>vr2: the Codex summary and tip of an enemy (the NEW CONTACT card shows the tip).</summary>
        internal static (string Summary, string Tip) EnemyLines(ArenaEnemyRole role) => EnemyText.TryGetValue(role, out var text) ? text : ("", "");

        /// <summary>What kind of threat a recipe makes, read from the components it adds.</summary>
        internal static string EnemyKind(ArenaEnemyRole role)
        {
            var s = Sample(role);
            if (role == ArenaEnemyRole.Sweeper) return "LANE HAZARD";
            if (s.Has<EscortAllyComponent>()) return "SUPPORT";
            if (s.Has<ProximityFuseComponent>()) return "BOMBER";
            if (s.Has<LeapAttackComponent>()) return "LUNGER";
            if (s.Has<TimedLineAttackComponent>()) return "BEAM";
            if (s.Has<OrbitTargetComponent>()) return "FLANKER";
            if (s.Has<AnchoredComponent>()) return s.Has<TimedTargetedFireComponent>() || s.Has<TimedRadialFireComponent>() ? "EMPLACEMENT" : "HAZARD";
            if (s.Has<MaintainRangeComponent>()) return "GUNNER";
            if (s.Has<SplitOnDeathComponent>()) return "SPLITTER";
            return s.Has<TimedTargetedFireComponent>() ? "SKIRMISHER" : "PURSUER";
        }

        /// <summary>The stat rows of an enemy, straight from its spawned components.</summary>
        internal static UICodexStat[] EnemyStats(ArenaEnemyRole role)
        {
            var s = Sample(role);
            var definition = ArenaArchetypes.Enemy(role);
            var rows = new List<UICodexStat>
            {
                new("HULL", N(s.Get<StatsComponent>().MaxHealth)),
                new("SPEED", definition.Speed > 0f ? Speed(definition.Speed) : "ANCHORED"),
                new("CONTACT", N(ArenaCombatSystem.ContactDamage(role, false)) + " DMG"),
            };
            if (s.Has<MaintainRangeComponent>()) rows.Add(new("KEEPS AT", Px(s.Get<MaintainRangeComponent>().PreferredDistance)));
            if (s.Has<OrbitTargetComponent>()) rows.Add(new("ORBIT", Px(s.Get<OrbitTargetComponent>().PreferredDistance)));
            if (s.Has<TimedTargetedFireComponent>())
            {
                var fire = s.Get<TimedTargetedFireComponent>();
                int rounds = fire.SpreadCount * 2 + 1;
                rows.Add(new("SHOT", (rounds > 1 ? $"{rounds} x " : "") + N(fire.Damage) + " DMG"));
                rows.Add(new("FIRES EVERY", Sec(fire.Interval)));
                rows.Add(new("SHOT SPEED", Speed(fire.Speed)));
                rows.Add(new("RANGE", Px(fire.Range)));
            }
            if (s.Has<TimedRadialFireComponent>())
            {
                var radial = s.Get<TimedRadialFireComponent>();
                rows.Add(new("BURST", $"{radial.ProjectileCount} WAY"));
                rows.Add(new("FIRES EVERY", Sec(radial.Interval)));
                rows.Add(new("SHOT", N(radial.Damage) + " DMG"));
            }
            if (s.Has<TimedLineAttackComponent>())
            {
                var line = s.Get<TimedLineAttackComponent>();
                rows.Add(new("BEAM", N(line.Damage) + " DMG"));
                rows.Add(new("FIRES EVERY", Sec(line.Interval)));
                rows.Add(new("CHARGE", Sec(line.ChargeTime)));
            }
            if (s.Has<AttackWindupComponent>()) rows.Add(new("TELL", Sec(s.Get<AttackWindupComponent>().Duration)));
            if (s.Has<LeapAttackComponent>())
            {
                var leap = s.Get<LeapAttackComponent>();
                rows.Add(new("LEAP EVERY", Sec(leap.Interval)));
                rows.Add(new("LEAP TELL", Sec(leap.WindupDuration)));
                rows.Add(new("LEAP SPEED", Speed(leap.LeapSpeed)));
            }
            if (s.Has<ProximityFuseComponent>())
            {
                var fuse = s.Get<ProximityFuseComponent>();
                rows.Add(new("ARMS AT", Px(fuse.TriggerRange)));
                rows.Add(new("FUSE", Sec(fuse.FuseDuration)));
                rows.Add(new("SHARDS", $"{fuse.BurstCount} x {N(fuse.BurstDamage)} DMG"));
            }
            if (s.Has<SplitOnDeathComponent>())
            {
                var split = s.Get<SplitOnDeathComponent>();
                rows.Add(new("SPLITS INTO", $"{split.Count} x {N(split.ChildHealth)} HP"));
            }
            if (s.Has<NearbyAllyProtectionComponent>()) rows.Add(new("WARD", "1 ALLY IMMUNE"));
            if (s.Has<AreaAllyProtectionComponent>())
            {
                var field = s.Get<AreaAllyProtectionComponent>();
                rows.Add(new("FIELD", $"{N((1f - field.Multiplier) * 100f)}% LESS DMG"));
                rows.Add(new("FIELD SIZE", Px(field.Radius)));
            }
            if (role == ArenaEnemyRole.Sweeper)
            {
                rows.Add(new("BEAM", N(ArenaEnemyRecipes.SweeperBeamDamage) + " DMG"));
                rows.Add(new("WARM-UP", Sec(ArenaEnemyRecipes.SweeperBeamWarmup)));
            }
            return rows.ToArray();
        }

        /// <summary>Idle animation from the role's real visual motion (spin and pulse).</summary>
        private static (float Spin, float Pulse, float Frequency) Motion(ArenaVisualMotionComponent? motion)
        {
            if (motion == null) return (0f, 0f, 1.4f);
            var m = motion.Value;
            float spin = (m.Mode & ArenaVisualMotionMode.ConstantSpin) != 0 ? m.SpinRate : 0f;
            float pulse = (m.Mode & ArenaVisualMotionMode.Pulse) != 0 ? m.PulseAmount : 0f;
            return (spin, pulse, m.PulseFrequency);
        }

        private static IEnumerable<VectorCodexItem> EnemyItems()
        {
            foreach (ArenaEnemyRole role in Enum.GetValues(typeof(ArenaEnemyRole)))
            {
                var definition = ArenaArchetypes.Enemy(role);
                // The Sweeper's body is near-black: lift it so the icon reads on the dark panel.
                Color color = role == ArenaEnemyRole.Sweeper ? new Color(146, 136, 190) : role == ArenaEnemyRole.Spikes ? new Color(190, 194, 207) : definition.Color;
                string id = VectorCodexIds.Enemy(role);
                string name = role.ToString().ToUpperInvariant();
                var captured = role;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Enemies, name),
                    Shape = Shape(definition.Glyph), Color = color,
                    LockedKicker = "ENEMY", LockedHint = "Not met yet. It is logged the first time it shows up near you, or when you destroy one.",
                    Describe = context =>
                    {
                        var sample = Sample(captured);
                        var motion = Motion(sample.Has<ArenaVisualMotionComponent>() ? sample.Get<ArenaVisualMotionComponent>() : null);
                        var text = EnemyText.TryGetValue(captured, out var t) ? t : (string.Empty, string.Empty);
                        return new UICodexDetail
                        {
                            Kicker = "ENEMY  " + EnemyKind(captured), Name = name, Summary = text.Item1, Tip = text.Item2,
                            Shape = Shape(definition.Glyph), Color = color, Spin = motion.Spin, Pulse = motion.Pulse, PulseFrequency = motion.Frequency,
                            Stats = EnemyStats(captured),
                            Records = new[]
                            {
                                new UICodexStat("DESTROYED", Count(context.Log.Get(id, CodexStats.Kills))),
                                new UICodexStat("ENCOUNTERS", Count(context.Log.Get(id, CodexStats.Encounters))),
                            },
                        };
                    },
                };
            }
        }

        // ---------------------------------------------------------------- bosses

        /// <summary>The bosses' recipes (Divider has none: it is a body of segments).</summary>
        internal static BossPatternRecipe Recipe(VectorCodexBoss boss, bool hard) => boss switch
        {
            VectorCodexBoss.Watcher => ArenaBossRecipes.Watcher(),
            VectorCodexBoss.FalseMind => ArenaBossRecipes.FalseMind(),
            VectorCodexBoss.King => ArenaBossRecipes.King(hard),
            VectorCodexBoss.Insect => ArenaBossRecipes.Insect(hard),
            VectorCodexBoss.Echo => ArenaBossRecipes.Echo(),
            VectorCodexBoss.Chorus => ArenaBossRecipes.Chorus(hard),
            VectorCodexBoss.Architect => ArenaFinaleRecipes.Architect(hard ? 1 : 0),
            VectorCodexBoss.Firewall => ArenaFinaleRecipes.Firewall(hard ? 1 : 0),
            VectorCodexBoss.PrismQueen => ArenaFinaleRecipes.PrismQueen(hard ? 1 : 0),
            _ => null,
        };

        /// <summary>Distinct phase names in order (looping phases are listed once).</summary>
        internal static string[] PhaseNames(BossPatternRecipe recipe) =>
            recipe == null ? Array.Empty<string>() : recipe.Phases.Select(phase => phase.Name).Distinct().ToArray();

        internal static ArenaBossKind? Kind(VectorCodexBoss boss) => boss switch
        {
            VectorCodexBoss.Watcher => ArenaBossKind.Eye,
            VectorCodexBoss.Divider => ArenaBossKind.Worm,
            VectorCodexBoss.FalseMind => ArenaBossKind.Brain,
            VectorCodexBoss.King => ArenaBossKind.King,
            VectorCodexBoss.Insect => ArenaBossKind.Insect,
            VectorCodexBoss.Chorus => ArenaBossKind.Chorus,
            VectorCodexBoss.Architect => ArenaBossKind.Architect,
            VectorCodexBoss.Firewall => ArenaBossKind.Firewall,
            VectorCodexBoss.PrismQueen => ArenaBossKind.PrismQueen,
            _ => null,
        };

        internal static float BossHealth(VectorCodexBoss boss) => boss switch
        {
            VectorCodexBoss.Divider => ArenaBossFactory.DividerSegments * ArenaBossFactory.DividerSegmentHealth,
            VectorCodexBoss.Echo => EchoMission.EchoHealth,
            _ => ArenaBossArchetypes.Boss(Kind(boss).Value).Health,
        };

        internal static string BossName(VectorCodexBoss boss) => boss == VectorCodexBoss.Echo ? "ECHO" : ArenaBossArchetypes.Boss(Kind(boss).Value).Name;

        private static Color BossColor(VectorCodexBoss boss) => boss == VectorCodexBoss.Echo ? EchoMission.EchoColor : ArenaBossArchetypes.Boss(Kind(boss).Value).Color;

        private static UIPreviewShape BossShape(VectorCodexBoss boss) => boss switch
        {
            VectorCodexBoss.Divider => UIPreviewShape.Capsule,
            VectorCodexBoss.Echo => UIPreviewShape.Triangle,
            _ => Shape(ArenaBossArchetypes.Boss(Kind(boss).Value).Glyph),
        };

        /// <summary>Where the boss is fought: its Arcade wave (and its HARD MODE wave in the second loop) and its Story missions.</summary>
        internal static string BossWhere(VectorCodexBoss boss)
        {
            var parts = new List<string>();
            var kind = Kind(boss);
            if (kind != null && ArenaFinaleRules.IsFinalBoss(kind.Value))
                parts.Add(kind.Value == ArenaFinaleRules.SecretBoss ? "ARCADE SECRET FINAL" : $"ARCADE WAVE {ArenaFinaleRules.FinalWave} (FINAL)");
            if (kind != null && ArenaBossSystem.IsInArcadeRotation(kind.Value)) parts.Add($"ARCADE WAVE {ArenaBossSystem.WaveForBoss(kind.Value)} (HARD {ArenaBossSystem.WaveForBoss(kind.Value, 1)})");
            var campaign = StoryProgress.Campaign;
            for (int i = 0; i < campaign.Count; i++)
                if (VectorCodexSeeding.StoryBoss(campaign[i]) == boss) parts.Add("STORY " + StoryCampaign.Number(i));
            return parts.Count == 0 ? "SANDBOX" : string.Join(", ", parts);
        }

        private static readonly Dictionary<VectorCodexBoss, (string Summary, string Hard, string Tip)> BossText = new()
        {
            [VectorCodexBoss.Watcher] = ("A heavy eye that locks onto you and charges in chains of telegraphed dashes.",
                $"Two Watchers at {N(ArenaBossSystem.HardWatcherHealth * 100f)}% hull each: one fires aimed shots, the other fires rays. Their dash chains interleave.",
                "Sidestep on the glow. The pause after the third dash is your window."),
            [VectorCodexBoss.Divider] = ($"A worm of {ArenaBossFactory.DividerSegments} segments sharing one health bar. The head lunges when it gets close.",
                $"Spawns a brood of small segments every {N(ArenaBossSystem.HardBroodInterval)} s.",
                "Cut it near the middle and you get two smaller worms. Keep the pieces in front of you."),
            [VectorCodexBoss.FalseMind] = ($"A mind ringed by {ArenaBossFactory.BrainCreepers} creepers that shield it, lunge at you and blink it around the arena.",
                $"Confusion fields scramble your controls every {N(ArenaBossSystem.HardConfuseInterval)} s.",
                "Break the creeper ring first. In the clone phase, every spot it will appear on is marked."),
            [VectorCodexBoss.King] = ("A giant crown that hops at you, shrinking as it loses health.",
                "Adds a charged six-shot volley and calls in Shooters between hops.",
                "The landing spot is marked for the whole wind-up: leave it, then fire."),
            [VectorCodexBoss.Insect] = ("A fast hunter that charges straight across lanes, breeds Seekers and strafes.",
                "More lane charges and a bigger brood each cycle.",
                "Watch the lane telegraph and step out of it; clear the brood before it strafes."),
            [VectorCodexBoss.Echo] = ("A rival VECTOR unit flying your own arsenal: Spread Shot, Piercer, Ray Gun and a dash, each with a tell.",
                "Story only: no Hard Mode version.",
                "It telegraphs like you do. Move on the glow, and hit it after each weapon."),
            [VectorCodexBoss.Chorus] = ("A white core in a turning ring of fragments. The core is shielded while any fragment lives.",
                "More fragments in the ring and in the split.",
                "Break fragments to open the core. In CHOIR, use the gap in each shockwave ring."),
            [VectorCodexBoss.Architect] = ("A giant wireframe rising behind the arena: two hands, an eye and a core, each with its own hull.",
                "Each loop: a third hand, a spiral for the eye, more spiral arms.",
                "Kill the hands first. A severed hand crawls for a few seconds: REWRITE it and it fights for you."),
            [VectorCodexBoss.Firewall] = ("A wall of code that pushes in from the edge, with two eyes, a mouth and turrets set into it.",
                "Each loop: a faster wall and more spit, the second wall early, a third eye.",
                "Stay off the wall: it burns. Beams are marked before they fire; the mouth spits Chasers."),
            [VectorCodexBoss.PrismQueen] = ("A bright queen of rainbow spirals, converging lances and lane dashes.",
                "Each loop: more spiral arms, more lances, longer dash chains.",
                "Every lance and dash lane is marked first. Keep moving across the spirals, not along them."),
        };

        private static string PhaseText(VectorCodexBoss boss, BossPatternPhase phase, bool hard) => (boss, phase.Name) switch
        {
            (VectorCodexBoss.Watcher, _) => $"{phase.Steps.Count(step => step.ActionId == ArenaBossRecipes.EyeDash)} telegraphed dashes, then a recovery pause.",
            (VectorCodexBoss.FalseMind, ArenaBossRecipes.MindShieldedPhase) => "Creepers shield it; it blinks beside you, then drifts.",
            (VectorCodexBoss.FalseMind, ArenaBossRecipes.MindClonesPhase) => "Creepers gone: it chases and splits into three ghosts.",
            (VectorCodexBoss.King, "HOPS") => "Telegraphed hops at you; the landing spot is marked." + (hard ? $" {phase.Loops} in a row." : ""),
            (VectorCodexBoss.King, "VOLLEY") => $"Charges, then fires a {phase.Steps.Max(step => step.ShotCount)}-shot spread.",
            (VectorCodexBoss.King, "SUMMON") => $"Calls in {N(phase.Steps.Max(step => step.Magnitude))} Shooters.",
            (VectorCodexBoss.Insect, "CHARGES") => $"{phase.Loops} lane charges straight across the arena.",
            (VectorCodexBoss.Insect, "BROOD") => $"Hovers and releases {N(phase.Steps.Max(step => step.Magnitude))} Seekers, {phase.Loops} times.",
            (VectorCodexBoss.Insect, "STRAFE") => "Rapid fire while hovering, then a telegraphed swoop.",
            (VectorCodexBoss.Echo, ArenaBossRecipes.EchoDuelPhase) => $"Strafes and cycles its weapons until {N(phase.ExitBelowHealth * 100f)}% hull.",
            (VectorCodexBoss.Echo, ArenaBossRecipes.EchoFrenzyPhase) => "The same loop with shorter tells; Seekers join in Story.",
            (VectorCodexBoss.Chorus, ArenaBossRecipes.ChorusRingPhase) => $"{N(phase.EnterMagnitude)} fragments take turns dashing at you. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.Chorus, ArenaBossRecipes.ChorusSplitPhase) => $"{N(phase.EnterMagnitude)} heavy fragments chase and split. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.Chorus, ArenaBossRecipes.ChorusChoirPhase) => "Unshielded: ghost blinks and gapped shockwaves.",
            (VectorCodexBoss.Architect, "RISE") => "Rises behind the arena; nothing can be hurt yet.",
            (VectorCodexBoss.Architect, ArenaFinaleRecipes.ArchHandsPhase) => "Hands slam where you stand (the spot is marked) and sweep beams. Until both hands are gone.",
            (VectorCodexBoss.Architect, ArenaFinaleRecipes.ArchEyePhase) => "The eye opens: rings, aimed fans, a spiral and Seekers.",
            (VectorCodexBoss.Architect, ArenaFinaleRecipes.ArchCorePhase) => "Core exposed: spirals and a beam cross while the walls fold in.",
            (VectorCodexBoss.Firewall, ArenaFinaleRecipes.FwAdvancePhase) => $"The wall advances; the eyes fire marked beams. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.Firewall, ArenaFinaleRecipes.FwBreachPhase) => $"Faster wall, fresh turrets, double beams. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.Firewall, ArenaFinaleRecipes.FwLockdownPhase) => "A second wall from the other side; the arena wraps top to bottom.",
            (VectorCodexBoss.PrismQueen, ArenaFinaleRecipes.PqDawnPhase) => $"Rainbow spiral, converging lances, a lane dash. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.PrismQueen, ArenaFinaleRecipes.PqNoonPhase) => $"Faster spirals, prism bursts and a lance grid. To {N(phase.ExitBelowHealth * 100f)}%.",
            (VectorCodexBoss.PrismQueen, ArenaFinaleRecipes.PqDuskPhase) => "Counter-turning spirals and dash chains that leave lances.",
            _ => string.Empty,
        };

        internal static UICodexStat[] BossPhases(VectorCodexBoss boss)
        {
            if (boss == VectorCodexBoss.Divider)
                return new[]
                {
                    new UICodexStat("BODY", "Chases you; the head lunges when close. Every segment can be shot."),
                    new UICodexStat("SPLIT", "Destroying a middle segment splits the worm in two."),
                };
            var recipe = Recipe(boss, false);
            var lines = new List<UICodexStat>();
            foreach (var name in PhaseNames(recipe))
                lines.Add(new UICodexStat(name, PhaseText(boss, recipe.Phases[recipe.PhaseIndex(name)], false)));
            // Hard Mode phases that the normal recipe does not have (the King's VOLLEY and SUMMON).
            var hardRecipe = Recipe(boss, true);
            foreach (var name in PhaseNames(hardRecipe).Except(PhaseNames(recipe)))
                lines.Add(new UICodexStat(name, "HARD: " + PhaseText(boss, hardRecipe.Phases[hardRecipe.PhaseIndex(name)], true)));
            return lines.ToArray();
        }

        private static IEnumerable<VectorCodexItem> BossItems()
        {
            foreach (VectorCodexBoss boss in Enum.GetValues(typeof(VectorCodexBoss)))
            {
                string id = VectorCodexIds.Boss(boss);
                string name = BossName(boss);
                var captured = boss;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Bosses, name),
                    Shape = BossShape(boss), Color = BossColor(boss),
                    LockedKicker = "BOSS",
                    LockedHint = Kind(boss) is ArenaBossKind secretKind && secretKind == ArenaFinaleRules.SecretBoss ? ArenaFinaleRules.SecretCodexHint
                        : "Not fought yet. It is logged the first time it appears.",
                    Describe = context =>
                    {
                        var text = BossText[captured];
                        var kind = Kind(captured);
                        float speed = captured == VectorCodexBoss.Echo ? 175f : ArenaBossArchetypes.Boss(kind.Value).Speed;
                        var phases = BossPhases(captured);
                        bool finale = kind.HasValue && ArenaFinaleRules.IsFinalBoss(kind.Value);
                        var lines = phases.Concat(new[] { new UICodexStat(finale ? "LOOPS" : "HARD MODE", text.Hard) }).ToArray();
                        var badges = captured == VectorCodexBoss.Chorus ? new[] { "FINAL" } : captured == VectorCodexBoss.Echo ? new[] { "STORY" }
                            : finale ? (kind.Value == ArenaFinaleRules.SecretBoss ? new[] { "FINAL", "SECRET" } : new[] { "FINAL" }) : Array.Empty<string>();
                        return new UICodexDetail
                        {
                            Kicker = "BOSS  " + BossWhere(captured), Name = name, Summary = text.Summary, Tip = text.Tip, Badges = badges,
                            Shape = BossShape(captured), Color = BossColor(captured), Pulse = .05f, PulseFrequency = 1.2f,
                            Stats = new[]
                            {
                                new UICodexStat("HULL", N(BossHealth(captured))),
                                new UICodexStat("SPEED", speed > 0f ? Speed(speed) : "HOPS AND DASHES"),
                                new UICodexStat("CONTACT", N(ArenaCombatSystem.ContactDamage(ArenaEnemyRole.Tank, true)) + " DMG"),
                                new UICodexStat("PHASES", phases.Length.ToString(CultureInfo.InvariantCulture)),
                            },
                            LinesTitle = "PHASES", Lines = lines,
                            Records = new[]
                            {
                                new UICodexStat("DEFEATED", Count(context.Log.Get(id, CodexStats.Kills))),
                                new UICodexStat("BEST KILL", Clock(context.Log.Get(id, CodexStats.BestTime))),
                                new UICodexStat("HARD KILLS", Count(context.Log.Get(id, CodexStats.Variant(CodexStats.Kills, VectorCodexHooks.HardVariant)))),
                            },
                        };
                    },
                };
            }
        }

        // ---------------------------------------------------------------- weapons and abilities

        private static string Availability(int printerIndex, StoryMission reward)
        {
            if (printerIndex < 0) return "ARCADE ONLY";
            if (printerIndex == 0) return "STARTER";
            return reward != null ? "STORY REWARD " + StoryCampaign.Number(StoryProgress.Campaign.IndexOf(reward.Id)) : "ARCADE AND STORY";
        }

        private static readonly Dictionary<ArenaLoadoutWeapon, string> WeaponSpecial = new()
        {
            [ArenaLoadoutWeapon.SingleShot] = "Fast and accurate: the reliable starting gun.",
            [ArenaLoadoutWeapon.SpreadShot] = "Rounds fan out in a cone; best up close.",
            [ArenaLoadoutWeapon.RayGun] = "An instant beam: no travel time. Ray Capacitor shortens its recharge.",
            [ArenaLoadoutWeapon.Piercer] = "Each shot passes through several enemies in a line.",
            [ArenaLoadoutWeapon.Pulse] = "An expanding ring around you: clears what is touching you.",
            [ArenaLoadoutWeapon.Ricochet] = "Bolts rebound off walls and keep going.",
            [ArenaLoadoutWeapon.MineLayer] = "Slow charges that sit in enemy paths.",
            [ArenaLoadoutWeapon.ArcGun] = "Each hit arcs to a nearby enemy.",
            [ArenaLoadoutWeapon.Lance] = "A long, narrow beam that pierces everything on the line.",
            [ArenaLoadoutWeapon.Boomerang] = "Flies out, then returns to you through targets.",
            [ArenaLoadoutWeapon.OrbitShot] = "A pair of shots that circle you as a shield.",
            [ArenaLoadoutWeapon.BurstShot] = $"{ArenaLoadouts.BurstCount} rounds {Sec(ArenaLoadouts.BurstGap)} apart per trigger pull.",
            [ArenaLoadoutWeapon.Splitter] = "Bursts into shards on impact or at the end of its range.",
        };

        internal static UICodexStat[] WeaponStats(ArenaLoadoutWeapon weapon)
        {
            var d = ArenaLoadouts.Weapon(weapon);
            float damage = ArenaWeaponSystem.ShotDamage(d, ArenaWeaponSystem.BaseProjectileDamage);
            float cooldown = ArenaWeaponSystem.FireCooldown(d, 0);
            int rounds = weapon == ArenaLoadoutWeapon.BurstShot ? ArenaLoadouts.BurstCount : d.Projectiles;
            float cycle = weapon == ArenaLoadoutWeapon.BurstShot ? cooldown + (ArenaLoadouts.BurstCount - 1) * ArenaLoadouts.BurstGap : cooldown;
            var rows = new List<UICodexStat>
            {
                new("DAMAGE", N(damage) + (rounds > 1 ? $" x {rounds}" : "")),
                new("FIRE RATE", N(1f / cycle) + " /s"),
                new("DPS", N(damage * rounds / cycle)),
                new("SPEED", d.IsRay || d.Speed <= 0f ? "INSTANT" : Speed(d.Speed)),
                new("RANGE", d.IsRay ? "BEAM" : d.Speed <= 0f ? "AROUND YOU" : Px(d.Speed * d.Lifetime)),
                new("PIERCE", d.Pierces > 0 ? d.Pierces.ToString(CultureInfo.InvariantCulture) : "NONE"),
            };
            if (d.Spread > 0f) rows.Add(new("SPREAD", N(d.Spread) + " RAD"));
            return rows.ToArray();
        }

        internal static UIPreviewShape WeaponShape(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot or ArenaLoadoutWeapon.OrbitShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun or ArenaLoadoutWeapon.Lance => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.BurstShot => UIPreviewShape.TripleDot,
            ArenaLoadoutWeapon.Splitter => UIPreviewShape.Bullseye,
            _ => UIPreviewShape.Octagon,
        };

        private static IEnumerable<VectorCodexItem> WeaponItems()
        {
            foreach (ArenaLoadoutWeapon weapon in Enum.GetValues(typeof(ArenaLoadoutWeapon)))
            {
                var d = ArenaLoadouts.Weapon(weapon);
                string id = VectorCodexIds.Weapon(weapon);
                var captured = weapon;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Weapons, d.Name),
                    Shape = WeaponShape(weapon), Color = d.Color,
                    LockedKicker = "WEAPON", LockedHint = "Not logged yet. Fire it in a run, or print it at the Story Unit Printer.",
                    Describe = context =>
                    {
                        int printer = Array.IndexOf(ArenaMetaSystem.StoryPrinterWeapons, captured);
                        return new UICodexDetail
                        {
                            Kicker = "WEAPON  " + Availability(printer, StoryProgress.Campaign.RewardSource(captured)), Name = d.Name, Summary = d.Description,
                            Shape = WeaponShape(captured), Color = d.Color, Spin = .6f,
                            Stats = WeaponStats(captured),
                            LinesTitle = "SPECIAL", Lines = new[] { new UICodexStat(string.Empty, WeaponSpecial[captured]) },
                            Records = new[] { new UICodexStat("SHOTS FIRED", Count(context.Log.Get(id, CodexStats.Uses))) },
                        };
                    },
                };
            }
        }

        internal static UICodexStat[] AbilityStats(ArenaLoadoutAbility ability)
        {
            var rows = new List<UICodexStat> { new("COOLDOWN", Sec(ArenaLoadouts.Ability(ability).Cooldown)) };
            switch (ability)
            {
                case ArenaLoadoutAbility.Bomb:
                    rows.Add(new("BLASTS", ArenaAbilityTuning.BombBlasts.ToString(CultureInfo.InvariantCulture)));
                    rows.Add(new("CORE BLAST", N(ArenaAbilityTuning.BombCoreDamage) + " DMG"));
                    rows.Add(new("RADIUS", Px(ArenaAbilityTuning.BombRadius)));
                    break;
                case ArenaLoadoutAbility.Freeze:
                    var freeze = new ArenaFreezeFieldComponent(-1);
                    rows.Add(new("DURATION", Sec(freeze.Remaining)));
                    rows.Add(new("RADIUS", Px(freeze.Radius)));
                    break;
                case ArenaLoadoutAbility.Shield:
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.ShieldSeconds)));
                    rows.Add(new("DAMAGE TAKEN", "NONE"));
                    break;
                case ArenaLoadoutAbility.BlackHole:
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.BlackHoleSeconds)));
                    rows.Add(new("RADIUS", Px(ArenaAbilityTuning.BlackHoleRadius)));
                    rows.Add(new("PULL", Speed(ArenaAbilityTuning.BlackHolePull)));
                    break;
                case ArenaLoadoutAbility.Blink:
                    rows.Add(new("DISTANCE", Px(ArenaAbilityTuning.BlinkDistance)));
                    rows.Add(new("INVULNERABLE", Sec(ArenaAbilityTuning.BlinkInvulnerable)));
                    break;
                case ArenaLoadoutAbility.DashBurst:
                    rows.Add(new("INVULNERABLE", Sec(ArenaAbilityTuning.DashBurstInvulnerable)));
                    rows.Add(new("BLAST", N(ArenaAbilityTuning.DashBurstDamage) + " DMG"));
                    rows.Add(new("RADIUS", Px(ArenaAbilityTuning.DashBurstRadius)));
                    break;
                case ArenaLoadoutAbility.PhaseDash:
                    rows.Add(new("INVULNERABLE", Sec(ArenaAbilityTuning.PhaseDashInvulnerable)));
                    break;
                case ArenaLoadoutAbility.Overdrive:
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.OverdriveSeconds)));
                    rows.Add(new("FIRE RATE", "+" + N(MathF.Round((1f / ArenaAbilityTuning.OverdriveCooldownScale - 1f) * 100f)) + "%"));
                    break;
                case ArenaLoadoutAbility.Repulse:
                    rows.Add(new("RADIUS", Px(ArenaAbilityTuning.RepulseRadius)));
                    rows.Add(new("FORCE", N(ArenaAbilityTuning.RepulseStrength)));
                    break;
                case ArenaLoadoutAbility.Decoy:
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.DecoySeconds)));
                    break;
                case ArenaLoadoutAbility.TimeSlow:
                    var slow = new ArenaTimeSlowFieldComponent();
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.TimeSlowLockSeconds)));
                    rows.Add(new("FIELD", Px(slow.Radius)));
                    break;
                case ArenaLoadoutAbility.Drone:
                    rows.Add(new("DURATION", Sec(ArenaAbilityTuning.DroneSeconds)));
                    rows.Add(new("SHOT", N(ArenaAbilityTuning.DroneDamage) + " DMG"));
                    rows.Add(new("FIRES EVERY", Sec(ArenaAbilityTuning.DroneInterval)));
                    rows.Add(new("RANGE", Px(ArenaAbilityTuning.DroneRange)));
                    break;
                case ArenaLoadoutAbility.MissileBarrage:
                    rows.Add(new("MISSILES", (ArenaAbilityTuning.MissileSide * 2 + 1).ToString(CultureInfo.InvariantCulture)));
                    break;
            }
            return rows.ToArray();
        }

        internal static UIPreviewShape AbilityShape(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield or ArenaLoadoutAbility.TimeSlow => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole or ArenaLoadoutAbility.Repulse => UIPreviewShape.Circle,
            ArenaLoadoutAbility.Blink or ArenaLoadoutAbility.PhaseDash => UIPreviewShape.Diamond,
            ArenaLoadoutAbility.Drone => UIPreviewShape.Pentagon,
            ArenaLoadoutAbility.Decoy => UIPreviewShape.RoundedSquare,
            _ => UIPreviewShape.Triangle,
        };

        internal static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new Color(255, 142, 97),
            ArenaLoadoutAbility.Freeze => new Color(135, 218, 255),
            ArenaLoadoutAbility.Shield => new Color(113, 169, 255),
            ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235),
            ArenaLoadoutAbility.DashBurst => new Color(255, 173, 83),
            ArenaLoadoutAbility.PhaseDash => new Color(126, 229, 246),
            ArenaLoadoutAbility.Blink => new Color(213, 169, 255),
            ArenaLoadoutAbility.Overdrive => new Color(255, 211, 112),
            ArenaLoadoutAbility.Repulse => new Color(255, 150, 118),
            ArenaLoadoutAbility.Decoy => new Color(194, 142, 239),
            ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246),
            ArenaLoadoutAbility.Drone => new Color(135, 218, 255),
            ArenaLoadoutAbility.MissileBarrage => new Color(255, 150, 105),
            _ => new Color(247, 230, 183),
        };

        private static IEnumerable<VectorCodexItem> AbilityItems()
        {
            foreach (ArenaLoadoutAbility ability in Enum.GetValues(typeof(ArenaLoadoutAbility)))
            {
                var d = ArenaLoadouts.Ability(ability);
                string id = VectorCodexIds.Ability(ability);
                var captured = ability;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Abilities, d.Name),
                    Shape = AbilityShape(ability), Color = AbilityColor(ability),
                    LockedKicker = "ABILITY", LockedHint = "Not logged yet. Use it in a run, or print it at the Story Unit Printer.",
                    Describe = context =>
                    {
                        int printer = Array.IndexOf(ArenaMetaSystem.StoryPrinterAbilities, captured);
                        return new UICodexDetail
                        {
                            Kicker = "ABILITY  " + Availability(printer, StoryProgress.Campaign.RewardSource(captured)), Name = d.Name, Summary = d.Description,
                            Shape = AbilityShape(captured), Color = AbilityColor(captured), Pulse = .06f, PulseFrequency = 1.1f,
                            Stats = AbilityStats(captured),
                            Tip = "Ability Capacitor upgrades and Ability firmware shorten the cooldown.", TipLabel = "NOTE",
                            Records = new[] { new UICodexStat("TIMES USED", Count(context.Log.Get(id, CodexStats.Uses))) },
                        };
                    },
                };
            }
        }

        // ---------------------------------------------------------------- upgrades

        /// <summary>The upgrades a level-up can offer, in offer order (Ray Capacitor only with a Ray Gun equipped).</summary>
        internal static ArenaUpgradeKind[] Upgrades() => Enum.GetValues(typeof(ArenaUpgradeKind)).Cast<ArenaUpgradeKind>().ToArray();

        /// <summary>What rank <paramref name="rank"/> (1-based) of an upgrade does, from the numbers the game applies.</summary>
        internal static string RankEffect(ArenaUpgradeKind upgrade, int rank)
        {
            int i = Math.Clamp(rank, 1, 3) - 1;
            return upgrade switch
            {
                ArenaUpgradeKind.RapidFire => $"Fire cooldown -{N(ArenaWeaponSystem.FireRateStep * rank)} s, or -{N(ArenaWeaponSystem.FireRateShare * 100f * rank)}% on slow weapons",
                ArenaUpgradeKind.PowerShot => $"+{N(ArenaProgressionSystem.PowerShotStep * ArenaWeaponSystem.ProjectileDamageShare * rank)} damage per round",
                ArenaUpgradeKind.SpreadShot => $"+{rank} extra round{(rank > 1 ? "s" : "")} per shot",
                ArenaUpgradeKind.PiercingRounds => $"Pierces {rank} more enem{(rank > 1 ? "ies" : "y")}",
                ArenaUpgradeKind.SwiftBolts => $"+{N(ArenaProgressionSystem.SwiftBoltsStep * rank)} px/s shot speed",
                ArenaUpgradeKind.AbilityCapacitor => $"Ability recharge interval -{N(ArenaProgressionSystem.AbilityCapacitorStep * rank)} s",
                ArenaUpgradeKind.RayCapacitor => $"Secondary ray interval -{N(ArenaProgressionSystem.RayCapacitorStep * rank)} s",
                ArenaUpgradeKind.BlastRadius => $"+{N(ArenaProgressionSystem.BlastRadiusStep * rank)} px bomb and pulse radius",
                ArenaUpgradeKind.DashDrive => $"Dash recharge -{N(ArenaProgressionSystem.DashDriveStep * rank)} s, longer dash",
                ArenaUpgradeKind.ReinforcedHull => $"+{N(ArenaRoundUpgrades.HullPerRank * rank)} max hull",
                ArenaUpgradeKind.BouncingShots => $"{rank} wall bounce{(rank > 1 ? "s" : "")}",
                ArenaUpgradeKind.LargerShots => $"+{ArenaShotUpgrades.SizeStepPerRank * rank} px shot size",
                ArenaUpgradeKind.LongerRange => $"+{N(ArenaShotUpgrades.RangePerRank * 100f * rank)}% range",
                ArenaUpgradeKind.CriticalShot => $"{N(ArenaShotUpgrades.CritChance[i] * 100f)}% chance of x{N(ArenaShotUpgrades.CritMultiplier)} damage",
                ArenaUpgradeKind.ExplosiveShots => $"Kills explode: {Px(ArenaShotUpgrades.ExplosionRadius[i])}, {N(ArenaShotUpgrades.ExplosionDamage)} damage",
                ArenaUpgradeKind.SplittingShots => SplitText(rank),
                ArenaUpgradeKind.HomingShots => $"Turns {N(ArenaShotUpgrades.HomingTurnRate[i])} rad/s toward enemies within {Px(ArenaShotUpgrades.HomingRange[i])}",
                ArenaUpgradeKind.Knockback => $"Shove of {N(ArenaShotUpgrades.KnockbackImpulse[i])}",
                ArenaUpgradeKind.Execution => $"x{N(ArenaShotUpgrades.ExecuteMultiplier)} damage below {N(ArenaShotUpgrades.ExecuteThreshold[i] * 100f)}% health",
                ArenaUpgradeKind.Momentum => $"Up to +{N(ArenaShotUpgrades.MomentumMax * 100f)}% damage over distance",
                ArenaUpgradeKind.LastShot => $"Every {ArenaShotUpgrades.LastShotEvery}th shot deals x{N(ArenaShotUpgrades.LastShotMultiplier)}",
                ArenaUpgradeKind.CloseQuarters => $"Up to x{N(1f + ArenaShotUpgrades.CloseQuartersBonus)} damage within {Px(ArenaShotUpgrades.CloseQuartersRange)}",
                ArenaUpgradeKind.Crossfire => $"Every {ArenaShotUpgrades.CrossfireEvery}th shot also fires backward",
                ArenaUpgradeKind.Aftershock => $"Next shot after an ability deals x{N(ArenaShotUpgrades.AftershockMultiplier)}",
                ArenaUpgradeKind.DashShot => $"Dashing throws {ArenaShotUpgrades.DashShotCount} bolts of {N(ArenaShotUpgrades.DashShotDamage)} damage",
                ArenaUpgradeKind.PerfectReload => $"First shot after {Sec(ArenaShotUpgrades.PerfectReloadDelay)} deals x{N(ArenaShotUpgrades.PerfectReloadMultiplier)}",
                ArenaUpgradeKind.Deflector => $"Blocks one hit, recharges in {Sec(ArenaRoundUpgrades.DeflectorInterval[i])}",
                ArenaUpgradeKind.ReflectDash => $"Shots within {Px(ArenaRoundUpgrades.ReflectDashRadius)} of a dash turn back",
                ArenaUpgradeKind.Uplink => $"REWRITE channel -{N(ArenaRoundUpgrades.UplinkChannelPerRank * 100f * rank)}%",
                ArenaUpgradeKind.Loyalty => $"Allies last +{N(ArenaRoundUpgrades.LoyaltyLifePerRank * 100f * rank)}%, +{N(ArenaRoundUpgrades.LoyaltyHealthPerRank * 100f * rank)}% health",
                ArenaUpgradeKind.Sidearm => $"Secondary recharge -{N(ArenaRoundUpgrades.SidearmCooldownPerRank * 100f * rank)}%",
                ArenaUpgradeKind.Surge => $"{Sec(ArenaRoundUpgrades.SurgeSeconds)} of +50% fire rate after an ability",
                ArenaUpgradeKind.GlassCannon => $"x{N(ArenaRoundUpgrades.GlassCannonDamage)} damage, -{N(ArenaRoundUpgrades.GlassCannonHull)} max hull",
                ArenaUpgradeKind.HeavyRounds => $"+{N(ArenaRoundUpgrades.HeavyDamagePerRank * 100f * rank)}% damage, +{N(ArenaRoundUpgrades.HeavyCooldownPerRank * 100f * rank)}% primary cooldown",
                ArenaUpgradeKind.Redline => $"Up to +{N(ArenaRoundUpgrades.RedlineMaxBonus * 100f)}% damage at 1 hull",
                ArenaUpgradeKind.Salvage => $"+{Px(ArenaRoundUpgrades.SalvageRangePerRank * rank)} XP magnet range",
                ArenaUpgradeKind.Repair => $"Repairs {N(ArenaRoundUpgrades.RepairAmount)} hull, repeatable",
                ArenaUpgradeKind.Bounty => $"+{N(ArenaRoundUpgrades.BountyScore * 100f)}% score per pick",
                ArenaUpgradeKind.Dividend => $"+{N(ArenaRoundUpgrades.DividendCore * 100f)}% CORE per pick",
                ArenaUpgradeKind.OverclockDamage => $"+{N(ArenaRoundUpgrades.OverclockDamageStep * 100f)}% damage per pick",
                ArenaUpgradeKind.OverclockCycle => $"Cooldowns x{N(ArenaRoundUpgrades.OverclockCycleStep)} per pick",
                ArenaUpgradeKind.OverclockThrust => $"+{N(ArenaRoundUpgrades.OverclockThrustStep)} px/s shot speed per pick",
                ArenaUpgradeKind.OverclockPlating => $"+{N(ArenaRoundUpgrades.OverclockPlatingHull * rank)} max hull",
                _ => string.Empty,
            };
        }

        private static string SplitText(int rank)
        {
            var split = ArenaShotUpgrades.SplitFor(ArenaLoadoutWeapon.SingleShot, rank);
            return $"Hits burst into {split.Count} shards at {N(split.DamageMultiplier * 100f)}% damage";
        }

        private static IEnumerable<VectorCodexItem> UpgradeItems()
        {
            foreach (var upgrade in Upgrades())
            {
                string id = VectorCodexIds.Upgrade(upgrade);
                string name = ArenaProgressionSystem.UpgradeName(upgrade);
                var captured = upgrade;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Upgrades, name),
                    Shape = ArenaProgressionSystem.UpgradePreview(upgrade), Color = ArenaProgressionSystem.UpgradeColor(upgrade),
                    LockedKicker = "UPGRADE", LockedHint = "Not logged yet. Pick it on a level-up to log it.",
                    Describe = context =>
                    {
                        int max = ArenaProgressionSystem.UpgradeMaxRank(captured);
                        bool rare = ArenaProgressionSystem.IsRareUpgrade(captured);
                        return new UICodexDetail
                        {
                            Kicker = (ArenaRoundUpgrades.IsOverclock(captured) ? "OVERCLOCK" : ArenaRoundUpgrades.IsRepeatable(captured) ? "REPEATABLE" : "ROUND UPGRADE") + (captured == ArenaUpgradeKind.RayCapacitor ? "  RAY GUN ONLY" : string.Empty),
                            Name = name, Summary = ArenaProgressionSystem.UpgradeDescription(captured), Badges = rare ? new[] { "RARE" } : Array.Empty<string>(),
                            Shape = ArenaProgressionSystem.UpgradePreview(captured), Color = ArenaProgressionSystem.UpgradeColor(captured), Spin = .35f,
                            Stats = new[]
                            {
                                new UICodexStat("MAX RANK", max.ToString(CultureInfo.InvariantCulture)),
                                new UICodexStat("OFFER WEIGHT", N(ArenaProgressionSystem.UpgradeWeight(captured))),
                            },
                            LinesTitle = max > 1 ? "PER RANK" : "EFFECT",
                            Lines = Enumerable.Range(1, max).Select(rank => new UICodexStat(max > 1 ? $"RANK {rank}" : string.Empty, RankEffect(captured, rank))).ToArray(),
                            Records = new[] { new UICodexStat("TIMES PICKED", Count(context.Log.Get(id, CodexStats.Picks))) },
                        };
                    },
                };
            }
        }

        private static IEnumerable<VectorCodexItem> EvolutionItems()
        {
            foreach (var evolution in ArenaEvolutions.All)
            {
                string id = VectorCodexIds.Evolution(evolution.Kind);
                var captured = evolution;
                var color = ArenaUpgradeIcons.EvolvedColor(evolution.Kind);
                var shape = ArenaProgressionSystem.UpgradePreview(evolution.Base);
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Upgrades, evolution.Name),
                    Shape = shape, Color = color,
                    LockedKicker = "EVOLUTION", LockedHint = "Not logged yet. Max an upgrade with the right partner and take the EVOLVED card.",
                    Describe = context => new UICodexDetail
                    {
                        Kicker = "EVOLUTION  ARCADE ONLY",
                        Name = captured.Name, Summary = captured.Text, Badges = new[] { "EVOLVED" },
                        Shape = shape, Color = color, Spin = .5f,
                        Stats = new[] { new UICodexStat("FROM", ArenaProgressionSystem.UpgradeName(captured.Base)) },
                        LinesTitle = "RECIPE",
                        Lines = new[] { new UICodexStat("BASE", ArenaProgressionSystem.UpgradeName(captured.Base) + " MAX") }
                            .Concat(captured.Catalysts.Select(c => new UICodexStat("PLUS", ArenaEvolutionRules.CatalystName(c)))).ToArray(),
                        Records = new[] { new UICodexStat("TIMES TAKEN", Count(context.Log.Get(id, CodexStats.Picks))) },
                    },
                };
            }
        }

        // ---------------------------------------------------------------- modules, firmware, attachments

        private static readonly Dictionary<string, string> StatLabels = new()
        {
            [ArenaMetaStats.FireRateLevel] = "fire-rate level",
            [ArenaMetaStats.MaxHealth] = "max hull",
            [ArenaMetaStats.AbilityInterval] = "s ability interval",
            [ArenaMetaStats.SecondaryInterval] = "secondary interval",
            [ArenaMetaStats.DashCooldown] = "dash recharge",
            [ArenaMetaStats.MoveSpeed] = "move speed",
            [ArenaMetaStats.MagnetRange] = "pickup magnet range",
            [ArenaMetaStats.ScoreMultiplier] = "score",
        };

        /// <summary>A modifier as text: "+2 max hull", "x1.2 score", "dash recharge 0.42".</summary>
        internal static string Describe(StatModifier modifier)
        {
            string label = StatLabels.TryGetValue(modifier.StatId, out var known) ? known : modifier.StatId;
            return modifier.Op switch
            {
                StatModifierOp.Add => (modifier.Value >= 0f ? "+" : "") + N(modifier.Value) + " " + label,
                StatModifierOp.Multiply => "x" + N(modifier.Value) + " " + label,
                _ => label + " set to " + N(modifier.Value),
            };
        }

        internal static string FirmwareRank(int track, int rank) => track switch
        {
            StoryFirmware.Hull => $"{N(StoryFirmware.HullAt(rank))} hull ({N(StoryFirmware.HullAt(rank) / 2f)} hearts), +{N(StoryFirmware.ThrustPerRank * rank)} thrust",
            StoryFirmware.Primary => $"+{N(StoryFirmware.DamagePerRank * ArenaWeaponSystem.ProjectileDamageShare * rank)} damage per round, fire-rate level {rank}",
            _ => $"Ability interval {Sec(StoryFirmware.AbilityIntervalAt(rank))}",
        };

        private static IEnumerable<VectorCodexItem> ModuleItems()
        {
            for (int index = 0; index < ArenaMetaModules.Count; index++)
            {
                var module = ArenaMetaModules.All[index];
                string id = VectorCodexIds.Module(module.Kind);
                int captured = index;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Modules, module.Name),
                    Shape = module.Shape, Color = module.Color,
                    LockedKicker = "ARCADE META MODULE", LockedHint = "Not owned yet. Buy it in the Arcade Meta Shop with CORE.",
                    Describe = context => new UICodexDetail
                    {
                        Kicker = "ARCADE META MODULE", Name = module.Name, Summary = module.Description,
                        Shape = module.Shape, Color = module.Color, Pulse = .04f,
                        Stats = Enumerable.Range(1, ArenaMetaModules.MaxRankOf(captured))
                            .Select(rank => new UICodexStat($"RANK {rank}", $"{ArenaMetaModules.PriceOfRank(captured, rank)} CORE")).ToArray(),
                        LinesTitle = "EFFECT WHEN EQUIPPED, BY RANK",
                        Lines = module.Ranks.Select((definition, rank) => new UICodexStat($"RANK {rank + 1}", ArenaMetaModules.RankLine(captured, rank + 1))).ToArray(),
                        Records = new[]
                        {
                            new UICodexStat("STATUS", ArenaMetaModules.IsEquipped(context.Meta, captured) ? "EQUIPPED" : ArenaMetaModules.IsOwned(context.Meta, captured) ? "OWNED" : "LOCKED"),
                            new UICodexStat("RANK", ArenaMetaModules.IsOwned(context.Meta, captured) ? $"{ArenaMetaModules.Rank(context.Meta, captured)} / {ArenaMetaModules.MaxRankOf(captured)}" : $"0 / {ArenaMetaModules.MaxRankOf(captured)}"),
                        },
                    },
                };
            }
            for (int track = 0; track < StoryFirmware.Names.Length; track++)
            {
                string id = VectorCodexIds.Firmware(track);
                int captured = track;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Modules, StoryFirmware.Names[track] + " FIRMWARE"),
                    Shape = StoryFirmware.Shapes[track], Color = StoryFirmware.Colors[track],
                    LockedKicker = "STORY FIRMWARE", LockedHint = "Not installed yet. Spend SP at the Story Firmware Updater.",
                    Describe = context =>
                    {
                        int rank = captured == StoryFirmware.Hull ? context.Story.ShipHullLevel : captured == StoryFirmware.Primary ? context.Story.PrimaryFirmwareLevel : context.Story.AbilityFirmwareLevel;
                        return new UICodexDetail
                        {
                            Kicker = "STORY FIRMWARE", Name = StoryFirmware.Names[captured] + " FIRMWARE", Summary = StoryFirmware.Details[captured],
                            Shape = StoryFirmware.Shapes[captured], Color = StoryFirmware.Colors[captured], Pulse = .04f,
                            Stats = new[]
                            {
                                new UICodexStat("MAX RANK", StoryFirmware.MaxRank.ToString(CultureInfo.InvariantCulture)),
                                new UICodexStat("PRICE", $"{StoryFirmware.PricePerRank} SP PER RANK"),
                            },
                            LinesTitle = "PER RANK",
                            Lines = Enumerable.Range(1, StoryFirmware.MaxRank).Select(r => new UICodexStat($"RANK {r}", FirmwareRank(captured, r))).ToArray(),
                            Records = new[] { new UICodexStat("INSTALLED", $"RANK {Math.Clamp(rank, 0, StoryFirmware.MaxRank)}") },
                        };
                    },
                };
            }
            for (int index = 0; index < StoryAttachments.Count; index++)
            {
                string id = VectorCodexIds.Attachment(index);
                int captured = index;
                yield return new VectorCodexItem
                {
                    Entry = Entry(id, VectorCodexIds.Modules, StoryAttachments.Names[index]),
                    Shape = StoryAttachments.Shapes[index], Color = StoryAttachments.Colors[index],
                    LockedKicker = "STORY ATTACHMENT", LockedHint = "Not printed yet. Print it at the Story Unit Printer.",
                    Describe = context => new UICodexDetail
                    {
                        Kicker = "STORY ATTACHMENT", Name = StoryAttachments.Names[captured], Summary = StoryAttachments.Details[captured],
                        Shape = StoryAttachments.Shapes[captured], Color = StoryAttachments.Colors[captured], Pulse = .04f,
                        Stats = new[] { new UICodexStat("PRICE", $"{StoryFirmware.PricePerRank} SP"), new UICodexStat("SLOTS", "ONE AT A TIME") },
                        Records = new[] { new UICodexStat("STATUS", context.Story.EquippedAttachment == captured + 1 ? "EQUIPPED" : ModifierFlags.Has(context.Story.UnlockedAttachmentsMask, captured) ? "PRINTED" : "LOCKED") },
                    },
                };
            }
        }

        // ---------------------------------------------------------------- story

        /// <summary>"LOGGED AFTER: 08 ECHO" for entries a mission unlocks.</summary>
        private static UICodexStat[] LoreSource(VectorLoreEntry lore)
        {
            var campaign = StoryProgress.Campaign;
            int index = lore.UnlockMission == null ? -1 : campaign.IndexOf(lore.UnlockMission);
            if (index < 0) return new[] { new UICodexStat("LOGGED", "FROM THE START") };
            return new[]
            {
                new UICodexStat("LOGGED AFTER", $"{StoryCampaign.Number(index)} {campaign[index].Name}"),
                new UICodexStat("ACT", StoryCampaign.Roman(campaign[index].Act)),
            };
        }

        private static IEnumerable<VectorCodexItem> LoreItems()
        {
            foreach (var lore in VectorCodexLore.All)
            {
                var captured = lore;
                yield return new VectorCodexItem
                {
                    Entry = Entry(lore.Id, VectorCodexIds.Story, lore.Title),
                    Shape = lore.Shape, Color = lore.Color,
                    LockedKicker = "STORY", LockedHint = $"Unlocks as the story continues (ACT {StoryCampaign.Roman(lore.Act)}).",
                    Describe = context => new UICodexDetail
                    {
                        Kicker = captured.Kicker, Name = captured.Title, Summary = captured.Summary, Body = captured.Body,
                        Shape = captured.Shape, Color = captured.Color, Pulse = .05f, PulseFrequency = .8f,
                        Records = LoreSource(captured),
                    },
                };
            }
        }
    }

    /// <summary>The variants VECTOR records separately.</summary>
    public static class VectorCodexHooks
    {
        public const string HardVariant = "hard";
    }
}
