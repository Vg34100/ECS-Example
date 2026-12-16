using System.Linq;
using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigPlayerSystem
    {
        private readonly StatsSystem _statsSystem;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousGamePad;

        public DigPlayerSystem(StatsSystem statsSystem)
        {
            _statsSystem = statsSystem;
        }

        public void Update(World world, float deltaTime)
        {
            _spillNoticeCooldown = Math.Max(0f, _spillNoticeCooldown - deltaTime);
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var gamePad = InputDevices.GamePad();
            if (UIStateUtils.IsGameplayBlocked(world))
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                _previousGamePad = gamePad;
                return;
            }
            bool terrainChanged = false;
            if (DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended)
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                _previousGamePad = gamePad;
                return;
            }

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, VelocityComponent, ColliderComponent>().ToList())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);

                if (stats.IsDead || stats.Health <= 0f)
                    continue; // DigRunSystem ends the run (no respawn: death costs the satchel)

                player.SwingCooldown = Math.Max(0f, player.SwingCooldown - deltaTime);
                player.BombCooldown = Math.Max(0f, player.BombCooldown - deltaTime);
                player.DrillTimer = Math.Max(0f, player.DrillTimer - deltaTime);
                player.InvulnerabilityTimer = Math.Max(0f, player.InvulnerabilityTimer - deltaTime);
                player.DigActiveTimer = Math.Max(0f, player.DigActiveTimer - deltaTime);
                player.DigPulse = Math.Max(0f, player.DigPulse - deltaTime / Math.Max(0.05f, player.SwingInterval));
                player.KeyboardAimTimer = Math.Max(0f, player.KeyboardAimTimer - deltaTime);
                player.GrappleCooldown = Math.Max(0f, player.GrappleCooldown - deltaTime);
                player.ScanTimer = Math.Max(0f, player.ScanTimer - deltaTime);
                player.ScanCooldown = Math.Max(0f, player.ScanCooldown - deltaTime);

                float inputX = 0f;
                if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
                    inputX -= 1f;
                if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
                    inputX += 1f;
                float inputY = 0f;
                if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up))
                    inputY -= 1f;
                if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down))
                    inputY += 1f;
                Vector2 leftStick = Vector2.Zero;
                if (gamePad.IsConnected)
                {
                    leftStick = new Vector2(gamePad.ThumbSticks.Left.X, -gamePad.ThumbSticks.Left.Y);
                    if (MathF.Abs(leftStick.X) > 0.18f) inputX = leftStick.X;
                    if (MathF.Abs(leftStick.Y) > 0.5f) inputY = MathF.Sign(leftStick.Y);
                }

                bool jumpPressed = Pressed(keyboard, _previousKeyboard, Keys.Space) || Pressed(keyboard, _previousKeyboard, Keys.W) || Pressed(keyboard, _previousKeyboard, Keys.Up);
                jumpPressed |= gamePad.IsConnected && gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released;
                bool jumpHeld = keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)
                    || (gamePad.IsConnected && gamePad.Buttons.A == ButtonState.Pressed);

                // Tools, each on its own action (DigControls): a mouse button aims at the cursor, a key (J/K/L, Q)
                // aims where the movement keys point (nothing = facing), a pad button the right stick, else the left
                // stick's direction.
                var tools = ReadTools(keyboard, mouse, gamePad);
                if (tools.KeyAimed)
                {
                    player.KeyboardAim = DirectionFromKeys(inputX, inputY, player.Facing);
                    player.KeyboardAimTimer = 0.6f;
                }
                else if (tools.MouseAimed || Math.Abs(mouse.X - _previousMouse.X) + Math.Abs(mouse.Y - _previousMouse.Y) > 2)
                    player.KeyboardAimTimer = 0f; // the mouse moved: it aims again

                var colliderBounds = collider.Bounds;
                player.AimDirection = GetAimDirection(world, GetPlayerCenter(position, collider), player, mouse, gamePad, tools.PadAimed ? leftStick : Vector2.Zero);

                // Jump while on the rope: let go with a hop (keeps the swing's momentum).
                if (jumpPressed && player.GrappleAttached)
                {
                    ReleaseGrapple(ref player);
                    velocity.Value = new Vector2(velocity.Value.X + inputX * 20f, Math.Min(velocity.Value.Y, -player.JumpSpeed * 0.85f));
                    player.JumpCutAvailable = true;
                    jumpPressed = false;
                }

                HandleTools(world, entity, ref digWorld, ref player, ref position, collider, tools, ref terrainChanged);

                if (player.GrappleAttached && !DigWorldUtils.IsSolid(digWorld, (int)player.GrappleAnchor.X, (int)player.GrappleAnchor.Y))
                    ReleaseGrapple(ref player); // the rock it hooked was dug away

                var motionInput = new DigMotionInput
                {
                    MoveX = inputX,
                    JumpPressed = jumpPressed,
                    JumpHeld = jumpHeld,
                    Down = inputY > 0f,
                    Drilling = player.SelectedTool == DigToolType.Drill,
                };
                player.PreviousVelocityY = velocity.Value.Y;
                var events = DigPlayerMotion.Step(ref player, ref position.Value, ref velocity.Value, colliderBounds, digWorld, motionInput, deltaTime);

                if (events.Buried)
                {
                    // Nowhere free within 8 px: the cells inside the body crumble (never stuck in rock).
                    var b = DigWorldUtils.GetBounds(position, collider);
                    for (int y = b.Top; y < b.Bottom; y++)
                        for (int x = b.Left; x < b.Right; x++)
                            DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                    terrainChanged = true;
                    DigFeedbackUtils.TriggerCollapseDust(world, GetPlayerCenter(position, collider), 4);
                }

                // Reached the anchor: let go with a small hop, so climbing onto the ledge above works.
                if (player.GrappleAttached && player.GrappleLength <= player.GrappleMinLength + 0.01f
                    && Vector2.Distance(GetPlayerCenter(position, collider), player.GrappleAnchor) <= player.GrappleMinLength + 3f)
                {
                    ReleaseGrapple(ref player);
                    velocity.Value.Y = Math.Min(velocity.Value.Y, -player.JumpSpeed * 0.7f);
                }

                UpdateAimVisual(world, entity, position, collider, player);
                world.AddComponent(entity, player);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);

                if (events.Landed)
                {
                    var b = DigWorldUtils.GetBounds(position, collider);
                    DigFeedbackUtils.TriggerLanding(world, new Vector2(b.Center.X, b.Bottom), player.LandImpact);
                    int fallDamage = DigRunRules.FallDamage(events.FallDistance, player.FallDamageHeight, player.FallDamageStep);
                    if (fallDamage > 0)
                        DigCombat.HurtPlayer(world, _statsSystem, entity, fallDamage, "a long fall");
                }
            }

            DigCombat.RemoveDead(world);

            if (terrainChanged)
                world.AddComponent(worldEntity, digWorld);

            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _previousGamePad = gamePad;
        }

        /// <summary>This frame's tool actions (held / just pressed) and which device fired them.</summary>
        public struct DigToolInput
        {
            public bool DigHeld, DigPressed, DrillHeld, GrappleHeld, GrapplePressed, BombHeld, BombPressed, ScanPressed;
            /// <summary>An aimed action came from a keyboard key (aim with the movement keys).</summary>
            public bool KeyAimed;
            /// <summary>An aimed action came from a mouse button (aim at the cursor).</summary>
            public bool MouseAimed;
            /// <summary>An aimed action came from the pad (left stick aims when the right stick is idle).</summary>
            public bool PadAimed;
        }

        private DigToolInput ReadTools(KeyboardState keyboard, MouseState mouse, GamePadState pad)
        {
            bool Down(string a) => DigControls.IsDown(a, keyboard, mouse, pad);
            bool Was(string a) => DigControls.IsDown(a, _previousKeyboard, _previousMouse, _previousGamePad);
            var t = new DigToolInput
            {
                DigHeld = Down(DigControls.Dig),
                DigPressed = Down(DigControls.Dig) && !Was(DigControls.Dig),
                DrillHeld = Down(DigControls.Drill),
                GrappleHeld = Down(DigControls.Grapple),
                GrapplePressed = Down(DigControls.Grapple) && !Was(DigControls.Grapple),
                BombHeld = Down(DigControls.Bomb),
                BombPressed = Down(DigControls.Bomb) && !Was(DigControls.Bomb),
                ScanPressed = Down(DigControls.Scan) && !Was(DigControls.Scan),
            };
            foreach (var a in AimedActions)
            {
                t.KeyAimed |= DigControls.KeyAimDown(a, keyboard);
                t.MouseAimed |= DigControls.MouseDown(a, mouse) && !DigControls.MouseDown(a, _previousMouse);
                t.PadAimed |= DigControls.PadDown(pad, a);
            }
            return t;
        }

        private static readonly string[] AimedActions = { DigControls.Dig, DigControls.Drill, DigControls.Grapple, DigControls.Bomb };

        /// <summary>8-way direction from held keys; nothing held = straight ahead.</summary>
        public static Vector2 DirectionFromKeys(float x, float y, int facing)
        {
            var dir = new Vector2(MathF.Sign(x), MathF.Sign(y));
            if (dir == Vector2.Zero) return new Vector2(facing < 0 ? -1f : 1f, 0f);
            dir.Normalize();
            return dir;
        }

        /// <summary>
        /// Every tool on its own action, all usable in the same frame: the drill (held, licensed, fuel) replaces the
        /// pickaxe while it runs; the grapple fires on press, hangs while held and drops on release (then cools down);
        /// bombs throw on press; the scanner pings on press. Unlicensed tools say why instead.
        /// </summary>
        internal static void HandleTools(World world, Entity playerEntity, ref DigWorldComponent digWorld, ref DigPlayerComponent player, ref PositionComponent position, ColliderComponent collider, DigToolInput tools, ref bool terrainChanged)
        {
            Vector2 playerCenter = GetPlayerCenter(position, collider);
            var bounds = DigWorldUtils.GetBounds(position, collider);
            Vector2 aim = player.AimDirection;
            // Digging sideways on foot keeps the floor (at most a one-pixel dip), so the tunnel stays walkable.
            int floorGuard = player.IsGrounded && MathF.Abs(aim.Y) < 0.45f ? bounds.Bottom : int.MaxValue;

            // Grapple.
            bool grappleOk = DigLicenses.Allows(player.Licenses, DigToolType.Grapple);
            if (player.GrappleAttached && (!tools.GrappleHeld || !grappleOk))
                ReleaseGrapple(ref player);
            if (tools.GrapplePressed)
            {
                if (!grappleOk) DigLicenseNotices.Locked(world, DigLicense.Grapple);
                else if (!player.GrappleAttached && player.GrappleCooldown <= 0f)
                {
                    if (DigWorldUtils.TryRaycastSolid(digWorld, playerCenter, aim, player.GrappleRange, out var hit))
                    {
                        player.GrappleAttached = true;
                        player.GrappleAnchor = new Vector2(hit.X + 0.5f, hit.Y + 0.5f);
                        player.GrappleLength = Vector2.Distance(playerCenter, player.GrappleAnchor);
                        Console.WriteLine($"[dig-tool] grapple hooked {player.GrappleLength:0} px up the line (range {player.GrappleRange:0})");
                    }
                    else player.GrappleCooldown = DigToolTuning.GrappleMissCooldown;
                }
            }

            // Drill (held) or pickaxe.
            bool drillOk = DigLicenses.Allows(player.Licenses, DigToolType.Drill);
            if (tools.DrillHeld && !drillOk && !player.InventoryOpen) DigLicenseNotices.Locked(world, DigLicense.Drill);
            bool drilling = tools.DrillHeld && drillOk;
            if (drilling)
            {
                if (player.DrillTimer <= 0f && DigShiftRules.TryBurnFuel(world, ref player, player.DrillInterval)) // shift: fuel gate
                {
                    if (Bite(world, ref digWorld, ref player, playerCenter, aim, player.DrillReach, player.DrillRadius + 2, drill: true, floorGuard))
                        terrainChanged = true;
                    player.DrillTimer = player.DrillInterval;
                }
                player.SwingQueued = false;
            }
            else
            {
                // Hold to keep swinging on the rhythm; a click during the cooldown is remembered.
                if (tools.DigPressed && player.SwingCooldown > 0f) player.SwingQueued = true;
                if ((tools.DigHeld || tools.DigPressed || player.SwingQueued) && player.SwingCooldown <= 0f)
                {
                    if (Bite(world, ref digWorld, ref player, playerCenter, aim, player.PickReach, player.MiningRadius, drill: false, floorGuard))
                        terrainChanged = true;
                    player.SwingCooldown = player.SwingInterval;
                    player.SwingQueued = false;
                    player.DigPulse = 1f;
                }
            }

            // Bomb: press to aim (the arc and blast ring show), let go to throw; a tap throws at once.
            if (tools.BombPressed)
            {
                if (!DigLicenses.Allows(player.Licenses, DigToolType.Bomb)) DigLicenseNotices.Locked(world, DigLicense.Bombs);
                else if (player.Bombs <= 0) DigFeedbackUtils.Announce(world, "NO BOMBS LEFT  -  SHOPS SELL BOMB PACKS");
                else player.BombAiming = true;
            }
            if (player.BombAiming && (!DigLicenses.Allows(player.Licenses, DigToolType.Bomb) || player.Bombs <= 0)) player.BombAiming = false;
            if (player.BombAiming && !tools.BombHeld && player.BombCooldown <= 0f)
            {
                player.BombAiming = false;
                SpawnBomb(world, playerEntity, position, collider, player);
                player.Bombs--;
                player.BombCooldown = DigToolTuning.BombCooldown;
                Console.WriteLine($"[dig-tool] bomb thrown, {player.Bombs} left");
            }

            // Scanner.
            if (tools.ScanPressed)
            {
                if (!DigLicenses.Allows(player.Licenses, DigToolType.Scanner)) DigLicenseNotices.Locked(world, DigLicense.Scanner);
                else DigScanner.TryPing(world, ref player, playerCenter);
            }

            // The tool in hand for the art.
            player.SelectedTool = drilling ? DigToolType.Drill : player.GrappleAttached ? DigToolType.Grapple : DigToolType.Pickaxe;
        }

        /// <summary>Lets go of the rope and starts the grapple cooldown.</summary>
        public static void ReleaseGrapple(ref DigPlayerComponent player)
        {
            if (!player.GrappleAttached) return;
            player.GrappleAttached = false;
            player.GrappleCooldown = Math.Max(player.GrappleCooldown, player.GrappleCooldownTime);
        }

        private static void SpawnBomb(World world, Entity owner, PositionComponent position, ColliderComponent collider, DigPlayerComponent player)
        {
            var bomb = world.CreateEntity();
            Vector2 aim = player.AimDirection.LengthSquared() > 0.0001f ? Vector2.Normalize(player.AimDirection) : new Vector2(player.Facing, 0f);
            Vector2 start = DigBlast.ThrowStart(GetPlayerCenter(position, collider), aim);
            world.AddComponent(bomb, new PositionComponent(start.X, start.Y));
            world.AddComponent(bomb, new ColliderComponent(new Rectangle(0, 0, DigBlast.BombSize, DigBlast.BombSize), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(bomb, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(32, 32, 32), new Vector2(DigBlast.BombSize, DigBlast.BombSize)));
            world.AddComponent(bomb, new DigBombComponent(DigToolTuning.BombFuse, player.BombRadius, owner, DigBlast.ThrowVelocity(aim), player.BombDamage));
        }

        /// <summary>Where a bomb thrown now goes (centre each frame) and where it blows: the aim preview (DigBombRenderSystem).</summary>
        public static Vector2 PredictThrow(in DigWorldComponent map, PositionComponent position, ColliderComponent collider, DigPlayerComponent player, List<Vector2> path)
        {
            Vector2 aim = player.AimDirection.LengthSquared() > 0.0001f ? Vector2.Normalize(player.AimDirection) : new Vector2(player.Facing, 0f);
            return DigBlast.Predict(map, DigBlast.ThrowStart(GetPlayerCenter(position, collider), aim), DigBlast.ThrowVelocity(aim), DigToolTuning.BombFuse, path);
        }

        /// <summary>The hitbox's true centre (pixel edges: a 6 px wide box at x spans x..x+6, centre x+3).</summary>
        private static Vector2 GetPlayerCenter(PositionComponent position, ColliderComponent collider)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            return new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
        }

        private static bool Pressed(KeyboardState current, KeyboardState previous, Keys key)
        {
            return current.IsKeyDown(key) && previous.IsKeyUp(key);
        }

        private static Vector2 GetAimDirection(World world, Vector2 playerCenter, DigPlayerComponent player, MouseState mouse, GamePadState gamePad, Vector2 padMoveStick)
        {
            if (gamePad.IsConnected)
            {
                Vector2 stick = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                if (stick.LengthSquared() >= 0.12f)
                {
                    stick.Normalize();
                    return stick;
                }
                // Trigger held, right stick idle: dig where the left stick points (8-way), else straight ahead.
                if (padMoveStick.LengthSquared() >= 0.12f)
                    return DirectionFromKeys(MathF.Abs(padMoveStick.X) > 0.4f ? padMoveStick.X : 0f, MathF.Abs(padMoveStick.Y) > 0.4f ? padMoveStick.Y : 0f, player.Facing);
                // A pad owns aim (findings: no mouse fallback).
                return player.KeyboardAimTimer > 0f ? player.KeyboardAim : new Vector2(player.Facing, 0f);
            }

            if (player.KeyboardAimTimer > 0f)
                return player.KeyboardAim;

            // The camera's real transform (position, zoom, kick, shake); the mouse is already in the 1280x720 frame
            // (InputDevices undoes the letterbox), and RenderResolution only exists during Draw.
            Vector2 worldMouse = ECS_Base.Mechanics.Camera.Systems.CameraSystem.ScreenToWorld(world, new Vector2(mouse.X, mouse.Y));

            Vector2 delta = worldMouse - playerCenter;
            if (delta.LengthSquared() < 2f)
                return new Vector2(player.Facing * 0.55f, 0.83f);

            delta.Normalize();
            return delta;
        }

        /// <summary>Hard cells: the drill grinds through them slowly (a hardened bit, DRILL BIT rank 2 / DIVE HARD BIT, doubles that); the pickaxe cracks them over a few bites.</summary>
        public static bool IsHard(DigCellType cell) => DigMaterials.IsHard(cell);

        /// <summary>Cells no tool cuts (bombs clear magma).</summary>
        public static bool IsUncuttable(DigCellType cell) => !DigMaterials.IsCuttable(cell) && cell != DigCellType.Empty;

        private static float _spillNoticeCooldown;

        /// <summary>
        /// One tool hit: a resource bar under the bite takes it; else the terrain gets a round bite swept from the
        /// player's centre along the aim (DigDigging: multi-hit progress, clean edges), enemies in it are hurt, and the
        /// feedback fires (break: chunks, ring, stop, kick; crack only: a clink; too hard: sparks).
        /// </summary>
        private static bool Bite(World world, ref DigWorldComponent digWorld, ref DigPlayerComponent player, Vector2 from, Vector2 aimDirection, float reach, int radius, bool drill, int floorGuard)
        {
            if (aimDirection.LengthSquared() < 0.0001f) aimDirection = Vector2.UnitY;
            aimDirection.Normalize();
            Vector2 to = from + aimDirection * reach;
            Vector2 impact = to + aimDirection * (radius * 0.5f);
            player.DigDirection = aimDirection;
            if (MathF.Abs(aimDirection.X) > 0.3f) player.Facing = aimDirection.X < 0f ? -1 : 1;

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                if (!bounds.Contains((int)MathF.Floor(to.X), (int)MathF.Floor(to.Y)) && !bounds.Contains((int)MathF.Floor(impact.X), (int)MathF.Floor(impact.Y)))
                    continue;

                bar.HitPoints -= drill ? 1 : 2;
                bar.HitFlashTimer = 0.14f;
                var barMaterial = bar.Type == DigResourceBarType.Gold ? DigImpactMaterial.BarGold : DigImpactMaterial.BarIron;
                if (bar.HitPoints <= 0)
                {
                    int kept = DigRunRules.CollectGold(ref player, bar.GoldReward);
                    DigRunRules.CollectIron(ref player, bar.IronReward);
                    DigClaritySystem.Popup(world, impact, kept, DigPopupKind.Gold);
                    DigClaritySystem.Popup(world, impact + new Vector2(0f, 8f), bar.IronReward, DigPopupKind.Iron);
                    world.RemoveEntity(entity);
                    DigFeedbackUtils.TriggerMiningImpact(world, impact, aimDirection, barMaterial, 6, 2, drill);
                    DigFeedbackUtils.TriggerOrePop(world, impact, DigFeedbackUtils.MaterialColor(barMaterial), 8);
                    if (kept < bar.GoldReward) SatchelFull(world);
                }
                else
                {
                    world.AddComponent(entity, bar);
                    DigFeedbackUtils.TriggerMiningImpact(world, impact, aimDirection, barMaterial, 3, 0, drill);
                }
                player.DigActiveTimer = 0.2f;
                return true;
            }

            var result = DigDigging.Bite(ref digWorld, from, to, radius, drill, player.DrillCutsStone, floorGuard);
            if (result.Touched) // the drill is loud, the pickaxe quiet (listener worms hunt by sound)
                ECS_Base.Mechanics.Noise.Systems.NoiseEvents.Emit(world, to, drill ? DigReasonsRules.DrillNoise : DigReasonsRules.PickNoise, DigReasonsRules.NoiseLife);
            // Gem mode (DigEconomy): gems:gold pays gem cells as gold (one gold counter, gold "+N"); gems:resource carries them as gems.
            int goldDue = player.GemsAsResource ? Math.Max(0, result.Gold - result.GemGold) : result.Gold;
            int keptGold = DigEconomy.Collect(ref player, result.Gold, result.GemGold, result.GemCells, out int gems);
            DigRunRules.CollectIron(ref player, result.Iron);
            if (keptGold > 0) DigClaritySystem.Popup(world, impact, keptGold, DigPopupKind.Gold);
            if (gems > 0) DigClaritySystem.Popup(world, impact + new Vector2(0f, -8f), gems, DigPopupKind.Gem);
            if (result.Iron > 0) DigClaritySystem.Popup(world, impact + new Vector2(0f, 8f), result.Iron, DigPopupKind.Iron);
            if (keptGold < goldDue) SatchelFull(world);

            int hits = DigCombat.DamageEnemiesInRadius(world, to, radius + 2f, drill ? DigCombat.DrillDamage : DigCombat.PickDamage, aimDirection);
            var material = DigFeedbackUtils.MaterialOf(result.Material);

            if (result.Removed > 0)
                DigFeedbackUtils.TriggerMiningImpact(world, impact, aimDirection, material, result.Removed, result.OreCount, drill);
            else if (result.Cracked > 0)
            {
                if (drill) DigFeedbackUtils.TriggerMiningImpact(world, impact, aimDirection, material, 0, 0, true); // grinding
                else DigFeedbackUtils.TriggerCrackHit(world, impact, aimDirection, material);
            }
            else if (result.Blocked > 0)
                DigFeedbackUtils.EmitSparks(world, impact, aimDirection, drill ? 4 : 7, new Color(255, 236, 190)); // clink: no tool cuts this
            if (result.Gold + result.Iron > 0)
                DigFeedbackUtils.TriggerOrePop(world, impact, result.OreColor.A > 0 ? result.OreColor : DigFeedbackUtils.MaterialColor(result.OreMaterial), result.Gold + result.Iron);

            if (result.Touched || hits > 0) player.DigActiveTimer = drill ? 0.12f : 0.2f;
            return result.Removed > 0 || result.Cracked > 0 || hits > 0;
        }

        private static void SatchelFull(World world)
        {
            if (_spillNoticeCooldown > 0f) return;
            _spillNoticeCooldown = 3f;
            DigFeedbackUtils.Announce(world, "SATCHEL FULL  -  BANK AT A TERMINAL");
        }

        private static void UpdateAimVisual(World world, Entity playerEntity, PositionComponent position, ColliderComponent collider, DigPlayerComponent player)
        {
            Vector2 playerCenter = GetPlayerCenter(position, collider);
            float rotation = MathF.Atan2(player.AimDirection.Y, player.AimDirection.X);
            float reach = MathF.Max(5f, player.MiningReach * 0.65f);
            float anticipationOffset = 0f;
            float anticipationSize = 1f;

            if (player.SelectedTool == DigToolType.Pickaxe && player.SwingCooldown > 0f)
            {
                float progress = 1f - MathHelper.Clamp(player.SwingCooldown / Math.Max(0.01f, player.SwingInterval), 0f, 1f);
                if (progress < 0.35f)
                    anticipationOffset = MathHelper.Lerp(-3.5f, -1f, progress / 0.35f);
                else
                    anticipationOffset = MathHelper.Lerp(-1f, 4.5f, (progress - 0.35f) / 0.65f);
                anticipationSize = 1.2f + (MathF.Sin(progress * MathF.PI) * 0.18f);
            }
            else if (player.SelectedTool == DigToolType.Drill && player.DrillTimer > 0f)
            {
                float pulse = 1f - MathHelper.Clamp(player.DrillTimer / Math.Max(0.01f, player.DrillInterval), 0f, 1f);
                anticipationOffset = 2.5f + (MathF.Sin(pulse * MathF.PI) * 1.5f);
                anticipationSize = 1.15f;
            }

            Vector2 size = player.SelectedTool switch
            {
                DigToolType.Pickaxe => new Vector2(8f, 2f) * anticipationSize,
                DigToolType.Drill => new Vector2(10f, 2f) * anticipationSize,
                DigToolType.Grapple => new Vector2(player.GrappleAttached ? Vector2.Distance(playerCenter, player.GrappleAnchor) : 9f, 1f),
                DigToolType.Bomb => new Vector2(5f, 5f),
                _ => new Vector2(8f, 2f)
            };
            Color color = player.SelectedTool switch
            {
                DigToolType.Pickaxe => new Color(205, 180, 110),
                DigToolType.Drill => new Color(120, 190, 255),
                DigToolType.Grapple => new Color(180, 180, 180),
                DigToolType.Bomb => new Color(255, 120, 60),
                _ => Color.White
            };
            Vector2 center = player.SelectedTool == DigToolType.Grapple && player.GrappleAttached
                ? (playerCenter + player.GrappleAnchor) * 0.5f
                : playerCenter + (player.AimDirection * (reach + anticipationOffset));

            world.AddComponent(playerEntity, new RotatedRectComponent(center, size, rotation, color));
        }
    }
}
