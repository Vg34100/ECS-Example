using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class Pikmin3DRenderSystem
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly BasicEffect _effect;
        private readonly SpriteBatch _spriteBatch;
        private readonly SpriteFont _font;

        public Pikmin3DRenderSystem(GraphicsDevice graphicsDevice, ContentManager content)
        {
            _graphicsDevice = graphicsDevice;
            _effect = new BasicEffect(graphicsDevice)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };
            _spriteBatch = new SpriteBatch(graphicsDevice);
            try
            {
                _font = content.Load<SpriteFont>("Default");
            }
            catch
            {
                _font = null;
            }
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

            // 1. RENDER 3D GROUND SHADOW DISCS
            RenderGroundShadows(world);

            // 2. RENDER 3D THROW TRAJECTORY PARABOLIC ARC
            RenderThrowTrajectory(world);

            // 3. RENDER 3D WHISTLE EXPANDING RING
            foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                if (whistle.IsBlowing && whistle.CurrentRadius > 0.1f)
                {
                    Draw3DRing(whistle.TargetPosition, whistle.CurrentRadius, new Color(255, 230, 80));
                }
            }

            // 4. RENDER 3D AIM RETICLE
            foreach (var reticleEntity in world.Query<AimReticle3DComponent>())
            {
                var reticle = world.GetComponent<AimReticle3DComponent>(reticleEntity);
                if (reticle.IsActive)
                {
                    Draw3DRing(reticle.Position, 0.75f, new Color(100, 220, 255));
                }
            }

            // 5. RENDER 2D SCREEN SPACE HUD & FLOATING WORLD LABELS
            if (_spriteBatch != null && _font != null)
            {
                Render2DOverlays(world, view, projection);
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
                Draw3DRing(shadowPos, shadowRadius, new Color(0, 0, 0, 120));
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

            int steps = 16;
            var arcPoints = new VertexPositionColor[steps + 1];

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.Y += MathF.Sin(t * MathF.PI) * 2.8f;
                arcPoints[i] = new VertexPositionColor(pos, new Color(255, 220, 100));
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

            // A. FLOATING WORLD LABELS: Carryable weight numbers [Attached/Required]
            foreach (var entity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryable = world.GetComponent<CarryableComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                Vector3 worldPos = trans.Position + new Vector3(0f, carryable.Size.Y + 0.5f, 0f);
                Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                if (screenPos.Z < 1f) // In front of camera
                {
                    int current = carryable.AttachedMinionIds?.Count ?? 0;
                    string label = $"[{current}/{carryable.RequiredMinions}] {carryable.Name}";
                    Color col = carryable.IsLifted ? Color.LimeGreen : Color.Yellow;
                    Vector2 labelSize = _font.MeasureString(label);
                    Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                    // Background shadow text
                    _spriteBatch.DrawString(_font, label, textPos + new Vector2(1, 1), Color.Black);
                    _spriteBatch.DrawString(_font, label, textPos, col);
                }
            }

            // B. FLOATING WORLD LABELS: Creature Health Bars
            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                Vector3 worldPos = trans.Position + new Vector3(0f, 1.4f, 0f);
                Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                if (screenPos.Z < 1f)
                {
                    string hpText = $"{creature.Name} HP: {MathF.Max(0f, creature.CurrentHealth):0}/{creature.MaxHealth:0}";
                    Vector2 labelSize = _font.MeasureString(hpText);
                    Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                    _spriteBatch.DrawString(_font, hpText, textPos + new Vector2(1, 1), Color.Black);
                    _spriteBatch.DrawString(_font, hpText, textPos, Color.Coral);
                }
            }

            // C. TOP-LEFT HUD OVERLAY PANEL
            int following = 0, thrown = 0, attacking = 0, carrying = 0, idle = 0;
            int redCount = 0, blueCount = 0, yellowCount = 0;

            foreach (var entity in world.Query<MinionComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                switch (minion.State)
                {
                    case MinionState.Following: following++; break;
                    case MinionState.Thrown: thrown++; break;
                    case MinionState.Attacking: attacking++; break;
                    case MinionState.Carrying: carrying++; break;
                    case MinionState.Idle: idle++; break;
                }
                switch (minion.Type)
                {
                    case MinionType.Red: redCount++; break;
                    case MinionType.Blue: blueCount++; break;
                    case MinionType.Yellow: yellowCount++; break;
                }
            }

            MinionType selectedType = MinionType.Red;
            foreach (var leaderEntity in world.Query<SquadLeaderComponent>())
            {
                selectedType = world.GetComponent<SquadLeaderComponent>(leaderEntity).SelectedType;
                break;
            }

            int incubating = 0, stored = 0;
            foreach (var nestEntity in world.Query<MinionNestComponent>())
            {
                var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                incubating = nest.IncubatingMinions;
                stored = nest.StoredMinions;
            }

            int totalField = following + thrown + attacking + carrying + idle;

            string hudText =
                $"=== 3D SQUAD ADVENTURE HUD ===\n" +
                $"SQUAD IN FORMATION: {following}  |  TOTAL FIELD: {totalField}\n" +
                $"TYPES: Red(Brawler): {redCount}  |  Blue(Speed): {blueCount}  |  Yellow(High Arc): {yellowCount}\n" +
                $"SELECTED TYPE: {selectedType.ToString().ToUpper()}\n" +
                $"STATES: Idle: {idle}  |  Attacking: {attacking}  |  Carrying: {carrying}  |  Flying: {thrown}\n" +
                $"NEST BASE: Stored: {stored}  |  Incubating Payload: {incubating} Seed(s)\n\n" +
                $"CONTROLS:\n" +
                $"• WASD: Move Leader  |  Arrows: Rotate Camera\n" +
                $"• Left Click / J: Throw Minion along 3D Arc\n" +
                $"• Right Click / K / Shift: Whistle (Recall Squad)\n" +
                $"• Q / E: Cycle Selected Minion Type (Red / Blue / Yellow)\n" +
                $"• F: Withdraw Stored Minion from Nest (when nearby)\n" +
                $"• O / P: Aim Reticle Distance";

            Vector2 hudPos = new Vector2(18, 18);
            _spriteBatch.DrawString(_font, hudText, hudPos + new Vector2(1, 1), Color.Black);
            _spriteBatch.DrawString(_font, hudText, hudPos, Color.Yellow);

            _spriteBatch.End();
        }
    }
}
