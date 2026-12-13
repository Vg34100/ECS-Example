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
    /// hook    PROTOTYPE hooks on for the Arcade run: shape, echo, both (hook:shape+echo), or rewrite (the bot then rewrites enemies)
    /// echoevery  CLASSIC echoes: seconds between echoes (and length replayed) instead of the default 20
    /// echomode   ECHOES variant: wake (default), earned or classic
    /// graze   GRAZE feature on for the Arcade run: bare graze (or graze:on) = PULSE, the default; graze:overdrive; graze:off = off
    /// wreckage   WRECKAGE feature on for the Arcade run
    /// grazefill  GRAZE meter starts with this many pips (footage: the dodging bots rarely skim shots, so a payoff can take a minute)
    /// cut     footage: once the Divider is out, break it at segment N (cut:18 = an 18-segment front, an 11-segment back
    ///         half to rewrite), as a kill there would
    /// ship    fly this ship (vector, needle, echo, anchor, tether), whether or not it is unlocked (footage only; the
    ///         sandboxed save store keeps the selection)
    /// bossphase  footage: skip the boss's pattern ahead N phases (bossphase:2), optionally from second T (bossphase:2@6), one
    ///         skip a second; after the last skip the boss's shield links are cleared and bosshp (if given) applies then
    ///         instead of at spawn (Story M11: past the False Mind's creepers; M15: straight to the CHOIR and the finish)
    /// Names are case-insensitive. Unknown names are logged and skipped.
    /// </summary>
    public sealed class VectorPlaytestScenario
    {
        /// <summary>CLOSE THE SHAPE is on in this scenario (the bot then circles groups of enemies).</summary>
        public bool HookShape => _hookShape;
        private readonly List<ArenaEnemyRole> _spawns = new List<ArenaEnemyRole>();
        private readonly List<(ArenaUpgradeKind kind, int rank)> _upgrades = new List<(ArenaUpgradeKind, int)>();
        private readonly List<string> _problems = new List<string>();
        private ArenaLoadoutWeapon? _primary, _secondary;
        private ArenaLoadoutAbility? _ability;
        private float _every, _nextSpawn, _levelUpEvery, _nextLevelUp;
        private int _health, _wave;
        private float _bossHealth;
        private readonly HashSet<int> _scaledBosses = new HashSet<int>();
        private bool _hookShape, _hookEcho, _hookRewrite;
        private float _echoEvery;
        private ArenaEchoMode? _echoMode;
        private ArenaGrazeMode? _graze;
        private bool _wreckage;
        private int _grazeFill;
        private bool _grazeFilled;
        private bool _applied;
        private ArenaShip? _ship;
        private int _cutAt = -1;
        private bool _cut;
        private int _bossPhases;
        private float _bossPhaseAt, _nextBossPhase;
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
                    case "hp": scenario._health = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "levelup": scenario._levelUpEvery = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "wave": scenario._wave = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "bosshp": scenario._bossHealth = Math.Clamp(float.Parse(value, CultureInfo.InvariantCulture), .001f, 1f); break;
                    case "tutorial": scenario.QueueTutorial = true; break;
                    case "hook":
                        foreach (string hook in value.ToLowerInvariant().Split('+', StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (hook == "shape") scenario._hookShape = true;
                            else if (hook == "echo" || hook == "echoes") scenario._hookEcho = true;
                            else if (hook == "both") scenario._hookShape = scenario._hookEcho = true;
                            else if (hook == "rewrite") scenario._hookRewrite = true;
                            else scenario._problems.Add($"unknown hook {hook}");
                        }
                        break;
                    case "echoevery": scenario._echoEvery = float.Parse(value, CultureInfo.InvariantCulture); break;
                    case "echomode":
                        int mode = Array.FindIndex(ArenaHookTuning.EchoModeNames, n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase));
                        if (mode >= 0) scenario._echoMode = (ArenaEchoMode)mode; else scenario._problems.Add($"unknown echo mode {value}");
                        break;
                    case "graze":
                        // Bare "graze" (or graze:on) = PULSE, the default payoff.
                        int grazeMode = value.Length == 0 || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase) ? (int)ArenaGrazeMode.Pulse
                            : Array.FindIndex(ArenaGrazeTuning.ModeNames, n => string.Equals(n, value, StringComparison.OrdinalIgnoreCase));
                        if (grazeMode >= 0) scenario._graze = (ArenaGrazeMode)grazeMode; else scenario._problems.Add($"unknown graze payoff {value}");
                        break;
                    case "grazefill": scenario._grazeFill = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "wreckage": scenario._wreckage = !string.Equals(value, "off", StringComparison.OrdinalIgnoreCase); break;
                    case "cut": scenario._cutAt = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "bossphase":
                    {
                        string[] bits = value.Split('@');
                        scenario._bossPhases = int.Parse(bits[0], CultureInfo.InvariantCulture);
                        if (bits.Length > 1) scenario._bossPhaseAt = float.Parse(bits[1], CultureInfo.InvariantCulture);
                        break;
                    }
                    case "ship": if (TryEnum(value, out ArenaShip ship)) scenario._ship = ship; else scenario._problems.Add($"unknown ship {value}"); break;
                    default: scenario._problems.Add($"unknown scenario key {key}"); break;
                }
            }
            return scenario;
        }

        /// <summary>Called every playing frame; returns log lines.</summary>
        public IEnumerable<string> Step(World world, Entity player, Vector2 playerCenter, float time)
        {
            if (IsEmpty) yield break;
            if (!_applied)
            {
                _applied = true;
                foreach (var problem in _problems) yield return "scenario: " + problem;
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
                foreach (var (kind, rank) in _upgrades)
                    for (int i = 0; i < rank; i++) ArenaProgressionSystem.ChangeUpgradeRank(world, player, kind, 1);
                if (_health > 0 && world.TryGetComponent<StatsComponent>(player, out var stats))
                {
                    stats.MaxHealth = _health; stats.Health = _health;
                    world.AddComponent(player, stats);
                }
                if (_hookShape || _hookEcho || _hookRewrite || _echoEvery > 0f || _echoMode.HasValue)
                    ArenaHooks.Set(world, hooks =>
                    {
                        hooks.ArcadeShape |= _hookShape; hooks.ArcadeEchoes |= _hookEcho; hooks.ArcadeRewrite |= _hookRewrite;
                        if (_echoEvery > 0f) hooks.EchoIntervalOverride = _echoEvery;
                        if (_echoMode.HasValue) hooks.EchoMode = _echoMode.Value;
                        return hooks;
                    });
                if (_graze.HasValue || _wreckage)
                    ArenaFeatures.Set(world, features =>
                    {
                        if (_graze.HasValue) features.ArcadeGraze = _graze.Value;
                        features.ArcadeWreckage |= _wreckage;
                        return features;
                    });
                if (_wave > 0)
                    foreach (var runEntity in world.Query<ArenaRunComponent>())
                    {
                        var run = world.GetComponent<ArenaRunComponent>(runEntity);
                        run.Wave = _wave; run.SpawnRemaining = 0; run.BossSpawnedWave = -1;
                        world.AddComponent(runEntity, run);
                    }
                yield return "scenario applied";
                _nextSpawn = time;
                _nextLevelUp = time + _levelUpEvery;
            }
            if (_grazeFill > 0 && !_grazeFilled && world.TryGetComponent<ECS_Base.Mechanics.Graze.Components.GrazerComponent>(player, out var grazer))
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
            if (_levelUpEvery > 0f && time >= _nextLevelUp && world.TryGetComponent<ArenaExperienceComponent>(player, out var experience) && !experience.Choosing)
            {
                for (int i = Math.Max(0, experience.Required - experience.Current); i > 0; i--) ArenaPickupSystem.AddExperience(world, player);
                _nextLevelUp = time + _levelUpEvery;
                yield return "scenario level-up";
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
