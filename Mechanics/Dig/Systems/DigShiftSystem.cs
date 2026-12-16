using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Level pressure hook (not built yet: the approved "load-bearing mine" cave-ins come next). Called every
    /// gameplay frame of a shift level with the level's clock; it can read the level's pressure points and the map.
    /// </summary>
    public interface IDigLevelPressure
    {
        void Step(World world, ref DigLevelComponent level, float deltaTime);
    }

    /// <summary>
    /// A shift level's rules each frame: the level clock (+ pressure hook), depth across levels, pickups (fuel
    /// canisters, bomb charges) and the lift. F at the lift opens the panel: GO DEEPER (the next level is built with
    /// everything carried), CLOCK OUT (bank 100% + depth bonus, the shift ends: the flow shows the summary), and at
    /// a station REFILL FUEL / PATCH UP. The panel blocks gameplay through its own UIModalStateComponent.
    /// </summary>
    public class DigShiftSystem
    {
        public const string LiftModalId = "DigLift";
        public const float LiftReach = 14f;
        private readonly IDigHost _host;
        private readonly Func<DigMetaState> _meta;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousPad;

        public IDigLevelPressure Pressure { get; set; }

        public DigShiftSystem(IDigHost host, Func<DigMetaState> meta)
        {
            _host = host;
            _meta = meta;
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var pad = InputDevices.GamePad();
            try { Step(world, deltaTime, keyboard, mouse, pad); }
            finally
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                _previousPad = pad;
            }
        }

        private void Step(World world, float deltaTime, KeyboardState keyboard, MouseState mouse, GamePadState pad)
        {
            if (!TryGetLevel(world, out var levelEntity, out var level) || level.Leaving) return;
            if (!DigWorldUtils.TryGetRun(world, out var runEntity, out var run) || run.Ended) { SetModal(world, false); return; }
            if (ScreenBlocked(world)) return;
            if (!TryGetPlayer(world, out var playerEntity, out var bounds)) return;

            bool P(Keys k) => keyboard.IsKeyDown(k) && _previousKeyboard.IsKeyUp(k);
            bool B(Buttons b) => pad.IsConnected && pad.IsButtonDown(b) && _previousPad.IsButtonUp(b);
            level.PanelNoticeTime = Math.Max(0f, level.PanelNoticeTime - deltaTime);

            if (level.PanelOpen)
            {
                var rows = DigLiftPanel.Choices(level);
                if (P(Keys.Escape) || B(Buttons.B)) { Close(world, levelEntity, ref level); return; }
                if (P(Keys.W) || P(Keys.Up) || B(Buttons.DPadUp)) level.PanelIndex = (level.PanelIndex - 1 + rows.Count) % rows.Count;
                if (P(Keys.S) || P(Keys.Down) || B(Buttons.DPadDown)) level.PanelIndex = (level.PanelIndex + 1) % rows.Count;
                int hover = DigMenus.HitTest(Enumerable.Range(0, rows.Count).Select(i => DigLiftPanel.Row(level, i)), new Point(mouse.X, mouse.Y));
                if (hover >= 0 && (mouse.X != _previousMouse.X || mouse.Y != _previousMouse.Y)) level.PanelIndex = hover;
                bool click = hover >= 0 && mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
                if (click) level.PanelIndex = hover;
                level.PanelIndex = Math.Clamp(level.PanelIndex, 0, rows.Count - 1);
                world.AddComponent(levelEntity, level);
                if (click || P(Keys.Enter) || P(Keys.Space) || B(Buttons.A)) // not F: a double tap must not pick a row
                    Choose(world, rows[level.PanelIndex], _host, _meta?.Invoke());
                return;
            }

            // Gameplay frame: level clock, pressure hook, depth across levels.
            if (!DigFlowSystem.BlocksGameplay(world) && deltaTime > 0f)
            {
                level.LevelTime += deltaTime;
                Pressure?.Step(world, ref level, deltaTime);
                if (DigWorldUtils.TryGetWorld(world, out _, out var map))
                {
                    float depth = level.Shift.DepthOffset + Math.Max(0f, bounds.Center.Y - map.SurfaceY);
                    if (depth > run.MaxDepth) { run.MaxDepth = depth; world.AddComponent(runEntity, run); }
                }
                CollectPickups(world, playerEntity, bounds);
            }

            bool interact = P(Keys.F) || B(Buttons.X);
            if (interact && NearLift(world, bounds))
            {
                level.PanelOpen = true;
                level.PanelIndex = 0;
                SetModal(world, true);
            }
            world.AddComponent(levelEntity, level);
        }

        /// <summary>Applies a lift panel choice (public for tests and the bot-free paths). False if it did nothing.</summary>
        public static bool Choose(World world, DigLiftChoice choice, IDigHost host, DigMetaState meta)
        {
            if (!TryGetLevel(world, out var levelEntity, out var level)) return false;
            if (!DigWorldUtils.TryGetRun(world, out var runEntity, out var run) || run.Ended) return false;
            if (!TryGetPlayer(world, out var playerEntity, out var bounds)) return false;
            var player = world.GetComponent<DigPlayerComponent>(playerEntity);
            var stats = world.GetComponent<StatsComponent>(playerEntity);
            var center = new Vector2(bounds.Center.X, bounds.Y);
            switch (choice)
            {
                case DigLiftChoice.ClockOut:
                {
                    var result = DigShiftRules.ClockOut(meta, ref player, ref run, level.Level);
                    if (result.TunnelGold > 0) DigFeedbackUtils.Announce(world, $"TUNNELLER TAKES {result.TunnelGold} GOLD");
                    world.AddComponent(playerEntity, player);
                    world.AddComponent(runEntity, run);
                    DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(140, 255, 215), Math.Clamp(8 + result.Banked / 10, 10, 26));
                    Close(world, levelEntity, ref level);
                    Console.WriteLine($"[dig] clock out at level {level.Level + 1}: carried={result.Carried} bonus={result.Bonus} banked={result.Banked} iron={result.Iron} tunnel={result.TunnelGold} milestones={result.Milestones}");
                    return true;
                }
                case DigLiftChoice.GoDeeper:
                {
                    if (level.Last) return false;
                    var next = DigShiftRules.NextLevel(level.Shift, player, stats, run, level.LevelHeight);
                    level.Leaving = true;
                    level.PanelOpen = false;
                    world.AddComponent(levelEntity, level);
                    Console.WriteLine($"[dig] go deeper: level {next.Level + 1} gold={player.Gold} iron={player.Iron} fuel={player.Fuel:0} bombs={player.Bombs}");
                    host?.Request(new DigScreenRequest(DigScreen.Run, DigMode.Main, next.LevelSeed) { Shift = next });
                    return true;
                }
                case DigLiftChoice.RefillFuel:
                {
                    if (!level.Station || level.FuelLocked || player.FuelMax <= 0f) return false;
                    if (player.Fuel >= player.FuelMax) { Notice(world, levelEntity, ref level, "TANK IS FULL"); return false; }
                    DigShiftRules.RefillFuel(ref player);
                    world.AddComponent(playerEntity, player);
                    Notice(world, levelEntity, ref level, "DRILL FUEL REFILLED");
                    return true;
                }
                case DigLiftChoice.Heal:
                {
                    if (!level.Station) return false;
                    if (stats.Health >= stats.MaxHealth) { Notice(world, levelEntity, ref level, "ALREADY AT FULL HEALTH"); return false; }
                    if (!DigShiftRules.TryHeal(ref player, ref stats)) { Notice(world, levelEntity, ref level, $"NEEDS {DigShiftRules.HealCost} CARRIED GOLD"); return false; }
                    world.AddComponent(playerEntity, player);
                    world.AddComponent(playerEntity, stats);
                    Notice(world, levelEntity, ref level, "PATCHED UP  +1 HP");
                    return true;
                }
                default:
                    Close(world, levelEntity, ref level);
                    return true;
            }
        }

        private static void Notice(World world, Entity levelEntity, ref DigLevelComponent level, string text)
        {
            level.PanelNotice = text;
            level.PanelNoticeTime = 1.6f;
            world.AddComponent(levelEntity, level);
        }

        private static void Close(World world, Entity levelEntity, ref DigLevelComponent level)
        {
            level.PanelOpen = false;
            world.AddComponent(levelEntity, level);
            SetModal(world, false);
        }

        private static void SetModal(World world, bool open)
        {
            foreach (var e in world.Query<UIModalStateComponent>().ToList())
            {
                var modal = world.GetComponent<UIModalStateComponent>(e);
                if (modal.ScreenId != LiftModalId || modal.IsOpen == open) continue;
                modal.IsOpen = open;
                world.AddComponent(e, modal);
            }
        }

        internal static void CollectPickups(World world, Entity playerEntity, Rectangle bounds)
        {
            var touch = bounds;
            touch.Inflate(3, 3);
            foreach (var e in world.Query<DigPickupComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var pb = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                if (!pb.Intersects(touch)) continue;
                var pickup = world.GetComponent<DigPickupComponent>(e);
                var player = world.GetComponent<DigPlayerComponent>(playerEntity);
                if (!Collect(ref player, pickup)) continue; // a full tank leaves the canister lying
                world.AddComponent(playerEntity, player);
                world.RemoveEntity(e);
                var at = new Vector2(pb.Center.X, pb.Center.Y);
                DigFeedbackUtils.TriggerRewardBurst(world, at, pickup.Kind == DigPickupKind.Fuel ? new Color(120, 230, 255) : new Color(255, 140, 80), 8);
                DigFeedbackUtils.Announce(world, pickup.Kind == DigPickupKind.Fuel ? $"FUEL +{(int)pickup.Amount}" : $"BOMBS +{Math.Max(1, (int)pickup.Amount)}");
            }
        }

        /// <summary>Applies a pickup; false if it would do nothing (fuel with a full tank).</summary>
        public static bool Collect(ref DigPlayerComponent player, DigPickupComponent pickup)
        {
            switch (pickup.Kind)
            {
                case DigPickupKind.Fuel:
                    if (player.FuelMax <= 0f || player.Fuel >= player.FuelMax) return false;
                    DigShiftRules.AddFuel(ref player, pickup.Amount);
                    return true;
                default:
                    player.Bombs += Math.Max(1, (int)pickup.Amount);
                    return true;
            }
        }

        /// <summary>
        /// The shift's objective line for the wrist display. A shift's goal is the lift (CLOCK OUT or GO DEEPER); the
        /// level's detours are side bets that pay at clock-out: a relic vault (+1 relic, iron), a nest heart (iron,
        /// carried), a shop nook. Carrying a relic says to bank it. Never "SURVIVE".
        /// </summary>
        public static string ObjectiveText(World world)
        {
            bool relic = false, carrying = false, nest = false, shop = false, station = false;
            if (TryGetLevel(world, out _, out var level)) station = level.Station;
            foreach (var _ in world.Query<DigRelicComponent>()) { relic = true; break; }
            foreach (var e in world.Query<DigEnemyComponent>())
                if (world.GetComponent<DigEnemyComponent>(e).Kind == DigEnemyKind.NestHeart) { nest = true; break; }
            foreach (var e in world.Query<DigShopItemComponent>())
                if (!world.GetComponent<DigShopItemComponent>(e).Purchased) { shop = true; break; }
            foreach (var e in world.Query<DigPlayerComponent>()) { carrying = world.GetComponent<DigPlayerComponent>(e).CarryingRelic; break; }
            return DigShiftRules.ObjectiveText(carrying, relic, nest, shop && !station);
        }

        public static bool NearLift(World world, Rectangle playerBounds)
        {
            foreach (var e in world.Query<DigLiftComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                b.Inflate((int)LiftReach, (int)LiftReach);
                if (b.Intersects(playerBounds)) return true;
            }
            return false;
        }

        public static bool TryGetLevel(World world, out Entity entity, out DigLevelComponent level)
        {
            foreach (var e in world.Query<DigLevelComponent>())
            {
                entity = e;
                level = world.GetComponent<DigLevelComponent>(e);
                return true;
            }
            entity = null;
            level = default;
            return false;
        }

        private static bool TryGetPlayer(World world, out Entity player, out Rectangle bounds)
        {
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>())
            {
                player = e;
                bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                return true;
            }
            player = null;
            bounds = Rectangle.Empty;
            return false;
        }

        private static bool ScreenBlocked(World world)
        {
            foreach (var e in world.Query<DigScreenComponent>())
            {
                var screen = world.GetComponent<DigScreenComponent>(e);
                return screen.Screen != DigScreen.Run || screen.Paused;
            }
            return false;
        }
    }
}
