using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.VectorArena.Presentation;
using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.CollapsingFloor.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Systems
{

    public class ArenaVisualSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own GPU objects (masks and the white pixel are shared).</summary>
        public void Dispose() { _spriteBatch?.Dispose(); }

        /// <summary>Extra layer drawn on the arena floor, under trails, shots and ships (WRECKAGE pieces), inside the world batch.</summary>
        public Action<World, SpriteBatch> FloorLayer;
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _trailBrush;
        private readonly Texture2D _triangleMask;
        private readonly Texture2D _diamondMask;
        private readonly Texture2D _octagonMask;
        private readonly Texture2D _circleMask;
        private readonly Texture2D _pentagonMask;
        private readonly Texture2D _hexagonMask;
        private readonly Texture2D _plusMask;
        private readonly Texture2D _roundedSquareMask;
        private readonly Texture2D _cornerMask;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private readonly Rectangle _arena;

        private static readonly System.Collections.Generic.Dictionary<GraphicsDevice, Texture2D[]> _maskCache = new System.Collections.Generic.Dictionary<GraphicsDevice, Texture2D[]>();
        /// <summary>One silhouette mask per ship (ArenaShips outlines; index = ArenaShip), kept across restarts like the glyphs.</summary>
        private static readonly System.Collections.Generic.Dictionary<GraphicsDevice, Texture2D[]> _shipMaskCache = new System.Collections.Generic.Dictionary<GraphicsDevice, Texture2D[]>();
        private readonly Texture2D[] _shipMasks;

        public ArenaVisualSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Rectangle arena)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            // Generated masks are kept across world restarts (rebuilding them cost ~0.6 s every return to the menu).
            if (!_maskCache.TryGetValue(graphicsDevice, out var masks) || masks[0].IsDisposed)
            {
                masks = new[]
                {
                    CreateTrailBrush(graphicsDevice),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Triangle),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Diamond),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Octagon),
                    CreatePremultipliedCircleMask(graphicsDevice),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Pentagon),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Hexagon),
                    CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Plus),
                    CreateRoundedSquareMask(graphicsDevice),
                    CreateCornerMask(graphicsDevice)
                };
                _maskCache[graphicsDevice] = masks;
            }
            _trailBrush = masks[0]; _triangleMask = masks[1]; _diamondMask = masks[2]; _octagonMask = masks[3]; _circleMask = masks[4];
            _pentagonMask = masks[5]; _hexagonMask = masks[6]; _plusMask = masks[7]; _roundedSquareMask = masks[8]; _cornerMask = masks[9];
            if (!_shipMaskCache.TryGetValue(graphicsDevice, out _shipMasks) || _shipMasks[0].IsDisposed)
            {
                _shipMasks = ArenaShips.All.OrderBy(d => (int)d.Ship).Select(d => CreateShipMask(graphicsDevice, d.Outline)).ToArray();
                _shipMaskCache[graphicsDevice] = _shipMasks;
            }
            _cameraSystem = cameraSystem;
            _arena = arena;
        }

        private float _clock;
        /// <summary>The world batch's transform this frame (DrawShip reopens the batch with a stretch on top of it).</summary>
        private Matrix _view = Matrix.Identity;

        public void Update(World world, float deltaTime)
        {
            _clock += deltaTime;
            foreach (var entity in world.Query<ArenaVisualComponent>())
            {
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 target = visual.BaseSize;
                bool isPlayer = world.HasComponent<PlayerComponent>(entity);
                // Ships other than VECTOR are rotated silhouettes: they stretch along the motion (ArenaHullStretch), not by width/height.
                ArenaShip hullShip = isPlayer && world.TryGetComponent<ArenaShipComponent>(entity, out var shipComponent) ? shipComponent.Ship : ArenaShip.Vector;
                bool hullStretch = isPlayer && ArenaHullStretch.UsesHullStretch(hullShip);
                if (isPlayer && world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                {
                    float speed = velocity.Value.Length();
                    float speedDelta = speed - visual.LastMotionSpeed;
                    if (MathF.Abs(speedDelta) > 24f) visual.AccelerationPulse = MathHelper.Clamp(MathF.Abs(speedDelta) / 170f, 0f, .22f);
                    visual.AccelerationPulse = Math.Max(0f, visual.AccelerationPulse - deltaTime * 2.8f);
                    float accelerationPulse = MathHelper.Clamp(speedDelta / 260f + visual.AccelerationPulse, -0.10f, 0.24f);
                    float stretch = ArenaHullStretch.MotionStretch(speed, accelerationPulse);
                    if (hullStretch)
                        ArenaHullStretch.Step(ref visual, hullShip, velocity.Value, stretch, deltaTime);
                    else if (MathF.Abs(velocity.Value.Y) > MathF.Abs(velocity.Value.X))
                        target = new Vector2(visual.BaseSize.X * (1f - stretch * .45f), visual.BaseSize.Y * (1f + stretch));
                    else
                        target = new Vector2(visual.BaseSize.X * (1f + stretch), visual.BaseSize.Y * (1f - stretch * .45f));
                    visual.LastMotionSpeed = speed;
                }
                else if (isPlayer)
                {
                    visual.AccelerationPulse = Math.Max(0f, visual.AccelerationPulse - deltaTime * 2.8f);
                    visual.LastMotionSpeed = 0f;
                    if (hullStretch) ArenaHullStretch.Step(ref visual, hullShip, Vector2.Zero, 0f, deltaTime);
                }
                if (isPlayer && world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                {
                    float progress = 1f - MathHelper.Clamp(hurt.Lifetime / hurt.InitialLifetime, 0f, 1f);
                    float punch = MathF.Sin(progress * MathF.PI);
                    target *= 1f + punch * .24f;
                }
                if (visual.RecoilTimer > 0f)
                {
                    visual.RecoilTimer = Math.Max(0f, visual.RecoilTimer - deltaTime);
                    // A rotated hull's DisplaySize is in its own frame (Y = nose): a small kick back along the nose.
                    target *= hullStretch ? new Vector2(1.08f, .9f) : new Vector2(0.86f, 1.15f);
                }
                if (world.TryGetComponent<ArenaVisualMotionComponent>(entity, out var motion))
                {
                    motion.Phase += deltaTime;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.ConstantSpin))
                        visual.Rotation += motion.SpinRate * deltaTime;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.MovementBank) && world.TryGetComponent<VelocityComponent>(entity, out var moving))
                    {
                        float speed = moving.Value.Length();
                        float bank = speed > 4f ? MathHelper.Clamp(moving.Value.X / speed, -1f, 1f) * motion.BankAngle : 0f;
                        // Smooth bank changes so a collider pushing an enemy against a wall
                        // cannot make its presentation snap or accumulate a bad angle.
                        float smoothedBank = MathHelper.Lerp(motion.AppliedBank, bank, MathHelper.Clamp(deltaTime * 8f, 0f, 1f));
                        visual.Rotation += smoothedBank - motion.AppliedBank;
                        motion.AppliedBank = smoothedBank;
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.FaceTarget) && world.TryGetComponent<SeekTargetComponent>(entity, out var seek))
                    {
                        Entity targetEntity = EntityLookup.Find(world, seek.TargetId);
                        if (targetEntity != null && world.TryGetComponent<PositionComponent>(targetEntity, out var targetPosition) && world.TryGetComponent<PositionComponent>(entity, out var selfPosition))
                        {
                            Vector2 offset = targetPosition.Value - selfPosition.Value;
                            if (offset.LengthSquared() > .001f)
                            {
                                float desired = MathF.Atan2(offset.Y, offset.X) + MathF.PI * .5f;
                                float difference = MathHelper.WrapAngle(desired - visual.Rotation);
                                visual.Rotation += difference * MathHelper.Clamp(deltaTime * 5f, 0f, 1f);
                            }
                        }
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.Wave))
                    {
                        float wave = MathF.Sin(motion.Phase * motion.PulseFrequency) * motion.BankAngle;
                        visual.Rotation += wave - motion.AppliedWave;
                        motion.AppliedWave = wave;
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.Pulse))
                        target *= 1f + MathF.Sin(motion.Phase * motion.PulseFrequency) * motion.PulseAmount;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.ChargeAnticipation) && world.TryGetComponent<LeapAttackComponent>(entity, out var leap) && leap.IsWindingUp)
                    {
                        // A non-uniform ellipse is rotated into the exact locked leap vector,
                        // not merely one of the screen axes.
                        float desired = MathF.Atan2(leap.Direction.Y, leap.Direction.X);
                        visual.Rotation += MathHelper.WrapAngle(desired - visual.Rotation) * MathHelper.Clamp(deltaTime * 13f, 0f, 1f);
                        // A readable anticipation, not a cartoon snap: Charger is a circle, so this needs to stay restrained.
                        target *= new Vector2(1.15f, .88f);
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.KnockbackSpin) && world.TryGetComponent<KnockbackComponent>(entity, out var knockback))
                    {
                        float direction = knockback.Velocity.X < 0f ? -1f : 1f;
                        visual.Rotation += direction * motion.SpinRate * MathHelper.Clamp(knockback.Velocity.Length() / 300f, .25f, 2.2f) * deltaTime;
                    }
                    world.AddComponent(entity, motion);
                }
                if (world.TryGetComponent<TimedRadialFireComponent>(entity, out var radial) && radial.Cooldown > radial.Interval - .10f)
                    target *= 1.15f;
                if (world.TryGetComponent<DamageFlashComponent>(entity, out var impactFlash) && impactFlash.FlashOn)
                    target *= Math.Max(visual.BaseSize.X, visual.BaseSize.Y) >= 48f ? 1.04f : 1.09f;
                if (isPlayer)
                {
                    // Spring response belongs to the controllable player; enemy silhouettes remain crisp and readable.
                    visual.DeformationVelocity += (target - visual.DisplaySize) * (190f * deltaTime) - visual.DeformationVelocity * (15f * deltaTime);
                    visual.DisplaySize += visual.DeformationVelocity * deltaTime;
                }
                else
                {
                    // Pulse, recoil and anticipation ease into their target dimensions.
                    // This also prevents the old one-frame growth that read as an offset jump.
                    visual.DisplaySize = Vector2.Lerp(visual.DisplaySize, target, MathHelper.Clamp(deltaTime * 12f, 0f, 1f));
                    visual.DeformationVelocity = Vector2.Zero;
                }
                world.AddComponent(entity, visual);
            }
        }

        public void Draw(World world)
        {
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>())
            {
                activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds;
                break;
            }

            _view = _cameraSystem.GetViewMatrix(world);
            _spriteBatch.Begin(transformMatrix: _view, samplerState: SamplerState.LinearClamp);
            _spriteBatch.Draw(_pixel, activeArena, new Color(34, 24, 42));
            DrawCollapsingFloor(world);
            FloorLayer?.Invoke(world, _spriteBatch);
            foreach (var entity in world.Query<ArenaTrailComponent>())
            {
                var trail = world.GetComponent<ArenaTrailComponent>(entity);
                DrawTrail(trail);
            }
            foreach (var entity in world.Query<PlayerComponent, ArenaAimComponent, PositionComponent>())
            {
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (!aim.HasAim) continue;
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(14f, 14f);
                Vector2 reticle = center + aim.Direction * 42f;
                DrawSmoothCircle(reticle, 4f, new Color(235, 240, 244, 210));
            }
            DrawFeedback(world);
            DrawAttackWindups(world);
            DrawOffscreenEnemyMarkers(world);
            bool reducedFlashing = ArenaImpactFeedback.ReducedFlashing(world);
            bool shipBroken = ArenaJuice.DeathBeatRunning(world); // the ship is breaking apart before the game over card
            foreach (var entity in world.Query<ArenaVisualComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                if (shipBroken && world.HasComponent<PlayerComponent>(entity)) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                if (world.TryGetComponent<AttackWindupComponent>(entity, out var windup) && windup.IsWindingUp)
                    visual.FillColor = Color.Lerp(visual.FillColor, WindupGlow, .25f + .6f * windup.Progress);
                if (world.TryGetComponent<DamageFlashComponent>(entity, out var flash))
                {
                    // Hit flash strobes white; Reduced Flashing: a steady partial tint for the same duration.
                    // vr3-bossfeel: a body already close to its flash color (the white Chorus core) flashes in a contrast color.
                    Color flashColor = ECS_Base.Mechanics.VectorArena.Data.ArenaHitFeedbackTuning.FlashFor(visual.FillColor, flash.FlashColor);
                    if (reducedFlashing) { if (flash.TimeRemaining > 0f) visual.FillColor = Color.Lerp(visual.FillColor, flashColor, .3f); }
                    else if (flash.FlashOn) visual.FillColor = flashColor;
                }
                if (world.HasComponent<PlayerComponent>(entity) && world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                {
                    float progress = 1f - MathHelper.Clamp(hurt.Lifetime / hurt.InitialLifetime, 0f, 1f);
                    float punch = MathF.Sin(progress * MathF.PI);
                    visual.FillColor = Color.Lerp(visual.FillColor, new Color(245, 58, 72), .6f * punch);
                    visual.DisplaySize *= 1f + punch * .16f;
                }
                if (world.HasComponent<PlayerComponent>(entity) && world.TryGetComponent<InvulnerabilityComponent>(entity, out var invuln))
                    visual.FillColor *= InvulnerableOpacity(world, invuln);
                var pos = world.GetComponent<PositionComponent>(entity).Value + (visual.BaseSize - visual.DisplaySize) * .5f;
                if (world.HasComponent<PlayerComponent>(entity) && world.TryGetComponent<ArenaShipComponent>(entity, out var ship) && ship.Ship != ArenaShip.Vector)
                {
                    DrawShip(world, entity, pos, visual, ship.Ship);
                    continue;
                }
                DrawGlyph(pos, visual);
            }
            DrawHealthBars(world);
            _spriteBatch.End();
            DrawHurtEdge(world);
        }

        /// <summary>
        /// Story COLLAPSE floor: solid sections are a faint grid (the stable core a little brighter), warning sections flash
        /// amber faster as they near the fall (steady with Reduced Flashing) and show a cross, fallen sections are a void.
        /// </summary>
        private void DrawCollapsingFloor(World world)
        {
            float clock = 0f;
            bool any = false;
            foreach (var e in world.Query<CollapsingFloorClockComponent>()) { clock = world.GetComponent<CollapsingFloorClockComponent>(e).Elapsed; any = true; break; }
            if (!any) return;
            bool reduced = ArenaImpactFeedback.ReducedFlashing(world);
            foreach (var e in world.Query<CollapsingFloorTileComponent>())
            {
                var tile = world.GetComponent<CollapsingFloorTileComponent>(e);
                var r = tile.Bounds;
                switch (tile.State)
                {
                    case FloorTileState.Fallen:
                        _spriteBatch.Draw(_pixel, r, new Color(5, 3, 9));
                        DrawRectOutline(new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), new Color(48, 30, 58), 2);
                        break;
                    case FloorTileState.Warning:
                    {
                        float p = tile.WarningProgress(clock);
                        float on = reduced ? .7f : (MathF.Sin(clock * (7f + 18f * p)) > 0f ? 1f : .35f);
                        var amber = new Color(255, 140, 60);
                        _spriteBatch.Draw(_pixel, r, amber * ((.10f + .22f * p) * on));
                        DrawRectOutline(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), amber * (.55f + .45f * on), 3);
                        DrawLine(new Vector2(r.Left + 18, r.Top + 18), new Vector2(r.Right - 18, r.Bottom - 18), amber * (.35f * on), 2f);
                        DrawLine(new Vector2(r.Right - 18, r.Top + 18), new Vector2(r.Left + 18, r.Bottom - 18), amber * (.35f * on), 2f);
                        break;
                    }
                    default:
                        // Held by a rewritten anchor: a faint cyan floor with a firmer outline (it will never fall now).
                        if (tile.Held) _spriteBatch.Draw(_pixel, r, new Color(120, 232, 255) * .05f);
                        DrawRectOutline(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4),
                            tile.Held ? new Color(90, 170, 200) : tile.Falls ? new Color(62, 48, 80) : new Color(96, 120, 160), tile.Held ? 2 : 1);
                        break;
                }
            }
        }

        private void DrawRectOutline(Rectangle r, Color color, int thickness)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
            _spriteBatch.Draw(_pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
        }

        /// <summary>Small health bars over entities that ask for one (Story COURIER).</summary>
        private void DrawHealthBars(World world)
        {
            foreach (var e in world.Query<ArenaHealthBarComponent, StatsComponent, PositionComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(e);
                if (stats.IsDead) continue;
                Vector2 position = world.GetComponent<PositionComponent>(e).Value;
                Vector2 size = world.TryGetComponent<ArenaVisualComponent>(e, out var visual) ? visual.BaseSize : new Vector2(28f);
                float fraction = stats.MaxHealth > 0f ? MathHelper.Clamp(stats.Health / stats.MaxHealth, 0f, 1f) : 0f;
                const int width = 68, height = 7;
                var back = new Rectangle((int)(position.X + size.X / 2f - width / 2f), (int)(position.Y - 16f), width, height);
                _spriteBatch.Draw(_pixel, new Rectangle(back.X - 1, back.Y - 1, back.Width + 2, back.Height + 2), new Color(0, 0, 0, 210));
                Color fill = fraction > .5f ? new Color(110, 230, 245) : fraction > .25f ? new Color(255, 200, 90) : new Color(245, 80, 90);
                _spriteBatch.Draw(_pixel, new Rectangle(back.X, back.Y, (int)(width * fraction), height), fill);
            }
        }

        private static readonly Color WindupGlow = new Color(255, 238, 196);
        private static readonly Color BeamCore = new Color(255, 116, 138);
        private static readonly Color SweeperRim = new Color(196, 202, 222);

        /// <summary>
        /// Sweeper lanes. Warm-up: a thin line that brightens (and, near the end, blinks unless Reduced Flashing is on),
        /// so the lane is readable well before it hurts. Live: a solid glowing beam. Drawn under the actors.
        /// </summary>
        private void DrawLinkedBeams(World world)
        {
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            foreach (var emitter in world.Query<LinkedBeamComponent>())
            {
                if (!LinkedBeamSystem.TryGetEnds(world, emitter, out Vector2 a, out Vector2 b)) continue;
                var beam = world.GetComponent<LinkedBeamComponent>(emitter);
                if (beam.IsLive)
                {
                    DrawLine(a, b, BeamCore * .22f, beam.HalfWidth * 2f + 3f);
                    DrawLine(a, b, BeamCore * .9f, beam.HalfWidth * 2f - 4f);
                    DrawLine(a, b, new Color(255, 236, 240, 235), 1.2f);
                    continue;
                }
                float p = beam.WarmupProgress;
                float alpha = MathHelper.Lerp(.18f, .75f, p);
                if (!steady && p > .6f && (int)(beam.Elapsed * 10f) % 2 == 0) alpha *= .45f;
                DrawLine(a, b, BeamCore * alpha, MathHelper.Lerp(1f, 2f, p));
                // Brackets at both ends close in as the lane arms.
                float bracket = MathHelper.Lerp(30f, 17f, p);
                DrawPolygon(Octagon(a, bracket), BeamCore * alpha, 1.2f);
                DrawPolygon(Octagon(b, bracket), BeamCore * alpha, 1.2f);
            }
            // Sweepers are near-black diamonds; a pale rim keeps them visible on the dark floor.
            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, ArenaVisualComponent>())
            {
                if (world.GetComponent<ArenaEnemyComponent>(entity).Role != ArenaEnemyRole.Sweeper) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float r = visual.DisplaySize.X * .5f + 2.5f;
                DrawPolygon(new[] { center + new Vector2(0f, -r), center + new Vector2(r, 0f), center + new Vector2(0f, r), center + new Vector2(-r, 0f) }, SweeperRim, 1.5f);
            }
        }

        /// <summary>
        /// I-frames: the player pulses at 6 Hz between full and half opacity (clocked by the timer itself, so it freezes with
        /// hitstop and stops exactly when damage can land again). Reduced Flashing: a steady ghost.
        /// </summary>
        private static float InvulnerableOpacity(World world, InvulnerabilityComponent invuln)
        {
            if (HitStop.IsActive(world)) return 1f; // the impact freeze reads as one solid frame
            if (ArenaImpactFeedback.ReducedFlashing(world)) return .5f;
            return (int)(invuln.TimeRemaining * 12f) % 2 == 0 ? 1f : .55f;
        }

        /// <summary>
        /// Ranged-attack telegraph (with the body glow): a small pip on the side facing the target
        /// that swells and brightens while an AttackWindupComponent runs. Kept quiet on purpose.
        /// </summary>
        private void DrawAttackWindups(World world)
        {
            foreach (var entity in world.Query<AttackWindupComponent, PositionComponent>())
            {
                var windup = world.GetComponent<AttackWindupComponent>(entity);
                if (!windup.IsWindingUp) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float p = windup.Progress;
                var color = WindupGlow * MathHelper.Lerp(.35f, .9f, p);
                DrawSmoothCircle(center + windup.AimDirection * 17f, MathHelper.Lerp(1.5f, 3.5f, p), color);
            }
        }

        /// <summary>Red screen edge while the player's hurt feedback runs. Reduced Flashing: a dim, steady edge.</summary>
        private void DrawHurtEdge(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, ArenaHurtFeedbackComponent>())
            {
                var hurt = world.GetComponent<ArenaHurtFeedbackComponent>(entity);
                float life = MathHelper.Clamp(hurt.Lifetime / hurt.InitialLifetime, 0f, 1f);
                bool reduced = ArenaImpactFeedback.ReducedFlashing(world);
                float strength = reduced ? .32f : life;
                var viewport = RenderResolution.VirtualViewport(_graphicsDevice);
                int depth = 34;
                _spriteBatch.Begin(blendState: BlendState.AlphaBlend, transformMatrix: RenderResolution.Matrix);
                for (int band = 0; band < depth; band += 2)
                {
                    float falloff = 1f - band / (float)depth;
                    var color = new Color(235, 40, 58) * (strength * falloff * falloff * .3f);
                    _spriteBatch.Draw(_pixel, new Rectangle(band, band, viewport.X - band * 2, 2), color);
                    _spriteBatch.Draw(_pixel, new Rectangle(band, viewport.Y - band - 2, viewport.X - band * 2, 2), color);
                    _spriteBatch.Draw(_pixel, new Rectangle(band, band + 2, 2, viewport.Y - band * 2 - 4), color);
                    _spriteBatch.Draw(_pixel, new Rectangle(viewport.X - band - 2, band + 2, 2, viewport.Y - band * 2 - 4), color);
                }
                _spriteBatch.End();
                return;
            }
        }

        private void DrawTrail(ArenaTrailComponent trail)
        {
            if (trail.Count < 1) return;
            // Afterimage version: discrete player-shaped shadow frames, sampled from real movement history.
            const float afterimageLife = .62f;
            for (int i = 0; i < trail.Count; i++)
            {
                var frame = trail.GetOldest(i);
                float freshness = MathHelper.Clamp(1f - frame.Age / afterimageLife, 0f, 1f);
                if (freshness <= .03f) continue;
                float size = MathHelper.Lerp(7f, 28f, freshness);
                var bounds = new Rectangle((int)(frame.Position.X - size * .5f), (int)(frame.Position.Y - size * .5f), (int)size, (int)size);
                _spriteBatch.Draw(_roundedSquareMask, new Rectangle(bounds.X + 2, bounds.Y + 3, bounds.Width, bounds.Height), new Color(5, 4, 10, (int)(freshness * 95f)));
                _spriteBatch.Draw(_roundedSquareMask, bounds, new Color(54, 42, 76, (int)(freshness * 72f)));
            }
            return;
            for (int i = 0; i < trail.Count - 1; i++)
            {
                ArenaTrailPoint a = trail.GetOldest(i);
                ArenaTrailPoint b = trail.GetOldest(i + 1);
                float age = (a.Age + b.Age) * 0.5f;
                float life = .18f + trail.Strength * .36f;
                float freshness = MathHelper.Clamp(1f - age / life, 0f, 1f);
                Vector2 direction = b.Position - a.Position;
                if (direction.LengthSquared() < 0.01f) continue;
                direction.Normalize();
                Vector2 perpendicular = new Vector2(-direction.Y, direction.X);
                // The plume leaves the player's exact center, then develops its wave farther back.
                float wind = MathF.Sin(trail.FlowTime * 10f - age * 15f) * MathHelper.Lerp(.3f, 1.4f, trail.Strength) * freshness * (1f - freshness);
                float halfWidth = MathHelper.Lerp(.65f, MathHelper.Lerp(3.5f, 8f, trail.Strength), freshness);
                Vector2 offset = perpendicular * wind;
                Vector2 midpoint = (a.Position + b.Position) * 0.5f + offset;
                float length = Vector2.Distance(a.Position, b.Position) + halfWidth * 2f;
                float rotation = MathF.Atan2(direction.Y, direction.X);
                DrawSoftTrailSegment(midpoint, rotation, length, halfWidth * 2f, new Color(205, 212, 216, (int)(freshness * MathHelper.Lerp(75f, 170f, trail.Strength))));
                if (freshness > 0.32f)
                {
                    DrawSoftTrailSegment(midpoint, rotation, length, halfWidth * 0.72f, new Color(255, 255, 255, (int)(freshness * MathHelper.Lerp(55f, 135f, trail.Strength))));
                }
            }
        }

        private void DrawFeedback(World world)
        {
            // Reduced Flashing dims the bright, short-lived bursts (kill rings, shards, muzzle flashes).
            float burst = ArenaImpactFeedback.ReducedFlashing(world) ? .4f : 1f;
            // Uplink Zones: broadcast rings with live capture progress fill
            foreach (var uplinkEntity in world.Query<UplinkZoneComponent, PositionComponent>())
            {
                if (world.HasComponent<Story.StoryFaintZoneComponent>(uplinkEntity)) continue; // route map: drawn faint by ArenaRouteFxSystem
                var uplink = world.GetComponent<UplinkZoneComponent>(uplinkEntity);
                Vector2 center = world.GetComponent<PositionComponent>(uplinkEntity).Value + new Vector2(15f, 15f);
                Color ringColor = uplink.IsCaptured ? new Color(255, 235, 120, 225) : new Color(116, 232, 244, 185);
                DrawSmoothCircle(center, uplink.Radius, new Color(ringColor.R, ringColor.G, ringColor.B, (byte)(uplink.IsCaptured ? 42 : 22)));
                DrawPolygon(Octagon(center, uplink.Radius), ringColor, uplink.IsCaptured ? 2.5f : 1.8f);
                if (uplink.Progress > 0f)
                {
                    float currentRadius = uplink.Radius * MathHelper.Clamp(uplink.Progress / 100f, 0f, 1f);
                    DrawSmoothCircle(center, currentRadius, new Color(ringColor.R, ringColor.G, ringColor.B, (byte)(uplink.IsCaptured ? 60 : 45)));
                }
            }

            // Hazard Lasers: clean vibrant red beams
            foreach (var laserEntity in world.Query<HazardLaserComponent>())
            {
                var laser = world.GetComponent<HazardLaserComponent>(laserEntity);
                float thickness = Math.Max(2f, laser.Thickness);
                // Rewritten (Act II): the same beam in the player's cyan (it burns enemies now, not you).
                Color post = laser.Rewritten ? new Color(120, 232, 255, 200) : new Color(255, 90, 105, 200);
                Color beam = laser.Rewritten ? new Color(120, 232, 255) : new Color(255, 65, 85);
                Color tell = laser.Rewritten ? new Color(160, 240, 255) : new Color(255, 120, 130);
                // Emitter posts at both ends stay visible so the player knows where a beam will be.
                DrawLine(laser.Start - new Vector2(6, 0), laser.Start + new Vector2(6, 0), post, 3f);
                DrawLine(laser.End - new Vector2(6, 0), laser.End + new Vector2(6, 0), post, 3f);
                if (laser.IsActive)
                {
                    DrawLine(laser.Start, laser.End, new Color(beam.R, beam.G, beam.B, (byte)60), thickness * 3f);
                    DrawLine(laser.Start, laser.End, new Color(beam.R, beam.G, beam.B, (byte)230), thickness);
                }
                else if (laser.IsWarning)
                {
                    // Telegraph: a thin flickering line before the beam turns on.
                    bool flick = (int)(laser.CycleTimer * 16f) % 2 == 0;
                    DrawLine(laser.Start, laser.End, new Color(tell.R, tell.G, tell.B, (byte)(flick ? 150 : 70)), 1.5f);
                }
            }

            // Story checkpoints: a small ring at the respawn point, dim until reached.
            foreach (var checkpointEntity in world.Query<ECS_Base.Mechanics.Checkpoints.Components.CheckpointComponent>())
            {
                var checkpoint = world.GetComponent<ECS_Base.Mechanics.Checkpoints.Components.CheckpointComponent>(checkpointEntity);
                Vector2 center = checkpoint.RespawnPoint + new Vector2(14f, 14f);
                Color ring = checkpoint.Reached ? new Color(117, 240, 160, 200) : new Color(110, 150, 175, 110);
                DrawPolygon(Octagon(center, 18f), ring, checkpoint.Reached ? 2f : 1.2f);
            }

            DrawStoryAct3(world);

            // Exit Beacons: glowing golden extraction portal
            foreach (var exitEntity in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(exitEntity);
                float radius = beacon.Radius > 0f ? beacon.Radius : 65f;
                Vector2 center = world.GetComponent<PositionComponent>(exitEntity).Value + new Vector2(24f, 24f);
                Color portalGold = new Color(255, 215, 90, 230);
                DrawSmoothCircle(center, radius, new Color(255, 215, 90, 35));
                DrawPolygon(Octagon(center, radius), portalGold, 2.5f);
                DrawSmoothCircle(center, radius * 0.45f, new Color(255, 240, 160, 70));
            }

            // The Relay is an authored mission objective, not just another invisible target.
            // Its ring and quiet enemy tethers make the siege readable at a glance.
            foreach (var relay in world.Query<ArenaStoryRelayComponent, PositionComponent>())
            {
                var relayData = world.GetComponent<ArenaStoryRelayComponent>(relay);
                Vector2 relayCenter = world.GetComponent<PositionComponent>(relay).Value + new Vector2(18f);
                float integrity = MathHelper.Clamp(relayData.Integrity / 100f, 0f, 1f);
                Color ringColor = integrity > .5f ? new Color(104, 228, 240, 190) : new Color(255, 158, 98, 200);
                DrawSmoothCircle(relayCenter, 44f, new Color(ringColor.R, ringColor.G, ringColor.B, (byte)34));
                DrawPolygon(Octagon(relayCenter, 44f), ringColor, 2f);
                foreach (var attacker in world.Query<ArenaStoryRelayTargetComponent, PositionComponent, StatsComponent>())
                {
                    if (world.GetComponent<StatsComponent>(attacker).IsDead) continue;
                    Vector2 source = ArenaWorld.GetCenter(world, attacker, world.GetComponent<PositionComponent>(attacker).Value);
                    DrawLine(source, relayCenter, new Color(ringColor.R, ringColor.G, ringColor.B, (byte)45), 1f);
                }
            }
            // Support effects are intentionally rendered from the same relationship components that apply damage modifiers.
            foreach (var provider in world.Query<NearbyAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<NearbyAllyProtectionComponent>(provider);
                Vector2 origin = ArenaWorld.GetCenter(world, provider, world.GetComponent<PositionComponent>(provider).Value);
                Entity target = EntityLookup.Find(world, protection.ProtectedEntityId);
                if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition)) continue;
                Vector2 protectedCenter = ArenaWorld.GetCenter(world, target, targetPosition.Value);
                // Shield bubble sized to the ward, so big and small enemies read as equally covered.
                float bubble = EntityBounds.Radius(world, target) + 9f;
                DrawLine(origin, protectedCenter, new Color(102, 165, 255, 175), 2f);
                DrawSmoothCircle(protectedCenter, bubble, new Color(60, 110, 200, 46));
                DrawPolygon(Octagon(protectedCenter, bubble), new Color(132, 182, 255, 165), 1.5f);
            }
            foreach (var provider in world.Query<AreaAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<AreaAllyProtectionComponent>(provider);
                Vector2 origin = ArenaWorld.GetCenter(world, provider, world.GetComponent<PositionComponent>(provider).Value);
                // Faint premultiplied fill + a clear rim: the field must never hide the enemies inside it.
                var warderGreen = new Color(98, 191, 126);
                DrawSmoothCircle(origin, protection.Radius, warderGreen * .07f);
                DrawPolygon(Octagon(origin, protection.Radius), warderGreen * .55f, 1.5f);
            }
            DrawLinkedBeams(world);
            // Impact stains deliberately render before projectiles and actors, so deaths leave a little color in the arena.
            foreach (var entity in world.Query<ArenaSplatterComponent, PositionComponent>())
            {
                var splatter = world.GetComponent<ArenaSplatterComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                Color fill = new Color((byte)(splatter.Color.R * .82f), (byte)(splatter.Color.G * .82f), (byte)(splatter.Color.B * .82f), (byte)255);
                DrawSmoothCircle(center, splatter.Radius, fill);
                DrawSmoothCircle(center + new Vector2(splatter.Radius * .52f, -splatter.Radius * .26f), splatter.Radius * .52f, fill);
            }
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(projectile.IsPlayerOwned ? 3f : 5f);
                float radius = projectile.IsPlayerOwned ? 3.5f : 5.5f;
                // Larger Shots / empowered rounds / split shards resize the hitbox: draw what actually collides.
                if (projectile.IsPlayerOwned && world.TryGetComponent<ColliderComponent>(entity, out var shotCollider) && shotCollider.Bounds.Width != 6)
                {
                    center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(shotCollider.Bounds.Width * .5f);
                    radius = 3.5f * shotCollider.Bounds.Width / 6f;
                }
                Color fill = projectile.IsPlayerOwned ? new Color(240, 244, 238) : new Color(238, 72, 82);
                // PRISM: shots that went through an ally lens are tinted (the fan reads as refracted light).
                if (projectile.IsPlayerOwned && world.HasComponent<RefractedShotComponent>(entity)) fill = ArenaPrism.ShotTint;
                if (!projectile.IsPlayerOwned && world.TryGetComponent<ArenaShotTintComponent>(entity, out var tint)) fill = tint.Color; // vr2-finale rainbow shots
                // Deliberately drawn as a larger vector disc with an offset ink shadow, not a pixel tile.
                DrawSmoothCircle(center + new Vector2(1.5f, 2f), radius + 1f, new Color(12, 10, 16, 210));
                DrawSmoothCircle(center, radius, fill);
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent, PositionComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                float fade = MathHelper.Clamp(ring.Lifetime / ring.InitialLifetime, 0f, 1f);
                DrawPolygon(Octagon(world.GetComponent<PositionComponent>(entity).Value, ring.Radius), new Color(ring.Color.R, ring.Color.G, ring.Color.B, (byte)(fade * 255f)) * burst, 2.5f);
            }
            foreach (var entity in world.Query<ArenaRayComponent, PositionComponent>())
            {
                var ray = world.GetComponent<ArenaRayComponent>(entity);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(start, start + ray.Direction * ray.Range, new Color(245, 238, 214, 190), 3f);
                DrawLine(start, start + ray.Direction * ray.Range, Color.White, 1f);
            }
            foreach (var entity in world.Query<AreaEffectVisualComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<AreaDamageComponent>(entity, out var area)) continue;
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                float progress = area.HasApplied
                    ? 1f - MathHelper.Clamp(area.VisualRemaining / Math.Max(.001f, area.VisualLifetime), 0f, 1f)
                    : MathHelper.Clamp(1f - area.Delay / .2f, 0f, 1f);
                float eased = MathF.Sin(progress * MathF.PI * .5f);
                float radius = area.HasApplied ? MathHelper.Lerp(24f, area.Radius, eased) : MathHelper.Lerp(9f, 24f, eased);
                float alpha = area.HasApplied ? MathHelper.Lerp(255f, 0f, progress) : 255f;
                Color red = new Color((byte)92, (byte)18, (byte)32, (byte)alpha);
                DrawSmoothCircle(position, radius, red);
            }
            foreach (var entity in world.Query<ArenaBlackHoleComponent, PositionComponent>())
            {
                var hole = world.GetComponent<ArenaBlackHoleComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                float life = MathHelper.Clamp(hole.Remaining / hole.InitialRemaining, 0f, 1f);
                float pulse = 1f + MathF.Sin(hole.Remaining * 9f) * .08f;
                DrawSmoothCircle(center + new Vector2(3f, 4f), 31f * pulse, new Color(9, 6, 16, 240));
                DrawSmoothCircle(center, 27f * pulse, new Color(64, 31, 104, 255));
                DrawSmoothCircle(center, 13f * pulse, new Color(7, 5, 12, 255));
                DrawPolygon(Octagon(center, hole.Radius), new Color((byte)178, (byte)121, (byte)235, (byte)(105f * life)), 2f);
            }
            foreach (var field in world.Query<ArenaFreezeFieldComponent, PositionComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                float life = MathHelper.Clamp(freeze.Remaining / freeze.InitialRemaining, 0f, 1f);
                DrawSmoothCircle(center, freeze.Radius, new Color((byte)84, (byte)184, (byte)235, (byte)(32f * life)));
                DrawPolygon(Octagon(center, freeze.Radius), new Color((byte)160, (byte)234, (byte)255, (byte)(210f * life)), 2f);
                DrawPolygon(Octagon(center, freeze.Radius * .74f), new Color((byte)135, (byte)218, (byte)255, (byte)(125f * life)), 1f);
            }
            foreach (var field in world.Query<ArenaTimeSlowFieldComponent, PositionComponent>())
            {
                var slow = world.GetComponent<ArenaTimeSlowFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                float life = MathHelper.Clamp(slow.Remaining / slow.InitialRemaining, 0f, 1f);
                float wave = 1f + MathF.Sin((1f - life) * 13f) * .035f;
                DrawSmoothCircle(center, slow.Radius * wave, new Color((byte)106, (byte)116, (byte)246, (byte)(20f * life)));
                DrawPolygon(Octagon(center, slow.Radius * wave), new Color((byte)157, (byte)167, (byte)255, (byte)(175f * life)), 2f);
                DrawPolygon(Octagon(center, slow.Radius * .68f), new Color((byte)110, (byte)202, (byte)248, (byte)(105f * life)), 1f);
            }
            foreach (var player in world.Query<PlayerComponent, TimedDamageModifierComponent, PositionComponent>())
            {
                var shield = world.GetComponent<TimedDamageModifierComponent>(player);
                if (shield.Multiplier > 0f) continue;
                Vector2 center = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value);
                float pulse = 1f + MathF.Sin(shield.Remaining * 10f) * .06f;
                DrawSmoothCircle(center, 25f * pulse, new Color((byte)94, (byte)151, (byte)255, (byte)42));
                DrawPolygon(Octagon(center, 27f * pulse), new Color((byte)158, (byte)205, (byte)255, (byte)215), 2f);
            }
            // DEFLECTOR (vr2): one thin broken hexagon per charged shield around the ship; nothing while recharging.
            foreach (var player in world.Query<PlayerComponent, HitShieldRechargeComponent, StatsComponent>())
            {
                int shields = world.GetComponent<StatsComponent>(player).HitShields;
                if (shields <= 0 || !world.TryGetComponent<PositionComponent>(player, out var shieldPosition)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, player, shieldPosition.Value);
                for (int ring = 0; ring < Math.Min(2, shields); ring++)
                {
                    float radius = 24f + ring * 5f;
                    for (int side = 0; side < 6; side++)
                    {
                        float a0 = side * MathF.Tau / 6f + .08f, a1 = (side + 1) * MathF.Tau / 6f - .08f; // gaps at the corners: segmented, not a solid ring
                        DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius,
                            new Color((byte)158, (byte)205, (byte)255, (byte)(ring == 0 ? 200 : 150)), 1.6f);
                    }
                }
            }
            // Spawn markers are drawn on the floor layer by ArenaJuicePresentationSystem (under shots and ships).
            foreach (var entity in world.Query<ArenaSandboxCursorComponent, PositionComponent>())
            {
                // Sandbox SPAWN AT CURSOR: where the next batch lands (the enemy's colour, a ring and a small cross).
                var cursor = world.GetComponent<ArenaSandboxCursorComponent>(entity);
                if (!cursor.Visible) continue;
                Vector2 c = world.GetComponent<PositionComponent>(entity).Value;
                DrawPolygon(Octagon(c, cursor.Radius), cursor.Color * .9f, 1.6f);
                DrawLine(c - new Vector2(6, 0), c + new Vector2(6, 0), cursor.Color, 1.2f);
                DrawLine(c - new Vector2(0, 6), c + new Vector2(0, 6), cursor.Color, 1.2f);
            }
            foreach (var entity in world.Query<ArenaDashTelegraphComponent, PositionComponent>())
            {
                var telegraph = world.GetComponent<ArenaDashTelegraphComponent>(entity);
                float fade = MathHelper.Clamp(telegraph.Lifetime / telegraph.InitialLifetime, 0f, 1f);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(start, start + telegraph.Direction * 420f, new Color((byte)255, (byte)108, (byte)124, (byte)(fade * 190f)), 3.5f);
                DrawLine(start, start + telegraph.Direction * 420f, new Color((byte)255, (byte)232, (byte)214, (byte)(fade * 220f)), 1f);
            }
            foreach (var entity in world.Query<TelegraphedLineHazardComponent, PositionComponent>())
            {
                var beam = world.GetComponent<TelegraphedLineHazardComponent>(entity);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                Color color = beam.IsActive ? new Color(255, 109, 188, 225) : new Color(255, 156, 211, 125);
                DrawLine(start, start + beam.Direction * beam.Range, color, beam.IsActive ? 4f : 1f);
                float capRadius = beam.IsActive ? 2f : .75f;
                DrawSmoothCircle(start, capRadius, color);
                DrawSmoothCircle(start + beam.Direction * beam.Range, capRadius, color);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                float fade = MathHelper.Clamp(shard.Lifetime / shard.InitialLifetime, 0f, 1f);
                Color color = new Color(shard.Color.R, shard.Color.G, shard.Color.B, (byte)(fade * 220f)) * burst;
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(position - shard.Direction * shard.Length * (1f - fade), position + shard.Direction * shard.Length * fade, color, shard.Length >= 10f ? 3.5f : 1.5f);
            }
            // Critical hits: a quick four-point star in the crit colour. Thin, small and gone in under 0.2 s, so it never
            // hides the enemy silhouette; Reduced Flashing dims and shrinks it.
            foreach (var entity in world.Query<ArenaCritSparkComponent, PositionComponent>())
            {
                var spark = world.GetComponent<ArenaCritSparkComponent>(entity);
                float life = MathHelper.Clamp(spark.Lifetime / spark.InitialLifetime, 0f, 1f);
                float pop = MathF.Sin((1f - life) * MathF.PI * .5f); // grows fast, then fades
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                // Reaches past a kill's death fragments (~20 px) so a crit that kills still reads as a crit.
                float reach = (14f + 20f * pop) * (burst < 1f ? .75f : 1f);
                float width = 3.6f * (.55f + .45f * life);
                float alpha = MathF.Sqrt(life) * burst;
                Color gold = ArenaImpactFeedback.CritColor * alpha;
                Color core = Color.White * alpha;
                // Turned a little so the star doesn't line up with the arena's axis-aligned walls.
                float angle = spark.Direction.LengthSquared() > .0001f ? MathF.Atan2(spark.Direction.Y, spark.Direction.X) : 0f;
                Vector2 a = new Vector2(MathF.Cos(angle), MathF.Sin(angle)), b = new Vector2(-a.Y, a.X);
                DrawCritRay(center, a, reach, width, gold);
                DrawCritRay(center, b, reach * .8f, width, gold);
                DrawCritRay(center, a, reach * .45f, width * .45f, core);
                DrawCritRay(center, b, reach * .36f, width * .45f, core);
            }
            // vr3-bossfeel hit cues: a boss hit = three short strokes thrown back along the shot in the boss's color; no
            // damage = a small steel-gray glance star. Both under 0.2 s and thin, never covering the body or the shots.
            foreach (var entity in world.Query<ArenaHitCueComponent, PositionComponent>())
            {
                var cue = world.GetComponent<ArenaHitCueComponent>(entity);
                float life = MathHelper.Clamp(cue.Lifetime / cue.InitialLifetime, 0f, 1f);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                float angle = cue.Direction.LengthSquared() > .0001f ? MathF.Atan2(cue.Direction.Y, cue.Direction.X) : 0f;
                Vector2 back = -new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                float alpha = MathF.Sqrt(life) * burst;
                if (cue.Blocked)
                {
                    float pop = MathF.Sin((1f - life) * MathF.PI * .5f);
                    float reach = 8f + 9f * pop;
                    Vector2 a = new Vector2(MathF.Cos(angle + MathF.PI / 4f), MathF.Sin(angle + MathF.PI / 4f)), b = new Vector2(-a.Y, a.X);
                    DrawCritRay(center, a, reach, 2.4f, cue.Color * alpha);
                    DrawCritRay(center, b, reach, 2.4f, cue.Color * alpha);
                }
                else
                {
                    float length = 6f + 10f * (1f - life);
                    for (int i = -1; i <= 1; i++)
                    {
                        float turn = i * .55f;
                        Vector2 dir = new Vector2(back.X * MathF.Cos(turn) - back.Y * MathF.Sin(turn), back.X * MathF.Sin(turn) + back.Y * MathF.Cos(turn));
                        Vector2 start = center + dir * (3f + 6f * (1f - life));
                        DrawLine(start, start + dir * length, cue.Color * alpha, 2f);
                    }
                }
            }
            foreach (var entity in world.Query<ArenaMuzzleFlashComponent, PositionComponent>())
            {
                var flash = world.GetComponent<ArenaMuzzleFlashComponent>(entity);
                float fade = MathHelper.Clamp(flash.Lifetime / flash.InitialLifetime, 0f, 1f);
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(position - flash.Direction * 3f, position + flash.Direction * (8f + fade * 5f), new Color((byte)255, (byte)255, (byte)255, (byte)(fade * 230f)) * burst, 2f);
            }
        }

        /// <summary>One axis of a four-point star: a thin diamond along <paramref name="axis"/>.</summary>
        private void DrawCritRay(Vector2 center, Vector2 axis, float reach, float halfWidth, Color color)
        {
            if (color.A == 0) return;
            // The smooth (anti-aliased) diamond glyph stretched into a ray; its ink reaches ~0.81 of the half-size.
            float ink = _diamondMask.Width * .5f * .81f;
            _spriteBatch.Draw(_diamondMask, center, null, color, MathF.Atan2(axis.Y, axis.X), new Vector2(_diamondMask.Width * .5f),
                new Vector2(reach / ink, halfWidth / ink), SpriteEffects.None, 0f);
        }

        private void DrawOffscreenEnemyMarkers(World world)
        {
            CameraComponent camera = default;
            bool hasCamera = false;
            foreach (var entity in world.Query<CameraComponent>()) { camera = world.GetComponent<CameraComponent>(entity); hasCamera = true; break; }
            if (!hasCamera) return;
            var view = RenderResolution.VirtualViewport(_graphicsDevice);
            Vector2 visible = new Vector2(view.X, view.Y) / camera.Zoom;
            float left = camera.Position.X, top = camera.Position.Y;
            float right = left + visible.X, bottom = top + visible.Y;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(enemy).IsDead) continue;
                Vector2 target = ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                if (target.X >= left && target.X <= right && target.Y >= top && target.Y <= bottom) continue;
                Vector2 clamped = new Vector2(MathHelper.Clamp(target.X, left + 18f, right - 18f), MathHelper.Clamp(target.Y, top + 18f, bottom - 18f));
                Vector2 direction = target - clamped;
                if (direction.LengthSquared() < .01f) continue;
                direction.Normalize();
                Vector2 side = new Vector2(-direction.Y, direction.X) * 4f;
                Color color = world.TryGetComponent<ArenaBossComponent>(enemy, out _) ? new Color(255, 225, 135) : new Color(220, 228, 235, 180);
                DrawFilledPolygon(new[] { clamped + direction * 8f, clamped - direction * 5f + side, clamped - direction * 5f - side }, color);
            }
        }

        private void DrawSoftTrailSegment(Vector2 position, float rotation, float length, float width, Color color)
        {
            _spriteBatch.Draw(_trailBrush, position, null, color, rotation, new Vector2(16f, 16f), new Vector2(length / 32f, width / 32f), SpriteEffects.None, 0f);
        }

        private static Texture2D CreateTrailBrush(GraphicsDevice graphicsDevice)
        {
            const int size = 32;
            var brush = new Texture2D(graphicsDevice, size, size);
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                float alpha = MathHelper.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                data[y * size + x] = new Color((byte)255, (byte)255, (byte)255, (byte)(alpha * alpha * 255f));
            }
            brush.SetData(data);
            return brush;
        }

        private static Texture2D CreatePremultipliedGlyphMask(GraphicsDevice graphicsDevice, ArenaGlyphType glyph)
        {
            const int size = 128, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = ((x + (sx + .5f) / supersample) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / supersample) / size) * 2f - 1f;
                    var point = new Vector2(px, py);
                    bool inside = glyph switch
                    {
                        ArenaGlyphType.Triangle => IsRoundedTriangle(point),
                        ArenaGlyphType.Diamond => IsRoundedDiamond(point),
                        ArenaGlyphType.Pentagon => IsRoundedRegularPolygon(point, 5, -MathF.PI / 2f),
                        ArenaGlyphType.Hexagon => IsRoundedRegularPolygon(point, 6, MathF.PI / 6f),
                        ArenaGlyphType.Plus => IsRoundedPlus(point),
                        _ => MathF.Max(MathF.Abs(px), MathF.Abs(py)) + .4142f * MathF.Min(MathF.Abs(px), MathF.Abs(py)) <= .82f
                    };
                    if (inside) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                // AlphaBlend is premultiplied: fully transparent texels must have zero RGB too.
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static bool IsRoundedTriangle(Vector2 point)
        {
            Vector2 center = new Vector2(0f, .16f);
            // Base width follows the equilateral-triangle ratio for this 1.22-unit height.
            Vector2[] vertices = { Vector2.Lerp(new Vector2(0f, -.64f), center, .13f), Vector2.Lerp(new Vector2(.705f, .58f), center, .13f), Vector2.Lerp(new Vector2(-.705f, .58f), center, .13f) };
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .105f;
        }

        private static bool IsRoundedDiamond(Vector2 point)
        {
            Vector2[] vertices = { new Vector2(0f, -.69f), new Vector2(.69f, 0f), new Vector2(0f, .69f), new Vector2(-.69f, 0f) };
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .12f;
        }

        private static bool IsRoundedRegularPolygon(Vector2 point, int sides, float startAngle)
        {
            var vertices = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = startAngle + MathF.Tau * i / sides;
                vertices[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * .68f;
            }
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .105f;
        }

        private static bool IsRoundedPlus(Vector2 point)
        {
            // Thick crossbars retain the rectangular Wall silhouette, while rounded corners
            // keep it in the same softened vector language as the other arena glyphs.
            return IsInsideRoundedRectangle(point, .75f, .32f, .13f) ||
                   IsInsideRoundedRectangle(point, .32f, .75f, .13f);
        }

        private static bool IsInsideRoundedRectangle(Vector2 point, float halfWidth, float halfHeight, float radius)
        {
            float dx = Math.Max(MathF.Abs(point.X) - (halfWidth - radius), 0f);
            float dy = Math.Max(MathF.Abs(point.Y) - (halfHeight - radius), 0f);
            return dx * dx + dy * dy <= radius * radius;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = MathHelper.Clamp(Vector2.Dot(point - a, edge) / edge.LengthSquared(), 0f, 1f);
            return Vector2.Distance(point, a + edge * t);
        }

        private static bool IsInsideConvex(Vector2 point, Vector2[] vertices)
        {
            float sign = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 edge = vertices[(i + 1) % vertices.Length] - vertices[i];
                float cross = edge.X * (point.Y - vertices[i].Y) - edge.Y * (point.X - vertices[i].X);
                if (MathF.Abs(cross) < .0001f) continue;
                if (sign == 0f) sign = MathF.Sign(cross); else if (MathF.Sign(cross) != sign) return false;
            }
            return true;
        }

        private static float DistanceToPolygon(Vector2 point, Vector2[] vertices)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 a = vertices[i], b = vertices[(i + 1) % vertices.Length], edge = b - a;
                float t = MathHelper.Clamp(Vector2.Dot(point - a, edge) / edge.LengthSquared(), 0f, 1f);
                nearest = Math.Min(nearest, Vector2.Distance(point, a + edge * t));
            }
            return nearest;
        }

        private static Texture2D CreateRoundedSquareMask(GraphicsDevice graphicsDevice)
        {
            const int size = 128, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            const float corner = 0.12f;
            const float straight = 1.0f - corner;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = MathF.Abs(((x + (sx + .5f) / supersample) / size) * 2f - 1f);
                    float py = MathF.Abs(((y + (sy + .5f) / supersample) / size) * 2f - 1f);
                    float dx = Math.Max(px - straight, 0f), dy = Math.Max(py - straight, 0f);
                    if (dx * dx + dy * dy <= corner * corner) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static Texture2D CreateCornerMask(GraphicsDevice graphicsDevice)
        {
            const int size = 64, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float fx = x + (sx + .5f) / supersample;
                    float fy = y + (sy + .5f) / supersample;
                    float dx = size - fx;
                    float dy = size - fy;
                    if (dx * dx + dy * dy <= size * size) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private void DrawRoundedRectPieces(int x, int y, int w, int h, int r, Color color)
        {
            if (w <= 0 || h <= 0) return;
            if (r <= 0 || w < 2 * r || h < 2 * r)
            {
                _spriteBatch.Draw(_pixel, new Rectangle(x, y, w, h), color);
                return;
            }

            // 4 Corner Arcs
            _spriteBatch.Draw(_cornerMask, new Rectangle(x, y, r, r), null, color, 0f, Vector2.Zero, SpriteEffects.None, 0f);
            _spriteBatch.Draw(_cornerMask, new Rectangle(x + w - r, y, r, r), null, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally, 0f);
            _spriteBatch.Draw(_cornerMask, new Rectangle(x, y + h - r, r, r), null, color, 0f, Vector2.Zero, SpriteEffects.FlipVertically, 0f);
            _spriteBatch.Draw(_cornerMask, new Rectangle(x + w - r, y + h - r, r, r), null, color, 0f, Vector2.Zero, SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically, 0f);

            // 3 Flat Fill Sections
            _spriteBatch.Draw(_pixel, new Rectangle(x, y + r, w, h - 2 * r), color);
            _spriteBatch.Draw(_pixel, new Rectangle(x + r, y, w - 2 * r, r), color);
            _spriteBatch.Draw(_pixel, new Rectangle(x + r, y + h - r, w - 2 * r, r), color);
        }

        private void DrawRoundedRectangle(Vector2 position, float width, float height, Color fillColor)
        {
            int x = (int)MathF.Round(position.X);
            int y = (int)MathF.Round(position.Y);
            int w = Math.Max(1, (int)MathF.Round(width));
            int h = Math.Max(1, (int)MathF.Round(height));
            int r = (int)MathHelper.Clamp(MathF.Min(w, h) * 0.14f, 2f, 8f);

            // Ink shadow
            DrawRoundedRectPieces(x + 2, y + 3, w, h, r, new Color(10, 8, 14, 210));
            // Main fill
            DrawRoundedRectPieces(x, y, w, h, r, fillColor);
        }

        private static Texture2D CreatePremultipliedCircleMask(GraphicsDevice graphicsDevice)
        {
            // Warder fields are much larger than bullets, so use a denser mask than the
            // original 128px version to keep their expanded edge genuinely smooth.
            const int size = 256, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = ((x + (sx + .5f) / supersample) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / supersample) / size) * 2f - 1f;
                    if (px * px + py * py <= .82f * .82f) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private void DrawSmoothCircle(Vector2 center, float radius, Color color)
        {
            int diameter = Math.Max(1, (int)MathF.Ceiling(radius * 2f));
            _spriteBatch.Draw(_circleMask, new Rectangle((int)(center.X - radius), (int)(center.Y - radius), diameter, diameter), color);
        }

        private void DrawGlyph(Vector2 position, ArenaVisualComponent visual)
        {
            float width = Math.Max(1, visual.DisplaySize.X);
            float height = Math.Max(1, visual.DisplaySize.Y);
            Vector2 center = position + new Vector2(width, height) * .5f;
            if (visual.Glyph == ArenaGlyphType.Square)
            {
                if (MathF.Abs(visual.Rotation) < 0.001f)
                {
                    DrawRoundedRectangle(position, width, height, visual.FillColor);
                    return;
                }
                DrawRotatedGlyph(_roundedSquareMask, center + new Vector2(2f, 3f), width, height, visual.Rotation, new Color(10, 8, 14, 210));
                DrawRotatedGlyph(_roundedSquareMask, center, width, height, visual.Rotation, visual.FillColor);
                return;
            }

            Texture2D mask = visual.Glyph switch
            {
                ArenaGlyphType.Triangle => _triangleMask,
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => _diamondMask,
                ArenaGlyphType.Circle => _circleMask,
                ArenaGlyphType.Pentagon => _pentagonMask,
                ArenaGlyphType.Hexagon => _hexagonMask,
                ArenaGlyphType.Plus => _plusMask,
                _ => _octagonMask
            };
            float glyphScale = visual.Glyph == ArenaGlyphType.Triangle ? 1.25f : 1f;
            float drawWidth = width * glyphScale, drawHeight = height * glyphScale;
            DrawRotatedGlyph(mask, center + new Vector2(2f, 3f), drawWidth, drawHeight, visual.Rotation, new Color(10, 8, 14, 210));
            DrawRotatedGlyph(mask, center, drawWidth, drawHeight, visual.Rotation, visual.FillColor);
            return;

            Vector2 legacyCenter = position + new Vector2(width, height) * 0.5f;
            Vector2[] points = visual.Glyph switch
            {
                ArenaGlyphType.Triangle => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.65f), legacyCenter + new Vector2(width * 0.6f, height * 0.5f), legacyCenter + new Vector2(-width * 0.6f, height * 0.5f)
                },
                ArenaGlyphType.Diamond => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.65f), legacyCenter + new Vector2(width * 0.65f, 0), legacyCenter + new Vector2(0, height * 0.65f), legacyCenter + new Vector2(-width * 0.65f, 0)
                },
                ArenaGlyphType.Octagon => Octagon(legacyCenter, Math.Max(width, height) * 0.62f),
                _ => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.5f), legacyCenter + new Vector2(width * 0.5f, 0), legacyCenter + new Vector2(0, height * 0.5f), legacyCenter + new Vector2(-width * 0.5f, 0)
                }
            };
            // Ink shadow gives the shapes separation without the chunky nested outline that made small triangles look pixelated.
            Vector2[] shadow = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) shadow[i] = points[i] + new Vector2(2f, 3f);
            DrawFilledPolygon(shadow, new Color(10, 8, 14, 210));
            DrawFilledPolygon(ScalePoints(points, legacyCenter, 0.90f), visual.FillColor);
            if (visual.Glyph == ArenaGlyphType.Octagon)
                _spriteBatch.Draw(_pixel, new Rectangle((int)legacyCenter.X - 2, (int)legacyCenter.Y - 2, 4, 4), visual.FillColor);
        }

        /// <summary>
        /// A ship other than VECTOR: its silhouette (same ink shadow and fill as every glyph), nose toward the aim, sized
        /// like the hull (the motion stretch still applies through DisplaySize).
        /// </summary>
        private void DrawShip(World world, Entity player, Vector2 position, ArenaVisualComponent visual, ArenaShip ship)
        {
            int index = (int)ship;
            if (index < 0 || index >= _shipMasks.Length) { DrawGlyph(position, visual); return; }
            Vector2 center = position + visual.DisplaySize * .5f;
            float scale = ArenaShipTuning.DrawSize / Math.Max(1f, visual.BaseSize.X);
            float width = visual.DisplaySize.X * scale, height = visual.DisplaySize.Y * scale;
            Vector2 aim = world.TryGetComponent<ArenaAimComponent>(player, out var aimComponent) && aimComponent.HasAim ? aimComponent.Direction : -Vector2.UnitY;
            float rotation = MathF.Atan2(aim.Y, aim.X) + MathF.PI / 2f;
            // Motion stretch along the travel direction, area kept (SquashStretch): a sprite can only scale on its own
            // axes, so the batch is reopened for this one ship with the stretch about its centre on top of the view.
            bool stretched = ArenaHullStretch.IsVisible(visual);
            if (stretched)
            {
                _spriteBatch.End();
                _spriteBatch.Begin(transformMatrix: SquashStretch.TransformAbout(center, visual.HullStretchAngle, visual.HullStretch) * _view, samplerState: SamplerState.LinearClamp);
            }
            DrawRotatedGlyph(_shipMasks[index], center + new Vector2(2f, 3f), width, height, rotation, new Color(10, 8, 14, 210));
            DrawRotatedGlyph(_shipMasks[index], center, width, height, rotation, visual.FillColor);
            if (stretched)
            {
                _spriteBatch.End();
                _spriteBatch.Begin(transformMatrix: _view, samplerState: SamplerState.LinearClamp);
            }
        }

        /// <summary>A ship silhouette mask from its outline ([-1, 1], any polygon), edges slightly rounded like the glyphs.</summary>
        private static Texture2D CreateShipMask(GraphicsDevice graphicsDevice, Vector2[] outline)
        {
            const int size = 128, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    var point = new Vector2(((x + (sx + .5f) / supersample) / size) * 2f - 1f, ((y + (sy + .5f) / supersample) / size) * 2f - 1f);
                    // Inset a little, then round back out: soft corners, the same weight as the other glyphs.
                    if (outline.Length > 2 && (InsidePolygon(point, outline, .94f) || DistanceToPolygon(point, Scaled(outline, .94f)) <= .05f)) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static Vector2[] Scaled(Vector2[] points, float scale) => points.Select(p => p * scale).ToArray();

        /// <summary>Even-odd point-in-polygon (works for the concave ship outlines).</summary>
        private static bool InsidePolygon(Vector2 point, Vector2[] outline, float scale)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[i] * scale, b = outline[j] * scale;
                if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        private void DrawRotatedGlyph(Texture2D texture, Vector2 center, float width, float height, float rotation, Color color)
        {
            _spriteBatch.Draw(texture, center, null, color, rotation,
                new Vector2(texture.Width * .5f, texture.Height * .5f),
                new Vector2(width / texture.Width, height / texture.Height), SpriteEffects.None, 0f);
        }

        private static Vector2[] ScalePoints(Vector2[] points, Vector2 center, float scale)
        {
            var scaled = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                scaled[i] = center + (points[i] - center) * scale;
            return scaled;
        }

        /// <summary>
        /// Act III markers: route waypoints (FALSE SIGNAL; the lure flickers in the false voice's colour) and the closing
        /// throne room (THE THRONE): the outside is dimmed, the live edge glows, the next edge flickers while it is telegraphed.
        /// </summary>
        private void DrawStoryAct3(World world)
        {
            foreach (var entity in world.Query<StoryWaypointComponent, PositionComponent>())
            {
                var waypoint = world.GetComponent<StoryWaypointComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                Color color = waypoint.Color;
                if (!waypoint.Genuine && (int)(_clock * 7f) % 5 == 0) color = Color.Lerp(color, new Color(236, 92, 214), .55f);
                float alpha = waypoint.Reached ? .3f : .85f;
                float bob = MathF.Sin(_clock * 3f) * 6f;
                DrawPolygon(Octagon(center, 26f), color * alpha, 2f);
                // A chevron pointing up the corridor.
                Vector2 tip = center + new Vector2(0f, -46f + bob);
                DrawLine(tip, tip + new Vector2(-16f, 16f), color * alpha, 3f);
                DrawLine(tip, tip + new Vector2(16f, 16f), color * alpha, 3f);
                if (!waypoint.Reached) DrawSmoothCircle(center, 10f, new Color(color.R, color.G, color.B, (byte)70));
            }

            foreach (var entity in world.Query<ShrinkingBoundsComponent>())
            {
                var bounds = world.GetComponent<ShrinkingBoundsComponent>(entity);
                Rectangle area = bounds.Current;
                var shade = new Color(6, 4, 10, 170);
                const int far = 4000;
                _spriteBatch.Draw(_pixel, new Rectangle(area.Left - far, area.Top - far, far * 2 + area.Width, far), shade);
                _spriteBatch.Draw(_pixel, new Rectangle(area.Left - far, area.Bottom, far * 2 + area.Width, far), shade);
                _spriteBatch.Draw(_pixel, new Rectangle(area.Left - far, area.Top, far, area.Height), shade);
                _spriteBatch.Draw(_pixel, new Rectangle(area.Right, area.Top, far, area.Height), shade);
                var gold = new Color(244, 196, 82);
                DrawRectOutline(area, bounds.State == ShrinkingBoundsState.Closing ? new Color(255, 120, 96) : gold, 3f);
                if (bounds.State == ShrinkingBoundsState.Warning)
                {
                    bool flick = (int)(_clock * 10f) % 2 == 0;
                    var warn = new Color(255, 96, 96, flick ? 200 : 90);
                    DrawRectOutline(bounds.Next, warn, 2f);
                    // Hatch the strip that is about to close.
                    var band = new Color(255, 80, 80, (int)(28 + 30 * bounds.StateProgress));
                    _spriteBatch.Draw(_pixel, new Rectangle(area.Left, area.Top, area.Width, Math.Max(0, bounds.Next.Top - area.Top)), band);
                    _spriteBatch.Draw(_pixel, new Rectangle(area.Left, bounds.Next.Bottom, area.Width, Math.Max(0, area.Bottom - bounds.Next.Bottom)), band);
                    _spriteBatch.Draw(_pixel, new Rectangle(area.Left, bounds.Next.Top, Math.Max(0, bounds.Next.Left - area.Left), bounds.Next.Height), band);
                    _spriteBatch.Draw(_pixel, new Rectangle(bounds.Next.Right, bounds.Next.Top, Math.Max(0, area.Right - bounds.Next.Right), bounds.Next.Height), band);
                }
            }
        }

        private void DrawRectOutline(Rectangle r, Color color, float thickness)
        {
            DrawLine(new Vector2(r.Left, r.Top), new Vector2(r.Right, r.Top), color, thickness);
            DrawLine(new Vector2(r.Left, r.Bottom), new Vector2(r.Right, r.Bottom), color, thickness);
            DrawLine(new Vector2(r.Left, r.Top), new Vector2(r.Left, r.Bottom), color, thickness);
            DrawLine(new Vector2(r.Right, r.Top), new Vector2(r.Right, r.Bottom), color, thickness);
        }

        private static Vector2[] Octagon(Vector2 center, float radius)
        {
            var points = new Vector2[8];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = MathF.PI / 8f + i * MathF.Tau / 8f;
                points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        private void DrawPolygon(Vector2[] points, Color color, float thickness)
        {
            for (int i = 0; i < points.Length; i++)
                DrawLine(points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private void DrawFilledPolygon(Vector2[] points, Color color)
        {
            float minY = points[0].Y;
            float maxY = points[0].Y;
            for (int i = 1; i < points.Length; i++)
            {
                minY = Math.Min(minY, points[i].Y);
                maxY = Math.Max(maxY, points[i].Y);
            }
            for (int y = (int)MathF.Ceiling(minY); y <= (int)MathF.Floor(maxY); y++)
            {
                var intersections = new List<float>();
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[(i + 1) % points.Length];
                    if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                        intersections.Add(a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                }
                intersections.Sort();
                for (int i = 0; i + 1 < intersections.Count; i += 2)
                {
                    int left = (int)MathF.Ceiling(intersections[i]);
                    int right = (int)MathF.Floor(intersections[i + 1]);
                    if (right >= left)
                        _spriteBatch.Draw(_pixel, new Rectangle(left, y, right - left + 1, 1), color);
                }
            }
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            // Centred on the segment (origin y .5): thick lines like the Sweeper beam grow evenly to both sides.
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }

    /// <summary>Dedicated full-screen state treatment for menu, upgrade, and results screens.
    /// It is drawn after the arena but before the shared UI panels, so these screens never read
    /// as text laid on top of live gameplay.</summary>
}
