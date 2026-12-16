using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class Pikmin3DRenderSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _effect?.Dispose();
            _spriteBatch?.Dispose();
        }

        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;
        private readonly SpriteBatch _spriteBatch;
        private readonly SpriteFont _font;

        public Pikmin3DRenderSystem(GraphicsDevice graphicsDevice, SpriteFont font)
        {
            _graphicsDevice = graphicsDevice;
            _effect = new BasicEffect(graphicsDevice)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _font = font;
        }

        public void Draw(World world)
        {
            var cameraEntity = world.Query<Camera3DComponent>().FirstOrDefault();
            if (cameraEntity == null) return;

            var camera = world.GetComponent<Camera3DComponent>(cameraEntity);
            if (!camera.IsActive) return;

            Matrix view = Matrix.CreateLookAt(camera.Position, camera.Target, Vector3.Up);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, _graphicsDevice.Viewport.AspectRatio, camera.NearPlane, camera.FarPlane);

            _effect.View = view;
            _effect.Projection = projection;

            // 1. RENDER 3D GROUND SHADOW DISCS & HAZARD ZONES
            RenderHazardZones(world);
            RenderGroundShadows(world);

            // 2. (28) RENDER INDIVIDUAL ONION PODS (RED, BLUE, YELLOW, WINGED & MAIN SHIP)
            RenderOnionPods(world);

            // 3. (23-29) RENDER PUZZLE OBJECTS (SEESAW, AIR VENTS, CIRCUITS, BURIED MOUNDS, CANDYPOP FLOWERS)
            RenderPuzzleObjects(world);

            // 4. RENDER FLOWER MINION HEAD BADGES
            RenderFlowerBadges(world);

            // 5. RENDER STOMP IMPACT SHADOW RINGS
            foreach (var creatureEntity in world.Query<HostileCreatureComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(creatureEntity);
                if (creature.IsStomper && (creature.State == CreatureState.Jumping || creature.State == CreatureState.Stomping))
                {
                    Draw3DRing(creature.StompTargetPos, 3.5f, new Color(255, 60, 40, 220));
                }
            }

            // 6. RENDER THROW TRAJECTORY PARABOLIC ARC
            RenderThrowTrajectory(world);

            // 7. (12) RENDER WHISTLE RINGS & WHISTLE PRE-RANGE BOUNDARY PREVIEW RING
            RenderWhistleRings(world);

            // 8. (11) RENDER 3D AIM RETICLE & LOCK-ON TARGET SILHOUETTE RING
            RenderReticleAndLockOn(world);

            // 9. RENDER 2D SCREEN SPACE OVERLAYS, HUD & DELIVERY BANNERS
            if (_spriteBatch != null && _font != null)
            {
                Render2DOverlays(world, view, projection);
            }
        }

        private void RenderOnionPods(World world)
        {
            foreach (var podEntity in world.Query<IndividualOnionPodComponent, Transform3DComponent>())
            {
                var pod = world.GetComponent<IndividualOnionPodComponent>(podEntity);
                var trans = world.GetComponent<Transform3DComponent>(podEntity);

                Color podColor = pod.IsMainShip ? Color.Gold : MinionComponent.GetColor(pod.Type);
                Draw3DRing(trans.Position, 2.5f, podColor);
                Draw3DRing(trans.Position + new Vector3(0f, 1.5f, 0f), 1.8f, podColor);
            }
        }

        private void RenderPuzzleObjects(World world)
        {
            // Air Vents
            foreach (var ventEnt in world.Query<AirUpdraftVentComponent, Transform3DComponent>())
            {
                var ventTrans = world.GetComponent<Transform3DComponent>(ventEnt);
                Draw3DRing(ventTrans.Position, 1.8f, Color.Cyan);
                Draw3DRing(ventTrans.Position + new Vector3(0f, 1.0f, 0f), 1.2f, Color.Cyan);
            }

            // Seesaw Scales
            foreach (var seesawEnt in world.Query<CounterweightSeesawComponent, Transform3DComponent>())
            {
                var seesaw = world.GetComponent<CounterweightSeesawComponent>(seesawEnt);
                var sTrans = world.GetComponent<Transform3DComponent>(seesawEnt);

                Vector3 leftPos = sTrans.Position + new Vector3(-2.2f, seesaw.LeftHeight, 0f);
                Vector3 rightPos = sTrans.Position + new Vector3(2.2f, seesaw.RightHeight, 0f);

                Draw3DRing(leftPos, 1.6f, Color.Khaki);
                Draw3DRing(rightPos, 1.6f, Color.Khaki);
            }

            // Electric Circuits
            foreach (var circuitEnt in world.Query<ElectricCircuitComponent, Transform3DComponent>())
            {
                var circuit = world.GetComponent<ElectricCircuitComponent>(circuitEnt);
                var cTrans = world.GetComponent<Transform3DComponent>(circuitEnt);
                Color wireColor = circuit.IsPowered ? Color.Yellow : Color.Gray;
                Draw3DRing(cTrans.Position, 3.2f, wireColor);
            }

            // Buried Dirt Mounds
            foreach (var moundEnt in world.Query<BuriedMoundComponent, Transform3DComponent>())
            {
                var mound = world.GetComponent<BuriedMoundComponent>(moundEnt);
                var mTrans = world.GetComponent<Transform3DComponent>(moundEnt);
                if (!mound.IsFullyDug)
                {
                    Draw3DRing(mTrans.Position, 2.2f, Color.SaddleBrown);
                }
            }

            // Candypop Transmutation Flowers
            foreach (var flowerEnt in world.Query<CandypopFlowerComponent, Transform3DComponent>())
            {
                var flower = world.GetComponent<CandypopFlowerComponent>(flowerEnt);
                var fTrans = world.GetComponent<Transform3DComponent>(flowerEnt);
                Color fCol = MinionComponent.GetColor(flower.TargetType);
                Draw3DRing(fTrans.Position, 1.8f, fCol);
            }
        }

        private void RenderFlowerBadges(World world)
        {
            foreach (var entity in world.Query<MinionComponent, Transform3DComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (minion.Growth == MinionGrowth.Flower)
                {
                    Vector3 headPos = trans.Position + new Vector3(0f, 0.35f, 0f);
                    Draw3DRing(headPos, 0.3f, Color.White);
                    Draw3DRing(headPos + new Vector3(0f, 0.1f, 0f), 0.15f, Color.Gold);
                }
            }
        }

        private void RenderHazardZones(World world)
        {
            foreach (var entity in world.Query<HazardZoneComponent>())
            {
                var hazard = world.GetComponent<HazardZoneComponent>(entity);
                Color zoneColor = hazard.Type == HazardType.Fire ? new Color((byte)255, (byte)80, (byte)40, (byte)180) : new Color((byte)40, (byte)160, (byte)255, (byte)180);
                Draw3DRing(hazard.Center, hazard.Radius, zoneColor);
            }
        }

        private void RenderGroundShadows(World world)
        {
            foreach (var entity in world.Query<Transform3DComponent, Primitive3DComponent>())
            {
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var primitive = world.GetComponent<Primitive3DComponent>(entity);

                float shadowRadius = MathF.Max(primitive.Size.X, primitive.Size.Z) * 0.5f;
                Vector3 shadowPos = new Vector3(transform.Position.X, 0.02f, transform.Position.Z);
                Draw3DRing(shadowPos, shadowRadius, new Color((byte)0, (byte)0, (byte)0, (byte)120));
            }
        }

        private void RenderThrowTrajectory(World world)
        {
            var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();
            if (leaderEntity == null) return;

            var leader = world.GetComponent<SquadLeaderComponent>(leaderEntity);
            var leaderTrans = world.GetComponent<Transform3DComponent>(leaderEntity);

            Vector3 startPos = leaderTrans.Position + new Vector3(0f, 0.8f, 0f);
            Vector3 endPos = leader.AimTargetPosition;

            float arcPeakHeight = leader.SelectedType switch
            {
                MinionType.Yellow => 4.5f,
                MinionType.Winged => 3.4f,
                _ => 2.6f
            };

            Color arcColor = MinionComponent.GetColor(leader.SelectedType);

            int steps = 18;
            var arcPoints = new VertexPositionColor[steps + 1];

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.Y += MathF.Sin(t * MathF.PI) * arcPeakHeight;
                arcPoints[i] = new VertexPositionColor(pos, arcColor);
            }

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _effect.World = Matrix.Identity;
            _effect.DiffuseColor = Vector3.One;

            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _graphicsDevice.DrawUserPrimitives(PrimitiveType.LineStrip, arcPoints, 0, steps);
            }
        }

        private void RenderWhistleRings(World world)
        {
            var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();
            if (leaderEntity != null)
            {
                var lTrans = world.GetComponent<Transform3DComponent>(leaderEntity);
                // (12) Whistle Max Pre-Range Boundary Preview Ring around player
                Draw3DRing(lTrans.Position, 7.5f, new Color(255, 255, 120, 60));
            }

            foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                if (whistle.IsBlowing && whistle.CurrentRadius > 0.1f)
                {
                    Draw3DRing(whistle.CurrentPosition, whistle.CurrentRadius, new Color(255, 230, 80));
                    Draw3DRing(whistle.CurrentPosition + new Vector3(0f, 1.2f, 0f), whistle.CurrentRadius * 0.85f, new Color(255, 230, 80));
                    Draw3DRing(whistle.CurrentPosition + new Vector3(0f, 2.4f, 0f), whistle.CurrentRadius * 0.7f, new Color(255, 230, 80));
                }
            }
        }

        private void RenderReticleAndLockOn(World world)
        {
            foreach (var reticleEntity in world.Query<AimReticle3DComponent>())
            {
                var reticle = world.GetComponent<AimReticle3DComponent>(reticleEntity);
                if (reticle.IsActive)
                {
                    Draw3DRing(reticle.Position, 0.75f, new Color(100, 220, 255));
                }
            }

            foreach (var leaderEntity in world.Query<SquadLeaderComponent>())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(leaderEntity);
                if (leader.LockedTargetEntityId != -1)
                {
                    var lockEnt = world.GetEntities().FirstOrDefault(e => e.Id == leader.LockedTargetEntityId);
                    if (lockEnt != null && world.TryGetComponent<Transform3DComponent>(lockEnt, out var lockTrans))
                    {
                        // (11) Lock-On Silhouette / Target Highlight Ring
                        Draw3DRing(lockTrans.Position + new Vector3(0f, 0.1f, 0f), 1.8f, Color.Gold);
                        Draw3DRing(lockTrans.Position + new Vector3(0f, 1.8f, 0f), 1.5f, Color.Gold);
                        Draw3DRing(lockTrans.Position + new Vector3(0f, 3.2f, 0f), 1.2f, Color.Gold);
                    }
                }
            }
        }

        private void Draw3DRing(Vector3 center, float radius, Color color)
        {
            int segments = 24;
            var vertices = new VertexPositionColor[segments + 1];

            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * MathHelper.TwoPi;
                Vector3 pos = center + new Vector3(MathF.Cos(angle) * radius, 0.04f, MathF.Sin(angle) * radius);
                vertices[i] = new VertexPositionColor(pos, color);
            }

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _effect.World = Matrix.Identity;
            _effect.DiffuseColor = Vector3.One;

            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _graphicsDevice.DrawUserPrimitives(PrimitiveType.LineStrip, vertices, 0, segments);
            }
        }

        private void Render2DOverlays(World world, Matrix view, Matrix projection)
        {
            Viewport viewport = _graphicsDevice.Viewport;
            _spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            var playerEntity = world.Query<PlayerComponent, Transform3DComponent>().FirstOrDefault();
            Vector3 pPos = playerEntity != null ? world.GetComponent<Transform3DComponent>(playerEntity).Position : Vector3.Zero;

            // (13) CLEAN DIEGETIC INTERACT PROMPTS (Only visible when within range < 3.5m!)
            foreach (var entity in world.Query<TestGuideSignComponent, Transform3DComponent>())
            {
                var sign = world.GetComponent<TestGuideSignComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (Vector3.Distance(pPos, trans.Position) <= 6.5f)
                {
                    Vector3 worldPos = trans.Position + new Vector3(0f, 2.5f, 0f);
                    Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                    if (screenPos.Z < 1f)
                    {
                        string signText = $"═══ {sign.Title} ═══\n{sign.Instructions}";
                        Vector2 labelSize = _font.MeasureString(signText);
                        Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                        _spriteBatch.DrawString(_font, signText, textPos + new Vector2(2, 2), Color.Black);
                        _spriteBatch.DrawString(_font, signText, textPos, sign.TextColor);
                    }
                }
            }

            // Carryables (Range-filtered)
            foreach (var entity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryable = world.GetComponent<CarryableComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (Vector3.Distance(pPos, trans.Position) <= 12.0f)
                {
                    Vector3 worldPos = trans.Position + new Vector3(0f, carryable.Size.Y + 0.5f, 0f);
                    Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                    if (screenPos.Z < 1f)
                    {
                        int current = carryable.AttachedMinionIds?.Count ?? 0;
                        string waitTag = carryable.IsWaitingForPath ? " [WAITING FOR CLEAR PATH]" : "";
                        string tag = carryable.IsTreasure ? $"[TREASURE +{carryable.CapacityReward} SQUAD CAP]" : (carryable.IsBridgePlank ? "[BRIDGE PLANK]" : "");
                        string label = $"[{current}/{carryable.RequiredMinions}] {carryable.Name} ({carryable.PrimaryType} Pod){tag}{waitTag}";
                        Color col = carryable.IsLifted ? Color.LimeGreen : Color.Yellow;
                        Vector2 labelSize = _font.MeasureString(label);
                        Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                        _spriteBatch.DrawString(_font, label, textPos + new Vector2(1, 1), Color.Black);
                        _spriteBatch.DrawString(_font, label, textPos, col);
                    }
                }
            }

            // Puzzle Prompts (Range-filtered)
            foreach (var entity in world.Query<BuriedMoundComponent, Transform3DComponent>())
            {
                var mound = world.GetComponent<BuriedMoundComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (!mound.IsFullyDug && Vector3.Distance(pPos, trans.Position) <= 8.0f)
                {
                    Vector3 worldPos = trans.Position + new Vector3(0f, 1.2f, 0f);
                    Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);
                    if (screenPos.Z < 1f)
                    {
                        string label = $"[DIGGING MOUND ({mound.CurrentDigProgress:0.0}/{mound.MaxDigProgress:0.0}s)] Throw Pikmin to Dig!";
                        Vector2 textPos = new Vector2(screenPos.X - _font.MeasureString(label).X * 0.5f, screenPos.Y);
                        _spriteBatch.DrawString(_font, label, textPos + new Vector2(1, 1), Color.Black);
                        _spriteBatch.DrawString(_font, label, textPos, Color.SaddleBrown);
                    }
                }
            }

            // Creature HP & State Labels
            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (Vector3.Distance(pPos, trans.Position) <= 15.0f)
                {
                    Vector3 worldPos = trans.Position + new Vector3(0f, 1.8f, 0f);
                    Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                    if (screenPos.Z < 1f)
                    {
                        string hpText = $"{creature.Name} HP: {MathF.Max(0f, creature.CurrentHealth):0}/{creature.MaxHealth:0}";

                        if (creature.State == CreatureState.TelegraphingShake)
                        {
                            hpText = $"[!] WARNING: SHAKE OFF IN {creature.StateTimer:0.0}s!\n" + hpText;
                        }
                        else if (creature.State == CreatureState.TelegraphingBite)
                        {
                            hpText = $"[!] WARNING: BITE IN {creature.StateTimer:0.0}s!\n" + hpText;
                        }
                        else if (creature.State == CreatureState.Jumping)
                        {
                            hpText = $"[!] WARNING: AIR STOMP IN PROGRESS!\n" + hpText;
                        }

                        Vector2 labelSize = _font.MeasureString(hpText);
                        Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);
                        Color textCol = creature.State == CreatureState.Jumping ? Color.Red : (creature.State == CreatureState.TelegraphingShake ? Color.Orange : Color.Coral);

                        _spriteBatch.DrawString(_font, hpText, textPos + new Vector2(1, 1), Color.Black);
                        _spriteBatch.DrawString(_font, hpText, textPos, textCol);
                    }
                }
            }

            // (15) RENDER DELIVERY SUMMARY BANNER EFFECT POPUPS AT TOP OF SCREEN
            var expiredBanners = new System.Collections.Generic.List<Entity>();

            foreach (var bannerEnt in world.Query<DeliveryBannerEffectComponent>())
            {
                var banner = world.GetComponent<DeliveryBannerEffectComponent>(bannerEnt);

                string bannerStr = $"★ {banner.Title} ★\n{banner.Subtitle}";
                Vector2 bSize = _font.MeasureString(bannerStr);
                Vector2 bPos = new Vector2(viewport.Width * 0.5f - bSize.X * 0.5f, 60f);

                _spriteBatch.DrawString(_font, bannerStr, bPos + new Vector2(2, 2), Color.Black);
                _spriteBatch.DrawString(_font, bannerStr, bPos, banner.TextColor);

                banner.Lifetime -= 0.016f;
                if (banner.Lifetime <= 0f)
                {
                    expiredBanners.Add(bannerEnt);
                }
                else
                {
                    world.AddComponent(bannerEnt, banner);
                }
            }

            foreach (var bannerEnt in expiredBanners)
            {
                world.RemoveEntity(bannerEnt);
            }

            _spriteBatch.End();
        }
    }
}
