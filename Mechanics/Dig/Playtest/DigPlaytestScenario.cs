using System;
using System.Globalization;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Autoplay setup for Dig (--scenario, keys split by '/', values after ':'), e.g. <c>seed:7/skip:hub/iron:200</c>.
    /// Keys: seed:N (run seeds), skip:title (start at the hub) | skip:hub (start in a run), iron:N and relics:N (hub
    /// currency), debtleft:N (debt nearly paid: see the win screen), hp:N (above the suit's max raises it: footage), air:N (DIVE air), closeup (start at max zoom),
    /// divefor:N (bot digs down N s before heading home), level:N (shift starts at level N), deeper:N (shift bot goes
    /// deeper N times, then clocks out), levelfor:N (shift bot mines N s per level before the lift), nearlift (footage: shift levels start in the lift bay, a dive beside its drop shaft), gold:N / fuel:N (carried gold / drill fuel at the start), feel (stamp the feel test course; use with bot feel), collapse (stamp the cave-in course; use with bot collapse), stress:off (LOAD-BEARING rock off: the simple support rule), heavy:off|on (HEAVY POCKETS), tremor:N|off (tremors start after N s on a level), tremorstyle:classic|A|B|C|D (rockfall, D default), frontgap:N (footage: the C/D front starts N px behind), stay:N (footage: the shift bot stands still N s per level), failevery:N (footage: D failures every N s), critters (footage: the biome's new enemies spawn around the start), nearpocket (footage: start beside the nearest ore pocket), showcase (footage: start beside the nearest guarded pocket, facing the gem core; bot clarity), lineup (footage: all nine creatures standing still in one room), arena (footage: a stone room with the biome's three new enemies; bot critters), molecourse (footage: that room with a stone floor and one mole buried under it; bot critters), jittercourse (footage: that room with a spitter by the wall, a slug and a mole out near the pacing miner; bot critters), thiefcourse (footage: the pilferer route course; bot thief), bombcourse (footage: hard shell and held slab rooms; bots bombs-shell, bombs-ceiling), threat:classic|new (creature set: classic, or travel danger along the route). Progression (2026-12-15): debtpaid:N (N% of the debt paid, milestones fire and queue their warden cards), licenses:none|all|grapple+bombs (replaces the save's licenses), shortcut:N (N tunneller shortcuts owned, shifts start in biome N+1), tunnelpaid:G@I (gold/iron already paid toward the next shortcut), divert:N (DIVERT %), cards:off (drop pending warden cards), fresh (footage: start from a new save; autoplay saves are a sandbox copy), aids:all (every navigation/info aid on without the scanner; dev builds only). The art agent owns style:/zoom:/stylecycle:/map: keys; DigPresentation owns ambient:off|mix, backwall:A|B|C and the footage keys ambientcycle:N/backwallcycle:N.
    /// </summary>
    public sealed class DigPlaytestScenario
    {
        public int Seed;
        public DigScreen? StartScreen;
        public int? Iron, Relics, DebtLeft;
        public float? Health, Air;
        /// <summary>Carried gold at the start of a run / shift (key <c>gold:N</c>).</summary>
        public int? Gold;
        /// <summary>Drill fuel at the start of a shift (key <c>fuel:N</c>).</summary>
        public float? Fuel;
        public bool Closeup;
        /// <summary>Stamp the movement/digging test course (DigFeelCourse) into the run map.</summary>
        public bool Feel;
        /// <summary>Stamp the cave-in test course (DigCollapseCourse) into the run map.</summary>
        public bool Collapse;
        /// <summary>stress:off|on: the LOAD-BEARING hook (null = leave the session preference alone).</summary>
        public bool? LoadBearing;
        public float DiveFor = 12f;
        /// <summary>Shift: start at this level (0-based; key <c>level:N</c> is 1-based), only for the first shift built.
        /// DIVE: the segment the first dive starts at (footage: level:5 starts at 268 m).</summary>
        public int StartLevel;
        /// <summary>Shift bot: how many times it picks GO DEEPER before it clocks out (default 2).</summary>
        public int Deeper = 2;
        /// <summary>Shift bot: seconds it mines a level before it heads for the lift.</summary>
        public float LevelFor = 10f;
        /// <summary>Footage shortcut (key <c>nearlift</c>): every shift level starts in the lift bay, so one short run can
        /// show several lift panels, a station and the summary. Never a gameplay setting.</summary>
        public bool NearLift;
        /// <summary>heavy:off|on (null = session default, on).</summary>
        public bool? HeavyPockets;
        /// <summary>tremor:N seconds on a level before tremors; tremor:off = never (float.MaxValue).</summary>
        public float? TremorStart;
        /// <summary>Rockfall style (tremorstyle:classic|A|B|C|D; D CAVE-IN is the default).</summary>
        public DigTremorStyle? TremorStyle;
        /// <summary>Footage (frontgap:N): the C/D front starts N px behind the player.</summary>
        public float FrontGap;
        /// <summary>Footage (stay:N): the shift bot stands still for the first N s of each level (lets the cave-in reach it).</summary>
        public float Stay;
        /// <summary>Footage (failevery:N): D's B-style failures every N s.</summary>
        public float FailEvery;
        /// <summary>Bot `reasons`: keep detouring this many s after the tremors start (linger:N, footage of the pressure).</summary>
        public float Linger;
        /// <summary>Footage: the biome's new enemies spawn a short walk from the start (every level).</summary>
        public bool Critters;
        /// <summary>Footage: the first level starts beside its nearest ore pocket.</summary>
        public bool NearPocket;
        /// <summary>Footage (clarity explainer, bot <c>clarity</c>): the first level starts beside its nearest guarded
        /// pocket, on the side of the nearest gem core.</summary>
        public bool Showcase;
        /// <summary>Footage (biome clips): a stone room around the start with the biome's three new enemies placed to
        /// do their jobs (DigReasonsFootage.BuildCritterArena; bot <c>critters</c> paces in it).</summary>
        public bool Arena;
        /// <summary>Footage (mole tells, bot <c>critters</c>): the arena room with a thick stone floor and only a mole in
        /// it, buried under the floor to one side (DigReasonsFootage.BuildMoleCourse).</summary>
        public bool MoleCourse;
        /// <summary>Footage: the critters bot never drills its floor patch (set by molecourse: the floor is the mole's).</summary>
        public bool NoFloorDrill;
        /// <summary>Footage (turning-round check, bot <c>critters</c>): the arena room with a spitter by the left wall, a slug
        /// and a mole out on the floor, all near the pacing miner (DigReasonsFootage.BuildJitterCourse).</summary>
        public bool JitterCourse;
        /// <summary>Footage (lineup): every creature side by side in one stone room, standing still (before/after stills).</summary>
        public bool Lineup;
        /// <summary>Footage (pilferer route check, bot <c>thief</c>): stamp DigThiefCourse into the first level.</summary>
        public bool ThiefCourse;
        /// <summary>Footage (bombs, bots <c>bombs-shell</c>/<c>bombs-ceiling</c>): stamp DigBombCourse into the first level.</summary>
        public bool BombCourse;
        /// <summary>threat:classic|new: the creature set shift levels are built with (null = session default, classic).</summary>
        public DigThreatMode? Threat;
        /// <summary>debtpaid:N: percent of the debt paid (milestones fire).</summary>
        public float? DebtPaidPercent;
        /// <summary>licenses:...: the save's licenses (null = leave them).</summary>
        public DigLicense? Licenses;
        public int? Shortcuts;
        public int? TunnelGold, TunnelIron, Divert;
        public bool CardsOff;
        /// <summary>fresh: the autoplay sandbox save starts over as a new inmate (DigDemoConfig swaps in a new state).</summary>
        public bool Fresh;
        /// <summary>aids:all: every navigation / info aid on, scanner or not (dev builds only; footage and playtests).</summary>
        public bool AllAids;
        private bool _metaApplied;

        public static DigPlaytestScenario Parse(string text)
        {
            var s = new DigPlaytestScenario();
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':', 2);
                string key = kv[0].Trim().ToLowerInvariant();
                string value = kv.Length > 1 ? kv[1].Trim() : string.Empty;
                float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
                switch (key)
                {
                    case "seed": s.Seed = (int)number; break;
                    case "skip": s.StartScreen = value == "hub" ? DigScreen.Run : DigScreen.Hub; break;
                    case "iron": s.Iron = (int)number; break;
                    case "relics": s.Relics = (int)number; break;
                    case "debtleft": s.DebtLeft = (int)number; break;
                    case "hp": s.Health = number; break;
                    case "air": s.Air = number; break;
                    case "closeup": s.Closeup = true; break;
                    case "feel": s.Feel = true; break;
                    case "collapse": s.Collapse = true; break;
                    case "stress": s.LoadBearing = value != "off"; break;
                    case "divefor": s.DiveFor = number; break;
                    case "level": s.StartLevel = Math.Max(0, (int)number - 1); break;
                    case "deeper": s.Deeper = (int)number; break;
                    case "levelfor": s.LevelFor = number; break;
                    case "nearlift": s.NearLift = true; break;
                    case "gold": s.Gold = (int)number; break;
                    case "fuel": s.Fuel = number; break;
                    case "heavy": s.HeavyPockets = value != "off"; break;
                    case "tremor": s.TremorStart = value == "off" ? float.MaxValue : Math.Max(0f, number); break;
                    case "tremorstyle": s.TremorStyle = DigTremorRules.Parse(value); break;
                    case "linger": s.Linger = number; break;
                    case "frontgap": s.FrontGap = Math.Max(0f, number); break;
                    case "stay": s.Stay = Math.Max(0f, number); break;
                    case "failevery": s.FailEvery = Math.Max(0f, number); break;
                    case "critters": s.Critters = true; break;
                    case "nearpocket": s.NearPocket = true; break;
                    case "showcase": s.Showcase = true; break;
                    case "arena": s.Arena = true; break;
                    case "molecourse": s.MoleCourse = true; s.NoFloorDrill = true; break;
                    case "jittercourse": s.JitterCourse = true; s.NoFloorDrill = true; break;
                    case "lineup": s.Lineup = true; break;
                    case "thiefcourse": s.ThiefCourse = true; break;
                    case "bombcourse": s.BombCourse = true; break;
                    case "threat": s.Threat = value == "new" ? DigThreatMode.New : DigThreatMode.Classic; break;
                    case "debtpaid": s.DebtPaidPercent = Math.Clamp(number, 0f, 99.9f); break;
                    case "licenses": case "license": s.Licenses = DigLicenses.Parse(value); break;
                    case "shortcut": s.Shortcuts = Math.Clamp((int)number, 0, DigShortcuts.All.Count); break;
                    case "tunnelpaid":
                    {
                        var gi = value.Split('@');
                        if (int.TryParse(gi[0], out int g)) s.TunnelGold = g;
                        if (gi.Length > 1 && int.TryParse(gi[1], out int ir)) s.TunnelIron = ir;
                        break;
                    }
                    case "divert": s.Divert = (int)number; break;
                    case "cards": s.CardsOff = value == "off"; break;
                    case "fresh": s.Fresh = true; break;
                    case "gems": s.GemMode = DigEconomy.ParseGemMode(value); break;
                    case "aids": s.AllAids = value == "all"; break;
                }
            }
            return s;
        }

        /// <summary>The <c>level:N</c> start, once (later shifts start at level 1).</summary>
        public int TakeStartLevel()
        {
            int level = StartLevel;
            StartLevel = 0;
            return level;
        }

        /// <summary>Once per process (autoplay saves are a sandbox copy).</summary>
        /// <summary>gems:gold / gems:resource (DigEconomy; the gem pick is pending).</summary>
        public DigGemMode? GemMode;

        public void ApplyToMeta(DigMetaState meta)
        {
            if (_metaApplied || meta == null) return;
            _metaApplied = true;
            if (Iron.HasValue) meta.Iron = Iron.Value;
            if (Relics.HasValue) meta.Relics = Relics.Value;
            if (DebtLeft.HasValue) { meta.DebtPaid = Math.Max(0, meta.DebtTotal - DebtLeft.Value); meta.SentenceServed = false; }
            if (DebtPaidPercent.HasValue)
            {
                meta.DebtPaid = (int)(meta.DebtTotal * DebtPaidPercent.Value / 100f);
                meta.SentenceServed = false;
                meta.Runs = Math.Max(1, meta.Runs);
                DigMilestones.Check(meta);
            }
            if (Licenses.HasValue) DigLicenses.Set(meta, Licenses.Value);
            if (Shortcuts.HasValue)
            {
                meta.Shortcuts = Shortcuts.Value;
                meta.TunnelRoutes = Math.Max(meta.TunnelRoutes, Math.Min(DigShortcuts.All.Count, Shortcuts.Value + 1));
                meta.StartBiome = Shortcuts.Value;
            }
            if (TunnelGold.HasValue || TunnelIron.HasValue)
            {
                meta.TunnelRoutes = Math.Max(meta.TunnelRoutes, Math.Min(DigShortcuts.All.Count, meta.Shortcuts + 1));
                if (TunnelGold.HasValue) meta.TunnelGold = TunnelGold.Value;
                if (TunnelIron.HasValue) meta.TunnelIron = TunnelIron.Value;
            }
            if (Divert.HasValue) meta.TunnelDivert = Divert.Value;
            if (CardsOff) meta.PendingCards?.Clear();
            if (GemMode.HasValue) meta.GemMode = DigEconomy.GemModeId(GemMode.Value);
        }

        public void ApplyToRun(World world)
        {
            // A shift's later levels carry the player over: hp:/gold: only set up its first level.
            bool laterLevel = (DigShiftSystem.TryGetLevel(world, out _, out var shiftLevel) && shiftLevel.Shift?.Player != null)
                || (DigDive.TryGet(world, out _, out var diveSegment) && diveSegment.State?.Player != null); // DIVE: later segments carry over too
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                if ((!Gold.HasValue && !Fuel.HasValue) || laterLevel) break;
                var dig = world.GetComponent<DigPlayerComponent>(e);
                if (Gold.HasValue) dig.Gold = Math.Min(dig.CarryCap, Gold.Value);
                if (Fuel.HasValue && dig.FuelMax > 0f) dig.Fuel = Math.Clamp(Fuel.Value, 0f, dig.FuelMax);
                world.AddComponent(e, dig);
                break;
            }
            foreach (var e in world.Query<DigPlayerComponent, StatsComponent>())
            {
                if (!Health.HasValue || laterLevel) break;
                var stats = world.GetComponent<StatsComponent>(e);
                stats.MaxHealth = Math.Max(stats.MaxHealth, Health.Value); // footage: hp above the suit's max raises it
                stats.Health = Health.Value;
                world.AddComponent(e, stats);
                break;
            }
            foreach (var e in world.Query<DigRunComponent>())
            {
                if (!Air.HasValue || laterLevel) break;
                var run = world.GetComponent<DigRunComponent>(e);
                if (run.Mode == DigMode.Dive) { run.Oxygen = Math.Min(run.OxygenMax, Air.Value); world.AddComponent(e, run); }
                break;
            }
            if (Feel)
                ECS_Base.Mechanics.Dig.Playtest.DigFeelCourse.Build(world);
            bool nearLift = NearLift && !laterLevel;
            if (nearLift) NearLift = false; // the first level only: later levels (and later shifts) are walked
            if (nearLift)
                foreach (var lift in world.Query<DigLiftComponent, ECS_Base.Mechanics.Movement.Components.PositionComponent>())
                {
                    var at = world.GetComponent<ECS_Base.Mechanics.Movement.Components.PositionComponent>(lift).Value; // lift top-left (10x14 on the floor)
                    foreach (var p in world.Query<DigPlayerComponent>())
                    {
                        world.AddComponent(p, new ECS_Base.Mechanics.Movement.Components.PositionComponent(at.X - 8, at.Y + 3));
                        var moved = world.GetComponent<DigPlayerComponent>(p);
                        moved.FallStartY = at.Y + 3; // a teleport is not a fall
                        world.AddComponent(p, moved);
                        break;
                    }
                    break;
                }
            if (nearLift && DigDive.TryGet(world, out _, out var diveNear)) // DIVE: start beside the drop shaft
                foreach (var p in world.Query<DigPlayerComponent>())
                {
                    var at = diveNear.Exit + new Vector2(-DigDiveRules.DropHalfWidth - 14, -11);
                    world.AddComponent(p, new ECS_Base.Mechanics.Movement.Components.PositionComponent(at.X, at.Y));
                    var moved = world.GetComponent<DigPlayerComponent>(p);
                    moved.FallStartY = at.Y;
                    world.AddComponent(p, moved);
                    break;
                }
            if (Collapse)
                ECS_Base.Mechanics.Dig.Playtest.DigCollapseCourse.Build(world);
            if (Critters) ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.SpawnBiomeCritters(world);
            if (NearPocket && !laterLevel) { NearPocket = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.MoveNearPocket(world); }
            if (ThiefCourse && !laterLevel) { ThiefCourse = false; ECS_Base.Mechanics.Dig.Playtest.DigThiefCourse.Build(world); }
            if (BombCourse) { BombCourse = false; ECS_Base.Mechanics.Dig.Playtest.DigBombCourse.Build(world); }
            if (Arena && !laterLevel) { Arena = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.BuildCritterArena(world); }
            if (JitterCourse && !laterLevel) { JitterCourse = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.BuildJitterCourse(world); }
            if (MoleCourse && !laterLevel) { MoleCourse = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.BuildMoleCourse(world); }
            if (Lineup && !laterLevel) { Lineup = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.BuildLineup(world); }
            if (Showcase && !laterLevel) { Showcase = false; ECS_Base.Mechanics.Dig.Playtest.DigReasonsFootage.MoveNearPocket(world, DigPocketKind.Guarded, DigPocketKind.HardShell); }
            if (Closeup)
                foreach (var e in world.Query<DigCameraComponent>())
                {
                    var cam = world.GetComponent<DigCameraComponent>(e);
                    cam.TargetZoom = cam.MaxZoom;
                    world.AddComponent(e, cam);
                    break;
                }
        }
    }
}
