using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Telemetry.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Telemetry
{
    /// <summary>
    /// Writes one log per VECTOR run (Arcade modes and Story missions): start (mode, VOLTAGE, ship, kit, modules, settings),
    /// waves (time, kills by role and by weapon, hits taken), level-up offers and picks, every hit taken (source, damage,
    /// health left), heals, REWRITE channels, ally losses, bosses and their phases, pauses, and the end (death and killer,
    /// mission result, mode finish, or abandoned). It watches run state each frame (cheap compares, no garbage) and hears
    /// hits through <see cref="Stats.Systems.StatsSystem.Damaged"/> (<see cref="OnDamaged"/>). Read the logs with tools/vector-runs.py.
    /// </summary>
    public sealed class ArenaTelemetrySystem : IDisposable
    {
        private enum Phase { Idle, Live, Ended }

        private readonly IRunLogStore _storeOverride;
        private RunLog _log;
        private Phase _phase;
        private bool _story;
        private int _wave;
        private float _waveStart, _time, _flushTimer;
        private bool _paused, _choosing;
        private float _offerOpened;
        private int[] _ranksAtOffer;
        private int _evolutionsAtOffer;
        private string _offerKey = "";
        private float _health = -1f, _maxHealth;
        private int _channelCompletions, _channelCancels, _channelRejections, _channelTarget = -1;
        private int _allies;
        private string _lastHitSource = "";
        private int _hitsThisWave, _hitsTotal;
        private float _damageThisWave, _damageTotal;
        private readonly Dictionary<string, int> _killsByRole = new();
        private readonly Dictionary<string, int> _killsBySource = new();
        private readonly Dictionary<string, float> _damageBySource = new();
        private readonly Dictionary<string, int> _runKillsBySource = new();
        private readonly Dictionary<string, float> _runDamageBySource = new();
        private readonly Dictionary<int, BossTrack> _bosses = new();
        private readonly List<int> _bossScratch = new();

        private struct BossTrack { public string Kind; public float Start, PhaseStart; public int Phase; }

        // Story attempt state (vr3-flow).
        private int _attempt, _lives = -1, _shipsLost, _alliesLost, _rewritesDone;
        private string _objectiveTitle;
        private readonly HashSet<string> _objectiveDone = new();
        private float _objectiveTimer;
        private string _secretBanner = "";
        /// <summary>Attempts per mission id in this session (retries count up; the world lives for the whole Story session).</summary>
        private readonly Dictionary<string, int> _missionAttempts = new();

        /// <param name="store">Where runs go (tests pass their own); null = <see cref="ArenaTelemetry.Store"/>.</param>
        public ArenaTelemetrySystem(IRunLogStore store = null) { _storeOverride = store; }

        /// <summary>Extra fields for run_start (the simulator writes its bot settings here).</summary>
        public Action<RunLog> StartExtras { get; set; }

        /// <summary>The run being written (null between runs).</summary>
        internal RunLog Active => _phase == Phase.Live ? _log : null;

        public void Update(World world, float deltaTime)
        {
            bool live = IsLive(world, out bool story, out bool over, out int attempt);
            // Story: one log per mission attempt. A retry starts a new attempt in the same frame the FAILED screen closes,
            // so the attempt number (not a gap in "live") says a new log is due.
            if (_phase == Phase.Live && _story && story && attempt != _attempt) Finish(world, "restart");
            if (_phase == Phase.Ended && (!live || (story && attempt != _attempt))) _phase = Phase.Idle;
            if (_phase == Phase.Idle && live && !over) Begin(world, story);
            if (_phase != Phase.Live) return;

            if (!ArenaPauseSystem.IsPaused(world) && !ArenaProgressionSystem.IsUpgradeOpen(world)) _time += deltaTime;
            TrackPause(world);
            TrackPlayer(world);
            if (!_story) TrackWave(world);
            TrackLevelUp(world);
            TrackBosses(world);
            if (_story) TrackStory(world, deltaTime);

            if (!live || over || EndReason(world) != null)
            {
                Finish(world, EndReason(world) ?? (over ? "death" : "left"));
                return;
            }
            _flushTimer += deltaTime;
            if (_flushTimer >= 1f) { _flushTimer = 0f; _log.Flush(); }
        }

        /// <summary>Hit hook (StatsSystem.Damaged): hits on the player, and damage/kills on enemies by source.</summary>
        public void OnDamaged(World world, Entity target, float amount, float healthAfter, Entity source)
        {
            if (_phase != Phase.Live || target == null) return;
            if (world.HasComponent<PlayerComponent>(target))
            {
                string name = ArenaTelemetry.SourceName(world, source);
                _lastHitSource = name;
                _hitsThisWave++; _hitsTotal++;
                _damageThisWave += amount; _damageTotal += amount;
                _log.Event("hit", _time).Str("src", name).Num("dmg", amount).Num("hp", healthAfter).Int("wave", _wave).End();
                _health = healthAfter;
                return;
            }
            if (!world.TryGetComponent<ArenaEnemyComponent>(target, out var enemy) || world.HasComponent<ConvertedComponent>(target)) return;
            string by = ArenaTelemetry.SourceName(world, source);
            Add(_damageBySource, by, amount);
            Add(_runDamageBySource, by, amount);
            if (healthAfter > 0f) return;
            string role = world.TryGetComponent<ArenaBossComponent>(target, out var boss) ? "Boss:" + boss.Kind : enemy.Role.ToString();
            Add(_killsByRole, role, 1);
            Add(_killsBySource, by, 1);
            Add(_runKillsBySource, by, 1);
        }

        /// <summary>Ends the live run now with <paramref name="result"/> (the simulator's wave/time caps).</summary>
        public void EndRun(World world, string result)
        {
            if (_phase == Phase.Live) Finish(world, result);
        }

        public void Dispose()
        {
            // The world is being thrown away (restart, quit to menu) while a run was live.
            if (_phase == Phase.Live && _log != null)
            {
                _log.Event("run_end", _time, force: true).Str("result", "abandoned").Int("wave", _wave).End();
                _log.Close();
            }
            _phase = Phase.Idle;
        }

        // ---- run lifetime ----

        private static bool IsLive(World world, out bool story, out bool over, out int attempt)
        {
            story = false; over = false; attempt = 0;
            foreach (var entity in world.Query<ArenaStoryComponent>())
            {
                var s = world.GetComponent<ArenaStoryComponent>(entity);
                if (!s.InRun) continue;
                // In Story but not flying a mission (route map, briefing, loadout, debrief): nothing to log. InRun alone is
                // true from the moment Story opens, which used to start the log on the mission list with the Arcade kit
                // and never let it end between missions (only the first mission of a session was logged).
                story = true; over = s.Failed; attempt = s.Attempt;
                return s.Active || s.Failed || s.DebriefRemaining > 0f;
            }
            if (ArenaMetaSystem.IsHomeOpen(world)) return false;
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                over = run.IsGameOver;
                return run.ElapsedTime > 0f || run.Wave > 0 || run.IsGameOver;
            }
            return false;
        }

        /// <summary>Why the run ended other than death: a mode rule (time up, rush cleared) or a Story result.</summary>
        private string EndReason(World world)
        {
            if (_story)
            {
                foreach (var entity in world.Query<ArenaStoryComponent>())
                {
                    var s = world.GetComponent<ArenaStoryComponent>(entity);
                    if (s.Failed) return "failed";
                    if (s.DebriefRemaining > 0f) return "complete";
                }
                return null;
            }
            return ArenaModeRun.IsFinished(world, out string reason) ? (string.IsNullOrEmpty(reason) ? "finished" : reason) : null;
        }

        private void Begin(World world, bool story)
        {
            _log?.Close();
            _log = new RunLog((_storeOverride ?? ArenaTelemetry.Store).Open());
            _phase = Phase.Live;
            _story = story;
            _time = 0f; _wave = 0; _waveStart = 0f; _flushTimer = 0f;
            _paused = false; _choosing = false; _offerKey = "";
            _health = -1f; _channelTarget = -1; _allies = 0; _lastHitSource = "";
            _hitsThisWave = _hitsTotal = 0; _damageThisWave = _damageTotal = 0f;
            _killsByRole.Clear(); _killsBySource.Clear(); _damageBySource.Clear(); _runKillsBySource.Clear(); _runDamageBySource.Clear(); _bosses.Clear();
            _attempt = 0; _lives = -1; _shipsLost = 0; _alliesLost = 0; _rewritesDone = 0; _objectiveTitle = null; _objectiveDone.Clear(); _objectiveTimer = 0f; _secretBanner = "";
            ReadChannel(world, out _channelCompletions, out _channelCancels, out _channelRejections, out _);

            var e = _log.Event("run_start", 0f).Int("v", ArenaTelemetry.Version)
                .Str("when", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))
                .Str("build", typeof(ArenaTelemetrySystem).Assembly.GetName().Version?.ToString() ?? "");
            if (story)
            {
                var mission = ArenaStorySystem.CurrentMission(world);
                ArenaStorySystem.TryGetStory(world, out var storyEntity, out var s);
                _attempt = s.Attempt;
                string id = mission?.Id ?? "";
                _missionAttempts[id] = _missionAttempts.TryGetValue(id, out int tries) ? tries + 1 : 1;
                bool expert = storyEntity != null && world.TryGetComponent<StoryMedalRunComponent>(storyEntity, out var medalRun) && medalRun.Expert;
                e.Str("mode", "Story").Int("mission", s.Mission + 1).Str("missionId", id).Str("missionName", mission?.Name ?? "").Int("route", s.Route)
                    .Str("act", mission != null ? StoryCampaign.Roman(mission.Act) : "")
                    .Num("par", StoryMedals.ParSeconds(mission, expert)).Int("lives", mission?.Lives ?? 0)
                    .Int("attempt", _missionAttempts[id]).Bool("replay", s.Replay).Bool("expert", expert)
                    .Int("hullFw", s.ShipHullLevel).Int("primaryFw", s.PrimaryFirmwareLevel).Int("abilityFw", s.AbilityFirmwareLevel).Int("attachment", s.EquippedAttachment);
            }
            else
            {
                e.Str("mode", ArenaModeRun.Mode(world).ToString()).Int("voltage", ArenaVoltageRun.ActiveTier(world)).Bool("practice", ArenaModeRun.IsPractice(world));
                bool sandbox = false;
                foreach (var d in world.Query<ArenaDebugSandboxComponent>()) sandbox |= world.GetComponent<ArenaDebugSandboxComponent>(d).Active;
                e.Bool("sandbox", sandbox);
            }
            if (ArenaWorld.TryGetPlayer(world, out var player, out _))
            {
                if (world.TryGetComponent<ArenaShipComponent>(player, out var ship)) e.Str("ship", ship.Ship.ToString());
                if (world.TryGetComponent<ArenaLoadoutComponent>(player, out var kit))
                    e.Str("primary", kit.Primary.ToString()).Str("secondary", kit.Secondary.ToString()).Str("ability", kit.Ability.ToString());
                if (world.TryGetComponent<StatsComponent>(player, out var stats)) e.Num("hp", stats.Health).Num("maxHp", stats.MaxHealth);
            }
            e.Arr("modules");
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = ArenaModeRun.EffectiveMeta(world, world.GetComponent<ArenaMetaProgressionComponent>(metaEntity));
                for (int i = 0; i < ArenaMetaModules.Count; i++)
                    if (ArenaMetaModules.IsEquipped(meta, i)) e.Item(ArenaMetaModules.All[i].Name);
                break;
            }
            e.EndArr();
            WriteSettings(e, ArenaTelemetry.Settings?.Invoke());
            StartExtras?.Invoke(e);
            e.End();
            _log.Flush();
        }

        private static void WriteSettings(RunLog e, object settings)
        {
            if (settings == null) return;
            e.Obj("settings");
            foreach (var field in settings.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                WriteValue(e, field.Name, field.FieldType, field.GetValue(settings));
            foreach (var property in settings.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (property.CanRead && property.GetIndexParameters().Length == 0) WriteValue(e, property.Name, property.PropertyType, property.GetValue(settings));
            e.EndObj();
        }

        private static void WriteValue(RunLog e, string name, Type type, object value)
        {
            if (value == null) return;
            if (type == typeof(bool)) e.Bool(name, (bool)value);
            else if (type == typeof(int)) e.Int(name, (int)value);
            else if (type == typeof(float)) e.Num(name, (float)value);
            else if (type == typeof(double)) e.Num(name, (float)(double)value);
            else if (type == typeof(string) || type.IsEnum) e.Str(name, value.ToString());
        }

        private void Finish(World world, string result)
        {
            if (!_story) CloseWave(world, false);
            var e = _log.Event("run_end", _time, force: true).Str("result", result).Int("wave", _wave);
            if (_story) WriteStoryEnd(world, e, result);
            else
                foreach (var entity in world.Query<ArenaRunComponent>())
                {
                    var run = world.GetComponent<ArenaRunComponent>(entity);
                    e.Int("score", run.Score).Int("kills", run.Kills).Num("runClock", run.ElapsedTime);
                    break;
                }
            if (result == "death" || result == "failed" || result == "restart") e.Str("killer", _lastHitSource);
            e.Int("hits", _hitsTotal).Num("damageTaken", _damageTotal);
            if (ArenaWorld.TryGetPlayer(world, out var player, out _))
            {
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var xp)) e.Int("level", xp.Level);
                if (world.TryGetComponent<StatsComponent>(player, out var stats)) e.Num("hp", Math.Max(0f, stats.Health));
                e.Obj("upgrades");
                if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
                    for (int i = 0; i < ranks.Ranks.Length; i++)
                        if (ranks.Ranks[i] > 0) e.Int(((ArenaUpgradeKind)i).ToString(), ranks.Ranks[i]);
                e.EndObj();
                e.Arr("evolutions");
                if (world.TryGetComponent<ArenaEvolutionsComponent>(player, out var evo))
                    foreach (ArenaEvolutionKind kind in Enum.GetValues(typeof(ArenaEvolutionKind)))
                        if (evo.Has(kind)) e.Item(kind.ToString());
                e.EndArr();
            }
            WriteMap(e, "killsBy", _runKillsBySource);
            WriteMap(e, "damageBy", _runDamageBySource);
            e.End();
            _log.Close();
            _phase = Phase.Ended;
        }

        // ---- per-frame trackers ----

        private void TrackPause(World world)
        {
            bool paused = ArenaPauseSystem.IsPaused(world);
            if (paused == _paused) return;
            _paused = paused;
            if (paused) { _pauseWall = DateTime.UtcNow; _log.Event("pause", _time).End(); }
            else _log.Event("resume", _time).Num("secs", (float)(DateTime.UtcNow - _pauseWall).TotalSeconds).End();
        }
        private DateTime _pauseWall;

        private void TrackPlayer(World world)
        {
            if (!ArenaWorld.TryGetPlayer(world, out var player, out _)) return;
            if (_story && world.TryGetComponent<StoryPlayerStateComponent>(player, out var ships))
            {
                // A ship lost: the Story puts the player back at the checkpoint with full health (not a heal).
                if (_lives >= 0 && ships.Lives < _lives)
                {
                    _shipsLost += _lives - ships.Lives;
                    _log.Event("ship_lost", _time).Int("left", ships.Lives).Str("killer", _lastHitSource).End();
                    if (world.TryGetComponent<StatsComponent>(player, out var respawned)) _health = respawned.Health;
                }
                _lives = ships.Lives;
            }
            if (world.TryGetComponent<StatsComponent>(player, out var stats))
            {
                if (_health < 0f) { _health = stats.Health; _maxHealth = stats.MaxHealth; }
                else if (stats.Health > _health + .001f)
                    _log.Event("heal", _time).Num("amt", stats.Health - _health).Num("hp", stats.Health).End();
                else if (stats.Health < _health - .001f)
                {
                    // Health lost outside StatsSystem (Story hazards that write the health directly): still a hit.
                    float amount = _health - stats.Health;
                    _lastHitSource = "Hazard";
                    _hitsThisWave++; _hitsTotal++;
                    _damageThisWave += amount; _damageTotal += amount;
                    _log.Event("hit", _time).Str("src", "Hazard").Num("dmg", amount).Num("hp", Math.Max(0f, stats.Health)).Int("wave", _wave).End();
                }
                _health = stats.Health;
                _maxHealth = stats.MaxHealth;
            }
            // REWRITE: the generic channel counts completions, cancels and refusals.
            ReadChannel(world, out int done, out int cancels, out int rejects, out int target);
            if (target >= 0 && target != _channelTarget)
                _log.Event("rewrite_start", _time).Str("target", TargetName(world, target)).End();
            if (done > _channelCompletions) _rewritesDone += done - _channelCompletions;
            if (done > _channelCompletions) _log.Event("rewrite_done", _time).Str("target", TargetName(world, _channelTarget >= 0 ? _channelTarget : target)).Int("allies", CountAllies(world)).End();
            if (cancels > _channelCancels) _log.Event("rewrite_cancel", _time).End();
            if (rejects > _channelRejections) _log.Event("rewrite_reject", _time).End();
            _channelCompletions = done; _channelCancels = cancels; _channelRejections = rejects; _channelTarget = target;
            int allies = CountAllies(world);
            if (allies < _allies) { _alliesLost += _allies - allies; _log.Event("ally_lost", _time).Int("allies", allies).End(); }
            _allies = allies;
        }

        private static void ReadChannel(World world, out int done, out int cancels, out int rejects, out int target)
        {
            done = cancels = rejects = 0; target = -1;
            foreach (var entity in world.Query<PlayerComponent, ChannelComponent>())
            {
                var channel = world.GetComponent<ChannelComponent>(entity);
                done = channel.Completions; cancels = channel.Cancels; rejects = channel.Rejections;
                target = channel.Progress > 0f ? channel.TargetId : -1;
                return;
            }
        }

        private static string TargetName(World world, int id) =>
            id >= 0 && world.TryGetEntity(id, out var entity) ? ArenaTelemetry.SourceName(world, entity) : "";

        private static int CountAllies(World world)
        {
            int count = 0;
            foreach (var entity in world.Query<ConvertedComponent, StatsComponent>())
                if (!world.GetComponent<StatsComponent>(entity).IsDead) count++;
            return count;
        }

        private void TrackWave(World world)
        {
            int wave = 0;
            foreach (var entity in world.Query<ArenaRunComponent>()) { wave = world.GetComponent<ArenaRunComponent>(entity).Wave; break; }
            if (wave == _wave) return;
            CloseWave(world, true);
            _wave = wave;
            _waveStart = _time;
            int level = 0;
            if (ArenaWorld.TryGetPlayer(world, out var player, out _) && world.TryGetComponent<ArenaExperienceComponent>(player, out var xp)) level = xp.Level;
            _log.Event("wave_start", _time).Int("wave", wave).Num("hp", Math.Max(0f, _health)).Num("maxHp", _maxHealth).Int("level", level).End();
            _log.Flush();
        }

        /// <summary>wave_clear (or the last, unfinished wave at the run's end) with its kills, damage and hits.</summary>
        private void CloseWave(World world, bool cleared)
        {
            if (_wave <= 0) return;
            var e = _log.Event(cleared ? "wave_clear" : "wave_last", _time).Int("wave", _wave).Num("secs", _time - _waveStart)
                .Int("hits", _hitsThisWave).Num("damageTaken", _damageThisWave).Num("hp", Math.Max(0f, _health));
            WriteMap(e, "kills", _killsByRole);
            WriteMap(e, "killsBy", _killsBySource);
            WriteMap(e, "damageBy", _damageBySource);
            e.End();
            _killsByRole.Clear(); _killsBySource.Clear(); _damageBySource.Clear();
            _hitsThisWave = 0; _damageThisWave = 0f;
        }

        private void TrackLevelUp(World world)
        {
            if (!ArenaWorld.TryGetPlayer(world, out var player, out _) || !world.TryGetComponent<ArenaExperienceComponent>(player, out var xp)) return;
            if (xp.Choosing)
            {
                var cards = ArenaProgressionSystem.Cards(world, xp);
                string key = OfferKey(cards);
                if (!_choosing)
                {
                    _choosing = true;
                    _offerOpened = (float)_wallClock.Elapsed.TotalSeconds;
                    _ranksAtOffer = world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null ? (int[])ranks.Ranks.Clone() : Array.Empty<int>();
                    _evolutionsAtOffer = world.TryGetComponent<ArenaEvolutionsComponent>(player, out var evo) ? evo.Mask : 0;
                    WriteOffer(world, player, "levelup_offer", xp, cards);
                }
                else if (key != _offerKey) WriteOffer(world, player, "levelup_reroll", xp, cards);
                _offerKey = key;
                return;
            }
            if (!_choosing) return;
            _choosing = false;
            string pick = "";
            if (world.TryGetComponent<ArenaEvolutionsComponent>(player, out var after) && after.Mask != _evolutionsAtOffer)
            {
                foreach (ArenaEvolutionKind kind in Enum.GetValues(typeof(ArenaEvolutionKind)))
                    if (after.Has(kind) && (_evolutionsAtOffer & (1 << (int)kind)) == 0) pick = "EVO:" + kind;
            }
            else if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
            {
                for (int i = 0; i < ranks.Ranks.Length; i++)
                    if (ranks.Ranks[i] > (i < _ranksAtOffer.Length ? _ranksAtOffer[i] : 0)) { pick = ((ArenaUpgradeKind)i).ToString(); break; }
                // A full-health hull repair changes no rank only when maxed; ReinforcedHull still ranks up, so "" = nothing applied.
            }
            _log.Event("levelup_pick", _time).Int("level", xp.Level).Str("pick", pick)
                .Num("think", (float)_wallClock.Elapsed.TotalSeconds - _offerOpened).End();
            _offerKey = "";
        }

        private readonly System.Diagnostics.Stopwatch _wallClock = System.Diagnostics.Stopwatch.StartNew();

        private void WriteOffer(World world, Entity player, string type, ArenaExperienceComponent xp, ArenaProgressionSystem.LevelUpCard[] cards)
        {
            var e = _log.Event(type, _time).Int("level", xp.Level + 1).Int("wave", _wave).Arr("cards");
            foreach (var card in cards)
                e.Item(card.Evolution.HasValue ? "EVO:" + card.Evolution.Value : card.Upgrade + "@" + (ArenaProgressionSystem.UpgradeRank(world, player, card.Upgrade) + 1));
            e.EndArr().End();
        }

        private static string OfferKey(ArenaProgressionSystem.LevelUpCard[] cards)
        {
            // Small and only built while the cards are open (a few frames per level-up).
            var parts = new string[cards.Length];
            for (int i = 0; i < cards.Length; i++) parts[i] = cards[i].Evolution.HasValue ? "E" + (int)cards[i].Evolution.Value : ((int)cards[i].Upgrade).ToString();
            return string.Join(",", parts);
        }

        private void TrackBosses(World world)
        {
            foreach (var key in _bosses.Keys) _bossScratch.Add(key);
            foreach (var entity in world.Query<ArenaBossComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                if (stats.IsDead) continue; // dying bodies linger a second: the fight ends on the killing blow
                int phase = world.TryGetComponent<BossPatternRunnerComponent>(entity, out var runner) ? runner.PhaseIndex : 0;
                if (!_bosses.TryGetValue(entity.Id, out var track))
                {
                    // Segmented bosses (THE DIVIDER) have one boss component per segment: track the first only.
                    string kind = world.GetComponent<ArenaBossComponent>(entity).Kind.ToString();
                    bool known = false;
                    foreach (var t in _bosses.Values) if (t.Kind == kind) { known = true; break; }
                    if (known) continue;
                    track = new BossTrack { Kind = kind, Start = _time, PhaseStart = _time, Phase = phase };
                    _log.Event("boss_start", _time).Str("boss", kind).Int("wave", _wave).Num("hp", stats.MaxHealth).End();
                }
                else if (phase != track.Phase)
                {
                    _log.Event("boss_phase", _time).Str("boss", track.Kind).Int("from", track.Phase).Int("to", phase).Num("secs", _time - track.PhaseStart).End();
                    track.Phase = phase;
                    track.PhaseStart = _time;
                }
                _bosses[entity.Id] = track;
                _bossScratch.Remove(entity.Id);
            }
            // Gone (or dead) this frame: the fight is over.
            foreach (int id in _bossScratch)
            {
                var track = _bosses[id];
                bool kindStillUp = false;
                foreach (var entity in world.Query<ArenaBossComponent, StatsComponent>())
                    if (world.GetComponent<ArenaBossComponent>(entity).Kind.ToString() == track.Kind && !world.GetComponent<StatsComponent>(entity).IsDead) { kindStillUp = true; _bosses[entity.Id] = track; break; }
                if (!kindStillUp)
                    _log.Event("boss_end", _time).Str("boss", track.Kind).Num("secs", _time - track.Start).Int("phase", track.Phase).Num("hp", Math.Max(0f, _health)).End();
                _bosses.Remove(id);
            }
            _bossScratch.Clear();
        }

        /// <summary>Story: objective changes (title, items ticked), and the hidden objective's banner (route secret).</summary>
        private void TrackStory(World world, float deltaTime)
        {
            var secret = StorySecrets.Run(world);
            string banner = secret.BannerRemaining > 0f ? (secret.BannerKicker ?? "") + "|" + (secret.BannerTitle ?? "") : "";
            if (banner.Length > 0 && banner != _secretBanner)
                _log.Event("secret", _time).Str("kicker", secret.BannerKicker ?? "").Str("title", secret.BannerTitle ?? "").End();
            _secretBanner = banner;

            // The objective is rebuilt by the script on demand: a few times a second is plenty for a log.
            _objectiveTimer -= deltaTime;
            if (_objectiveTimer > 0f) return;
            _objectiveTimer = .25f;
            var mission = ArenaStorySystem.CurrentMission(world);
            if (mission?.Script == null || !ArenaStorySystem.TryGetStory(world, out _, out var story) || !story.Active || story.DebriefRemaining > 0f) return;
            MissionObjective objective;
            try { objective = mission.Script.Objective(world, story); }
            catch (Exception) { return; } // a log must never break play
            if (objective == null) return;
            if (objective.Title != _objectiveTitle)
            {
                _log.Event("objective", _time).Str("title", objective.Title).End();
                _objectiveTitle = objective.Title;
            }
            foreach (var item in objective.Items)
                if (item.Done && _objectiveDone.Add(objective.Title + "|" + item.Label))
                    _log.Event("objective_done", _time).Str("title", objective.Title).Str("item", item.Label ?? "").Str("value", item.Value ?? "").End();
        }

        /// <summary>Story run_end fields: time vs par, kills, ships, rewrites, medals, the opened route.</summary>
        private void WriteStoryEnd(World world, RunLog e, string result)
        {
            var mission = ArenaStorySystem.CurrentMission(world);
            ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story);
            int kills = 0;
            foreach (var entity in world.Query<ArenaRunComponent>()) { kills = world.GetComponent<ArenaRunComponent>(entity).Kills - story.KillsAtStart; break; }
            bool complete = result == "complete";
            // Out of ships: the last one goes down without a respawn (a mission rule can fail the attempt too).
            bool lastShipDown = result == "failed" && ArenaWorld.TryGetPlayer(world, out var pilot, out _) &&
                world.TryGetComponent<StatsComponent>(pilot, out var pilotStats) && pilotStats.Health <= 0f;
            float seconds = complete ? story.LastMissionTime : story.Elapsed;
            StoryMedalRunComponent medalRun = default;
            bool hasMedals = storyEntity != null && world.TryGetComponent(storyEntity, out medalRun);
            int score = complete && hasMedals && medalRun.Settled ? medalRun.Result.Score
                : complete ? StoryScore.Compute(story.LastMissionKills, story.Rewrites, story.LastMissionTime, StoryMedals.ParSeconds(mission, medalRun.Expert), story.LastMissionShipsLeft) : 0;
            e.Int("score", score).Int("kills", Math.Max(0, kills)).Num("runClock", seconds)
                .Num("time", seconds).Num("par", StoryMedals.ParSeconds(mission, medalRun.Expert))
                .Int("shipsLost", lastShipDown ? _shipsLost + 1 : _shipsLost).Int("shipsLeft", lastShipDown ? 0 : Math.Max(0, _lives))
                .Int("rewrites", story.Rewrites).Int("rewriteChannels", _rewritesDone).Int("alliesLost", _alliesLost)
                .Int("captives", story.CaptivesFreed).Int("takenBack", story.TakenBack);
            e.Arr("medals");
            if (complete && hasMedals && medalRun.Settled)
                foreach (var medal in StoryMedals.All)
                    if ((medalRun.Result.Earned & medal) != 0) e.Item(medal.ToString());
            e.EndArr();
            e.Arr("newMedals");
            if (complete && hasMedals && medalRun.Settled)
                foreach (var medal in StoryMedals.All)
                    if ((medalRun.Result.New & medal) != 0) e.Item(medal.ToString());
            e.EndArr();
            if (complete && story.LastRouteOpened >= 0 && StoryProgress.Campaign.IsValidIndex(story.LastRouteOpened))
                e.Str("routeOpened", StoryProgress.Campaign[story.LastRouteOpened].Id);
            if (complete) e.Bool("firstClear", story.LastWasFirstClear).Int("sp", story.LastMissionEarnedSP);
            if (_objectiveTitle != null) e.Str("objective", _objectiveTitle);
        }

        private static void Add(Dictionary<string, int> map, string key, int amount) =>
            map[key] = map.TryGetValue(key, out int current) ? current + amount : amount;

        private static void Add(Dictionary<string, float> map, string key, float amount) =>
            map[key] = map.TryGetValue(key, out float current) ? current + amount : amount;

        private static void WriteMap(RunLog e, string key, Dictionary<string, int> map)
        {
            e.Obj(key);
            foreach (var pair in map) e.Int(pair.Key, pair.Value);
            e.EndObj();
        }

        private static void WriteMap(RunLog e, string key, Dictionary<string, float> map)
        {
            e.Obj(key);
            foreach (var pair in map) e.Num(pair.Key, pair.Value);
            e.EndObj();
        }
    }
}
