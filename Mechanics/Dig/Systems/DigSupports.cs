using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Props: find the air column between floor and ceiling at the aim point, put a strut up, take it down. The stress
    /// pass (DigCollapse) reads <see cref="DigSupportComponent"/>s; any change re-checks the rock around the head plate.
    /// </summary>
    public static class DigSupports
    {
        /// <summary>The air column through <paramref name="at"/>: ceiling above within reach, floor below. Reason is a player-facing notice when it fails.</summary>
        public static bool TryFindSpan(in DigWorldComponent map, Vector2 at, out int x, out int top, out int bottom, out string reason)
        {
            x = (int)MathF.Floor(at.X);
            int y = (int)MathF.Floor(at.Y);
            top = bottom = 0;
            reason = null;
            if (x < 1 || x >= map.Width - 1 || y < 0 || y >= map.Height) { reason = "NOTHING TO PROP HERE"; return false; }
            if (DigWorldUtils.IsSolid(map, x, y)) { reason = "AIM A PROP AT OPEN SPACE"; return false; }
            int up = y;
            while (up >= 0 && !DigWorldUtils.IsSolid(map, x, up) && y - up <= DigStressTable.SupportMaxHeight) up--;
            int down = y;
            while (down < map.Height && !DigWorldUtils.IsSolid(map, x, down) && down - up <= DigStressTable.SupportMaxHeight + 1) down++;
            if (up < map.SurfaceY || !DigWorldUtils.IsSolid(map, x, up)) { reason = "NO ROOF IN REACH TO PROP"; return false; }
            if (down >= map.Height || !DigWorldUtils.IsSolid(map, x, down)) { reason = "NO FLOOR UNDER THE PROP"; return false; }
            top = up + 1;
            bottom = down - 1;
            int height = bottom - top + 1;
            if (height < DigStressTable.SupportMinHeight) { reason = "TOO TIGHT FOR A PROP"; return false; }
            if (height > DigStressTable.SupportMaxHeight) { reason = "NO ROOF IN REACH TO PROP"; return false; }
            return true;
        }

        public static Entity Place(World world, ref DigWorldComponent map, int x, int top, int bottom)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new DigSupportComponent(x, top, bottom, DigStressTable.SupportHealth));
            map.MarkSettle(x, top - 1);
            map.MarkSettle(x, bottom + 1);
            return e;
        }

        /// <summary>Takes a prop down (debris along the post); the rock it held is re-checked.</summary>
        public static void Break(World world, ref DigWorldComponent map, Entity entity, string why)
        {
            if (!world.HasComponent<DigSupportComponent>(entity)) return;
            var prop = world.GetComponent<DigSupportComponent>(entity);
            world.RemoveEntity(entity);
            map.MarkSettle(prop.X, prop.Top - 1);
            map.MarkSettle(prop.X, prop.Bottom + 1);
            for (int y = prop.Top, i = 0; y <= prop.Bottom; y += 3, i++)
                DigFeedbackUtils.EmitOne(world, new Vector2(prop.X + 0.5f, y), new Vector2((i % 2 == 0 ? -1f : 1f) * 24f, -20f), i % 3 == 0 ? new Color(232, 186, 70) : new Color(150, 160, 176), 1.6f, 0.5f, true);
        }

        public static bool HasFooting(in DigWorldComponent map, in DigSupportComponent prop)
        {
            bool foot = false, cap = false;
            for (int dx = -DigStressTable.SupportFootHalfWidth; dx <= DigStressTable.SupportFootHalfWidth; dx++)
                foot |= DigWorldUtils.IsSolid(map, prop.X + dx, prop.Bottom + 1);
            for (int dx = -DigStressTable.SupportCapHalfWidth; dx <= DigStressTable.SupportCapHalfWidth; dx++)
                cap |= DigWorldUtils.IsSolid(map, prop.X + dx, prop.Top - 1);
            return foot && cap;
        }
    }

    /// <summary>
    /// Prop input and upkeep. R (pad Y) puts a prop up at the aim point (DigStressTable.SupportReach along the aim)
    /// from the player's stock (<see cref="DigPlayerComponent.Supports"/>). Every frame each prop checks its floor and
    /// ceiling are still there, blasts in reach snap it, and enemies touching it wear it down. F7 toggles the
    /// LOAD-BEARING hook (session preference) for comparison.
    /// </summary>
    public class DigSupportSystem
    {
        public const Keys HookToggleKey = Keys.F7;
        private readonly DigCollapsePreference _preference;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousGamePad;

        public DigSupportSystem(DigCollapsePreference preference = null) { _preference = preference; }

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var gamePad = InputDevices.GamePad();
            bool place = DigControls.IsDown(DigControls.Prop, keyboard, mouse, gamePad) && !DigControls.IsDown(DigControls.Prop, _previousKeyboard, _previousMouse, _previousGamePad);
            bool toggle = keyboard.IsKeyDown(HookToggleKey) && _previousKeyboard.IsKeyUp(HookToggleKey);
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _previousGamePad = gamePad;

            if (deltaTime <= 0f || DigFlowSystem.BlocksGameplay(world)) return;
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map)) return;
            if (DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended) return;

            if (toggle)
            {
                var state = DigCollapse.GetState(world, _preference);
                DigCollapse.SetLoadBearing(state, !state.LoadBearing);
                if (_preference != null) _preference.LoadBearing = state.LoadBearing;
                DigFeedbackUtils.Announce(world, state.LoadBearing ? "LOAD-BEARING ROCK ON" : "LOAD-BEARING ROCK OFF  -  SIMPLE CAVE-INS");
            }
            if (place) TryPlace(world, ref map);
            Upkeep(world, ref map, deltaTime);
        }

        /// <summary>The player puts a prop up at the aim point (public for tests and bots).</summary>
        public static bool TryPlace(World world, ref DigWorldComponent map)
        {
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && (stats.IsDead || stats.Health <= 0f)) return false;
                var player = world.GetComponent<DigPlayerComponent>(e);
                if (player.Supports <= 0) { DigFeedbackUtils.Announce(world, "NO PROPS LEFT"); return false; }
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                var center = new Vector2(b.X + b.Width / 2f, b.Y + b.Height / 2f);
                var aim = player.AimDirection.LengthSquared() > 0.01f ? Vector2.Normalize(player.AimDirection) : new Vector2(player.Facing, 0f);
                // Along the aim; if that point is in rock, try nearer (a prop goes up where you stand).
                for (float reach = DigStressTable.SupportReach; reach >= 0f; reach -= 2f)
                {
                    var at = center + aim * reach;
                    if (DigWorldUtils.IsSolid(map, (int)MathF.Floor(at.X), (int)MathF.Floor(at.Y))) continue;
                    if (!DigSupports.TryFindSpan(map, at, out int x, out int top, out int bottom, out string reason))
                    {
                        DigFeedbackUtils.Announce(world, reason);
                        Console.WriteLine($"[dig-tool] prop refused: {reason}");
                        return false;
                    }
                    foreach (var other in world.Query<DigSupportComponent>())
                        if (Math.Abs(world.GetComponent<DigSupportComponent>(other).X - x) <= 2) { DigFeedbackUtils.Announce(world, "A PROP IS ALREADY THERE"); return false; }
                    DigSupports.Place(world, ref map, x, top, bottom);
                    player.Supports--;
                    world.AddComponent(e, player);
                    Console.WriteLine($"[dig-tool] prop placed at x {x}, {player.Supports} left");
                    DigFeedbackUtils.EmitDust(world, new Vector2(x + 0.5f, top), new Color(150, 130, 110), 2);
                    return true;
                }
                DigFeedbackUtils.Announce(world, "AIM A PROP AT OPEN SPACE");
                Console.WriteLine("[dig-tool] prop refused: no open space along the aim");
                return false;
            }
            return false;
        }

        /// <summary>Props lose their footing, snap in blasts and wear under enemies.</summary>
        public static void Upkeep(World world, ref DigWorldComponent map, float deltaTime)
        {
            foreach (var e in world.Query<DigSupportComponent>().ToList())
            {
                var prop = world.GetComponent<DigSupportComponent>(e);
                prop.Age += deltaTime;
                if (!DigSupports.HasFooting(map, prop)) { DigSupports.Break(world, ref map, e, "footing"); continue; }
                bool blasted = false;
                foreach (var x in world.Query<ExplosionComponent>())
                {
                    var blast = world.GetComponent<ExplosionComponent>(x);
                    float cy = MathHelper.Clamp(blast.Center.Y, prop.Top, prop.Bottom);
                    if (Vector2.Distance(blast.Center, new Vector2(prop.X + 0.5f, cy)) <= blast.MaxRadius + 2f) { blasted = true; break; }
                }
                if (blasted) { DigSupports.Break(world, ref map, e, "blast"); continue; }
                var rect = new Rectangle(prop.X - 1, prop.Top, 3, prop.Bottom - prop.Top + 1);
                foreach (var enemy in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>())
                {
                    var eb = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(enemy), world.GetComponent<ColliderComponent>(enemy));
                    if (eb.Intersects(rect)) prop.Health -= DigStressTable.SupportEnemyWear * deltaTime;
                }
                if (prop.Health <= 0f) { DigSupports.Break(world, ref map, e, "worn"); continue; }
                world.AddComponent(e, prop);
            }
        }
    }
}
