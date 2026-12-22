using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>
    /// Draws a level in flat programmer art: sky + two parallax hill bands, tiles, movers, pickups, enemies, the boss,
    /// Pip and Mote, wind streaks and particles. Uses the shared camera view (RenderResolution included).
    /// </summary>
    public sealed class PipWorldRenderer : IDisposable
    {
        private readonly PipContext _ctx;
        private readonly CameraSystem _camera;
        private readonly SpriteBatch _batch;
        private readonly PipDraw _d;
        private const int TS = 16;

        public PipWorldRenderer(PipContext ctx, GraphicsDevice device, CameraSystem camera, SpriteFont font)
        {
            _ctx = ctx;
            _camera = camera;
            _batch = new SpriteBatch(device);
            _d = new PipDraw(_batch, device, font);
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            var level = _ctx.Level;
            if (_ctx.Screen != PipScreen.Level || level == null) return;
            var pal = PipPalette.For(level.Def.Theme);
            Vector2 cam = Vector2.Zero;
            foreach (var e in world.Query<CameraComponent>()) { cam = world.GetComponent<CameraComponent>(e).Position; break; }
            float t = _ctx.Clock;

            // Sky and parallax bands (screen space)
            _batch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: RenderResolution.Matrix);
            for (int i = 0; i < 12; i++)
                _d.Rect(0, i * 60, 1280, 61, Color.Lerp(pal.SkyTop, pal.SkyBottom, i / 11f));
            DrawBand(pal.Far, cam.X * 0.2f, 470, 90, 160, 70);
            DrawBand(pal.Near, cam.X * 0.4f, 540, 70, 110, 50);
            _batch.End();

            _batch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: _camera.GetViewMatrix(world));
            var view = new Rectangle((int)cam.X - TS, (int)cam.Y - TS, (int)PipCamera.ViewSize.X + TS * 3, (int)PipCamera.ViewSize.Y + TS * 3);
            DrawTiles(level, pal, view, t);
            DrawWind(world, t);
            DrawMovers(world, pal, level.Def.Theme);
            DrawProps(world, level, t);
            DrawPickups(world, t);
            DrawEnemies(world, t);
            DrawBoss(world, t);
            DrawShots(world);
            DrawHero(world, t);
            DrawMote(world, t);
            DrawParticles(world);
            _batch.End();
        }

        private void DrawBand(Color c, float scroll, int baseY, int amp, int period, int width)
        {
            float offset = -(scroll % (period * 2));
            for (float x = offset - period * 2; x < 1280 + period * 2; x += period)
            {
                int k = (int)Math.Floor((x - offset) / period);
                float h = amp * (0.55f + 0.45f * MathF.Abs(MathF.Sin(k * 1.7f)));
                _d.Rect(x, baseY - h, period + 1, h + 400, c);
                _d.Rect(x + period * 0.25f, baseY - h - width * 0.3f, period * 0.5f, width * 0.3f + 1, c);
            }
        }

        private bool SolidLook(PipLevelState level, int x, int y)
        {
            var t = level.Layout.At(x, y);
            if (x < 0 || x >= level.Layout.Width) return true;
            return t == PipTile.Ground || t == PipTile.Stone || t == PipTile.Cracked || t == PipTile.Thorns || t == PipTile.Soil;
        }

        private void DrawTiles(PipLevelState level, PipPalette pal, Rectangle view, float time)
        {
            int x0 = Math.Max(0, view.Left / TS), x1 = Math.Min(level.Layout.Width - 1, view.Right / TS);
            int y0 = Math.Max(0, view.Top / TS), y1 = Math.Min(level.Layout.Height - 1, view.Bottom / TS);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var tile = level.Layout.At(x, y);
                    if (tile == PipTile.Empty) continue;
                    int px = x * TS, py = y * TS;
                    bool openAbove = !SolidLook(level, x, y - 1);
                    switch (tile)
                    {
                        case PipTile.Ground:
                            _d.Rect(px, py, TS, TS, pal.Dirt);
                            if ((x * 7 + y * 13) % 5 == 0) _d.Rect(px + 4, py + 7, 2, 2, Color.Lerp(pal.Dirt, Color.Black, 0.2f));
                            if ((x * 3 + y * 5) % 7 == 0) _d.Rect(px + 10, py + 11, 2, 2, Color.Lerp(pal.Dirt, Color.White, 0.15f));
                            if (openAbove)
                            {
                                _d.Rect(px, py, TS, 5, pal.Grass);
                                _d.Rect(px, py + 5, TS, 1, Color.Lerp(pal.Grass, Color.Black, 0.35f));
                                if ((x % 3) == 0) _d.Rect(px + 3, py - 2, 1, 2, pal.Grass);
                                if ((x % 4) == 1) _d.Rect(px + 11, py - 1, 1, 1, pal.Grass);
                            }
                            if (!SolidLook(level, x - 1, y)) _d.Rect(px, py, 1, TS, Color.Lerp(pal.Dirt, Color.Black, 0.3f));
                            if (!SolidLook(level, x + 1, y)) _d.Rect(px + TS - 1, py, 1, TS, Color.Lerp(pal.Dirt, Color.Black, 0.3f));
                            break;
                        case PipTile.Stone:
                            _d.Rect(px, py, TS, TS, pal.Stone);
                            _d.Rect(px, py + 7, TS, 1, pal.StoneLine);
                            _d.Rect(px + ((y % 2) == 0 ? 7 : 2), py, 1, 7, pal.StoneLine);
                            _d.Rect(px + ((y % 2) == 0 ? 12 : 10), py + 8, 1, 8, pal.StoneLine);
                            if (openAbove) _d.Rect(px, py, TS, 1, Color.Lerp(pal.Stone, Color.White, 0.3f));
                            break;
                        case PipTile.OneWay:
                            if (level.Def.Theme == PipTheme.Sky)
                            {
                                _d.Rect(px, py + 1, TS, 6, pal.Plank);
                                _d.Rect(px + 2, py - 1, 5, 3, pal.Plank);
                                _d.Rect(px + 9, py - 2, 5, 3, pal.Plank);
                                _d.Rect(px, py + 6, TS, 1, new Color(190, 205, 230));
                            }
                            else
                            {
                                _d.Rect(px, py, TS, 4, pal.Plank);
                                _d.Rect(px, py + 4, TS, 1, Color.Lerp(pal.Plank, Color.Black, 0.4f));
                                _d.Rect(px + 7, py + 5, 2, 4, Color.Lerp(pal.Plank, Color.Black, 0.3f));
                            }
                            break;
                        case PipTile.Spikes:
                            for (int k = 0; k < 3; k++) _d.Triangle(px + 1 + k * 5, py + 9, 5, 7, new Color(220, 220, 230));
                            _d.Rect(px, py + 15, TS, 1, new Color(120, 120, 140));
                            break;
                        case PipTile.Thorns:
                            _d.Rect(px, py, TS, TS, new Color(50, 90, 50));
                            for (int k = 0; k < 4; k++) _d.Rect(px + 1 + k * 4, py + 2 + (k % 2) * 6, 2, 2, new Color(230, 230, 200));
                            break;
                        case PipTile.Cracked:
                            _d.Rect(px, py, TS, TS, Color.Lerp(pal.Stone, new Color(170, 140, 110), 0.5f));
                            _d.Line(new Vector2(px + 3, py + 2), new Vector2(px + 8, py + 8), PipPalette.Ink);
                            _d.Line(new Vector2(px + 8, py + 8), new Vector2(px + 6, py + 14), PipPalette.Ink);
                            _d.Line(new Vector2(px + 8, py + 8), new Vector2(px + 13, py + 6), PipPalette.Ink);
                            _d.Outline(px, py, TS, TS, Color.Lerp(pal.Stone, Color.Black, 0.35f));
                            break;
                        case PipTile.Prize:
                        case PipTile.PrizeCoat:
                            {
                                float bob = MathF.Sin(time * 4f + x) * 0.5f;
                                var c = tile == PipTile.Prize ? new Color(245, 190, 70) : new Color(120, 200, 90);
                                _d.Rect(px, py, TS, TS, c);
                                _d.Outline(px, py, TS, TS, Color.Lerp(c, Color.Black, 0.45f));
                                _d.Rect(px + 6, py + 3 + bob, 4, 2, Color.White);
                                _d.Rect(px + 9, py + 5 + bob, 2, 3, Color.White);
                                _d.Rect(px + 7, py + 8 + bob, 2, 2, Color.White);
                                _d.Rect(px + 7, py + 11 + bob, 2, 2, Color.White);
                                break;
                            }
                        case PipTile.Soil:
                            {
                                var soil = new Color(150, 105, 70);
                                _d.Rect(px, py, TS, TS, soil);
                                for (int k = 0; k < 5; k++) _d.Rect(px + (x * 5 + k * 7) % 13 + 1, py + (y * 3 + k * 5) % 13 + 1, 2, 2, Color.Lerp(soil, Color.Black, 0.25f));
                                if (openAbove) { _d.Rect(px, py, TS, 2, Color.Lerp(soil, Color.White, 0.2f)); _d.Rect(px + 3, py + 2, 10, 1, Color.Lerp(soil, Color.Black, 0.35f)); }
                                _d.Outline(px, py, TS, TS, Color.Lerp(soil, Color.Black, 0.3f));
                                break;
                            }
                        case PipTile.PrizeUsed:
                            _d.Rect(px, py, TS, TS, new Color(140, 100, 70));
                            _d.Outline(px, py, TS, TS, new Color(90, 60, 40));
                            break;
                        case PipTile.Red:
                        case PipTile.Blue:
                            {
                                bool red = tile == PipTile.Red;
                                bool solid = red == level.RedSolid;
                                var c = red ? PipPalette.Red : PipPalette.Blue;
                                if (solid)
                                {
                                    _d.Rect(px, py, TS, TS, c);
                                    _d.Outline(px, py, TS, TS, Color.Lerp(c, Color.Black, 0.4f));
                                    _d.Rect(px + 3, py + 3, 3, 3, Color.Lerp(c, Color.White, 0.4f));
                                }
                                else
                                {
                                    for (int k = 0; k < TS; k += 4)
                                    {
                                        _d.Rect(px + k, py, 2, 1, c * 0.8f); _d.Rect(px + k, py + TS - 1, 2, 1, c * 0.8f);
                                        _d.Rect(px, py + k, 1, 2, c * 0.8f); _d.Rect(px + TS - 1, py + k, 1, 2, c * 0.8f);
                                    }
                                }
                                break;
                            }
                        case PipTile.Switch:
                            {
                                var c = level.RedSolid ? PipPalette.Red : PipPalette.Blue;
                                _d.Rect(px, py, TS, TS, new Color(235, 235, 240));
                                _d.Rect(px + 3, py + 3, TS - 6, TS - 6, c);
                                _d.Outline(px, py, TS, TS, new Color(90, 90, 100));
                                if (level.SwitchFlash > 0f) _d.Rect(px, py, TS, TS, Color.White * (level.SwitchFlash * 2f));
                                break;
                            }
                    }
                }
        }

        private void DrawWind(World world, float t)
        {
            foreach (var e in world.Query<ForceZoneComponent>())
            {
                var z = world.GetComponent<ForceZoneComponent>(e);
                bool on = z.IsOn;
                if (!on && !z.IsWarning) continue;
                var dir = z.Acceleration;
                if (dir.LengthSquared() < 1f) continue;
                dir.Normalize();
                float alpha = on ? 0.55f : 0.2f;
                int count = Math.Max(6, z.Area.Width * z.Area.Height / 1400);
                for (int i = 0; i < count; i++)
                {
                    float sx = (i * 73.13f) % 1f, sy = (i * 31.7f + 0.37f) % 1f;
                    float travel = (t * (on ? 1.6f : 0.4f) + i * 0.137f) % 1f;
                    var p = new Vector2(z.Area.X + z.Area.Width * ((sx + (dir.X != 0 ? travel * Math.Sign(dir.X) : 0)) % 1f + 1f) % 1f,
                                        z.Area.Y + z.Area.Height * ((sy + (dir.Y != 0 ? travel * Math.Sign(dir.Y) : 0)) % 1f + 1f) % 1f);
                    var a = p - dir * 10f;
                    _d.Line(a, p, Color.White * alpha, 1f);
                }
            }
        }

        private void DrawMovers(World world, PipPalette pal, PipTheme theme)
        {
            foreach (var e in world.Query<MovingSolidComponent>())
            {
                var m = world.GetComponent<MovingSolidComponent>(e);
                var r = m.Bounds;
                if (m.OneWay)
                {
                    _d.Rect(r.X, r.Y + 1, r.Width, r.Height - 1, pal.Plank);
                    for (int k = 2; k < r.Width - 4; k += 7) _d.Rect(r.X + k, r.Y - 2, 5, 3, pal.Plank);
                    _d.Rect(r.X, r.Bottom - 1, r.Width, 1, new Color(190, 205, 230));
                }
                else
                {
                    var c = new Color(200, 150, 90);
                    _d.Rect(r, c);
                    _d.Rect(r.X, r.Y, r.Width, 2, Color.Lerp(c, Color.White, 0.35f));
                    _d.Rect(r.X, r.Bottom - 2, r.Width, 2, Color.Lerp(c, Color.Black, 0.35f));
                    for (int k = 6; k < r.Width; k += 12) _d.Rect(r.X + k, r.Y + 3, 2, 2, Color.Lerp(c, Color.Black, 0.4f));
                }
            }
        }

        private void DrawProps(World world, PipLevelState level, float t)
        {
            foreach (var e in world.Query<PipGoalComponent>())
            {
                var g = world.GetComponent<PipGoalComponent>(e);
                int px = g.Tile.X * TS, py = (g.Tile.Y + 1) * TS;
                _d.Rect(px - 6, py - 44, 4, 44, new Color(120, 80, 50));
                _d.Rect(px + 18, py - 44, 4, 44, new Color(120, 80, 50));
                _d.Rect(px - 8, py - 48, 32, 5, new Color(150, 100, 60));
                float glow = 0.5f + 0.5f * MathF.Sin(t * 3f);
                var gate = g.Secret ? new Color(210, 150, 255) : new Color(255, 230, 140);
                _d.Rect(px - 2, py - 43, 20, 43, gate * (0.25f + 0.2f * glow));
                _d.Dot(new Vector2(px + 8, py - 54), 8f, g.Secret ? gate : PipPalette.Sunstone * 0.9f);
                if (g.Secret) { _d.Rect(px + 7, py - 62, 2, 16, Color.White * 0.7f); _d.Rect(px, py - 55, 16, 2, Color.White * 0.7f); }
            }
            foreach (var e in world.Query<PipFlagComponent>())
            {
                var f = world.GetComponent<PipFlagComponent>(e);
                int px = f.Tile.X * TS + 7, py = (f.Tile.Y + 1) * TS;
                _d.Rect(px, py - 30, 2, 30, new Color(230, 230, 230));
                var c = f.Reached ? new Color(110, 200, 255) : new Color(160, 160, 170);
                float wave = MathF.Sin(f.Wave) * 1.5f;
                _d.Rect(px + 2, py - 30 + (f.Reached ? 0 : 16), 10 + wave, 7, c);
                _d.Rect(px + 2, py - 30 + (f.Reached ? 0 : 16) + 7, 6 + wave, 2, c);
            }
            foreach (var e in world.Query<PipSignComponent>())
            {
                var s = world.GetComponent<PipSignComponent>(e);
                int px = s.Tile.X * TS, py = (s.Tile.Y + 1) * TS;
                _d.Rect(px + 7, py - 8, 2, 8, new Color(110, 70, 40));
                _d.Rect(px + 1, py - 17, 14, 10, new Color(200, 150, 90));
                _d.Outline(px + 1, py - 17, 14, 10, new Color(110, 70, 40));
                _d.Rect(px + 4, py - 14, 8, 1, new Color(110, 70, 40));
                _d.Rect(px + 4, py - 11, 6, 1, new Color(110, 70, 40));
            }
            foreach (var e in world.Query<PipNpcComponent>())
            {
                var n = world.GetComponent<PipNpcComponent>(e);
                int px = n.Tile.X * TS, py = (n.Tile.Y + 1) * TS;
                _d.Rect(px + 2, py - 14, 12, 12, new Color(120, 160, 200));
                _d.Rect(px + 12, py - 10, 4, 2, new Color(240, 190, 80));
                _d.Rect(px + 9, py - 12, 2, 2, PipPalette.Ink);
                _d.Rect(px + 4, py - 2, 2, 2, new Color(240, 190, 80));
                _d.Rect(px + 9, py - 2, 2, 2, new Color(240, 190, 80));
            }
            foreach (var e in world.Query<PipLanternComponent>())
            {
                var l = world.GetComponent<PipLanternComponent>(e);
                int px = l.Tile.X * TS, py = l.Tile.Y * TS;
                _d.Rect(px + 7, py - 4, 2, 5, new Color(90, 80, 70));
                _d.Rect(px + 3, py + 1, 10, 12, new Color(70, 60, 55));
                var glass = l.Lit ? new Color(255, 210, 110) : new Color(80, 90, 110);
                float flick = l.Lit ? 0.85f + 0.15f * MathF.Sin(t * 9f + l.Flicker * 6f) : 1f;
                _d.Rect(px + 5, py + 3, 6, 8, glass * flick);
                if (l.Lit) _d.Dot(new Vector2(px + 8, py + 7), 14f, new Color(255, 200, 100) * 0.35f);
            }
        }

        private void DrawPickups(World world, float t)
        {
            foreach (var e in world.Query<PipPickupComponent>())
            {
                var p = world.GetComponent<PipPickupComponent>(e);
                float bob = p.Velocity == Vector2.Zero ? MathF.Sin(p.Bob) * 2f : 0f;
                var c = p.Position + new Vector2(0, bob);
                switch (p.Kind)
                {
                    case PipPickupKind.Seed:
                        _d.Rect(c.X - 2, c.Y - 3, 4, 6, PipPalette.Seed);
                        _d.Rect(c.X - 3, c.Y - 1, 6, 3, PipPalette.Seed);
                        _d.Rect(c.X - 1, c.Y - 3, 1, 2, Color.White);
                        break;
                    case PipPickupKind.Sunstone:
                        {
                            float pulse = 1f + 0.12f * MathF.Sin(t * 5f);
                            if (!p.Found) _d.Dot(c, 14f * pulse, PipPalette.Sunstone * 0.5f);
                            var col = p.Found ? new Color(255, 255, 255, 120) : PipPalette.Sunstone;
                            _d.Diamond(c, 10f * pulse, col);
                            _d.Diamond(c, 5f, p.Found ? new Color(255, 255, 255, 90) : new Color(255, 245, 200));
                            break;
                        }
                    case PipPickupKind.Heart:
                        DrawHeart(c - new Vector2(6, 5), 1f, PipPalette.Heart);
                        break;
                    case PipPickupKind.Coat:
                        _d.Rect(c.X - 6, c.Y - 4, 12, 8, PipPalette.Coat);
                        for (int k = 0; k < 3; k++) _d.Triangle(c.X - 6 + k * 4, c.Y - 8, 4, 4, Color.Lerp(PipPalette.Coat, Color.White, 0.4f));
                        break;
                }
            }
        }

        public void DrawHeart(Vector2 at, float s, Color c)
        {
            _d.Rect(at.X + 1 * s, at.Y, 4 * s, 3 * s, c);
            _d.Rect(at.X + 7 * s, at.Y, 4 * s, 3 * s, c);
            _d.Rect(at.X, at.Y + 1 * s, 12 * s, 4 * s, c);
            _d.Rect(at.X + 1 * s, at.Y + 5 * s, 10 * s, 2 * s, c);
            _d.Rect(at.X + 3 * s, at.Y + 7 * s, 6 * s, 2 * s, c);
            _d.Rect(at.X + 5 * s, at.Y + 9 * s, 2 * s, 1 * s, c);
        }

        private void DrawEnemies(World world, float t)
        {
            foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>())
            {
                var en = world.GetComponent<PipEnemyComponent>(e);
                if (en.Kind == PipEnemyKind.Boss) continue;
                var b = world.GetComponent<SideScrollerBodyComponent>(e);
                var info = PipEnemies.Info(en.Kind);
                bool hopperCrouch = world.TryGetComponent<ECS_Base.Mechanics.SideScroller.Components.HopperComponent>(e, out var hop) && hop.Crouching;
                var charger = world.TryGetComponent<ChargerComponent>(e, out var ch) ? ch.State : ChargerState.Patrol;
                DrawEnemy(en.Kind, new Vector2(b.Pixel.X, b.Pixel.Y), info, b.Facing, en.Anim, en.Flipped > 0f, en.HurtFlash > 0f, en.WindingUp || charger == ChargerState.WindUp || hopperCrouch, charger == ChargerState.Charge, t);
            }
            foreach (var e in world.Query<PipDefeatedComponent>())
            {
                var d = world.GetComponent<PipDefeatedComponent>(e);
                var info = PipEnemies.Info(d.Kind);
                if (d.Squashed)
                {
                    float k = 1f - d.Time / 0.45f;
                    _d.Rect(d.Position.X, d.Position.Y + d.Size.Y - 3, d.Size.X, 3, info.Body * k);
                }
                else DrawEnemy(d.Kind, d.Position, info, 1, d.Time, true, false, false, false, t);
            }
        }

        private void DrawEnemy(PipEnemyKind kind, Vector2 p, PipEnemyInfo info, int facing, float anim, bool flipped, bool flash, bool tell, bool charging, float t)
        {
            float w = info.Size.X, h = info.Size.Y;
            var body = flash ? Color.White : info.Body;
            var acc = info.Accent;
            float eyeX = facing > 0 ? p.X + w - 5 : p.X + 2;
            if (flipped)
            {
                // Upside down + circling stars
                _d.Rect(p.X, p.Y + h * 0.35f, w, h * 0.65f, body);
                _d.Rect(p.X + 2, p.Y + h * 0.2f, 2, 3, PipPalette.Ink);
                _d.Rect(p.X + w - 4, p.Y + h * 0.2f, 2, 3, PipPalette.Ink);
                for (int k = 0; k < 3; k++)
                {
                    float a = t * 6f + k * 2.1f;
                    _d.Rect(p.X + w / 2 + MathF.Cos(a) * 8 - 1, p.Y - 4 + MathF.Sin(a) * 2, 2, 2, new Color(255, 250, 160));
                }
                return;
            }
            switch (kind)
            {
                case PipEnemyKind.Beetle:
                    _d.Rect(p.X + 1, p.Y + 1, w - 2, h - 3, body);
                    _d.Rect(p.X + 3, p.Y, w - 6, 1, body);
                    _d.Rect(p.X + w / 2 - 0.5f, p.Y + 1, 1, h - 4, Color.Lerp(body, Color.Black, 0.3f));
                    _d.Rect(p.X + 2, p.Y + 2, 3, 2, acc);
                    _d.Rect(eyeX, p.Y + h - 6, 2, 2, Color.White);
                    float leg = (int)(anim * 8) % 2;
                    _d.Rect(p.X + 2 + leg, p.Y + h - 2, 2, 2, PipPalette.Ink);
                    _d.Rect(p.X + w - 4 - leg, p.Y + h - 2, 2, 2, PipPalette.Ink);
                    break;
                case PipEnemyKind.Spikeshell:
                    _d.Rect(p.X, p.Y + h - 4, w, 4, new Color(220, 190, 150));
                    _d.Rect(p.X + 2, p.Y + 3, w - 4, h - 6, body);
                    for (int k = 0; k < 3; k++) _d.Triangle(p.X + 1 + k * 4, p.Y - 1, 4, 4, acc);
                    _d.Rect(eyeX, p.Y + h - 4, 2, 2, PipPalette.Ink);
                    break;
                case PipEnemyKind.Hopper:
                    {
                        float squash = tell ? 2f : 0f;
                        _d.Rect(p.X, p.Y + 3 + squash, w, h - 3 - squash, body);
                        _d.Rect(p.X + 1, p.Y + squash, 4, 4, body);
                        _d.Rect(p.X + w - 5, p.Y + squash, 4, 4, body);
                        _d.Rect(p.X + 2, p.Y + 1 + squash, 2, 2, PipPalette.Ink);
                        _d.Rect(p.X + w - 4, p.Y + 1 + squash, 2, 2, PipPalette.Ink);
                        _d.Rect(p.X + 2, p.Y + h - 3, w - 4, 1, acc);
                        break;
                    }
                case PipEnemyKind.Flitter:
                    {
                        bool up = (int)(anim * 10) % 2 == 0;
                        _d.Rect(p.X + 3, p.Y + 1, w - 6, h - 2, body);
                        _d.Rect(p.X - 3, p.Y + (up ? 0 : 3), 6, 3, Color.Lerp(body, Color.Black, 0.2f));
                        _d.Rect(p.X + w - 3, p.Y + (up ? 0 : 3), 6, 3, Color.Lerp(body, Color.Black, 0.2f));
                        _d.Rect(p.X + 4, p.Y + 3, 1, 1, acc);
                        _d.Rect(p.X + w - 5, p.Y + 3, 1, 1, acc);
                        break;
                    }
                case PipEnemyKind.Spitter:
                    {
                        float swell = tell ? 2f : 0f;
                        var head = tell ? Color.Lerp(body, new Color(255, 230, 120), 0.35f + 0.25f * MathF.Sin(t * 30f)) : body;
                        _d.Rect(p.X + w / 2 - 1, p.Y + 8, 2, h - 8, acc);
                        _d.Rect(p.X + 1, p.Y + h - 4, 4, 2, acc);
                        _d.Rect(p.X + w - 5, p.Y + h - 6, 4, 2, acc);
                        _d.Rect(p.X + 1 - swell, p.Y - swell, w - 2 + swell * 2, 9 + swell, head);
                        _d.Rect(facing > 0 ? p.X + w - 4 : p.X + 1, p.Y + 3, 3, 3, PipPalette.Ink);
                        _d.Rect(p.X + 4, p.Y + 1, 2, 2, Color.White);
                        break;
                    }
                case PipEnemyKind.Roller:
                    {
                        var c = tell ? Color.Lerp(body, new Color(255, 160, 60), 0.4f + 0.3f * MathF.Sin(t * 25f)) : body;
                        if (charging)
                        {
                            _d.Rect(p.X + 1, p.Y + 1, w - 2, h - 2, c);
                            float spin = anim * 20f;
                            for (int k = 0; k < 3; k++) _d.Rect(p.X + 2 + ((int)(spin + k * 4) % (int)(w - 4)), p.Y + 2, 1, h - 4, Color.Lerp(c, Color.Black, 0.35f));
                        }
                        else
                        {
                            _d.Rect(p.X, p.Y + 3, w, h - 3, c);
                            for (int k = 0; k < 4; k++) _d.Rect(p.X + 1 + k * 3.5f, p.Y + 2, 2, h - 3, Color.Lerp(c, Color.White, 0.15f));
                            _d.Rect(eyeX, p.Y + h - 6, 2, 2, acc);
                        }
                        break;
                    }
            }
        }

        private void DrawBoss(World world, float t)
        {
            if (!PipBoss.TryBoss(world, out var e, out var boss)) return;
            var en = world.GetComponent<PipEnemyComponent>(e);
            var b = world.GetComponent<SideScrollerBodyComponent>(e);
            var info = PipEnemies.Info(PipEnemyKind.Boss);
            float shake = boss.State == PipBossState.WindUp ? MathF.Sin(t * 60f) * 1.5f : 0f;
            var p = new Vector2(b.Pixel.X + shake, b.Pixel.Y);
            float w = b.Box.Width, h = b.Box.Height;
            var body = en.HurtFlash > 0f && (int)(t * 20) % 2 == 0 ? Color.White : info.Body;
            if (boss.State == PipBossState.WindUp) body = Color.Lerp(body, new Color(255, 90, 60), 0.35f + 0.25f * MathF.Sin(t * 20f));
            bool dazed = boss.State == PipBossState.Dazed || boss.State == PipBossState.Hurt;
            // legs
            float leg = boss.State == PipBossState.Charge ? (int)(t * 16) % 2 * 2 : 0;
            for (int k = 0; k < 3; k++) _d.Rect(p.X + 6 + k * 12 + leg, p.Y + h - 4, 4, 4, PipPalette.Ink);
            // shell
            _d.Rect(p.X + 2, p.Y + 8, w - 4, h - 12, body);
            _d.Rect(p.X + 6, p.Y + 4, w - 12, 4, body);
            _d.Rect(p.X + 2, p.Y + h - 8, w - 4, 2, Color.Lerp(body, Color.Black, 0.35f));
            // spikes (gone dark when dazed: safe to stomp)
            var spike = dazed ? new Color(110, 100, 90) : info.Accent;
            for (int k = 0; k < 5; k++) _d.Triangle(p.X + 5 + k * 7, p.Y - 2, 6, 6, spike);
            // head
            float hx = b.Facing > 0 ? p.X + w - 4 : p.X - 8;
            _d.Rect(hx, p.Y + 12, 12, 12, Color.Lerp(info.Body, Color.Black, 0.2f));
            _d.Rect(b.Facing > 0 ? hx + 7 : hx + 2, p.Y + 14, 3, 3, dazed ? Color.White : new Color(255, 230, 100));
            _d.Rect(b.Facing > 0 ? hx + 9 : hx, p.Y + 20, 3, 3, new Color(230, 220, 200));
            if (dazed)
                for (int k = 0; k < 4; k++)
                {
                    float a = t * 5f + k * 1.6f;
                    _d.Rect(p.X + w / 2 + MathF.Cos(a) * 16 - 1.5f, p.Y - 10 + MathF.Sin(a) * 3, 3, 3, new Color(255, 250, 160));
                }
            if (boss.Flipped && !b.Grounded)
                for (int k = 0; k < 3; k++) _d.Rect(p.X + 8 + k * 12, p.Y - 8 - (int)(t * 20 + k) % 3, 3, 3, new Color(255, 250, 160));
            // Crouch tell before a leap: dust puffs and a squat line under the shell.
            if (boss.State == PipBossState.Leap && b.Grounded && boss.Timer > PipBossTuning.LeapTime)
                _d.Rect(p.X - 2, p.Y + h - 2, w + 4, 2, new Color(255, 90, 60));
            DrawRidgesAndStones(world, t);
        }

        private void DrawRidgesAndStones(World world, float t)
        {
            foreach (var s in world.Query<PipShockwaveComponent>())
            {
                var wv = world.GetComponent<PipShockwaveComponent>(s);
                float hgt = wv.Height > 0f ? wv.Height : 10f;
                _d.Triangle(wv.Position.X - 7, wv.Position.Y - hgt, 14, hgt, new Color(240, 200, 120));
                _d.Rect(wv.Position.X - 2, wv.Position.Y - hgt * 0.6f, 4, hgt * 0.6f, new Color(200, 140, 80));
            }
            foreach (var e in world.Query<PipCeilingStoneComponent>())
            {
                var st = world.GetComponent<PipCeilingStoneComponent>(e);
                if (st.State == PipStoneState.Gone)
                {
                    // regrowing: a faint outline
                    _d.Rect(st.Tile.X * 16 + 3, st.Tile.Y * 16, 10, 2, new Color(120, 95, 80, 160));
                    continue;
                }
                var c = st.State == PipStoneState.Shaking ? Color.Lerp(new Color(150, 120, 100), new Color(255, 120, 80), 0.5f + 0.5f * MathF.Sin(t * 30f)) : new Color(150, 120, 100);
                _d.Rect(st.Position.X - 7, st.Position.Y - 7, 14, 14, c);
                _d.Rect(st.Position.X - 5, st.Position.Y - 5, 4, 3, Color.Lerp(c, Color.White, 0.25f));
                _d.Rect(st.Position.X - 7, st.Position.Y + 5, 14, 2, Color.Lerp(c, Color.Black, 0.35f));
                if (st.State == PipStoneState.Hanging)
                    for (int k = 0; k < 3; k++) _d.Rect(st.Position.X - 4 + k * 4, st.Position.Y + 9, 1, 1, new Color(200, 180, 160)); // cracks of dust under a loose stone
            }
        }

        private void DrawShots(World world)
        {
            foreach (var e in world.Query<PipShotComponent>())
            {
                var s = world.GetComponent<PipShotComponent>(e);
                _d.Rect(s.Position.X - 3, s.Position.Y - 3, 6, 6, new Color(120, 70, 40));
                _d.Rect(s.Position.X - 2, s.Position.Y - 2, 2, 2, new Color(230, 190, 120));
            }
        }

        private void DrawHero(World world, float t)
        {
            if (!PipWorld.TryHero(world, out var hero, out var b)) return;
            var h = world.GetComponent<PipHeroComponent>(hero);
            var stats = world.GetComponent<StatsComponent>(hero);
            if (stats.IsInvulnerable && !h.Dead && (int)(t * 20) % 2 == 0) return;
            float w = b.Box.Width, ht = b.Box.Height;
            float squash = h.Squash;
            float sw = w * (1f + squash), sh = ht * (1f - squash);
            var p = new Vector2(b.Pixel.X + (w - sw) / 2f, b.Pixel.Y + (ht - sh));
            int f = b.Facing;
            var body = h.HurtFlash > 0f ? Color.White : PipPalette.Hero;
            if (h.Dead)
            {
                _d.Rect(p.X, p.Y + 4, sw, sh - 4, body);
                _d.Rect(p.X + 3, p.Y + sh - 4, 2, 2, PipPalette.Ink);
                _d.Rect(p.X + sw - 5, p.Y + sh - 4, 2, 2, PipPalette.Ink);
                return;
            }
            var mv = world.TryGetComponent<SideScrollerMovesComponent>(hero, out var m0) ? m0 : default;
            if (mv.State != SideScrollerMoveState.None && mv.State != SideScrollerMoveState.PoundLand) { DrawHeroMove(b, mv, body, h.Coat, t); return; }
            // tail
            float tailWave = MathF.Sin(t * 8f) * 1.5f;
            _d.Rect(f > 0 ? p.X - 5 : p.X + sw, p.Y + sh - 6 + tailWave * 0.3f, 5, 1, PipPalette.HeroEar);
            // ears
            _d.Rect(p.X + 1, p.Y - 3, 4, 4, PipPalette.HeroEar);
            _d.Rect(p.X + sw - 5, p.Y - 3, 4, 4, PipPalette.HeroEar);
            _d.Rect(p.X + 2, p.Y - 2, 2, 2, new Color(240, 170, 160));
            _d.Rect(p.X + sw - 4, p.Y - 2, 2, 2, new Color(240, 170, 160));
            // body (rounded)
            _d.Rect(p.X + 1, p.Y, sw - 2, sh, body);
            _d.Rect(p.X, p.Y + 2, sw, sh - 4, body);
            _d.Rect(f > 0 ? p.X + sw * 0.45f : p.X + 2, p.Y + sh * 0.45f, sw * 0.4f, sh * 0.4f, PipPalette.HeroBelly);
            // eye + nose
            float ex = f > 0 ? p.X + sw - 5 : p.X + 3;
            _d.Rect(ex, p.Y + 4, 2, 3, PipPalette.Ink);
            _d.Rect(f > 0 ? p.X + sw - 1 : p.X - 1, p.Y + 7, 2, 2, new Color(240, 130, 130));
            // feet (run cycle)
            float step = b.Grounded && Math.Abs(b.Velocity.X) > 10f ? MathF.Sin(h.RunCycle) * 2f : 0f;
            _d.Rect(p.X + 2 + step, p.Y + sh - 1, 3, 2, PipPalette.HeroEar);
            _d.Rect(p.X + sw - 5 - step, p.Y + sh - 1, 3, 2, PipPalette.HeroEar);
            // thorn coat: green back with spikes
            if (h.Coat)
            {
                float bx = f > 0 ? p.X - 1 : p.X + sw - 4;
                _d.Rect(bx, p.Y + 1, 5, sh - 3, PipPalette.Coat);
                for (int k = 0; k < 3; k++) _d.Rect(f > 0 ? bx - 2 : bx + 5, p.Y + 2 + k * 4, 2, 2, Color.Lerp(PipPalette.Coat, Color.White, 0.4f));
            }
            if (b.WallSliding) _d.Rect(f > 0 ? p.X + sw : p.X - 1, p.Y + 4, 1, 6, Color.White * 0.6f);
        }

        /// <summary>Pip in a dive (stretched flat, arms ahead), a belly slide (flat on the ground) or a pound (curled ball).</summary>
        private void DrawHeroMove(SideScrollerBodyComponent b, SideScrollerMovesComponent mv, Color body, bool coat, float t)
        {
            int f = b.Facing;
            var c = b.Center;
            if (mv.State == SideScrollerMoveState.Dive || mv.State == SideScrollerMoveState.Slide)
            {
                bool slide = mv.State == SideScrollerMoveState.Slide;
                float w = 18f, hh = slide ? 8f : 9f;
                float x = c.X - w / 2f, y = slide ? b.Bottom - hh : c.Y - hh / 2f;
                _d.Rect(x + 1, y, w - 2, hh, body);
                _d.Rect(x, y + 1, w, hh - 2, body);
                _d.Rect(f > 0 ? x + 4 : x + 4, y + hh - 3, w - 8, 3, PipPalette.HeroBelly);
                // ears swept back, arms ahead, tail behind
                float back = f > 0 ? x - 1 : x + w - 3;
                _d.Rect(back, y - 2, 4, 3, PipPalette.HeroEar);
                _d.Rect(f > 0 ? x + w : x - 3, y + 2, 3, 2, PipPalette.HeroEar);
                _d.Rect(f > 0 ? x - 6 : x + w, y + hh / 2f, 6, 1, PipPalette.HeroEar);
                _d.Rect(f > 0 ? x + w - 5 : x + 3, y + 2, 2, 2, PipPalette.Ink);
                if (coat) _d.Rect(x + 3, y - 1, w - 6, 2, PipPalette.Coat);
                if (!slide) for (int k = 0; k < 3; k++) _d.Rect(f > 0 ? x - 10 - k * 4 : x + w + 4 + k * 4, y + 1 + k * 3, 3, 1, Color.White * 0.5f);
                return;
            }
            // pound: a curled ball that spins during the hang, with speed lines while dropping
            float r = 7f;
            float spin = mv.State == SideScrollerMoveState.PoundHang ? mv.Time * 40f : 0f;
            _d.Rect(c.X - r, c.Y - r + 1, r * 2, r * 2 - 2, body);
            _d.Rect(c.X - r + 1, c.Y - r, r * 2 - 2, r * 2, body);
            var ear = new Vector2(MathF.Cos(spin), MathF.Sin(spin)) * 5f;
            _d.Rect(c.X - ear.X - 2, c.Y - 6 - ear.Y * 0.3f, 4, 3, PipPalette.HeroEar);
            _d.Rect(c.X - 3, c.Y + 1, 6, 4, PipPalette.HeroBelly);
            if (coat) _d.Rect(c.X - 5, c.Y - r, 10, 2, PipPalette.Coat);
            if (mv.State == SideScrollerMoveState.PoundFall)
                for (int k = -1; k <= 1; k++) _d.Rect(c.X + k * 5, c.Y - r - 10, 1, 7, Color.White * 0.55f);
        }

        private void DrawMote(World world, float t)
        {
            if (!PipWorld.TryMote(world, out _, out var c)) return;
            float pulse = 1f + 0.1f * MathF.Sin(t * 6f);
            _d.Dot(c.Position, 12f * pulse, PipPalette.MoteGlow * 0.45f);
            if (c.IsThrown)
            {
                var back = c.Velocity;
                if (back.LengthSquared() > 1f) { back.Normalize(); for (int k = 1; k <= 3; k++) _d.Dot(c.Position - back * k * 5f, 4f - k, PipPalette.MoteGlow * (0.5f - k * 0.12f)); }
            }
            _d.Diamond(c.Position, 6f * pulse, PipPalette.Mote);
            _d.Rect(c.Position.X - 1, c.Position.Y - 1, 2, 2, Color.White);
            // leaf
            _d.Rect(c.Position.X, c.Position.Y - 6, 2, 2, new Color(120, 200, 90));
        }

        private void DrawParticles(World world)
        {
            foreach (var e in world.Query<PipParticleComponent>())
            {
                var p = world.GetComponent<PipParticleComponent>(e);
                float k = Math.Clamp(p.Life / Math.Max(0.01f, p.MaxLife), 0f, 1f);
                float s = p.Size * (0.5f + 0.5f * k);
                _d.Rect(p.Position.X - s / 2, p.Position.Y - s / 2, s, s, p.Color * Math.Min(1f, k * 1.5f));
            }
        }
    }
}
