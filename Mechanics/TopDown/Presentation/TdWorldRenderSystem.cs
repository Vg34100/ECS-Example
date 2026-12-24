using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>Draws the area (tiles), pickups, enemies, the hero and effects through the camera. Programmer art.</summary>
    public sealed partial class TdWorldRenderSystem : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly CameraSystem _camera;
        private readonly SpriteBatch _batch;
        private readonly TdPaint _p;
        private float _time;

        public TdWorldRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _device = device;
            _camera = camera;
            _batch = new SpriteBatch(device);
            _p = new TdPaint(_batch, WhitePixel.For(device));
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            var session = TdQuery.Session(world);
            if (session == null || session.Grid == null || session.Screen == TdScreen.Title) return;
            _time = (float)(DateTime.Now.TimeOfDay.TotalSeconds % 1000.0);
            if (session.Save != null) _time = session.Save.PlaySeconds;
            _p.Pixel = WhitePixel.For(_device);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, _camera.GetViewMatrix(world));
            var view = ViewRect(world);
            DrawTiles(session, view);
            DrawPowerGround(world, session, view);
            DrawGimmickGround(world, session);
            DrawBossGroundTells(world);
            DrawProps(world, session);
            DrawPickups(world);
            DrawSeeds(world);
            DrawEnemies(world, session);
            DrawPlayer(world, session);
            DrawShots(world);
            DrawGimmickOverlay(world, session);
            DrawPowerOverlay(world, session);
            DrawPitchOverlay(world, session, view);
            DrawFx(world);
            _batch.End();
        }

        private static Rectangle ViewRect(World world)
        {
            var topLeft = CameraSystem.ScreenToWorld(world, Vector2.Zero);
            var bottomRight = CameraSystem.ScreenToWorld(world, new Vector2(Game1.VirtualWidth, Game1.VirtualHeight));
            return new Rectangle((int)topLeft.X - 16, (int)topLeft.Y - 16, (int)(bottomRight.X - topLeft.X) + 32, (int)(bottomRight.Y - topLeft.Y) + 32);
        }

        // ------------------------------------------------------------------ palette

        private struct Palette
        {
            public Color Floor, FloorDot, Path, Wall, WallTop, WallDark, Water, Accent;
        }

        private static Palette PaletteFor(TdTheme theme) => theme switch
        {
            TdTheme.Cellar => new Palette
            {
                Floor = new Color(96, 76, 60), FloorDot = new Color(110, 88, 70), Path = new Color(120, 98, 76),
                Wall = new Color(120, 72, 50), WallTop = new Color(150, 96, 66), WallDark = new Color(70, 40, 30),
                Water = new Color(50, 80, 120), Accent = new Color(230, 170, 80),
            },
            TdTheme.Mire => new Palette
            {
                Floor = new Color(60, 88, 80), FloorDot = new Color(70, 100, 90), Path = new Color(84, 110, 96),
                Wall = new Color(50, 70, 76), WallTop = new Color(76, 104, 108), WallDark = new Color(26, 38, 44),
                Water = new Color(46, 96, 90), Accent = new Color(170, 220, 140),
            },
            TdTheme.Mill => new Palette
            {
                Floor = new Color(92, 96, 104), FloorDot = new Color(104, 108, 116), Path = new Color(120, 110, 92),
                Wall = new Color(96, 78, 60), WallTop = new Color(128, 104, 78), WallDark = new Color(52, 42, 34),
                Water = new Color(52, 92, 130), Accent = new Color(210, 200, 170),
            },
            TdTheme.Lamp or TdTheme.Beast => PitchThemePalette(theme),
            TdTheme.Interior => new Palette
            {
                Floor = new Color(150, 120, 90), FloorDot = new Color(140, 110, 84), Path = new Color(160, 130, 98),
                Wall = new Color(110, 84, 64), WallTop = new Color(140, 108, 80), WallDark = new Color(60, 44, 34),
                Water = new Color(60, 100, 160), Accent = new Color(240, 200, 120),
            },
            _ => new Palette
            {
                Floor = new Color(98, 160, 76), FloorDot = new Color(110, 176, 84), Path = new Color(196, 174, 120),
                Wall = new Color(128, 124, 116), WallTop = new Color(160, 156, 146), WallDark = new Color(80, 76, 72),
                Water = new Color(60, 120, 200), Accent = new Color(255, 230, 120),
            },
        };

        // ------------------------------------------------------------------ tiles

        private Color[,] _tint;
        private TdAreaDef _tintArea;

        /// <summary>Open maps: each region's ground color, blended over a few tiles at the borders (cached per area).</summary>
        private Color[,] RegionTint(TdSession session)
        {
            if (_tintArea == session.Area && _tint != null) return _tint;
            _tintArea = session.Area;
            int w = session.Width, h = session.Height;
            _tint = new Color[w, h];
            var raw = new Color?[w, h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    raw[x, y] = session.Area.RegionAt(new Point(x, y))?.Tint;
            // A 9x9 box blur: borders fade over about four tiles each way.
            const int Radius = 4;
            var fallback = PaletteFor(session.Area.Theme).Floor;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0; int n = 0;
                    for (int oy = -Radius; oy <= Radius; oy++)
                        for (int ox = -Radius; ox <= Radius; ox++)
                        {
                            int sx = Math.Clamp(x + ox, 0, w - 1), sy = Math.Clamp(y + oy, 0, h - 1);
                            var c = raw[sx, sy] ?? fallback;
                            r += c.R; g += c.G; b += c.B; n++;
                        }
                    _tint[x, y] = new Color((int)(r / n), (int)(g / n), (int)(b / n));
                }
            return _tint;
        }

        private void DrawTiles(TdSession session, Rectangle view)
        {
            var pal = PaletteFor(session.Area.Theme);
            var tint = session.IsOpen ? RegionTint(session) : null;
            int x0 = Math.Max(0, view.Left / TdTiles.Size), y0 = Math.Max(0, view.Top / TdTiles.Size);
            int x1 = Math.Min(session.Width - 1, view.Right / TdTiles.Size), y1 = Math.Min(session.Height - 1, view.Bottom / TdTiles.Size);
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    var room = TdAreaDef.RoomOfTile(new Point(tx, ty));
                    if (!session.Area.HasRoom(room)) { _p.Rect(tx * 16, ty * 16, 16, 16, Color.Black); continue; }
                    var tilePal = pal;
                    if (tint != null) { tilePal.Floor = tint[tx, ty]; tilePal.FloorDot = TdPaint.Shade(tint[tx, ty], 1.1f); }
                    if (session.Pow.Withered) WitherPalette(ref tilePal);
                    PitchPalette(session, ref tilePal, tx, ty);
                    char c = session.Tile(tx, ty);
                    if (TdTiles.IsProp(c)) c = Gimmicks.TdProps.Under(session, new Point(tx, ty)); // the prop itself is drawn by DrawProps
                    if (!DrawPitchTile(session, tilePal, tx, ty, c) && !DrawGimmickTile(session, tilePal, tx, ty, c) && !DrawPowerTile(session, tilePal, tx, ty, c)) DrawTile(session, tilePal, tx, ty, c);
                }
        }

        private void Ground(Palette pal, float x, float y, int tx, int ty)
        {
            _p.Rect(x, y, 16, 16, pal.Floor);
            for (int i = 0; i < 3; i++)
            {
                float h = TdPaint.Hash(tx, ty, i);
                if (h < 0.5f) continue;
                _p.Rect(x + (int)(TdPaint.Hash(tx, ty, i + 7) * 14), y + (int)(TdPaint.Hash(tx, ty, i + 13) * 14), 2, 1, pal.FloorDot);
            }
        }

        private void DrawTile(TdSession session, Palette pal, int tx, int ty, char c)
        {
            float x = tx * 16, y = ty * 16;
            switch (c)
            {
                case TdTiles.Path:
                    _p.Rect(x, y, 16, 16, pal.Path);
                    if (TdPaint.Hash(tx, ty, 3) > 0.6f) _p.Rect(x + 4 + (int)(TdPaint.Hash(tx, ty) * 8), y + 6, 2, 2, TdPaint.Shade(pal.Path, 0.85f));
                    break;
                case TdTiles.Flowers:
                    Ground(pal, x, y, tx, ty);
                    for (int i = 0; i < 3; i++)
                    {
                        var col = i == 0 ? new Color(250, 240, 120) : i == 1 ? new Color(240, 120, 150) : new Color(250, 250, 250);
                        float fx = x + 2 + (int)(TdPaint.Hash(tx, ty, i + 20) * 11), fy = y + 2 + (int)(TdPaint.Hash(tx, ty, i + 30) * 11);
                        _p.Rect(fx, fy, 2, 2, col);
                    }
                    break;
                case TdTiles.Wall:
                case TdTiles.Cracked:
                case TdTiles.Brittle:
                    DrawWall(session, pal, tx, ty, x, y, c);
                    break;
                case TdTiles.Tree:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 6, y + 10, 4, 6, new Color(90, 60, 40));
                    _p.Disc(new Vector2(x + 8, y + 7), 7.5f, new Color(40, 100, 50));
                    _p.Disc(new Vector2(x + 7, y + 5), 4.5f, new Color(60, 130, 64));
                    _p.Rect(x + 5, y + 3, 2, 2, new Color(90, 160, 90));
                    break;
                case TdTiles.Water:
                {
                    _p.Rect(x, y, 16, 16, pal.Water);
                    float wave = (_time * 1.5f + tx * 0.7f + ty * 0.3f) % 4f;
                    _p.Rect(x + 2 + (int)(wave * 2), y + 4 + (tx + ty) % 3 * 3, 4, 1, TdPaint.Shade(pal.Water, 1.35f));
                    // shore line where water meets land
                    if (session.Tile(tx, ty - 1) != TdTiles.Water && session.Tile(tx, ty - 1) != TdTiles.Bridge) _p.Rect(x, y, 16, 2, TdPaint.Shade(pal.Water, 0.7f));
                    break;
                }
                case TdTiles.Pit:
                    _p.Rect(x, y, 16, 16, new Color(8, 6, 10));
                    if (session.Tile(tx, ty - 1) != TdTiles.Pit) _p.Rect(x, y, 16, 3, TdPaint.Shade(pal.Floor, 0.45f));
                    break;
                case TdTiles.Bush:
                case TdTiles.BushStairs:
                    Ground(pal, x, y, tx, ty);
                    _p.Disc(new Vector2(x + 8, y + 9), 6.5f, new Color(36, 110, 50));
                    _p.Disc(new Vector2(x + 7, y + 7), 4f, new Color(60, 150, 70));
                    _p.Rect(x + 5, y + 5, 2, 1, new Color(110, 190, 110));
                    break;
                case TdTiles.Grass:
                    Ground(pal, x, y, tx, ty);
                    for (int i = 0; i < 4; i++)
                    {
                        float gx = x + 1 + i * 4, gy = y + 4 + (i % 2) * 5;
                        _p.Rect(gx, gy, 1, 6, new Color(50, 120, 50));
                        _p.Rect(gx + 1, gy - 2, 1, 8, new Color(70, 150, 60));
                        _p.Rect(gx + 2, gy + 1, 1, 5, new Color(50, 120, 50));
                    }
                    break;
                case TdTiles.Ledge:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x, y + 8, 16, 8, TdPaint.Shade(pal.Floor, 0.62f));
                    _p.Rect(x, y + 7, 16, 2, TdPaint.Shade(pal.Floor, 1.18f));
                    for (int i = 0; i < 4; i++) _p.Rect(x + 1 + i * 4, y + 11, 2, 1, TdPaint.Shade(pal.Floor, 0.45f));
                    break;
                case TdTiles.Post:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 5, y + 3, 6, 12, new Color(120, 80, 50));
                    _p.Rect(x + 5, y + 3, 6, 2, new Color(160, 112, 70));
                    _p.Rect(x + 4, y + 7, 8, 2, new Color(200, 200, 120));
                    break;
                case TdTiles.Bridge:
                    _p.Rect(x, y, 16, 16, pal.Water);
                    for (int i = 0; i < 4; i++) _p.Rect(x, y + i * 4, 16, 3, new Color(150, 110, 70));
                    _p.Rect(x, y, 1, 16, new Color(90, 60, 40)); _p.Rect(x + 15, y, 1, 16, new Color(90, 60, 40));
                    break;
                case TdTiles.Locked:
                    _p.Rect(x, y, 16, 16, pal.WallDark);
                    _p.Rect(x + 1, y + 1, 14, 15, new Color(130, 84, 48));
                    _p.Rect(x + 1, y + 7, 14, 1, new Color(90, 56, 30));
                    _p.Rect(x + 6, y + 5, 4, 4, new Color(230, 200, 90));
                    _p.Rect(x + 7, y + 6, 2, 4, new Color(40, 30, 20));
                    break;
                case TdTiles.GreatDoor:
                    _p.Rect(x, y, 16, 16, pal.WallDark);
                    _p.Rect(x + 1, y + 1, 14, 15, new Color(150, 40, 50));
                    _p.Outline(x + 1, y + 1, 14, 15, new Color(230, 190, 80));
                    _p.Diamond(new Vector2(x + 8, y + 8), 4, 5, new Color(240, 210, 100));
                    _p.Rect(x + 7, y + 7, 2, 3, new Color(40, 20, 20));
                    break;
                case TdTiles.Shutter:
                    _p.Rect(x, y, 16, 16, pal.WallDark);
                    for (int i = 0; i < 4; i++) _p.Rect(x + 1 + i * 4, y, 2, 16, new Color(150, 150, 160));
                    _p.Rect(x, y + 7, 16, 2, new Color(110, 110, 120));
                    break;
                case TdTiles.ShutterOpen:
                    Ground(pal, x, y, tx, ty);
                    _p.Outline(x, y, 16, 16, TdPaint.Shade(pal.Floor, 0.8f));
                    break;
                case TdTiles.Switch:
                case TdTiles.SwitchOn:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 3, y + 10, 10, 4, new Color(90, 90, 100));
                    _p.Disc(new Vector2(x + 8, y + 8), 4f, c == TdTiles.SwitchOn ? new Color(90, 180, 255) : new Color(220, 70, 60));
                    _p.Rect(x + 6, y + 6, 2, 1, Color.White * 0.8f);
                    break;
                case TdTiles.Stairs:
                    _p.Rect(x, y, 16, 16, new Color(40, 34, 30));
                    for (int i = 0; i < 4; i++) _p.Rect(x + 1, y + 2 + i * 3, 14, 2, new Color(100 - i * 15, 90 - i * 14, 80 - i * 12));
                    break;
                case TdTiles.Sign:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 7, y + 9, 2, 6, new Color(100, 70, 40));
                    _p.Rect(x + 2, y + 3, 12, 7, new Color(170, 130, 80));
                    _p.Rect(x + 4, y + 5, 8, 1, new Color(100, 70, 40)); _p.Rect(x + 4, y + 7, 6, 1, new Color(100, 70, 40));
                    break;
                case TdTiles.HouseWall:
                    _p.Rect(x, y, 16, 16, new Color(210, 190, 150));
                    _p.Rect(x, y + 15, 16, 1, new Color(150, 130, 100));
                    if ((tx + ty) % 3 == 0) { _p.Rect(x + 4, y + 4, 8, 7, new Color(80, 120, 160)); _p.Rect(x + 7, y + 4, 2, 7, new Color(210, 190, 150)); }
                    break;
                case TdTiles.Roof:
                    _p.Rect(x, y, 16, 16, new Color(160, 70, 60));
                    for (int i = 0; i < 4; i++) _p.Rect(x, y + 3 + i * 4, 16, 1, new Color(120, 50, 44));
                    break;
                case TdTiles.Pedestal:
                {
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 1, y + 6, 14, 10, new Color(170, 170, 180));
                    _p.Rect(x + 1, y + 6, 14, 2, new Color(210, 210, 220));
                    int stones = session.Save?.Wardstones ?? 0;
                    for (int i = 0; i < 2; i++)
                    {
                        var col = i < stones ? new Color(190, 120, 255) : new Color(70, 60, 80);
                        _p.Diamond(new Vector2(x + 5 + i * 6, y + 11), 2, 3, col);
                    }
                    if (stones >= 2) _p.Disc(new Vector2(x + 8, y + 3), 2f + MathF.Sin(_time * 4f), new Color(220, 180, 255) * 0.8f);
                    break;
                }
                case TdTiles.Statue:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 3, y + 11, 10, 4, new Color(120, 120, 130));
                    _p.Rect(x + 5, y + 4, 6, 8, new Color(160, 160, 170));
                    _p.Disc(new Vector2(x + 8, y + 4), 3f, new Color(170, 170, 180));
                    break;
                case TdTiles.Chest:
                case TdTiles.ChestOpen:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 2, y + 5, 12, 10, new Color(150, 96, 50));
                    _p.Outline(x + 2, y + 5, 12, 10, new Color(90, 56, 30));
                    if (c == TdTiles.Chest)
                    {
                        _p.Rect(x + 2, y + 8, 12, 1, new Color(90, 56, 30));
                        _p.Rect(x + 7, y + 8, 2, 3, new Color(240, 210, 90));
                    }
                    else _p.Rect(x + 3, y + 6, 10, 3, new Color(30, 20, 14));
                    break;
                case TdTiles.Npc:
                    Ground(pal, x, y, tx, ty);
                    session.Npcs.TryGetValue(new Point(tx, ty), out var npc);
                    DrawPerson(new Vector2(x + 8, y + 9), NpcColor(npc), new Color(240, 200, 160), Vector2.UnitY, 0f);
                    break;
                case TdTiles.Ware:
                {
                    _p.Rect(x, y, 16, 16, pal.Floor);
                    _p.Rect(x + 1, y + 8, 14, 7, new Color(120, 80, 50));
                    if (session.Wares.TryGetValue(new Point(tx, ty), out var ware) && TdRules.WareAvailable(session, new Point(tx, ty), ware))
                    {
                        var (kind, _) = TdRules.ParseWare(ware);
                        DrawItemIcon(kind, new Vector2(x + 8, y + 6));
                    }
                    break;
                }
                default:
                    Ground(pal, x, y, tx, ty);
                    break;
            }
        }

        private void DrawWall(TdSession session, Palette pal, int tx, int ty, float x, float y, char c)
        {
            bool openBelow = !TdTiles.BlocksPlayer(session.Tile(tx, ty + 1)) || session.Tile(tx, ty + 1) == TdTiles.Water;
            Color baseC = c == TdTiles.Brittle ? TdPaint.Shade(pal.WallTop, 1.08f) : pal.Wall;
            _p.Rect(x, y, 16, 16, baseC);
            if (openBelow)
            {
                // front face
                _p.Rect(x, y + 10, 16, 6, pal.WallDark);
                _p.Rect(x, y + 10, 16, 1, TdPaint.Shade(pal.WallDark, 1.3f));
            }
            if (session.Area.Theme == TdTheme.Cellar || session.Area.Theme == TdTheme.Interior || session.Area.Theme == TdTheme.Mill)
            {
                // bricks
                for (int row = 0; row < (openBelow ? 2 : 4); row++)
                {
                    float off = row % 2 == 0 ? 0 : 4;
                    _p.Rect(x, y + row * 4 + 3, 16, 1, pal.WallDark);
                    _p.Rect(x + off + 7, y + row * 4, 1, 3, pal.WallDark);
                }
            }
            else
            {
                if (TdPaint.Hash(tx, ty, 5) > 0.5f) _p.Rect(x + 3, y + 3, 4, 2, pal.WallTop);
                if (TdPaint.Hash(tx, ty, 6) > 0.6f) _p.Rect(x + 9, y + 6, 3, 2, TdPaint.Shade(pal.Wall, 0.85f));
            }
            if (c == TdTiles.Cracked)
            {
                var dark = new Color(30, 26, 24);
                _p.Line(new Vector2(x + 4, y + 2), new Vector2(x + 8, y + 7), dark);
                _p.Line(new Vector2(x + 8, y + 7), new Vector2(x + 6, y + 12), dark);
                _p.Line(new Vector2(x + 8, y + 7), new Vector2(x + 12, y + 9), dark);
            }
            else if (c == TdTiles.Brittle)
            {
                var dark = TdPaint.Shade(pal.Wall, 0.6f);
                _p.Outline(x + 1, y + 1, 14, 14, dark);
                _p.Line(new Vector2(x + 3, y + 3), new Vector2(x + 13, y + 13), dark);
                _p.Line(new Vector2(x + 13, y + 3), new Vector2(x + 3, y + 13), dark);
            }
        }

        private static Color NpcColor(string id) => id switch
        {
            TdWorld.ElderId => new Color(150, 110, 200),
            TdWorld.FisherId => new Color(70, 130, 190),
            TdWorld.ScoutId => new Color(200, 150, 60),
            TdWorld.ShopkeeperId => new Color(200, 90, 90),
            TdWorld.HermitId => new Color(120, 120, 120),
            _ => new Color(160, 160, 160),
        };

        /// <summary>A small person: body, head, eyes toward <paramref name="facing"/>.</summary>
        private void DrawPerson(Vector2 center, Color body, Color skin, Vector2 facing, float bob)
        {
            _p.Ellipse(center + new Vector2(0, 6), 5, 2, new Color(0, 0, 0, 70));
            _p.Rect(center.X - 4, center.Y - 2 + bob, 8, 7, body);
            _p.Rect(center.X - 4, center.Y + 4 + bob, 8, 1, TdPaint.Shade(body, 0.7f));
            _p.Rect(center.X - 3, center.Y - 7 + bob, 6, 5, skin);
            if (facing.Y >= -0.3f)
            {
                float ex = MathF.Round(facing.X * 1.5f);
                _p.Rect(center.X - 2 + ex, center.Y - 5 + bob, 1, 1, Color.Black);
                _p.Rect(center.X + 1 + ex, center.Y - 5 + bob, 1, 1, Color.Black);
            }
        }

        // ------------------------------------------------------------------ items

        public void DrawItemIcon(string kind, Vector2 c)
        {
            switch (kind)
            {
                case "boots":
                    _p.Rect(c.X - 4, c.Y - 3, 3, 6, new Color(150, 90, 50)); _p.Rect(c.X - 4, c.Y + 2, 5, 2, new Color(110, 60, 30));
                    _p.Rect(c.X + 1, c.Y - 3, 3, 6, new Color(150, 90, 50)); _p.Rect(c.X + 1, c.Y + 2, 5, 2, new Color(110, 60, 30));
                    _p.Rect(c.X - 4, c.Y - 3, 8, 1, new Color(240, 220, 120));
                    break;
                case "hook":
                    _p.Line(c + new Vector2(-4, 4), c + new Vector2(3, -3), new Color(80, 160, 70), 2);
                    _p.Rect(c.X + 2, c.Y - 5, 3, 3, new Color(220, 220, 200));
                    break;
                case "seeds":
                case "seedrefill":
                    _p.Disc(c, 3.5f, new Color(230, 120, 50)); _p.Rect(c.X - 1, c.Y - 6, 2, 3, new Color(80, 160, 60));
                    break;
                case "piece":
                    _p.Heart(c - new Vector2(3.5f, 3), 1f, new Color(240, 60, 80), new Color(90, 40, 50), 0.5f);
                    break;
                case "container":
                case "heart":
                case "tonic":
                    if (kind == "tonic") { _p.Rect(c.X - 2, c.Y - 4, 4, 2, new Color(200, 200, 200)); _p.Rect(c.X - 3, c.Y - 2, 6, 6, new Color(240, 80, 110)); }
                    else _p.Heart(c - new Vector2(3.5f, 3), 1f, new Color(240, 60, 80), new Color(90, 40, 50));
                    break;
                case "key":
                    _p.Rect(c.X - 4, c.Y - 2, 4, 4, new Color(200, 200, 210)); _p.Rect(c.X - 3, c.Y - 1, 2, 2, Color.Black * 0.5f);
                    _p.Rect(c.X, c.Y - 1, 5, 2, new Color(200, 200, 210)); _p.Rect(c.X + 3, c.Y + 1, 1, 2, new Color(200, 200, 210));
                    break;
                case "greatkey":
                    _p.Rect(c.X - 5, c.Y - 3, 5, 6, new Color(230, 190, 70)); _p.Rect(c.X - 4, c.Y - 1, 2, 2, new Color(150, 40, 50));
                    _p.Rect(c.X, c.Y - 1, 6, 2, new Color(230, 190, 70)); _p.Rect(c.X + 3, c.Y + 1, 1, 3, new Color(230, 190, 70)); _p.Rect(c.X + 5, c.Y + 1, 1, 2, new Color(230, 190, 70));
                    break;
                case "stone":
                    _p.Diamond(c, 4, 6, new Color(180, 110, 250)); _p.Rect(c.X - 1, c.Y - 3, 1, 2, Color.White * 0.8f);
                    break;
                case "glints":
                    _p.Diamond(c, 3, 5, new Color(255, 220, 110));
                    break;
                case "heft": // a charm: half feather, half stone
                    _p.Disc(c, 4.5f, new Color(150, 150, 160));
                    _p.Rect(c.X, c.Y - 4, 4, 8, new Color(235, 245, 255));
                    _p.Rect(c.X - 1, c.Y - 7, 2, 3, new Color(200, 170, 90));
                    break;
                case "swap":
                    _p.Line(c + new Vector2(-4, 5), c + new Vector2(3, -4), new Color(150, 110, 70), 2);
                    _p.Disc(c + new Vector2(3, -4), 2.5f, new Color(200, 170, 255));
                    break;
                case "bind":
                    _p.Ring(c, 4f, new Color(110, 200, 90), 2f, 12);
                    _p.Rect(c.X + 2, c.Y + 2, 3, 3, new Color(70, 140, 60));
                    break;
                default:
                    DrawPitchItemIcon(kind, c);
                    break;
            }
        }

        private void DrawPickups(World world)
        {
            foreach (var e in world.Query<TdPickupComponent, PositionComponent>())
            {
                var pk = world.GetComponent<TdPickupComponent>(e);
                var c = world.GetComponent<PositionComponent>(e).Value;
                if (pk.Lifetime > 0f && pk.Lifetime - pk.Age < 2f && (int)(pk.Age * 12) % 2 == 0) continue; // blink before vanishing
                float pop = pk.Age < 0.25f ? -MathF.Sin(pk.Age / 0.25f * MathF.PI) * 6f : 0f;
                float bob = MathF.Sin(_time * 4f + e.Id) * (pk.Lifetime > 0f ? 0.5f : 1.2f);
                _p.Ellipse(c + new Vector2(0, 4), 3.5f, 1.5f, new Color(0, 0, 0, 80));
                var at = c + new Vector2(0, pop + bob - 2);
                switch (pk.Kind)
                {
                    case TdPickupKind.Glint: _p.Diamond(at, 2.5f, 4f, new Color(120, 230, 255)); _p.Rect(at.X - 1, at.Y - 2, 1, 1, Color.White); break;
                    case TdPickupKind.GlintFive: _p.Diamond(at, 3.5f, 5f, new Color(255, 210, 90)); _p.Rect(at.X - 1, at.Y - 3, 1, 2, Color.White); break;
                    case TdPickupKind.Heart: DrawItemIcon("heart", at); break;
                    case TdPickupKind.Seeds: DrawItemIcon("seeds", at); break;
                    case TdPickupKind.SmallKey: DrawItemIcon("key", at); break;
                    case TdPickupKind.HeartPiece: DrawItemIcon("piece", at); break;
                    case TdPickupKind.HeartContainer: _p.Heart(at - new Vector2(7, 6), 2f, new Color(240, 60, 80), new Color(90, 40, 50)); break;
                    case TdPickupKind.Wardstone: DrawItemIcon("stone", at); _p.Ring(at, 8f + MathF.Sin(_time * 3f) * 1.5f, new Color(200, 150, 255) * 0.6f); break;
                }
            }
        }

        private void DrawSeeds(World world)
        {
            foreach (var e in world.Query<TdSeedComponent, PositionComponent>())
            {
                var seed = world.GetComponent<TdSeedComponent>(e);
                var c = world.GetComponent<PositionComponent>(e).Value;
                float fuse = Math.Max(0f, seed.Fuse);
                float rate = fuse < 0.5f ? 16f : fuse < 1f ? 8f : 4f;
                bool flash = (int)(_time * rate) % 2 == 0;
                float swell = 1f + (1f - fuse / TdTuning.SeedFuse) * 0.35f;
                _p.Ellipse(c + new Vector2(0, 4), 4, 1.5f, new Color(0, 0, 0, 90));
                _p.Disc(c, 4f * swell, flash ? new Color(255, 230, 180) : new Color(220, 100, 40));
                _p.Rect(c.X - 1, c.Y - 7 * swell, 2, 3, new Color(80, 160, 60));
                // reach preview while it burns
                _p.Ring(c, TdTuning.SeedRadius, new Color(255, 160, 80) * (flash ? 0.35f : 0.15f));
            }
        }

        // ------------------------------------------------------------------ enemies

        private void DrawEnemies(World world, TdSession session)
        {
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>())
            {
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                var r = TdQuery.Bounds(world, e);
                var recipe = TdEnemyRecipes.Get(enemy.Kind);
                Vector2 c = r.Center.ToVector2();
                bool flash = enemy.Flash > 0f && (int)(enemy.Flash * 40) % 2 == 0;
                bool stunned = world.HasComponent<ActionLockComponent>(e) && !world.HasComponent<SurfaceCycleComponent>(e);
                float tell = TellAmount(world, e);
                Vector2 shake = tell > 0f ? new Vector2(MathF.Sin(_time * 70f) * 0.8f * tell, 0) : Vector2.Zero;
                Color body = flash ? Color.White : HushTint(session, e, recipe.Color);
                if (tell > 0f && !flash) body = TdPaint.Mix(body, new Color(255, 80, 60), 0.35f + 0.35f * MathF.Sin(_time * 30f));
                if (enemy.Dying) body = Color.White * (enemy.DeathTimer / 0.22f);
                c += shake;

                switch (enemy.Kind)
                {
                    case TdEnemyKind.Mossling:
                    {
                        float squash = tell > 0f ? 1.5f : MathF.Abs(MathF.Sin(enemy.AnimTime * 6f));
                        Shadow(c, r.Width);
                        _p.Ellipse(c + new Vector2(0, 1 + squash), r.Width / 2f + squash * 0.6f, r.Height / 2f - squash * 0.5f, body);
                        _p.Rect(c.X - 3, c.Y - 1, 2, 2, Color.Black); _p.Rect(c.X + 1, c.Y - 1, 2, 2, Color.Black);
                        _p.Rect(c.X - 4, c.Y - 4, 3, 1, TdPaint.Shade(body, 1.3f));
                        break;
                    }
                    case TdEnemyKind.Beetle:
                    case TdEnemyKind.BrambleBeetle:
                        DrawBeetle(world, e, enemy, c, r, body, tell);
                        break;
                    case TdEnemyKind.Grindback:
                        DrawGrindback(world, e, c, r, body, tell);
                        break;
                    case TdEnemyKind.HushWarden:
                        DrawWarden(world, e, c, r, body, tell);
                        break;
                    case TdEnemyKind.Spitter:
                    {
                        float swell = tell > 0f ? 1f + tell * 0.4f : 1f;
                        Shadow(c, r.Width);
                        _p.Rect(c.X - 6, c.Y + 2, 12, 4, new Color(60, 120, 50));
                        _p.Disc(c - new Vector2(0, 1), 5f * swell, body);
                        var aim = enemy.Facing;
                        _p.Disc(c - new Vector2(0, 1) + aim * 4f * swell, 2f, new Color(40, 20, 30));
                        break;
                    }
                    case TdEnemyKind.Shellback:
                    {
                        Shadow(c, r.Width);
                        _p.Disc(c, 6f, stunned ? TdPaint.Shade(body, 0.7f) : body);
                        _p.Disc(c - new Vector2(1, 2), 3f, TdPaint.Shade(body, 1.25f));
                        if (world.TryGetComponent<FrontGuardComponent>(e, out var guard) && !stunned)
                        {
                            var f = guard.Facing;
                            var side = new Vector2(-f.Y, f.X);
                            for (int i = -4; i <= 4; i++) _p.Rect(c.X + f.X * 8 + side.X * i - 1, c.Y + f.Y * 8 + side.Y * i - 1, 3, 3, new Color(220, 220, 230));
                        }
                        break;
                    }
                    case TdEnemyKind.Flitter:
                    {
                        float flap = MathF.Sin(enemy.AnimTime * 22f) * 3f;
                        _p.Ellipse(c + new Vector2(0, 9), 3, 1, new Color(0, 0, 0, 70));
                        _p.Rect(c.X - 7, c.Y - 2 + flap, 5, 3, TdPaint.Shade(body, 0.8f));
                        _p.Rect(c.X + 2, c.Y - 2 + flap, 5, 3, TdPaint.Shade(body, 0.8f));
                        _p.Disc(c, 3.5f, body);
                        _p.Rect(c.X - 2, c.Y - 1, 1, 1, new Color(255, 240, 120)); _p.Rect(c.X + 1, c.Y - 1, 1, 1, new Color(255, 240, 120));
                        break;
                    }
                    case TdEnemyKind.Burrower:
                    {
                        var cycle = world.TryGetComponent<SurfaceCycleComponent>(e, out var cy) ? cy : default;
                        if (cycle.Phase == SurfacePhase.Hidden)
                        {
                            _p.Ellipse(c + new Vector2(0, 3), 5, 2.5f, new Color(110, 80, 50));
                            _p.Rect(c.X - 2, c.Y + 1, 4, 1, new Color(140, 110, 70));
                            break;
                        }
                        float up = cycle.Phase == SurfacePhase.Rising ? cycle.PhaseProgress : cycle.Phase == SurfacePhase.Sinking ? 1f - cycle.PhaseProgress : 1f;
                        _p.Ellipse(c + new Vector2(0, 4), 7, 3, new Color(110, 80, 50));
                        float h = 9f * up;
                        _p.Rect(c.X - 5, c.Y + 4 - h, 10, h, body);
                        if (up > 0.6f)
                        {
                            _p.Rect(c.X - 3, c.Y + 4 - h + 2, 2, 2, Color.Black); _p.Rect(c.X + 1, c.Y + 4 - h + 2, 2, 2, Color.Black);
                            _p.Rect(c.X - 2, c.Y + 4 - h + 5, 4, 1 + tell * 2, new Color(60, 20, 20));
                        }
                        break;
                    }
                    case TdEnemyKind.Wisp:
                    {
                        float pulse = 1f + MathF.Sin(enemy.AnimTime * 10f) * 0.5f;
                        _p.Disc(c, 6f + pulse, new Color(255, 220, 120) * 0.25f);
                        _p.Disc(c, 4f, body);
                        _p.Disc(c, 2f, Color.White);
                        break;
                    }
                    case TdEnemyKind.Guard:
                    {
                        Shadow(c, r.Width);
                        var f = enemy.Facing.LengthSquared() > 0.01f ? Vector2.Normalize(enemy.Facing) : Vector2.UnitY;
                        _p.Rect(c.X - 5, c.Y - 3, 10, 9, body);
                        _p.Rect(c.X - 4, c.Y - 8, 8, 6, new Color(80, 40, 40));
                        _p.Rect(c.X - 3, c.Y - 6, 6, 1, new Color(255, 200, 80));
                        _p.Line(c + f * 2f, c + f * (11f + tell * 3f), new Color(210, 210, 200), 2f);
                        break;
                    }
                    case TdEnemyKind.MireMoth:
                        DrawMoth(world, e, c, r, body);
                        break;
                }
                if (stunned && !enemy.Dying && enemy.Kind != TdEnemyKind.Wisp)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float a = _time * 6f + i * MathHelper.TwoPi / 3f;
                        _p.Rect(c.X + MathF.Cos(a) * 6f - 1, r.Top - 4 + MathF.Sin(a) * 2f, 2, 2, new Color(255, 240, 140));
                    }
                }
            }
        }

        /// <summary>0..1 while the enemy shows a tell (leap wind-up, shot wind-up, boss rear-up).</summary>
        private static float TellAmount(World world, Entity e)
        {
            if (world.TryGetComponent<LeapAttackComponent>(e, out var leap) && leap.IsWindingUp) return 1f;
            if (world.TryGetComponent<AttackWindupComponent>(e, out var windup) && windup.IsWindingUp) return MathHelper.Clamp(windup.Progress, 0.2f, 1f);
            if (world.TryGetComponent<TdBossComponent>(e, out var boss) && (boss.State == TdBossState.Windup || boss.State == TdBossState.Shoot || boss.State == TdBossState.DiveTell)) return 1f;
            return 0f;
        }

        private void Shadow(Vector2 c, int width) => _p.Ellipse(c + new Vector2(0, 5), width / 2f, 2f, new Color(0, 0, 0, 70));

        private void DrawBeetle(World world, Entity e, TdEnemyComponent enemy, Vector2 c, Rectangle r, Color body, float tell)
        {
            bool boss = enemy.Boss;
            var f = enemy.Facing.LengthSquared() > 0.01f ? Vector2.Normalize(enemy.Facing) : Vector2.UnitY;
            if (world.TryGetComponent<FrontGuardComponent>(e, out var guard)) f = guard.Facing;
            bool stunnedBoss = boss && world.TryGetComponent<TdBossComponent>(e, out var b) && b.State == TdBossState.Stunned;
            float rx = r.Width / 2f, ry = r.Height / 2f;
            Shadow(c + new Vector2(0, ry - 4), r.Width);
            if (stunnedBoss)
            {
                // on its back: legs up, belly showing
                _p.Ellipse(c, rx, ry, TdPaint.Shade(body, 0.6f));
                _p.Ellipse(c, rx * 0.7f, ry * 0.65f, new Color(230, 200, 150));
                for (int i = 0; i < 3; i++)
                {
                    float wig = MathF.Sin(_time * 20f + i) * 2f;
                    _p.Rect(c.X - rx * 0.6f + i * rx * 0.6f, c.Y - ry - 3 + wig, 2, 4, new Color(60, 40, 30));
                }
                return;
            }
            float lift = tell > 0f ? 2f : 0f;
            _p.Ellipse(c - new Vector2(0, lift), rx, ry, body);
            _p.Line(c - f * rx * 0.8f - new Vector2(0, lift), c + f * rx * 0.1f - new Vector2(0, lift), TdPaint.Shade(body, 0.6f));
            // horns / front plate
            var side = new Vector2(-f.Y, f.X);
            Color horn = boss ? new Color(200, 200, 180) : new Color(230, 210, 160);
            float hornLen = boss ? 9f : 5f;
            _p.Line(c + f * rx * 0.8f + side * 3f, c + f * (rx + hornLen) + side * (boss ? 5f : 2f), horn, boss ? 3f : 2f);
            _p.Line(c + f * rx * 0.8f - side * 3f, c + f * (rx + hornLen) - side * (boss ? 5f : 2f), horn, boss ? 3f : 2f);
            if (boss)
            {
                for (int i = -5; i <= 5; i++) _p.Rect(c.X + f.X * rx * 0.85f + side.X * i * 1.6f - 1, c.Y + f.Y * ry * 0.85f + side.Y * i * 1.6f - 1, 3, 3, new Color(110, 160, 70));
                _p.Rect(c.X + f.X * 4 - 3, c.Y + f.Y * 4 - 2, 2, 2, new Color(255, 80, 60));
                _p.Rect(c.X + f.X * 4 + 1, c.Y + f.Y * 4 - 2, 2, 2, new Color(255, 80, 60));
            }
            if (tell > 0f) _p.Ring(c, rx + 4f + MathF.Sin(_time * 20f) * 1.5f, new Color(255, 90, 60) * 0.7f);
        }

        /// <summary>GRINDBACK: a millstone shell on legs (grooves turn while it rams); flipped, the soft underside shows.</summary>
        private void DrawGrindback(World world, Entity e, Vector2 c, Rectangle r, Color body, float tell)
        {
            var boss = world.TryGetComponent<TdBossComponent>(e, out var b) ? b : default;
            var f = world.TryGetComponent<FrontGuardComponent>(e, out var guard) ? guard.Facing : Vector2.UnitY;
            float rx = r.Width / 2f, ry = r.Height / 2f;
            Shadow(c + new Vector2(0, ry - 4), r.Width);
            if (boss.State == TdBossState.Stunned)
            {
                _p.Ellipse(c, rx, ry, TdPaint.Shade(body, 0.55f));
                _p.Ellipse(c, rx * 0.72f, ry * 0.68f, new Color(220, 180, 150));
                for (int i = 0; i < 4; i++)
                {
                    float wig = MathF.Sin(_time * 22f + i) * 2f;
                    _p.Rect(c.X - rx * 0.7f + i * rx * 0.45f, c.Y - ry - 3 + wig, 2, 4, new Color(60, 50, 44));
                }
                return;
            }
            float lift = tell > 0f ? 2f : 0f;
            var at = c - new Vector2(0, lift);
            for (int i = 0; i < 4; i++) // legs
            {
                float step = MathF.Sin(_time * (boss.State == TdBossState.Charge ? 30f : 10f) + i * 1.6f) * 1.5f;
                _p.Rect(at.X - rx + 2 + i * (rx * 2 - 6) / 3f, at.Y + ry - 3 + step, 3, 4, new Color(60, 54, 50));
            }
            _p.Ellipse(at, rx, ry, body);
            _p.Ellipse(at, rx * 0.68f, ry * 0.62f, TdPaint.Shade(body, 0.86f));
            float spin = boss.State == TdBossState.Charge ? _time * 14f : _time * 1.5f;
            for (int i = 0; i < 6; i++) // grooves
            {
                float a = spin + i * MathHelper.Pi / 3f;
                var d = new Vector2(MathF.Cos(a) * rx * 0.62f, MathF.Sin(a) * ry * 0.58f);
                _p.Line(at + d * 0.3f, at + d, TdPaint.Shade(body, 0.6f));
            }
            _p.Disc(at, 3f, new Color(50, 46, 44));
            var side = new Vector2(-f.Y, f.X);
            _p.Line(at + f * rx * 0.8f + side * 4f, at + f * (rx + 7f) + side * 5f, new Color(210, 205, 190), 3f);
            _p.Line(at + f * rx * 0.8f - side * 4f, at + f * (rx + 7f) - side * 5f, new Color(210, 205, 190), 3f);
            _p.Rect(at.X + f.X * 6 - 3, at.Y + f.Y * 6 - 2, 2, 2, new Color(255, 200, 80));
            _p.Rect(at.X + f.X * 6 + 1, at.Y + f.Y * 6 - 2, 2, 2, new Color(255, 200, 80));
            if (tell > 0f || boss.State == TdBossState.Windup) _p.Ring(at, rx + 4f + MathF.Sin(_time * 20f) * 1.5f, new Color(255, 90, 60) * 0.7f);
        }

        private void DrawMoth(World world, Entity e, Vector2 c, Rectangle r, Color body)
        {
            var boss = world.TryGetComponent<TdBossComponent>(e, out var b) ? b : default;
            float h = boss.Height;
            _p.Ellipse(c + new Vector2(0, 6), 10f - h * 0.2f, 3f, new Color(0, 0, 0, 90));
            var at = c - new Vector2(0, h);
            float flap = boss.State == TdBossState.Grounded ? 0f : MathF.Sin(_time * 14f) * 4f;
            Color wing = TdPaint.Shade(body, 0.85f);
            _p.Ellipse(at + new Vector2(-10, -2 + flap * 0.5f), 9, 7 - flap * 0.3f, wing);
            _p.Ellipse(at + new Vector2(10, -2 + flap * 0.5f), 9, 7 - flap * 0.3f, wing);
            _p.Disc(at + new Vector2(-10, -2), 3f, new Color(240, 200, 90));
            _p.Disc(at + new Vector2(10, -2), 3f, new Color(240, 200, 90));
            _p.Ellipse(at, 4, 8, body);
            _p.Rect(at.X - 2, at.Y - 6, 1, 2, Color.Black); _p.Rect(at.X + 1, at.Y - 6, 1, 2, Color.Black);
            if (boss.State == TdBossState.Grounded)
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = _time * 6f + i * 2.1f;
                    _p.Rect(at.X + MathF.Cos(a) * 9f, at.Y - 12 + MathF.Sin(a) * 2f, 2, 2, new Color(255, 240, 140));
                }
            }
            if (boss.State == TdBossState.Shoot) _p.Ring(at, 14f, new Color(200, 240, 120) * 0.6f);
        }

        // ------------------------------------------------------------------ player

        private void DrawPlayer(World world, TdSession session)
        {
            var player = TdQuery.Player(world);
            if (player == null) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            var r = TdQuery.Bounds(world, player);
            Vector2 c = r.Center.ToVector2();
            var stats = world.GetComponent<StatsComponent>(player);
            bool blink = stats.IsInvulnerable && pc.Action != TdPlayerAction.ItemGet && (int)(_time * 20f) % 2 == 0;

            if (pc.Action == TdPlayerAction.HookOut || pc.Action == TdPlayerAction.HookPull)
            {
                Vector2 from = c;
                Vector2 to = pc.HookHead;
                float length = Vector2.Distance(from, to);
                int links = Math.Max(1, (int)(length / 4f));
                for (int i = 0; i <= links; i++)
                {
                    var p = Vector2.Lerp(from, to, i / (float)links);
                    _p.Rect(p.X - 1, p.Y - 1, 2, 2, i % 2 == 0 ? new Color(70, 150, 60) : new Color(110, 190, 80));
                }
                _p.Disc(to, 2.5f, new Color(230, 230, 210));
            }

            if (pc.Action == TdPlayerAction.Falling)
            {
                float s = 1f - pc.ActionTime / TdTuning.PitFallSeconds;
                _p.Disc(c, 5f * Math.Max(0.1f, s), new Color(60, 170, 150));
                return;
            }
            if (pc.Action == TdPlayerAction.Dead)
            {
                float t = Math.Min(1f, pc.ActionTime / 0.8f);
                _p.Rect(c.X - 5, c.Y - 1, 10, 5, new Color(60, 170, 150));
                _p.Rect(c.X - 7, c.Y, 4, 4, new Color(240, 200, 160));
                if (t >= 1f) _p.Ring(c, 10f, Color.White * 0.4f);
                return;
            }
            if (pc.Action == TdPlayerAction.Dash)
            {
                for (int i = 1; i <= 3; i++) _p.Rect(c.X - 4 - pc.DashDirection.X * i * 5, c.Y - 4 - pc.DashDirection.Y * i * 5, 8, 9, new Color(120, 220, 200) * (0.35f / i));
            }
            if (blink) return;
            if (pc.Action == TdPlayerAction.Hop)
            {
                // Ledge hop: the shadow stays on the ground line, the body arcs above it.
                float ht = MathHelper.Clamp(pc.ActionTime / TdTuning.HopSeconds, 0f, 1f);
                _p.Ellipse(c + new Vector2(0, 6), 4, 2, new Color(0, 0, 0, 70));
                c.Y -= MathF.Sin(ht * MathF.PI) * TdTuning.HopHeight;
            }

            if (DrawPitchHero(world, session, player, pc, c)) return;
            Color tunic = pc.HurtFlash > 0f ? new Color(255, 140, 140) : new Color(60, 170, 150);
            Color hair = new Color(230, 140, 60);
            float bob = pc.Action == TdPlayerAction.Free && world.GetComponent<VelocityComponent>(player).Value.LengthSquared() > 1f ? (MathF.Sin(pc.StepTime * 16f) > 0 ? -1 : 0) : 0;
            var f = pc.Facing.LengthSquared() > 0.01f ? pc.Facing : Vector2.UnitY;

            if (session.HeroSmall) { DrawSmallHero(c, f, tunic, hair, bob); return; }

            // Sword behind the body when facing up
            bool swordBehind = f.Y < -0.3f;
            if (pc.Action == TdPlayerAction.Sword && swordBehind) DrawSword(c, pc);

            if (pc.Action != TdPlayerAction.Hop) _p.Ellipse(c + new Vector2(0, 6), 5, 2, new Color(0, 0, 0, 80));
            _p.Rect(c.X - 4, c.Y - 1 + bob, 8, 7, tunic);
            _p.Rect(c.X - 4, c.Y + 2 + bob, 8, 1, new Color(120, 80, 40)); // belt
            _p.Rect(c.X - 4, c.Y + 5 + bob, 3, 1, new Color(60, 40, 30)); _p.Rect(c.X + 1, c.Y + 5 + bob, 3, 1, new Color(60, 40, 30));
            _p.Rect(c.X - 3, c.Y - 7 + bob, 6, 6, new Color(240, 200, 160));
            // hair: covers the face when seen from behind
            if (f.Y < -0.3f) _p.Rect(c.X - 3, c.Y - 8 + bob, 6, 6, hair);
            else
            {
                _p.Rect(c.X - 3, c.Y - 8 + bob, 6, 2, hair);
                if (f.X < -0.3f) _p.Rect(c.X + 1, c.Y - 7 + bob, 2, 4, hair);
                else if (f.X > 0.3f) _p.Rect(c.X - 3, c.Y - 7 + bob, 2, 4, hair);
                float ex = MathF.Round(f.X * 1.5f);
                if (MathF.Abs(f.X) < 0.3f || f.X < 0) _p.Rect(c.X - 2 + ex, c.Y - 5 + bob, 1, 2, Color.Black);
                if (MathF.Abs(f.X) < 0.3f || f.X > 0) _p.Rect(c.X + 1 + ex, c.Y - 5 + bob, 1, 2, Color.Black);
            }
            // scarf tail toward the back
            _p.Rect(c.X - f.X * 5 - 1, c.Y - 1 + bob - f.Y * 2, 2, 3, new Color(230, 80, 70));

            if (pc.Action == TdPlayerAction.Sword && !swordBehind) DrawSword(c, pc);
            if (pc.Action == TdPlayerAction.ItemGet && pc.HeldItem != null)
            {
                _p.Rect(c.X - 6, c.Y - 9, 2, 4, new Color(240, 200, 160)); _p.Rect(c.X + 4, c.Y - 9, 2, 4, new Color(240, 200, 160));
                DrawItemIcon(pc.HeldItem, c + new Vector2(0, -15));
                _p.Disc(c + new Vector2(0, -15), 9f + MathF.Sin(_time * 6f), new Color(255, 250, 200) * 0.18f);
            }
        }

        private void DrawSword(Vector2 c, TdPlayerComponent pc)
        {
            float t = MathHelper.Clamp(pc.ActionTime / (TdTuning.SwordSeconds * 0.7f), 0f, 1f);
            t = 1f - (1f - t) * (1f - t);
            float baseAngle = MathF.Atan2(pc.Facing.Y, pc.Facing.X);
            float a = baseAngle - TdTuning.SwordHalfArc + t * TdTuning.SwordHalfArc * 2f;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var hilt = c + dir * 5f;
            var tip = c + dir * (TdTuning.SwordReach - 2f);
            // swing trail
            for (int i = 1; i <= 4; i++)
            {
                float ta = a - i * 0.22f;
                if (ta < baseAngle - TdTuning.SwordHalfArc) break;
                var td = new Vector2(MathF.Cos(ta), MathF.Sin(ta));
                _p.Line(c + td * 9f, c + td * (TdTuning.SwordReach - 2f), new Color(255, 255, 255) * (0.3f / i), 2f);
            }
            _p.Line(hilt, tip, new Color(230, 236, 245), 2f);
            _p.Line(hilt, hilt + dir * 2f, new Color(150, 100, 50), 3f);
        }

        // ------------------------------------------------------------------ shots / fx

        private void DrawShots(World world)
        {
            foreach (var e in world.Query<TdShotComponent, PositionComponent>())
            {
                var s = world.GetComponent<TdShotComponent>(e);
                var p = world.GetComponent<PositionComponent>(e).Value;
                _p.Disc(p + new Vector2(0, 5), s.Radius * 0.7f, new Color(0, 0, 0, 60));
                _p.Disc(p, s.Radius, s.Color);
                _p.Rect(p.X - 1, p.Y - 1, 1, 1, Color.White);
            }
        }

        private void DrawFx(World world)
        {
            foreach (var e in world.Query<TdFxComponent>())
            {
                var fx = world.GetComponent<TdFxComponent>(e);
                float k = 1f - fx.T;
                switch (fx.Kind)
                {
                    case TdFxKind.Ring:
                        _p.Ring(fx.Position, fx.Size * (0.3f + 0.7f * fx.T), fx.Color * k, 2f);
                        break;
                    case TdFxKind.Puff:
                    case TdFxKind.Dust:
                        _p.Disc(fx.Position, fx.Size * (0.6f + fx.T), fx.Color * (k * 0.8f));
                        break;
                    case TdFxKind.Text:
                        break; // drawn by the HUD (needs the font)
                    case TdFxKind.Sparkle:
                        _p.Rect(fx.Position.X - 1, fx.Position.Y, 3, 1, fx.Color * k);
                        _p.Rect(fx.Position.X, fx.Position.Y - 1, 1, 3, fx.Color * k);
                        break;
                    default:
                        _p.Rect(fx.Position.X, fx.Position.Y, fx.Size, fx.Size, fx.Color * k);
                        break;
                }
            }
        }
    }
}
