using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Vector's first-run rule and replay request for the Arcade controls tutorial.</summary>
    public static class ArenaTutorial
    {
        public const string Move = "move", Fire = "fire", Secondary = "secondary", Dash = "dash", Ability = "ability", GoodLuck = "good-luck";

        /// <summary>Where the prompt sits: lower centre, between the loadout cards and above the XP bar.</summary>
        public static readonly Rectangle PromptBounds = new Rectangle(410, 526, 460, 114);

        /// <summary>Set from Settings > REPLAY TUTORIAL (or by the "tutorial" bot): the next Arcade run shows it. In memory only.</summary>
        public static bool ReplayRequested { get; private set; }
        public static void RequestReplay(bool requested = true) => ReplayRequested = requested;

        /// <summary>
        /// First-run rule: show it automatically only if it was never finished or skipped AND the player has never
        /// played Arcade (no best score, no Meta Core earned). Old saves without the flag therefore only see it
        /// when they never got anywhere.
        /// </summary>
        public static bool ShouldAutoStart(bool tutorialDone, int bestScore, int currency) =>
            !tutorialDone && bestScore <= 0 && currency <= 0;

        /// <summary>Start decision for a fresh Arcade run.</summary>
        public static bool ShouldStart(bool replayRequested, bool tutorialDone, int bestScore, int currency) =>
            replayRequested || ShouldAutoStart(tutorialDone, bestScore, currency);
    }

    /// <summary>
    /// Arcade first-run tutorial. Decides once per world (each run is a fresh world) whether to start it, then drives
    /// the shared <see cref="TutorialSequenceSystem"/> with Vector's steps: MOVE, AIM + FIRE (three slow Chasers),
    /// SECONDARY, DASH, ABILITY, GOOD LUCK. Waves wait while it runs (<see cref="ArenaRunSystem"/>); pause hides it.
    /// Key labels come from the live bindings (<see cref="VectorControls.Map"/>), or the fixed pad layout when a
    /// controller is connected. [TAB] / BACK skips. Finishing or skipping saves <see cref="VectorSettingsData.ArcadeTutorialDone"/>.
    /// </summary>
    public sealed class ArenaTutorialSystem
    {
        private const float MoveDistance = 260f;
        private const float DummySpeed = 36f;
        private readonly Rectangle _arena;
        private readonly TutorialSequenceSystem _sequence;
        private readonly Action<bool> _persistDone;
        private bool _decided;

        // Per-step state for the completion checks.
        private Vector2 _lastPlayerPosition;
        private float _moved;
        private readonly List<Entity> _dummies = new List<Entity>();
        private int _dummyCount;
        private float _lastSecondaryCooldown, _lastAbilityCooldown;
        private bool _skipKeyWasDown;

        /// <param name="persistDone">Saves the "tutorial done" flag (argument: skipped). Defaults to the settings save.</param>
        public ArenaTutorialSystem(Rectangle arena, Action<bool> persistDone = null)
        {
            _arena = arena;
            _persistDone = persistDone ?? (_ => { VectorSaveService.Settings.ArcadeTutorialDone = true; VectorSaveService.SaveSettings(); });
            _sequence = new TutorialSequenceSystem(BuildSteps(), ArenaEnemyAi.IsSuspended, SkipPressed, OnFinished, SkipHint);
        }

        public TutorialSequenceSystem Sequence => _sequence;

        public void Update(World world, float deltaTime)
        {
            if (!_decided) Decide(world);
            _sequence.Update(world, deltaTime);
        }

        /// <summary>Waits for Arcade gameplay to begin (home closed, not Story, not the sandbox), then decides once.</summary>
        private void Decide(World world)
        {
            if (ArenaMetaSystem.IsHomeOpen(world) || ArenaRunSystem.IsGameOver(world)) return;
            _decided = true;
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaStorySystem.IsActive(world)) return;
            if (!ArenaModes.Get(ArenaModeRun.PendingMode(world)).AllowsTutorial) return; // DAILY / BOSS RUSH / BLITZ never pause for it
            foreach (var debug in world.Query<ArenaDebugSandboxComponent>())
                if (world.GetComponent<ArenaDebugSandboxComponent>(debug).Active) return;
            int bestScore = 0, currency = 0;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                bestScore = meta.BestScore; currency = meta.Currency;
                break;
            }
            bool replay = ArenaTutorial.ReplayRequested;
            ArenaTutorial.RequestReplay(false);
            if (!ArenaTutorial.ShouldStart(replay, VectorSaveService.Settings.ArcadeTutorialDone, bestScore, currency)) return;
            TutorialSequenceSystem.Start(world, ArenaTutorial.PromptBounds);
            Console.WriteLine("[tutorial] started" + (replay ? " (replay)" : " (first run)"));
        }

        private void OnFinished(World world, bool skipped)
        {
            Console.WriteLine(skipped ? "[tutorial] skipped" : "[tutorial] finished");
            _persistDone(skipped);
        }

        // ---- Input labels ----

        /// <summary>Prompts follow the device in use (InputDeviceTracker), like the HUD cards.</summary>
        private static bool Pad => InputDeviceTracker.IsGamepad;

        /// <summary>"[LMB]": the first bound slot of an action, as the player has it now.</summary>
        private static string Key(string action)
        {
            var map = VectorControls.Map;
            var binding = map.Get(action, 0);
            if (binding.IsNone) binding = map.Get(action, 1);
            return binding.IsNone ? "[UNBOUND]" : $"[{binding.Label}]";
        }

        private static string MoveKeys() =>
            $"{Key(VectorControls.MoveUp)} {Key(VectorControls.MoveLeft)} {Key(VectorControls.MoveDown)} {Key(VectorControls.MoveRight)}";

        private static string SkipHint(World world) => Pad ? "[BACK] SKIP" : "[TAB] SKIP";

        private bool SkipPressed(World world)
        {
            bool down = InputDevices.Keyboard().IsKeyDown(Keys.Tab) || (InputDevices.GamePad().IsConnected && InputDevices.GamePad().Buttons.Back == ButtonState.Pressed);
            bool pressed = down && !_skipKeyWasDown;
            _skipKeyWasDown = down;
            return pressed;
        }

        // ---- Steps ----

        private List<TutorialStep> BuildSteps() => new List<TutorialStep>
        {
            new TutorialStep
            {
                Id = ArenaTutorial.Move, Title = "MOVE",
                Body = _ => Pad ? "Fly with the LEFT STICK." : $"Fly with {MoveKeys()}.",
                OnEnter = world => { _moved = 0f; _lastPlayerPosition = PlayerCenter(world); },
                Progress = (world, dt) =>
                {
                    Vector2 now = PlayerCenter(world);
                    _moved += Math.Min(40f, Vector2.Distance(now, _lastPlayerPosition)); // ignore teleports
                    _lastPlayerPosition = now;
                    return _moved / MoveDistance;
                }
            },
            new TutorialStep
            {
                Id = ArenaTutorial.Fire, Title = "AIM + FIRE",
                Body = world => (Pad ? "Aim with the RIGHT STICK, hold [RT] to fire." : $"Aim with the mouse, hold {Key(VectorControls.Fire)} to fire.")
                    + $" Destroy the targets ({_dummyCount - AliveDummies(world)}/{_dummyCount}).",
                OnEnter = world => SpawnDummies(world, 3),
                Progress = (world, dt) => _dummyCount == 0 ? 1f : 1f - AliveDummies(world) / (float)_dummyCount
            },
            new TutorialStep
            {
                Id = ArenaTutorial.Secondary, Title = "SECONDARY",
                Body = world => $"Fire your secondary, {WeaponName(world, secondary: true)}, with {(Pad ? "[LT]" : Key(VectorControls.Secondary))}.",
                OnEnter = world => { _lastSecondaryCooldown = Weapon(world).SecondaryCooldown; SpawnDummies(world, 1); },
                Progress = (world, dt) => Rose(Weapon(world).SecondaryCooldown, ref _lastSecondaryCooldown) ? 1f : 0f
            },
            new TutorialStep
            {
                Id = ArenaTutorial.Dash, Title = "DASH",
                Body = _ => $"Dash with {(Pad ? "[LB]" : Key(VectorControls.Dash))}. You are briefly invulnerable: dash through shots and enemies.",
                Progress = (world, dt) => Dashing(world) ? 1f : 0f
            },
            new TutorialStep
            {
                Id = ArenaTutorial.Ability, Title = "ABILITY",
                Body = world => $"Use your ability, {AbilityName(world)}, with {(Pad ? "[RB]" : Key(VectorControls.Ability))}. It recharges over time.",
                OnEnter = world => { _lastAbilityCooldown = Weapon(world).AbilityCooldown; SpawnDummies(world, 2); },
                Progress = (world, dt) => Rose(Weapon(world).AbilityCooldown, ref _lastAbilityCooldown) ? 1f : 0f
            },
            TutorialStep.Message(ArenaTutorial.GoodLuck, "GOOD LUCK", "Wave 1 incoming. Level up by collecting XP.", 2.2f)
        };

        /// <summary>A cooldown went up since last frame: the weapon or ability was just used.</summary>
        private static bool Rose(float now, ref float last)
        {
            bool rose = now > last + .0001f;
            last = now;
            return rose;
        }

        private static ArenaWeaponComponent Weapon(World world)
        {
            foreach (var e in world.Query<PlayerComponent, ArenaWeaponComponent>()) return world.GetComponent<ArenaWeaponComponent>(e);
            return default;
        }

        private static bool Dashing(World world)
        {
            foreach (var e in world.Query<PlayerComponent, ArenaDashComponent>()) return world.GetComponent<ArenaDashComponent>(e).IsDashing;
            return false;
        }

        private static ArenaLoadoutComponent Loadout(World world)
        {
            foreach (var e in world.Query<PlayerComponent, ArenaLoadoutComponent>()) return world.GetComponent<ArenaLoadoutComponent>(e);
            return new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Bomb);
        }

        private static string WeaponName(World world, bool secondary)
        {
            var loadout = Loadout(world);
            return ArenaLoadouts.Weapon(secondary ? loadout.Secondary : loadout.Primary).Name;
        }

        private static string AbilityName(World world) => ArenaLoadouts.Ability(Loadout(world).Ability).Name;

        private Vector2 PlayerCenter(World world)
        {
            foreach (var e in world.Query<PlayerComponent, PositionComponent>())
                return ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);
            return _arena.Center.ToVector2();
        }

        /// <summary>Slow Chasers spread around the player, inside the arena. They count as normal enemies (XP, kills).</summary>
        private void SpawnDummies(World world, int count)
        {
            _dummies.Clear();
            Vector2 player = PlayerCenter(world);
            Vector2 toCentre = _arena.Center.ToVector2() - player;
            float baseAngle = toCentre.LengthSquared() > 1f ? MathF.Atan2(toCentre.Y, toCentre.X) : 0f;
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i - (count - 1) / 2f) * .55f;
                Vector2 spot = player + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 250f;
                spot.X = MathHelper.Clamp(spot.X, _arena.Left + 60, _arena.Right - 60);
                spot.Y = MathHelper.Clamp(spot.Y, _arena.Top + 60, _arena.Bottom - 60);
                var dummy = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Chaser, spot);
                if (world.TryGetComponent<ChaseTargetComponent>(dummy, out var chase)) { chase.Speed = DummySpeed; world.AddComponent(dummy, chase); }
                _dummies.Add(dummy);
            }
            _dummyCount = _dummies.Count;
        }

        private int AliveDummies(World world) =>
            _dummies.Count(d => world.HasComponent<ArenaEnemyComponent>(d) &&
                                !(world.TryGetComponent<StatsComponent>(d, out var stats) && stats.IsDead));
    }
}
