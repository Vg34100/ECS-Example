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

            // 1. RENDER 3D GROUND SHADOW DISCS & HAZARD ZONES
            RenderHazardZones(world);
            RenderGroundShadows(world);

            // 2. RENDER 3D THROW TRAJECTORY PARABOLIC ARC
            RenderThrowTrajectory(world);

            // 3. RENDER 3D WHISTLE EXPANDING CYLINDER RINGS
            foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                if (whistle.IsBlowing && whistle.CurrentRadius > 0.1f)
                {
                    Draw3DRing(whistle.TargetPosition, whistle.CurrentRadius, new Color(255, 230, 80));
                    Draw3DRing(whistle.TargetPosition + new Vector3(0f, 1.2f, 0f), whistle.CurrentRadius * 0.85f, new Color(255, 230, 80));
                    Draw3DRing(whistle.TargetPosition + new Vector3(0f, 2.4f, 0f), whistle.CurrentRadius * 0.7f, new Color(255, 230, 80));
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

            // 5. RENDER 2D SCREEN SPACE OVERLAYS & HUD
            if (_spriteBatch != null && _font != null)
            {
                Render2DOverlays(world, view, projection);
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

            // A. FLOATING WORLD LABELS: Carryable weight numbers
            foreach (var entity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryable = world.GetComponent<CarryableComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                Vector3 worldPos = trans.Position + new Vector3(0f, carryable.Size.Y + 0.5f, 0f);
                Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                if (screenPos.Z < 1f)
                {
                    int current = carryable.AttachedMinionIds?.Count ?? 0;
                    string label = $"[{current}/{carryable.RequiredMinions}] {carryable.Name}";
                    Color col = carryable.IsLifted ? Color.LimeGreen : Color.Yellow;
                    Vector2 labelSize = _font.MeasureString(label);
                    Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                    _spriteBatch.DrawString(_font, label, textPos + new Vector2(1, 1), Color.Black);
                    _spriteBatch.DrawString(_font, label, textPos, col);
                }
            }

            // B. FLOATING WORLD LABELS: Creature HP Bars & Attack Telegraph Warnings
            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                Vector3 worldPos = trans.Position + new Vector3(0f, 1.6f, 0f);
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

                    Vector2 labelSize = _font.MeasureString(hpText);
                    Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);
                    Color textCol = creature.State == CreatureState.TelegraphingBite ? Color.Red : (creature.State == CreatureState.TelegraphingShake ? Color.Orange : Color.Coral);

                    _spriteBatch.DrawString(_font, hpText, textPos + new Vector2(1, 1), Color.Black);
                    _spriteBatch.DrawString(_font, hpText, textPos, textCol);
                }
            }

            // C. FLOATING WORLD LABELS: Breakable Wall HP Bars
            foreach (var entity in world.Query<BreakableWallComponent, Transform3DComponent>())
            {
                var wall = world.GetComponent<BreakableWallComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                Vector3 worldPos = trans.Position + new Vector3(0f, 1.8f, 0f);
                Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                if (screenPos.Z < 1f)
                {
                    string wallText = $"{wall.Name} HP: {MathF.Max(0f, wall.CurrentHealth):0}/{wall.MaxHealth:0}";
                    Vector2 labelSize = _font.MeasureString(wallText);
                    Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                    _spriteBatch.DrawString(_font, wallText, textPos + new Vector2(1, 1), Color.Black);
                    _spriteBatch.DrawString(_font, wallText, textPos, Color.Orange);
                }
            }

            // D. FLOATING WORLD LABELS: Wild Sprout Pluck Prompts
            foreach (var entity in world.Query<WildSproutComponent, Transform3DComponent>())
            {
                var sprout = world.GetComponent<WildSproutComponent>(entity);
                var trans = world.GetComponent<Transform3DComponent>(entity);

                if (!sprout.IsPlucked)
                {
                    Vector3 worldPos = trans.Position + new Vector3(0f, 0.8f, 0f);
                    Vector3 screenPos = viewport.Project(worldPos, projection, view, Matrix.Identity);

                    if (screenPos.Z < 1f)
                    {
                        string sproutText = $"[F / X] Pluck {sprout.Type} Sprout";
                        Vector2 labelSize = _font.MeasureString(sproutText);
                        Vector2 textPos = new Vector2(screenPos.X - labelSize.X * 0.5f, screenPos.Y);

                        _spriteBatch.DrawString(_font, sproutText, textPos + new Vector2(1, 1), Color.Black);
                        _spriteBatch.DrawString(_font, sproutText, textPos, MinionComponent.GetColor(sprout.Type));
                    }
                }
            }

            // E. TOP-LEFT MAIN HUD PANEL
            int following = 0, thrown = 0, attacking = 0, carrying = 0, panicking = 0, idle = 0;
            int redCount = 0, blueCount = 0, yellowCount = 0, wingedCount = 0;

            foreach (var entity in world.Query<MinionComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                switch (minion.State)
                {
                    case MinionState.Following: following++; break;
                    case MinionState.Thrown: thrown++; break;
                    case MinionState.Attacking: attacking++; break;
                    case MinionState.Carrying: carrying++; break;
                    case MinionState.Panicking: panicking++; break;
                    case MinionState.Idle: idle++; break;
                }
                switch (minion.Type)
                {
                    case MinionType.Red: redCount++; break;
                    case MinionType.Blue: blueCount++; break;
                    case MinionType.Yellow: yellowCount++; break;
                    case MinionType.Winged: wingedCount++; break;
                }
            }

            MinionType selectedType = MinionType.Red;
            float playerHp = 5f, playerMaxHp = 5f;
            foreach (var leaderEntity in world.Query<SquadLeaderComponent, PlayerHealthComponent>())
            {
                selectedType = world.GetComponent<SquadLeaderComponent>(leaderEntity).SelectedType;
                var hpComp = world.GetComponent<PlayerHealthComponent>(leaderEntity);
                playerHp = hpComp.CurrentHealth;
                playerMaxHp = hpComp.MaxHealth;
                break;
            }

            int incubating = 0, totalStored = 0;
            bool menuOpen = false;
            foreach (var nestEntity in world.Query<MinionNestComponent>())
            {
                var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                incubating = nest.IncubatingMinions;
                totalStored = nest.TotalStored;
                menuOpen = nest.MenuOpen;
                break;
            }

            int totalField = following + thrown + attacking + carrying + panicking + idle;

            string hearts = string.Concat(Enumerable.Repeat("♥ ", (int)MathF.Max(0f, playerHp)));

            string hudText =
                $"=== 3D SQUAD ADVENTURE HUD ===\n" +
                $"LEADER HEALTH: [ {hearts}] ({playerHp:0}/{playerMaxHp:0})\n" +
                $"SQUAD IN FORMATION: {following}  |  TOTAL FIELD: {totalField}\n" +
                $"TYPES: Red(Brawler): {redCount}  |  Blue(Water): {blueCount}  |  Yellow(High Arc): {yellowCount}  |  Pink(Winged): {wingedCount}\n" +
                $"SELECTED TYPE: {selectedType.ToString().ToUpper()}\n" +
                $"STATES: Idle: {idle}  |  Attacking: {attacking}  |  Carrying: {carrying}  |  Panicking: {panicking}\n" +
                $"NEST BASE: Stored: {totalStored}  |  Incubating Payload: {incubating} Seed(s)\n\n" +
                $"CONTROLS:\n" +
                $"• WASD / Left Stick: Move Leader  |  Arrows / Right Stick: Orbit / Aim Reticle\n" +
                $"• Left Click / RT / A: Throw Minion (Auto-Magnetic Target Snap)\n" +
                $"• Right Click / LT / B: Whistle (3D Cylinder Recall & Cure Panic)\n" +
                $"• Q / E / LB / RB: Cycle Selected Minion Type\n" +
                $"• C / Hold R-Stick: Swarm Charge Squad (Aggro Pathing)\n" +
                $"• F / X: Interact with Nest Base / Pluck Wild Sprouts";

            Vector2 hudPos = new Vector2(18, 18);
            _spriteBatch.DrawString(_font, hudText, hudPos + new Vector2(1, 1), Color.Black);
            _spriteBatch.DrawString(_font, hudText, hudPos, Color.Yellow);

            // F. INTERACTIVE NEST BASE DEPOSIT / WITHDRAW MENU MODAL
            if (menuOpen)
            {
                Vector2 menuPos = new Vector2(340, 150);
                int redStored = (world.Query<MinionNestComponent>().FirstOrDefault() != null ? world.GetComponent<MinionNestComponent>(world.Query<MinionNestComponent>().First()).RedStored : 0);
                int blueStored = (world.Query<MinionNestComponent>().FirstOrDefault() != null ? world.GetComponent<MinionNestComponent>(world.Query<MinionNestComponent>().First()).BlueStored : 0);
                int yellowStored = (world.Query<MinionNestComponent>().FirstOrDefault() != null ? world.GetComponent<MinionNestComponent>(world.Query<MinionNestComponent>().First()).YellowStored : 0);
                int wingedStored = (world.Query<MinionNestComponent>().FirstOrDefault() != null ? world.GetComponent<MinionNestComponent>(world.Query<MinionNestComponent>().First()).WingedStored : 0);

                string menuText =
                    $"╔══════════════════════════════════════════════════════╗\n" +
                    $"║               NEST BASE STORAGE MENU                 ║\n" +
                    $"╠══════════════════════════════════════════════════════╣\n" +
                    $"║ STORED IN NEST:                                      ║\n" +
                    $"║ • Red Minions:    {redStored}                                   ║\n" +
                    $"║ • Blue Minions:   {blueStored}                                   ║\n" +
                    $"║ • Yellow Minions: {yellowStored}                                   ║\n" +
                    $"║ • Winged Minions: {wingedStored}                                   ║\n" +
                    $"╠══════════════════════════════════════════════════════╣\n" +
                    $"║ CONTROLS:                                            ║\n" +
                    $"║ [ 1 Key / Button Y / D-Pad Up ] Deposit All Minions  ║\n" +
                    $"║ [ 2 Key / Button A / D-Pad Down ] Withdraw {selectedType.ToString().ToUpper()} Minion ║\n" +
                    $"║ [ F Key / Button X / Button B ] Close Storage Menu   ║\n" +
                    $"╚══════════════════════════════════════════════════════╝";

                _spriteBatch.DrawString(_font, menuText, menuPos + new Vector2(2, 2), Color.Black);
                _spriteBatch.DrawString(_font, menuText, menuPos, Color.Gold);
            }

            _spriteBatch.End();
        }
    }
}
