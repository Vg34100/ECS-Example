using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Sets up an autoplay run for footage, the way the Sandbox would (--scenario).
    /// Syntax (no spaces; avoids characters cmd.exe splits on):
    ///   spawn:Sweeper+Shielder/every:6/primary:BurstShot/secondary:Splitter/ability:Bomb/upgrade:HomingShots@3+CriticalShot/hp:40/wave:5
    /// spawn   roles spawned when the run starts (and again every N seconds with every:N)
    /// primary, secondary, ability   loadout, by enum name
    /// upgrade round upgrades, Kind@rank
    /// hp      max and current health (keeps the bot alive for longer footage)
    /// wave    jump the run to this wave (boss waves come from the wave number; 30+ is the HARD MODE loop)
    /// bosshp  every boss starts at this share of its health (bosshp:0.05 to film a boss dying, e.g. the wave-25 Insect
    ///         whose defeat opens HARD MODE: wave:25/bosshp:0.05)
    /// tutorial  queue the Arcade first-run tutorial (bots other than "tutorial" then skip it with [TAB])
    /// levelup open a level-up card every N seconds (fills the XP bar; for filming the upgrade cards)
    /// graze   GRAZE feature on for the Arcade run: bare graze (or graze:on / graze:pulse) = PULSE; graze:off = off
    /// wreckage   WRECKAGE feature on for the Arcade run
    /// health  HEALTH DROPS forced on (health:on) for any run; ARCADE and BLITZ have them anyway (mode data)
    /// healthlook  repair capsule look A|B|C (ArenaHealthLook; candidates awaiting a pick, B is the default)
    /// healthdrop  footage: a repair capsule 110 px from the ship every N s (healthdrop:7), so the pickup is easy to film
    ///         (needs health:on; the real drops are rare)
    /// hurt    footage: start the run this much health below max (hurt:4), so a repair capsule has something to heal
    /// grazefill  GRAZE meter starts with this many pips (footage: the dodging bots rarely skim shots, so a payoff can take a minute)
    /// cut     footage: once the Divider is out, break it at segment N (cut:18 = an 18-segment front, an 11-segment back
    ///         half to rewrite), as a kill there would
    /// allies  footage: keep N REWRITE allies (allies:3, or allies:3@Tank for a role; default Tank), topped up next to the
    ///         ship every 2 s (PRISM refraction footage: ship:prism/allies:3)
    /// ship    fly this ship (vector, needle, echo, anchor, tether, prism), whether or not it is unlocked (footage only; the
    ///         sandboxed save store keeps the selection)
    /// bossphase  footage: skip the boss's pattern ahead N phases (bossphase:2), optionally from second T (bossphase:2@6), one
    ///         skip a second; after the last skip the boss's shield links are cleared and bosshp (if given) applies then
    ///         instead of at spawn (Story M11: past the False Mind's creepers; M15: straight to the CHOIR and the finish)
    /// zoom    footage: hold the camera at this zoom (the game's is 1.5; zoom:2.4 = a close follow on the ship for REWRITE
    ///         close-ups). Camera only, gameplay is untouched.
    /// evolve   footage: meet these evolutions' recipes (evolve:LockOn+Pinball; base to max, cheapest catalyst), so the next
    ///         level-up offers an EVOLVED card (pair with levelup:N to film the card)
    /// evolved  footage: take these evolutions outright (evolved:Supernova+ChainReaction; base raised to max), to film the effect
    /// challenges  footage: challenges:fresh = a brand-new player's challenge progress (nothing kept from older saves, so
    ///         weapons and abilities are locked), applied on the first frame
    /// challengefill  footage: start the run with a challenge counter at N (challengefill:kills@55 = five kills from
    ///         SPREAD SHOT's "60 in one run"), several joined with +
    /// mode    play this Arcade mode (arcade, daily, boss-rush, blitz), unlocked for the footage if it is not (sandboxed save);
    ///         a DAILY gets the day's ranked attempt back, so the footage shows a ranked run
    /// timer   footage: a timed mode's clock starts with this many seconds left (timer:12 = BLITZ about to end)
    /// meta    footage: Arcade meta modules for this run, Module@rank joined with + (meta:LongDash@3+DashCharge+Reroll@2;
    ///         ArenaMetaUpgrade names, rank 1 by default), applied like equipped modules on the first playing frame
    ///         (QUICK START then fires on the next frame)
    /// juice   footage: juice:classic = the hit effects as they were before round 1 (spawn markers, bursts, no sparks, slow
    ///         motion, impact frames, boss wreck or death beat), for BEFORE clips
    /// rumblemeter  footage: draw what the controller would feel as a meter (video can't show vibration)
    /// clutterlog   log [juice] effect counts and coverage (whole arena, near the ship) every second
    /// flashes  flashes:reduced = Settings FLASHES REDUCED for this run
    /// shake    shake:off|low|normal = Settings SCREEN SHAKE for this run
    /// sector  footage: start in sector N (1-based; sector:3 = wave 21, LANES)
    /// sectortour  footage: every N s jump to the next sector's first wave (enemies cleared), to film each sector and its change
    /// event   footage: start this run event (swarm, overcharge, blackout, elite-hunt, bounty) on the current wave after 2 s
    /// eventtour  footage: start the next run event every N s (all five in turn)
    /// elites  footage: the next N wave spawns come as elites (traits roll as usual)
    /// pacing  footage: pacing:fresh = a brand-new player's enemy pool (vector_pacing.json reset; sandboxed save)
    /// contact footage: show the NEW CONTACT card for this role after 2 s (contact:Sweeper)
    /// Names are case-insensitive. Unknown names are logged and skipped.
    /// </summary>
    public sealed partial class VectorPlaytestScenario
    {
        private readonly List<ArenaEnemyRole> _spawns = new List<ArenaEnemyRole>();
        private bool _maxPool;
        private readonly List<(ArenaUpgradeKind kind, int rank)> _upgrades = new List<(ArenaUpgradeKind, int)>();
        private readonly List<string> _problems = new List<string>();
        private readonly List<ArenaEvolutionKind> _evolve = new List<ArenaEvolutionKind>(), _evolved = new List<ArenaEvolutionKind>();
        private ArenaLoadoutWeapon? _primary, _secondary;
        private ArenaLoadoutAbility? _ability;
        private float _every, _nextSpawn, _levelUpEvery, _nextLevelUp;
        private int _health, _wave;
        // vr2-finale footage keys: loop:N, final:<kind>, finalhp:N, loopmods:<Mod>@N+..., secrethint
        private int _loops = -1;
        private ArenaBossKind? _final;
        private float _finalHealth;
        private bool _secretHint, _finalScaled;
        private readonly List<(ArenaLoopModifier mod, int stacks)> _loopMods = new();
        private float _bossHealth;
        private readonly HashSet<int> _scaledBosses = new HashSet<int>();
        private ArenaGrazeMode? _graze;
        private bool _wreckage;
        private bool _healthDrops;
        private float _hurt;
        private float _healthDropEvery, _nextHealthDrop = 2f;
        private int _grazeFill;
        private bool _grazeFilled;
        private bool _applied;
        private readonly List<(ArenaMetaUpgrade module, int rank)> _meta = new List<(ArenaMetaUpgrade, int)>();
        private ArenaShip? _ship;
        /// <summary>Round 2 medals (footage): seed this many Story medals; EXPERT MODE on (campaign finished); a hull color.</summary>
        private int _medalSeed = -1;
        private bool _expertOn;
        private string _hullColor;
        private int _allies;
        private ArenaEnemyRole _allyRole = ArenaEnemyRole.Tank;
        private float _nextAlly;
        private int _cutAt = -1;
        private bool _cut;
        private int _bossPhases;
        private bool _freshChallenges, _earlyApplied, _challengeFilled;
        private readonly List<(string counter, int value)> _challengeFill = new List<(string, int)>();
        private float _bossPhaseAt, _nextBossPhase;
        private ArenaMode? _mode;
        private float _timer;
        private bool _juiceClassic, _rumbleMeter, _clutterLog, _flashesReduced;
        private ArenaShakeLevel? _shake;
        // vr2 sectors footage
        private int _sector, _tourSector;
        private float _sectorTour, _nextSectorJump, _eventTour, _nextEvent = 2f;
        private ArenaRunEventKind? _event;
        private bool _eventDone, _freshPacing, _contactDone;
        private int _elites, _tourEvent, _eventWaitWave = -1;
        private ArenaEnemyRole? _contact;
        /// <summary>The Arcade mode this scenario plays (null = whatever is selected).</summary>
        public ArenaMode? Mode => _mode;
        /// <summary>Footage camera zoom (0 = the game's own).</summary>
        public float Zoom { get; private set; }
        /// <summary>The ship this scenario flies (null = whatever is selected).</summary>
        public ArenaShip? Ship => _ship;

        public bool IsEmpty { get; private set; } = true;
        /// <summary>The run starts with the first-run tutorial (as on a fresh save).</summary>
        public bool QueueTutorial { get; private set; }

        public static VectorPlaytestScenario Parse(string text)
        {
            var scenario = new VectorPlaytestScenario();
            if (string.IsNullOrWhiteSpace(text)) return scenario;
            scenario.IsEmpty = false;
            foreach (string part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(':');
                string key = colon < 0 ? part : part.Substring(0, colon);
                string value = colon < 0 ? "" : part.Substring(colon + 1);
                switch (key.ToLowerInvariant())
                {
                    case "spawn":
                        foreach (string role in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                            if (TryEnum(role, out ArenaEnemyRole r)) scenario._spawns.Add(r); else scenario._problems.Add($"unknown enemy {role}");
                        break;
                    case "every": scenario._every = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "primary": if (TryEnum(value, out ArenaLoadoutWeapon p)) scenario._primary = p; else scenario._problems.Add($"unknown weapon {value}"); break;
                    case "secondary": if (TryEnum(value, out ArenaLoadoutWeapon s)) scenario._secondary = s; else scenario._problems.Add($"unknown weapon {value}"); break;
                    case "ability": if (TryEnum(value, out ArenaLoadoutAbility a)) scenario._ability = a; else scenario._problems.Add($"unknown ability {value}"); break;
                    case "upgrade":
                        foreach (string entry in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] bits = entry.Split('@');
                            int rank = bits.Length > 1 ? int.Parse(bits[1], CultureInfo.InvariantCulture) : 1;
                            if (TryEnum(bits[0], out ArenaUpgradeKind kind)) scenario._upgrades.Add((kind, rank)); else scenario._problems.Add($"unknown upgrade {bits[0]}");
                        }
                        break;
                    case "evolve":
                    case "evolved":
                        foreach (string name in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                            if (ArenaEvolutions.TryParse(name, out var evolution)) (key.ToLowerInvariant() == "evolve" ? scenario._evolve : scenario._evolved).Add(evolution);
                            else scenario._problems.Add($"unknown evolution {name}");
                        break;
                    case "hp": scenario._health = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "maxpool": scenario._maxPool = true; break; // every capped card the loadout can use at its cap (OVERCLOCK footage)
                    case "levelup": scenario._levelUpEvery = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "wave": scenario._wave = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "loop": scenario._loops = Math.Max(0, int.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "final": if (TryEnum(value, out ArenaBossKind finalKind) && ArenaFinaleRules.IsFinalBoss(finalKind)) scenario._final = finalKind; else scenario._problems.Add($"unknown final boss {value}"); break;
                    case "finalhp": scenario._finalHealth = Math.Clamp(float.Parse(value, CultureInfo.InvariantCulture), .001f, 1f); break;
                    case "secrethint": scenario._secretHint = true; break;
                    case "loopmods":
                        foreach (var item in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var bits = item.Split('@');
                            if (TryEnum(bits[0], out ArenaLoopModifier loopMod)) scenario._loopMods.Add((loopMod, bits.Length > 1 ? int.Parse(bits[1], CultureInfo.InvariantCulture) : 1));
                            else scenario._problems.Add($"unknown loop modifier {bits[0]}");
                        }
                        break;
                    case "bosshp": scenario._bossHealth = Math.Clamp(float.Parse(value, CultureInfo.InvariantCulture), .001f, 1f); break;
                    case "tutorial": scenario.QueueTutorial = true; break;
                    case "graze":
                        // Bare "graze" (or graze:on) = PULSE, the default payoff.
                        int grazeMode = value.Length == 0 || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase) ? (int)ArenaGrazeMode.Pulse
                            : Array.FindIndex(ArenaGrazeTuning.ModeNames, n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase));
                        if (grazeMode >= 0) scenario._graze = (ArenaGrazeMode)grazeMode; else scenario._problems.Add($"unknown graze payoff {value}");
                        break;
                    case "grazefill": scenario._grazeFill = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "healthdrop": scenario._healthDropEvery = Math.Max(1f, float.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "hurt": scenario._hurt = Math.Max(0f, float.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "healthlook": if (ArenaHealthLooks.TryParse(value, out var look)) ArenaHealthLooks.Current = look; else scenario._problems.Add($"unknown health look {value}"); break;
                    case "health": scenario._healthDrops = !string.Equals(value, "off", StringComparison.OrdinalIgnoreCase); break;
                    case "wreckage": scenario._wreckage = !string.Equals(value, "off", StringComparison.OrdinalIgnoreCase); break;
                    case "cut": scenario._cutAt = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "bossphase":
                    {
                        string[] bits = value.Split('@');
                        scenario._bossPhases = int.Parse(bits[0], CultureInfo.InvariantCulture);
                        if (bits.Length > 1) scenario._bossPhaseAt = float.Parse(bits[1], CultureInfo.InvariantCulture);
                        break;
                    }
                    case "zoom": scenario.Zoom = Math.Clamp(float.Parse(value, CultureInfo.InvariantCulture), .5f, 6f); break;
                    case "allies":
                    {
                        string[] bits = value.Split('@');
                        scenario._allies = int.Parse(bits[0], CultureInfo.InvariantCulture);
                        if (bits.Length > 1) { if (TryEnum(bits[1], out ArenaEnemyRole allyRole)) scenario._allyRole = allyRole; else scenario._problems.Add($"unknown enemy {bits[1]}"); }
                        break;
                    }
                    case "ship": if (TryEnum(value, out ArenaShip ship)) scenario._ship = ship; else scenario._problems.Add($"unknown ship {value}"); break;
                    case "medals": scenario._medalSeed = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "expert": scenario._expertOn = !string.Equals(value, "off", StringComparison.OrdinalIgnoreCase); break;
                    case "color": scenario._hullColor = value.ToLowerInvariant(); break;
                    case "challenges":
                        if (string.Equals(value, "fresh", StringComparison.OrdinalIgnoreCase)) scenario._freshChallenges = true;
                        else scenario._problems.Add($"unknown challenges option {value}");
                        break;
                    case "challengefill":
                        foreach (string entry in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] bits = entry.Split('@');
                            if (bits.Length == 2 && int.TryParse(bits[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int fill)) scenario._challengeFill.Add((bits[0].ToLowerInvariant(), fill));
                            else scenario._problems.Add($"bad challengefill {entry}");
                        }
                        break;
                    case "mode": if (ArenaModes.TryParse(value, out var mode)) scenario._mode = mode; else scenario._problems.Add($"unknown mode {value}"); break;
                    case "meta":
                        foreach (var entry in value.Split('+', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var bits = entry.Split('@');
                            int rank = bits.Length > 1 ? int.Parse(bits[1], CultureInfo.InvariantCulture) : 1;
                            if (TryEnum(bits[0], out ArenaMetaUpgrade module)) scenario._meta.Add((module, rank));
                            else scenario._problems.Add($"unknown meta module {bits[0]}");
                        }
                        break;
                    case "juice": scenario._juiceClassic = string.Equals(value, "classic", StringComparison.OrdinalIgnoreCase); break;
                    case "rumblemeter": scenario._rumbleMeter = true; break;
                    case "clutterlog": scenario._clutterLog = true; break;
                    case "flashes": scenario._flashesReduced = string.Equals(value, "reduced", StringComparison.OrdinalIgnoreCase); break;
                    case "shake": if (TryEnum(value, out ArenaShakeLevel shake)) scenario._shake = shake; else scenario._problems.Add($"unknown shake {value}"); break;
                    case "sector": scenario._sector = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "sectortour": scenario._sectorTour = Math.Max(2f, float.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "event":
                        var ev = ArenaRunEvents.Get(value.ToLowerInvariant());
                        if (ev != null) scenario._event = ev.Kind; else scenario._problems.Add($"unknown event {value}");
                        break;
                    case "eventtour": scenario._eventTour = Math.Max(2f, float.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "elites": scenario._elites = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture)); break;
                    case "pacing": scenario._freshPacing = string.Equals(value, "fresh", StringComparison.OrdinalIgnoreCase); break;
                    case "contact": if (TryEnum(value, out ArenaEnemyRole contact)) scenario._contact = contact; else scenario._problems.Add($"unknown role {value}"); break;
                    case "timer": scenario._timer = Math.Max(.1f, float.Parse(value, CultureInfo.InvariantCulture)); break;
                    default: if (!scenario.ParseRouteKey(key.ToLowerInvariant(), value)) scenario._problems.Add($"unknown scenario key {key}"); break;
                }
            }
            return scenario;
        }

        /// <summary>vr2 footage keys: sector tour, forced events / elites, a NEW CONTACT card.</summary>
        private IEnumerable<string> StepSectors(World world, float time)
        {
            if (_sectorTour > 0f && time >= _nextSectorJump && !ArenaBossSystem.HasBoss(world))
            {
                _nextSectorJump = time + _sectorTour;
                _tourSector++;
                foreach (var e in world.Query<ArenaEnemyComponent>().ToList()) if (!world.HasComponent<ArenaBossComponent>(e)) world.RemoveEntity(e);
                foreach (var e in world.Query<ArenaPendingSpawnComponent>().ToList()) world.RemoveEntity(e);
                foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
                {
                    var run = world.GetComponent<ArenaRunComponent>(runEntity);
                    run.Wave = ArenaSectors.FirstWave(_tourSector) - 1; run.SpawnRemaining = 0; run.BossSpawnedWave = run.Wave; run.Intermission = 0f;
                    world.AddComponent(runEntity, run);
                }
                yield return $"scenario sector tour -> {ArenaSectors.Label(_tourSector)}";
            }
            if (_event.HasValue && !_eventDone && time >= 2f && ArenaVoltageRun.TryGetRun(world, out _, out var r) && r.Wave >= 1)
            {
                _eventDone = true;
                ArenaRunEventSystem.Force(world, _event.Value);
                yield return $"scenario event {_event.Value}";
            }
            // Event tour: end the wave (enemies cleared), then start the event as the next wave begins, like a real roll.
            if (_eventTour > 0f && _eventWaitWave < 0 && time >= _nextEvent && !ArenaBossSystem.HasBoss(world) && ArenaVoltageRun.TryGetRun(world, out var tourRun, out var tr) && tr.Wave >= 1)
            {
                foreach (var e in world.Query<ArenaEnemyComponent>().ToList()) if (!world.HasComponent<ArenaBossComponent>(e)) world.RemoveEntity(e);
                foreach (var e in world.Query<ArenaPendingSpawnComponent>().ToList()) world.RemoveEntity(e);
                if (ArenaBossRotation.HasBoss(tr.Wave + 1)) tr.Wave++; // skip boss waves
                tr.SpawnRemaining = 0; tr.Intermission = 0f; tr.BossSpawnedWave = tr.Wave;
                world.AddComponent(tourRun, tr);
                _eventWaitWave = tr.Wave;
            }
            if (_eventWaitWave >= 0 && ArenaVoltageRun.TryGetRun(world, out _, out var nr) && nr.Wave > _eventWaitWave && nr.SpawnRemaining > 0)
            {
                _eventWaitWave = -1;
                _nextEvent = time + _eventTour;
                var kind = ArenaRunEvents.All[_tourEvent++ % ArenaRunEvents.All.Length].Kind;
                ArenaRunEventSystem.Force(world, kind);
                yield return $"scenario event tour {kind} on wave {nr.Wave}";
            }
            if (_elites > 0)
            {
                ArenaRunEventSystem.ForceElites(world, _elites);
                yield return $"scenario next {_elites} spawns elite";
                _elites = 0;
            }
            if (_contact.HasValue && !_contactDone && time >= 2f)
            {
                _contactDone = true;
                ArenaWaveExtras.ShowContact(world, _contact.Value);
                yield return $"scenario contact card {_contact.Value}";
            }
        }

        /// <summary>Called on the bot's first frame, whatever the screen (save-level setup); returns log lines.</summary>
        public IEnumerable<string> ApplyEarly()
        {
            if (_earlyApplied) yield break;
            _earlyApplied = true;
            if ((_medalSeed >= 0 || _expertOn || _hullColor != null) && StoryMedalProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
                foreach (var line in StoryMedalFootage.Apply(_medalSeed, _expertOn, _hullColor, _ship)) yield return line;
            if (_freshPacing && ArenaPacingProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
            {
                ArenaPacingProgress.ResetToFresh();
                yield return "scenario pacing reset (fresh enemy pool)";
            }
            if (_freshChallenges && ArenaChallengeProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
            {
                ArenaChallengeProgress.ResetToFresh();
                yield return "scenario challenges reset (fresh player)";
            }
            // Only the running game (autoplay: sandboxed saves); tests share the in-memory progress.
            if (_mode.HasValue && ArenaArcadeProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
            {
                var definition = ArenaModes.Get(_mode.Value);
                if (!string.IsNullOrEmpty(definition.UnlockReward) && !ArenaModeRun.IsUnlocked(_mode.Value))
                {
                    ArenaChallengeProgress.Data.Grant(definition.UnlockReward);
                    ArenaChallengeProgress.Persist();
                }
                if (definition.OneRankedAttemptPerDay) ArenaArcadeProgress.Data.Daily.RankedDay = 0;
                ArenaModeRun.Select(_mode.Value);
                ArenaArcadeProgress.Persist();
                yield return $"scenario mode {definition.Name}";
            }
        }

        /// <summary>Called every playing frame; returns log lines.</summary>
        public IEnumerable<string> Step(World world, Entity player, Vector2 playerCenter, float time)
        {
            if (IsEmpty) yield break;
            if (Zoom > 0f)
                foreach (var cameraEntity in world.Query<ECS_Base.Mechanics.Camera.Components.CameraComponent>().ToList())
                {
                    var camera = world.GetComponent<ECS_Base.Mechanics.Camera.Components.CameraComponent>(cameraEntity);
                    if (camera.Zoom == Zoom) continue;
                    camera.Zoom = Zoom;
                    world.AddComponent(cameraEntity, camera);
                }
            if (!_applied)
            {
                _applied = true;
                foreach (var problem in _problems) yield return "scenario: " + problem;
                if (_juiceClassic || _rumbleMeter || _clutterLog)
                {
                    ArenaJuice.Ensure(world);
                    if (ArenaJuice.TryGet(world, out var juiceHolder, out var juice))
                    {
                        juice.Classic = _juiceClassic; juice.ShowRumbleMeter = _rumbleMeter; juice.ClutterLog = _clutterLog;
                        world.AddComponent(juiceHolder, juice);
                    }
                    yield return $"scenario juice classic={_juiceClassic} rumblemeter={_rumbleMeter} clutterlog={_clutterLog}";
                }
                if (_flashesReduced)
                    foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
                    {
                        var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                        meta.ReducedFlashing = true;
                        world.AddComponent(metaEntity, meta);
                    }
                if (_shake.HasValue) ECS_Base.Mechanics.Camera.Systems.CameraShakeSystem.SetScale(world, ArenaFeelSettings.ShakeScale(_shake.Value));
                if (_primary.HasValue || _secondary.HasValue || _ability.HasValue)
                {
                    var loadout = world.GetComponent<ArenaLoadoutComponent>(player);
                    if (_primary.HasValue) loadout.Primary = _primary.Value;
                    if (_secondary.HasValue) loadout.Secondary = _secondary.Value;
                    if (_ability.HasValue) loadout.Ability = _ability.Value;
                    world.AddComponent(player, loadout);
                }
                if (_ship.HasValue)
                {
                    ArenaShipProgress.Unlock(_ship.Value);
                    ArenaShipProgress.Select(_ship.Value);
                    ArenaShips.Apply(world, player, _ship.Value);
                }
                if (_meta.Count > 0)
                {
                    var ranks = new int[ArenaMetaModules.Count];
                    var meta = new ArenaMetaProgressionComponent();
                    foreach (var (module, rank) in _meta)
                    {
                        ranks[(int)module] = Math.Clamp(rank, 1, ArenaMetaModules.MaxRankOf((int)module));
                        meta.UnlockedMetaMask |= 1 << (int)module;
                        meta.EquippedMetaMask |= 1 << (int)module;
                    }
                    ArenaMetaPerks.Apply(world, player, ArenaMetaPerks.Resolve(meta, ranks));
                    yield return "scenario meta modules " + string.Join("+", _meta.Select(m => $"{m.module}@{ranks[(int)m.module]}"));
                }
                foreach (var (kind, rank) in _upgrades)
                    for (int i = 0; i < rank; i++) ArenaProgressionSystem.ChangeUpgradeRank(world, player, kind, 1);
                if (_maxPool)
                {
                    for (int guard = 0; guard < 400; guard++)
                    {
                        var offers = ArenaProgressionSystem.AvailableUpgrades(world, player, new Random(guard)).Where(k => !ArenaRoundUpgrades.IsExtra(k)).ToList();
                        if (offers.Count == 0) break;
                        ArenaProgressionSystem.ApplyUpgrade(world, player, offers[0]);
                    }
                    yield return "scenario: capped pool maxed";
                }
                foreach (var evolution in _evolve)
                    yield return ArenaEvolutionRules.ForceRecipe(world, player, evolution)
                        ? $"scenario recipe met: {ArenaEvolutions.Get(evolution).Name}" : $"scenario: {evolution} needs a loadout catalyst";
                foreach (var evolution in _evolved)
                {
                    ArenaEvolutionRules.GrantForTesting(world, player, evolution);
                    yield return $"scenario evolved: {ArenaEvolutions.Get(evolution).Name}";
                }
                if (_health > 0 && world.TryGetComponent<StatsComponent>(player, out var stats))
                {
                    stats.MaxHealth = _health; stats.Health = _health;
                    world.AddComponent(player, stats);
                }
                if (_hurt > 0f && world.TryGetComponent<StatsComponent>(player, out var hurtStats))
                {
                    hurtStats.Health = Math.Max(1f, hurtStats.Health - _hurt);
                    world.AddComponent(player, hurtStats);
                }
                if (_graze.HasValue || _wreckage || _healthDrops)
                    ArenaFeatures.Set(world, features =>
                    {
                        if (_graze.HasValue) features.ArcadeGraze = _graze.Value;
                        features.ArcadeWreckage |= _wreckage;
                        features.ArcadeHealth |= _healthDrops;
                        return features;
                    });
                if (_timer > 0f)
                    foreach (var runEntity in world.Query<ArenaRunComponent, ECS_Base.Mechanics.RunModes.Components.RunCountdownComponent>().ToList())
                    {
                        var countdown = world.GetComponent<ECS_Base.Mechanics.RunModes.Components.RunCountdownComponent>(runEntity);
                        countdown.Remaining = Math.Min(countdown.Remaining, _timer);
                        world.AddComponent(runEntity, countdown);
                    }
                if (_sector > 0 && _wave <= 0) _wave = ArenaSectors.FirstWave(_sector - 1);
                if (_sectorTour > 0f) { _nextSectorJump = time + _sectorTour; _tourSector = Math.Max(0, _sector - 1); }
                int finaleWave = _wave;
                if (_loops >= 0 || _final.HasValue || _secretHint || _loopMods.Count > 0)
                {
                    var finale = ArenaFinale.Ensure(world, out var finaleRun);
                    if (_loops >= 0) finale.LoopsCompleted = _loops;
                    if (_final.HasValue) finale.ForcedFinal = _final.Value;
                    foreach (var (mod, count) in _loopMods)
                        for (int i = 0; i < count; i++) finale.Stacks = ArenaLoopModifiers.AddStack(finale.Stacks, mod);
                    int loopBase = finale.LoopsCompleted * ArenaFinaleRules.FinalWave;
                    if (_secretHint && finaleWave <= 0)
                    {
                        // As if 28 waves of this loop were played without a repair capsule: the hint plays when wave 30 starts.
                        finaleWave = loopBase + ArenaFinaleRules.HintWave - 1;
                        finale.WavesPlayedThisLoop = ArenaFinaleRules.HintWave - 2;
                    }
                    else if (_final.HasValue && finaleWave <= 0) finaleWave = loopBase + ArenaFinaleRules.FinalWave;
                    else if (_loops > 0 && finaleWave <= 0) finaleWave = loopBase + 1;
                    finale.LastWaveSeen = finaleWave;
                    finale.CapsulesAtLoopStart = ArenaFinale.CapsulesCollected(world);
                    ArenaFinale.Write(world, finaleRun, finale);
                    ArenaFinale.SyncRunLoop(world, finaleRun, finale.LoopsCompleted);
                    yield return $"scenario finale: loops {finale.LoopsCompleted}, final {(_final?.ToString() ?? "rolled")}, mods {ArenaLoopModifiers.Summary(finale.Stacks)}";
                }
                if (finaleWave > 0)
                    foreach (var runEntity in world.Query<ArenaRunComponent>())
                    {
                        var run = world.GetComponent<ArenaRunComponent>(runEntity);
                        run.Wave = finaleWave; run.SpawnRemaining = 0; run.BossSpawnedWave = -1;
                        if (finaleWave != _wave) run.Intermission = Math.Max(run.Intermission, 1f); // the boss system gets the wave before the run moves on
                        world.AddComponent(runEntity, run);
                    }
                yield return "scenario applied";
                _nextSpawn = time;
                _nextLevelUp = time + _levelUpEvery;
            }
            foreach (var line in StepSectors(world, time)) yield return line;
            // The run's challenge counters exist from its first live frame (ArenaChallengeSystem).
            if (_challengeFill.Count > 0 && !_challengeFilled && ArenaChallengeSystem.CurrentRun(world) is { } challengeRun)
            {
                _challengeFilled = true;
                foreach (var (counter, value) in _challengeFill)
                    ECS_Base.Mechanics.Challenges.Data.ChallengeTracker.Max(ArenaChallengeProgress.Data, challengeRun, counter, value);
                yield return $"scenario challenge counters {string.Join("+", _challengeFill.Select(f => f.counter + "@" + f.value))}";
            }
            // Wait for a grazer with a meter (every ship starts with a meterless, score-only one until GRAZE syncs).
            if (_grazeFill > 0 && !_grazeFilled && world.TryGetComponent<ECS_Base.Mechanics.Graze.Components.GrazerComponent>(player, out var grazer) && grazer.MeterMax > 0f)
            {
                _grazeFilled = true;
                grazer.Meter = Math.Min(_grazeFill, grazer.MeterMax - 1f);
                world.AddComponent(player, grazer);
                yield return $"scenario graze meter {grazer.Meter:0}";
            }
            if (_cutAt > 0 && !_cut)
            {
                var head = world.Query<ArenaWormSegmentComponent>().FirstOrDefault(e => !world.HasComponent<ECS_Base.Mechanics.AI.Components.FollowEntityComponent>(e));
                if (head != null)
                {
                    var chain = new List<Entity> { head };
                    var followers = world.Query<ArenaWormSegmentComponent, ECS_Base.Mechanics.AI.Components.FollowEntityComponent>().ToList();
                    for (int i = 0; i < chain.Count && chain.Count <= _cutAt; i++)
                    {
                        var next = followers.FirstOrDefault(f => world.GetComponent<ECS_Base.Mechanics.AI.Components.FollowEntityComponent>(f).LeaderId == chain[i].Id);
                        if (next != null) chain.Add(next);
                    }
                    if (chain.Count > _cutAt && time > 2f)
                    {
                        _cut = true;
                        var cutStats = world.GetComponent<StatsComponent>(chain[_cutAt]);
                        cutStats.Health = 0f; cutStats.IsDead = true;
                        world.AddComponent(chain[_cutAt], cutStats);
                        yield return $"scenario cut the Divider at segment {_cutAt}";
                    }
                }
            }
            if (_bossPhases > 0 && time >= _bossPhaseAt && time >= _nextBossPhase)
            {
                var boss = world.Query<ArenaBossComponent, ECS_Base.Mechanics.Combat.Components.BossPatternRunnerComponent>().FirstOrDefault();
                if (boss != null && ECS_Base.Mechanics.Combat.Systems.BossPatternSystem.SkipToNextPhase(world, boss))
                {
                    _bossPhases--;
                    _nextBossPhase = time + 1f;
                    yield return $"scenario skipped a boss phase ({_bossPhases} to go)";
                    if (_bossPhases == 0)
                        foreach (var link in world.Query<ECS_Base.Mechanics.Combat.Components.ShieldLinkComponent>().ToList())
                            if (world.GetComponent<ECS_Base.Mechanics.Combat.Components.ShieldLinkComponent>(link).OwnerId == boss.Id) world.RemoveEntity(link); // gone, not killed (no splits)
                }
            }
            if (_finalHealth > 0f && !_finalScaled && ArenaFinale.TryGet(world, out _, out var finaleState) && finaleState.Stage == ArenaFinaleStage.Fighting && finaleState.FinalBossId > 0)
            {
                _finalScaled = true;
                foreach (var part in world.Query<StatsComponent>().ToList())
                {
                    bool member = world.TryGetComponent<HealthPoolMemberComponent>(part, out var m) && m.OwnerId == finaleState.FinalBossId;
                    if (!member && part.Id != finaleState.FinalBossId) continue;
                    if (world.HasComponent<HealthPoolComponent>(part)) continue;
                    var partStats = world.GetComponent<StatsComponent>(part);
                    partStats.Health = Math.Max(1f, partStats.MaxHealth * _finalHealth);
                    world.AddComponent(part, partStats);
                }
                yield return $"scenario final boss health x{_finalHealth:0.###}";
            }
            if (_bossHealth > 0f && _bossPhases <= 0)
                foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>().ToList())
                {
                    if (!_scaledBosses.Add(boss.Id)) continue;
                    var bossStats = world.GetComponent<StatsComponent>(boss);
                    if (bossStats.IsDead) continue;
                    bossStats.Health = Math.Max(1f, bossStats.MaxHealth * _bossHealth);
                    world.AddComponent(boss, bossStats);
                    yield return $"scenario boss health x{_bossHealth:0.###}";
                }
            if (_allies > 0 && time >= _nextAlly && ArenaPrism.LivingAllies(world) < _allies)
            {
                _nextAlly = time + 2f;
                float angle = time * 2.3f;
                var unit = ArenaRunSystem.SpawnEnemyAt(world, _allyRole, playerCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 80f);
                if (unit != null)
                {
                    ArenaRewrite.Complete(world, player, unit);
                    yield return $"scenario ally {_allyRole} #{unit.Id} rewritten";
                }
            }
            if (_levelUpEvery > 0f && time >= _nextLevelUp && world.TryGetComponent<ArenaExperienceComponent>(player, out var experience) && !experience.Choosing)
            {
                for (int i = Math.Max(0, experience.Required - experience.Current); i > 0; i--) ArenaPickupSystem.AddExperience(world, player);
                _nextLevelUp = time + _levelUpEvery;
                yield return "scenario level-up";
            }
            if (_healthDropEvery > 0f && time >= _nextHealthDrop && ArenaHealthDrops.IsOn(world))
            {
                _nextHealthDrop = time + _healthDropEvery;
                float side = time * 1.7f;
                ArenaHealthDrops.Spawn(world, playerCenter + new Vector2(MathF.Cos(side), MathF.Sin(side)) * 110f, "scenario");
                yield return "scenario health capsule";
            }
            if (_spawns.Count > 0 && time >= _nextSpawn)
            {
                foreach (var role in _spawns)
                    ArenaRunSystem.SpawnEnemy(world, new Rectangle(0, 0, 960, 540), role, playerCenter);
                yield return $"scenario spawned {string.Join("+", _spawns)}";
                _nextSpawn = _every > 0f ? time + _every : float.MaxValue;
            }
        }

        private static bool TryEnum<T>(string name, out T value) where T : struct => Enum.TryParse(name, true, out value);
    }
}
