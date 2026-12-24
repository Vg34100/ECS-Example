using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Squad.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// Turns keyboard / mouse / pad input into the keeper's squad commands: cursor on the ground (mouse ray, right
    /// stick, or ahead of the keeper), throw, whistle, swap, dismiss, pull cocoons and open the nest panel.
    /// Runs before the shared squad systems.
    /// </summary>
    public class GardenInputSystem
    {
        public const float AspectRatio = 16f / 9f;
        private readonly GardenSession _session;
        private InputSnapshot _prev;
        private GamePadState _prevPad;
        private Point _prevMouse;
        private int _prevWheel;
        private bool _primed;

        public GardenInputSystem(GardenSession session) { _session = session; }

        /// <summary>Movement input for the shared PlayerInput3DSystem (x right, y forward).</summary>
        public static Vector2 MoveInput(World world)
        {
            var now = InputSnapshot.Capture();
            var map = GardenControls.Map;
            Vector2 move = Vector2.Zero;
            if (map.IsDown(GardenControls.MoveUp, now)) move.Y += 1f;
            if (map.IsDown(GardenControls.MoveDown, now)) move.Y -= 1f;
            if (map.IsDown(GardenControls.MoveLeft, now)) move.X -= 1f;
            if (map.IsDown(GardenControls.MoveRight, now)) move.X += 1f;
            var pad = InputDevices.GamePad();
            if (pad.ThumbSticks.Left.LengthSquared() > .04f) move += pad.ThumbSticks.Left;
            if (pad.DPad.Left == ButtonState.Pressed) move.X -= 1f;
            if (pad.DPad.Right == ButtonState.Pressed) move.X += 1f;
            if (pad.DPad.Down == ButtonState.Pressed) move.Y -= 1f;
            return move;
        }

        /// <summary>Camera yaw rate (rad/s) from the turn keys / shoulder buttons.</summary>
        public static float TurnInput(InputSnapshot now, GamePadState pad)
        {
            float yaw = 0f;
            if (GardenControls.Map.IsDown(GardenControls.TurnLeft, now) || pad.IsButtonDown(Buttons.LeftShoulder)) yaw -= GardenRules.CameraTurnSpeed;
            if (GardenControls.Map.IsDown(GardenControls.TurnRight, now) || pad.IsButtonDown(Buttons.RightShoulder)) yaw += GardenRules.CameraTurnSpeed;
            return yaw;
        }

        public void Update(World world, float deltaTime)
        {
            var now = InputSnapshot.Capture();
            var pad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();
            if (!_primed) { _prev = now; _prevPad = pad; _prevMouse = mouse.Position; _prevWheel = mouse.ScrollWheelValue; _primed = true; }

            if (GardenFlow.IsPlaying(world))
            {
                foreach (var keeper in world.Query<KeeperComponent>().ToList())
                {
                    DriveCamera(world, keeper, now, pad, deltaTime);
                    Drive(world, keeper, now, pad, mouse, deltaTime);
                }
                if (GardenControls.Map.WasPressed(GardenControls.MapScreen, now, _prev) || Pressed(pad, Buttons.Back))
                    GardenFlow.Set(world, GardenScreen.Map);
            }

            _prev = now;
            _prevPad = pad;
            _prevMouse = mouse.Position;
            _prevWheel = mouse.ScrollWheelValue;
        }

        /// <summary>Camera requests for the shared third-person rig: turn, zoom stops, swing behind, lock on.</summary>
        private void DriveCamera(World world, Entity keeper, InputSnapshot now, GamePadState pad, float dt)
        {
            var map = GardenControls.Map;
            foreach (var ce in world.Query<ThirdPersonRigComponent>().ToList())
            {
                var rig = world.GetComponent<ThirdPersonRigComponent>(ce);
                float turn = TurnInput(now, pad);
                rig.YawTarget += turn * dt;
                if (turn != 0f) rig.NoteManualTurn();
                bool zoomPad = pad.Triggers.Right > .5f && _prevPad.Triggers.Right <= .5f;
                if (map.WasPressed(GardenControls.Zoom, now, _prev) || zoomPad) rig.Zoom = (rig.Zoom + 1) % 3;
                if (map.WasPressed(GardenControls.Recenter, now, _prev) || Pressed(pad, Buttons.RightStick)) rig.RecenterRequested = true;
                bool lockPad = pad.Triggers.Left > .5f && _prevPad.Triggers.Left <= .5f;
                if (map.WasPressed(GardenControls.LockOn, now, _prev) || lockPad)
                {
                    // Cycle: nearest, next, ..., off. Creatures, loot and obstacles all lock.
                    rig.LockTargetId = CycleLock(world, keeper, rig.LockTargetId);
                    if (rig.LockTargetId >= 0) GardenSounds.Play(GardenSfx.UiMove, .5f, .3f);
                }
                // Drop the lock when the thing is gone, finished or far away.
                if (rig.LockTargetId >= 0 && !GardenAim.StillValid(world, world.GetComponent<Transform3DComponent>(keeper).Position, rig.LockTargetId, GardenRules.LockOnRange * 1.4f)) rig.LockTargetId = -1;
                world.AddComponent(ce, rig);
            }
        }

        /// <summary>The first lock-on target (nearest the keeper, a little toward the cursor) within range, or -1.</summary>
        public static int LockCandidate(World world, Entity keeper) => CycleLock(world, keeper, -1);

        /// <summary>The next lock-on target after <paramref name="current"/> (-1 after the last one: lock off).</summary>
        public static int CycleLock(World world, Entity keeper, int current)
        {
            var kp = world.GetComponent<Transform3DComponent>(keeper).Position;
            var cursor = world.GetComponent<SquadLeaderComponent>(keeper).Cursor;
            var candidates = GardenAim.Candidates(world, kp, GardenRules.LockOnRange);
            return ThrowAim.NextLock(candidates, kp, cursor, current, GardenRules.LockOnRange);
        }

        /// <summary>
        /// The throw target this frame: the locked thing, else the target the pointer is on (ray against bodies) or the one
        /// nearest the cursor within the assist radius that the selected type can work on. -1 = plain ground throw.
        /// </summary>
        public static int AimTarget(World world, Entity keeper, Vector3 rayOrigin, Vector3 rayDirection, bool pad)
        {
            var kp = world.GetComponent<Transform3DComponent>(keeper).Position;
            var leader = world.GetComponent<SquadLeaderComponent>(keeper);
            foreach (var ce in world.Query<ThirdPersonRigComponent>())
            {
                int locked = world.GetComponent<ThirdPersonRigComponent>(ce).LockTargetId;
                if (locked >= 0) return locked;
            }
            var candidates = GardenAim.Candidates(world, kp, GardenRules.ThrowRange * 1.6f, leader.SelectedKind);
            return ThrowAim.Pick(candidates, rayOrigin, rayDirection, leader.Cursor, pad ? GardenRules.AimAssistRadiusPad : GardenRules.AimAssistRadius);
        }

        private void Drive(World world, Entity keeper, InputSnapshot now, GamePadState pad, MouseState mouse, float dt)
        {
            var k = world.GetComponent<KeeperComponent>(keeper);
            var leader = world.GetComponent<SquadLeaderComponent>(keeper);
            var t = world.GetComponent<Transform3DComponent>(keeper);
            var map = GardenControls.Map;
            if (k.KnockedOut || (world.TryGetComponent<StatsComponent>(keeper, out var stats) && stats.IsDead)) return;

            // Cursor.
            bool mouseMoved = (mouse.Position - _prevMouse).ToVector2().LengthSquared() > 4f;
            if (mouseMoved) k.MouseCursor = true;
            if (InputDeviceTracker.IsGamepad && !mouseMoved) k.MouseCursor = false;
            Vector3 cursor;
            Vector3 rayOrigin = Vector3.Zero, rayDirection = Vector3.Zero;
            if (k.MouseCursor && TryGroundUnderPointer(world, mouse.Position.ToVector2(), out var hit, out rayOrigin, out rayDirection)) cursor = hit;
            else
            {
                Vector2 stick = pad.ThumbSticks.Right;
                float yaw = CameraYaw(world);
                Vector3 aim;
                if (stick.LengthSquared() > .05f)
                    aim = Vector3.Transform(new Vector3(stick.X, 0f, -stick.Y), Matrix.CreateRotationY(yaw)) * (GardenRules.ThrowRange * .95f);
                else
                    aim = SquadRules.Forward(t.Rotation.Y) * 4f;
                Vector3 goal = new Vector3(t.Position.X + aim.X, t.Position.Y, t.Position.Z + aim.Z);
                cursor = Vector3.Lerp(leader.Cursor, goal, 1f - MathF.Exp(-14f * dt));
            }
            cursor.Y = TerrainGround.Height(world, cursor);
            leader.Cursor = cursor;
            world.AddComponent(keeper, leader);
            int aimed = AimTarget(world, keeper, rayOrigin, k.MouseCursor ? rayDirection : Vector3.Zero, !k.MouseCursor);
            if (System.Environment.GetEnvironmentVariable("GARDEN_AIM_DEBUG") != null) Console.WriteLine($"[aim] mm {mouseMoved} mc {k.MouseCursor} pad {InputDeviceTracker.IsGamepad} mouse {mouse.Position} cur {cursor.X:0.0},{cursor.Z:0.0} ray {rayDirection.Length():0.0} sel {leader.SelectedKind} -> {aimed}");
            leader.HasThrowTarget = aimed >= 0;
            leader.ThrowTargetId = aimed;

            bool padA = Pressed(pad, Buttons.A);
            bool interact = map.WasPressed(GardenControls.Interact, now, _prev) || Pressed(pad, Buttons.DPadUp);
            Entity cocoon = NearestCocoon(world, t.Position);
            bool pull = (interact || padA) && cocoon != null;
            if (pull) Pull(world, keeper, cocoon);
            else if (interact && SquadRules.DistanceXZ(t.Position, GardenRules.NestPosition) <= GardenRules.NestReach)
                GardenFlow.Set(world, GardenScreen.NestPanel);

            leader.ThrowRequested = !pull && (map.WasPressed(GardenControls.Throw, now, _prev) || padA);
            leader.WhistleHeld = map.IsDown(GardenControls.Whistle, now) || pad.IsButtonDown(Buttons.B);
            leader.DismissRequested = map.WasPressed(GardenControls.Dismiss, now, _prev) || Pressed(pad, Buttons.X);
            int wheel = mouse.ScrollWheelValue - _prevWheel;
            if (map.WasPressed(GardenControls.Swap, now, _prev) || Pressed(pad, Buttons.Y) || wheel < 0) leader.SwapDirection = 1;
            else if (wheel > 0) leader.SwapDirection = -1;

            world.AddComponent(keeper, leader);
            world.AddComponent(keeper, k);
        }

        private bool Pressed(GamePadState pad, Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);

        public static Entity NearestCocoon(World world, Vector3 at)
        {
            Entity best = null;
            float bestD = GardenRules.PullReach;
            foreach (var e in world.Query<CocoonComponent>())
            {
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float d = SquadRules.DistanceXZ(p, at);
                if (d <= bestD) { bestD = d; best = e; }
            }
            return best;
        }

        /// <summary>Pulls a cocoon: the helper pops out and joins the squad (or waits by it when the squad is full).</summary>
        public void Pull(World world, Entity keeper, Entity cocoon)
        {
            var c = world.GetComponent<CocoonComponent>(cocoon);
            var pos = world.GetComponent<Transform3DComponent>(cocoon).Position;
            world.RemoveEntity(cocoon);
            var leader = world.GetComponent<SquadLeaderComponent>(keeper);
            var state = SquadRules.CountFollowers(world, keeper.Id) < leader.MaxFollowers ? SquadState.Following : SquadState.Idle;
            var helper = GardenLayout.SpawnHelper(world, keeper.Id, c.Kind, pos, state);
            var mt = world.GetComponent<Transform3DComponent>(helper);
            mt.Position.Y = TerrainGround.Height(world, pos) + .9f;
            world.AddComponent(helper, mt);
            _session.Report.Born++;
            SquadRules.Raise(world, SquadEventType.Joined, pos, (int)c.Kind, helper.Id, -1);
            GardenFeedback.Pulled(world, pos, c.Kind);
            if (!_session.Progress.IsUnlocked(c.Kind))
            {
                _session.Progress.Unlock(c.Kind);
                var r = GardenKinds.Of(c.Kind);
                _session.Banner("NEW HELPER: " + r.Name, r.Job, r.Color, 6f);
            }
        }

        public static float CameraYaw(World world)
        {
            foreach (var e in world.Query<Camera3DComponent>()) return world.GetComponent<Camera3DComponent>(e).Yaw;
            return 0f;
        }

        /// <summary>Ground point under a pointer in the 1280x720 frame (on the terrain when there is one, else y = 0).</summary>
        public static bool TryGroundUnderPointer(World world, Vector2 pointer, out Vector3 hit) => TryGroundUnderPointer(world, pointer, out hit, out _, out _);

        /// <summary>Ground under the pointer plus the view ray it came from (origin on the near plane, direction).</summary>
        public static bool TryGroundUnderPointer(World world, Vector2 pointer, out Vector3 hit, out Vector3 rayOrigin, out Vector3 rayDirection)
        {
            hit = Vector3.Zero;
            rayOrigin = Vector3.Zero;
            rayDirection = Vector3.Zero;
            Camera3DComponent cam = default;
            bool found = false;
            foreach (var e in world.Query<Camera3DComponent>()) { cam = world.GetComponent<Camera3DComponent>(e); found = true; break; }
            if (!found) return false;
            var inv = Matrix.Invert(cam.ViewMatrix * cam.ProjectionMatrix(AspectRatio));
            float nx = pointer.X / Game1.VirtualWidth * 2f - 1f, ny = 1f - pointer.Y / Game1.VirtualHeight * 2f;
            Vector3 near = Unproject(new Vector4(nx, ny, 0f, 1f), inv);
            Vector3 far = Unproject(new Vector4(nx, ny, 1f, 1f), inv);
            Vector3 dir = far - near;
            rayOrigin = near;
            rayDirection = dir;
            var terrain = TerrainGround.For(world);
            if (terrain != null)
            {
                // March the view ray over the terrain (first ground it meets), up to 200 m.
                Vector3 d = Vector3.Normalize(dir);
                var meets = terrain.Raycast(near, near + d * 200f);
                if (meets.HasValue)
                {
                    hit = new Vector3(meets.Value.X, terrain.HeightAt(meets.Value.X, meets.Value.Z), meets.Value.Z);
                    return true;
                }
            }
            if (dir.Y > -1e-4f) return false;
            float s = -near.Y / dir.Y;
            hit = near + dir * s;
            hit.Y = 0f;
            return true;
        }

        private static Vector3 Unproject(Vector4 clip, Matrix inverse)
        {
            var v = Vector4.Transform(clip, inverse);
            return new Vector3(v.X, v.Y, v.Z) / v.W;
        }

        /// <summary>Screen point (1280x720 frame) of a world position (bots aim the mouse with it).</summary>
        public static bool TryProject(World world, Vector3 worldPoint, out Vector2 screen)
        {
            screen = Vector2.Zero;
            foreach (var e in world.Query<Camera3DComponent>())
            {
                var cam = world.GetComponent<Camera3DComponent>(e);
                var clip = Vector4.Transform(new Vector4(worldPoint, 1f), cam.ViewMatrix * cam.ProjectionMatrix(AspectRatio));
                if (clip.W <= .01f) return false;
                screen = new Vector2((clip.X / clip.W + 1f) * .5f * Game1.VirtualWidth, (1f - clip.Y / clip.W) * .5f * Game1.VirtualHeight);
                return true;
            }
            return false;
        }
    }
}
