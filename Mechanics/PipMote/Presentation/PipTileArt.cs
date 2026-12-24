using System;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>
    /// Round 4 tileset: code-drawn tiles with edge awareness (grass caps that hang over edges, rounded corners, soil
    /// strata by depth, roots and stones, ceilings with drips), masonry with bevels, theme decor (flowers, ferns, moss,
    /// mushrooms, crystals, thorn roots), back walls in caves, and the new blocks (nut, glowcap, seed pod).
    /// Every choice is a hash of the tile position, so the art never flickers.
    /// </summary>
    public sealed partial class PipWorldRenderer
    {
        private static uint TileHash(int x, int y, int salt = 0)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        private static Color Shade(Color c, float amount) => amount >= 0f ? Color.Lerp(c, Color.White, amount) : Color.Lerp(c, Color.Black, -amount);

        private bool Earthy(PipLevelState level, int x, int y)
        {
            var t = level.Layout.At(x, y);
            if (x < 0 || x >= level.Layout.Width || y >= level.Layout.Height) return true;
            return t == PipTile.Ground || t == PipTile.Soil;
        }

        /// <summary>Rows of solid ground above this tile, up to 8 (0 = the surface row).</summary>
        private int Depth(PipLevelState level, int x, int y)
        {
            int d = 0;
            while (d < 8 && SolidLook(level, x, y - d - 1)) d++;
            return d;
        }

        private (Color Grass, Color GrassDark, Color GrassLight, Color Dirt, Color DirtDark) Earth(PipTheme theme, PipPalette pal)
        {
            var grass = pal.Grass;
            return (grass, Shade(grass, -0.35f), Shade(grass, 0.25f), pal.Dirt, Shade(pal.Dirt, -0.3f));
        }

        private void DrawTiles(PipLevelState level, PipPalette pal, Rectangle view, float time)
        {
            var theme = level.Def.Theme;
            var e = Earth(theme, pal);
            int x0 = Math.Max(0, view.Left / TS), x1 = Math.Min(level.Layout.Width - 1, view.Right / TS);
            int y0 = Math.Max(0, view.Top / TS), y1 = Math.Min(level.Layout.Height - 1, view.Bottom / TS);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var tile = level.Layout.At(x, y);
                    if (tile == PipTile.Empty) continue;
                    int px = x * TS, py = y * TS;
                    uint h = TileHash(x, y);
                    bool openAbove = !SolidLook(level, x, y - 1);
                    bool openBelow = !SolidLook(level, x, y + 1) && y + 1 < level.Layout.Height;
                    bool openLeft = !SolidLook(level, x - 1, y), openRight = !SolidLook(level, x + 1, y);
                    switch (tile)
                    {
                        case PipTile.Ground: DrawGround(level, theme, pal, e, x, y, px, py, h, openAbove, openBelow, openLeft, openRight, time); break;
                        case PipTile.Stone: DrawStone(level, theme, pal, x, y, px, py, h, openAbove, openBelow, openLeft, openRight); break;
                        case PipTile.OneWay: DrawOneWay(level, theme, pal, x, y, px, py, h); break;
                        case PipTile.Spikes:
                            {
                                var steel = new Color(214, 218, 230);
                                _d.Rect(px, py + 13, TS, 3, new Color(110, 110, 128));
                                _d.Rect(px, py + 13, TS, 1, new Color(160, 160, 176));
                                for (int k = 0; k < 4; k++)
                                {
                                    float sx = px + k * 4;
                                    _d.Triangle(sx, py + 6, 4, 7, steel);
                                    _d.Rect(sx + 1, py + 9, 1, 4, Color.White * 0.7f);
                                    _d.Rect(sx + 3, py + 10, 1, 3, new Color(140, 140, 160));
                                }
                                break;
                            }
                        case PipTile.Thorns: DrawThorns(theme, x, y, px, py, h); break;
                        case PipTile.Cracked:
                            {
                                var c = Color.Lerp(pal.Stone, new Color(176, 146, 112), 0.5f);
                                _d.Rect(px, py, TS, TS, c);
                                _d.Rect(px, py, TS, 2, Shade(c, 0.2f));
                                _d.Rect(px, py + TS - 2, TS, 2, Shade(c, -0.3f));
                                var crack = Shade(c, -0.6f);
                                int ox = (int)(h % 4);
                                _d.Line(new Vector2(px + 3 + ox, py + 1), new Vector2(px + 8, py + 8), crack);
                                _d.Line(new Vector2(px + 8, py + 8), new Vector2(px + 5 + ox, py + 15), crack);
                                _d.Line(new Vector2(px + 8, py + 8), new Vector2(px + 14, py + 6 - ox), crack);
                                _d.Rect(px + 10, py + 11, 2, 2, Shade(c, -0.25f));
                                _d.Rect(px + 2, py + 4, 2, 1, Shade(c, 0.35f));
                                break;
                            }
                        case PipTile.Prize:
                        case PipTile.PrizeCoat:
                            {
                                float shine = (time * 1.3f + x * 0.37f) % 3f;
                                var c = new Color(246, 192, 72);
                                _d.Rect(px, py, TS, TS, Shade(c, -0.45f));
                                _d.Rect(px + 1, py + 1, TS - 2, TS - 2, c);
                                _d.Rect(px + 1, py + 1, TS - 2, 2, Shade(c, 0.35f));
                                _d.Rect(px + 1, py + TS - 3, TS - 2, 2, Shade(c, -0.25f));
                                foreach (var (cx, cy) in new[] { (2, 2), (12, 2), (2, 12), (12, 12) }) _d.Rect(px + cx, py + cy, 2, 2, Shade(c, -0.35f));
                                _d.Rect(px + 6, py + 4, 4, 2, Color.White);
                                _d.Rect(px + 9, py + 5, 2, 3, Color.White);
                                _d.Rect(px + 7, py + 8, 2, 2, Color.White);
                                _d.Rect(px + 7, py + 11, 2, 2, Color.White);
                                if (shine < 0.5f) _d.Rect(px + 1 + shine * 28f, py + 1, 2, TS - 2, Color.White * 0.45f);
                                break;
                            }
                        case PipTile.Soil:
                            {
                                var soil = new Color(156, 108, 72);
                                _d.Rect(px, py, TS, TS, soil);
                                for (int k = 0; k < 6; k++)
                                {
                                    uint r = TileHash(x, y, k + 3);
                                    _d.Rect(px + r % 13 + 1, py + (r >> 8) % 13 + 1, 2 + (r >> 16) % 2, 2, (r & 1) == 0 ? Shade(soil, -0.25f) : Shade(soil, 0.18f));
                                }
                                if (openAbove)
                                {
                                    _d.Rect(px, py, TS, 3, Shade(soil, 0.22f));
                                    for (int k = 0; k < 4; k++) _d.Rect(px + 1 + k * 4, py - 1, 3, 2, Shade(soil, 0.12f));
                                }
                                _d.Rect(px, py + TS - 1, TS, 1, Shade(soil, -0.3f));
                                break;
                            }
                        case PipTile.PrizeUsed:
                            {
                                var c = new Color(150, 106, 74);
                                _d.Rect(px, py, TS, TS, Shade(c, -0.35f));
                                _d.Rect(px + 1, py + 1, TS - 2, TS - 2, c);
                                _d.Rect(px + 1, py + 1, TS - 2, 1, Shade(c, 0.2f));
                                foreach (var (cx, cy) in new[] { (2, 2), (12, 2), (2, 12), (12, 12) }) _d.Rect(px + cx, py + cy, 2, 2, Shade(c, -0.35f));
                                break;
                            }
                        case PipTile.Red:
                        case PipTile.Blue:
                            {
                                bool red = tile == PipTile.Red;
                                bool solid = red == level.RedSolid;
                                var c = red ? PipPalette.Red : PipPalette.Blue;
                                if (solid)
                                {
                                    _d.Rect(px, py, TS, TS, Shade(c, -0.4f));
                                    _d.Rect(px + 1, py + 1, TS - 2, TS - 2, c);
                                    _d.Rect(px + 1, py + 1, TS - 2, 2, Shade(c, 0.35f));
                                    _d.Rect(px + 1, py + 1, 2, TS - 2, Shade(c, 0.2f));
                                    _d.Rect(px + 1, py + TS - 3, TS - 2, 2, Shade(c, -0.25f));
                                    if (red) { _d.Rect(px + 6, py + 6, 4, 4, Shade(c, 0.45f)); }
                                    else { _d.Rect(px + 5, py + 7, 6, 2, Shade(c, 0.45f)); _d.Rect(px + 7, py + 5, 2, 6, Shade(c, 0.45f)); }
                                }
                                else
                                {
                                    for (int k = 0; k < TS; k += 4)
                                    {
                                        _d.Rect(px + k, py, 2, 1, c * 0.8f); _d.Rect(px + k, py + TS - 1, 2, 1, c * 0.8f);
                                        _d.Rect(px, py + k, 1, 2, c * 0.8f); _d.Rect(px + TS - 1, py + k, 1, 2, c * 0.8f);
                                    }
                                    _d.Rect(px + 6, py + 6, 4, 4, c * 0.35f);
                                }
                                break;
                            }
                        case PipTile.Switch:
                            {
                                var c = level.RedSolid ? PipPalette.Red : PipPalette.Blue;
                                _d.Rect(px, py, TS, TS, new Color(96, 96, 108));
                                _d.Rect(px + 1, py + 1, TS - 2, TS - 2, new Color(236, 236, 242));
                                _d.Rect(px + 1, py + TS - 3, TS - 2, 2, new Color(190, 190, 200));
                                _d.Dot(new Vector2(px + 8, py + 8), 4.5f, Shade(c, -0.3f));
                                _d.Dot(new Vector2(px + 8, py + 7.5f), 3.5f, c);
                                _d.Rect(px + 6, py + 5, 2, 1, Color.White * 0.8f);
                                if (level.SwitchFlash > 0f) _d.Rect(px, py, TS, TS, Color.White * (level.SwitchFlash * 2f));
                                break;
                            }
                        case PipTile.Nut:
                            {
                                // ACORN HELM block: a hard nut shell with a cross-hatched cap band.
                                var shell = new Color(170, 112, 60);
                                _d.Rect(px, py, TS, TS, Shade(shell, -0.45f));
                                _d.Rect(px + 1, py + 1, TS - 2, TS - 2, shell);
                                _d.Rect(px + 1, py + 1, TS - 2, 5, new Color(120, 84, 50));
                                for (int k = 0; k < 4; k++) { _d.Rect(px + 2 + k * 4, py + 2, 2, 1, new Color(160, 120, 76)); _d.Rect(px + 4 + k * 4, py + 4, 2, 1, new Color(90, 62, 36)); }
                                _d.Rect(px + 3, py + 8, 3, 5, Shade(shell, 0.25f));
                                _d.Rect(px + 1, py + TS - 3, TS - 2, 2, Shade(shell, -0.25f));
                                _d.Rect(px + 7, py + 7, 2, 2, Shade(shell, -0.4f));
                                break;
                            }
                        case PipTile.Glowcap:
                            {
                                var cap = level.Glow ? new Color(140, 250, 220) : new Color(70, 96, 110);
                                if (level.Glow) _d.Dot(new Vector2(px + 8, py + 4), 13f, new Color(120, 255, 210) * (0.25f + 0.08f * MathF.Sin(time * 4f + x)));
                                _d.Rect(px + 6, py + 5, 4, 10, level.Glow ? new Color(230, 240, 220) : new Color(80, 90, 96));
                                if (level.Glow)
                                {
                                    _d.Rect(px, py + 1, TS, 4, cap);
                                    _d.Rect(px + 2, py - 1, TS - 4, 2, cap);
                                    _d.Rect(px + 3, py + 1, 2, 2, Color.White);
                                    _d.Rect(px + 10, py + 2, 2, 1, Color.White);
                                    _d.Rect(px, py + 4, TS, 1, Shade(cap, -0.3f));
                                }
                                else
                                {
                                    // dark and see-through: not solid without the firefly
                                    for (int k = 0; k < TS; k += 3) _d.Rect(px + k, py + 1, 2, 1, cap);
                                    _d.Rect(px + 2, py - 1, TS - 4, 1, cap * 0.7f);
                                }
                                break;
                            }
                        case PipTile.Pod:
                            {
                                // Seed pod: a plump green pod with a seam; it glows a little with what is inside.
                                PipPower inside = level.Layout.Pods.TryGetValue(new Point(x, y), out var pw) ? pw : PipPower.None;
                                var pod = new Color(120, 176, 76);
                                float bob = MathF.Sin(time * 2.5f + x) * 0.5f;
                                _d.Rect(px + 2, py + 1 + bob, TS - 4, TS - 2, Shade(pod, -0.4f));
                                _d.Rect(px + 3, py + 2 + bob, TS - 6, TS - 4, pod);
                                _d.Rect(px + 1, py + 4 + bob, TS - 2, TS - 8, pod);
                                _d.Rect(px + 4, py + 3 + bob, 2, 6, Shade(pod, 0.35f));
                                _d.Rect(px + 7, py + 2 + bob, 2, TS - 4, inside == PipPower.None ? Shade(pod, -0.3f) : PipPowers.Info(inside).Accent);
                                _d.Rect(px + 7, py - 1 + bob, 2, 3, new Color(90, 130, 60));
                                break;
                            }
                    }
                }
        }

        private void DrawGround(PipLevelState level, PipTheme theme, PipPalette pal, (Color Grass, Color GrassDark, Color GrassLight, Color Dirt, Color DirtDark) e,
            int x, int y, int px, int py, uint h, bool openAbove, bool openBelow, bool openLeft, bool openRight, float time)
        {
            int depth = Depth(level, x, y);
            // strata: topsoil, then darker bands deeper down
            var dirt = depth <= 1 ? e.Dirt : depth <= 4 ? Shade(e.Dirt, -0.1f) : Shade(e.Dirt, -0.2f);
            _d.Rect(px, py, TS, TS, dirt);
            if (depth >= 2 && depth % 3 == 2) _d.Rect(px, py + 5 + (int)(h % 4), TS, 2, Shade(dirt, -0.12f));
            // pebbles and grit
            for (int k = 0; k < 3; k++)
            {
                uint r = TileHash(x, y, 10 + k);
                if ((r & 3) == 0) continue;
                _d.Rect(px + r % 14, py + (r >> 8) % 14, 2, 1 + (r >> 20) % 2, (r & 4) == 0 ? Shade(dirt, -0.25f) : Shade(dirt, 0.15f));
            }
            // embedded stone or root, now and then
            if (depth >= 2 && (h & 15) == 3)
            {
                var stone = Color.Lerp(pal.Stone, dirt, 0.3f);
                _d.Rect(px + 3, py + 5, 9, 6, Shade(stone, -0.3f));
                _d.Rect(px + 4, py + 5, 7, 5, stone);
                _d.Rect(px + 5, py + 6, 3, 1, Shade(stone, 0.3f));
            }
            else if (depth >= 1 && depth <= 3 && (h & 31) == 7)
            {
                var root = Shade(dirt, -0.35f);
                _d.Rect(px + 2, py + 3, 1, 6, root);
                _d.Rect(px + 3, py + 8, 5, 1, root);
                _d.Rect(px + 8, py + 9, 1, 4, root);
            }
            // side and bottom edges
            if (openLeft) { _d.Rect(px, py, 2, TS, Shade(dirt, -0.3f)); _d.Rect(px + 2, py, 1, TS, Shade(dirt, 0.12f)); }
            if (openRight) _d.Rect(px + TS - 2, py, 2, TS, Shade(dirt, -0.35f));
            if (openBelow)
            {
                _d.Rect(px, py + TS - 3, TS, 3, Shade(dirt, -0.3f));
                // hanging roots and drips under ceilings
                if ((h & 3) == 0) _d.Rect(px + 4 + (h >> 4) % 8, py + TS, 1, 3 + (h >> 8) % 4, Shade(dirt, -0.35f));
                if ((h & 7) == 5) _d.Rect(px + 2 + (h >> 6) % 10, py + TS, 2, 2, Shade(dirt, -0.2f));
            }
            if (!openAbove) return;
            // the surface: grass cap (or moss, dry grass, cave fungus by theme), hanging a little over open sides
            bool cave = theme == PipTheme.Cave || theme == PipTheme.Falls;
            var top = cave ? Color.Lerp(e.Grass, new Color(80, 110, 120), 0.4f) : e.Grass;
            if (theme == PipTheme.Ridge) top = Color.Lerp(e.Grass, new Color(200, 180, 90), 0.35f);
            _d.Rect(px, py, TS, 5, top);
            _d.Rect(px, py, TS, 1, Shade(top, 0.3f));
            _d.Rect(px, py + 5, TS, 1, Shade(top, -0.35f));
            for (int k = 0; k < 4; k++)
            {
                uint r = TileHash(x, y, 20 + k);
                _d.Rect(px + k * 4 + (r % 3), py + 5, 2, 1 + (r >> 4) % 3, top); // ragged lower edge
                if ((r >> 7) % 3 == 0) _d.Rect(px + k * 4 + (r % 4), py - 1 - (r >> 9) % 2, 1, 2 + (r >> 9) % 2, Shade(top, 0.1f)); // blades
            }
            if (openLeft)
            {
                _d.Rect(px - 1, py + 1, 2, 4, top);
                _d.Rect(px - 1, py + 5, 1, 3, Shade(top, -0.2f));
                _d.Rect(px, py, 1, 1, Color.Transparent);
            }
            if (openRight)
            {
                _d.Rect(px + TS - 1, py + 1, 2, 4, top);
                _d.Rect(px + TS, py + 5, 1, 3, Shade(top, -0.2f));
            }
        }

        private void DrawStone(PipLevelState level, PipTheme theme, PipPalette pal, int x, int y, int px, int py, uint h, bool openAbove, bool openBelow, bool openLeft, bool openRight)
        {
            var c = pal.Stone;
            bool odd = (y & 1) == 1;
            _d.Rect(px, py, TS, TS, pal.StoneLine);
            // two bricks per row, offset every other row; each with its own tone and bevel
            int split = odd ? 4 : 10;
            void Brick(int bx, int by, int bw, int bh, uint r)
            {
                var b = Shade(c, ((int)(r % 5) - 2) * 0.04f);
                _d.Rect(bx, by, bw, bh, b);
                _d.Rect(bx, by, bw, 1, Shade(b, 0.25f));
                _d.Rect(bx, by, 1, bh, Shade(b, 0.12f));
                _d.Rect(bx, by + bh - 1, bw, 1, Shade(b, -0.2f));
                if ((r >> 5) % 7 == 0) _d.Rect(bx + 2, by + 2, 2, 1, Shade(b, -0.25f));
            }
            Brick(px, py, split - 1, 7, TileHash(x, y, 1));
            Brick(px + split, py, TS - split, 7, TileHash(x, y, 2));
            int split2 = odd ? 10 : 4;
            Brick(px, py + 8, split2 - 1, 8, TileHash(x, y, 3));
            Brick(px + split2, py + 8, TS - split2, 8, TileHash(x, y, 4));
            if (openLeft) _d.Rect(px, py, 1, TS, Shade(pal.StoneLine, -0.2f));
            if (openRight) _d.Rect(px + TS - 1, py, 1, TS, Shade(pal.StoneLine, -0.2f));
            if (openBelow) _d.Rect(px, py + TS - 1, TS, 1, Shade(pal.StoneLine, -0.3f));
            if (openAbove)
            {
                _d.Rect(px, py, TS, 2, Shade(c, 0.3f));
                // moss in green places
                if (theme == PipTheme.Grove || theme == PipTheme.Hollow || theme == PipTheme.Meadow || theme == PipTheme.Falls)
                {
                    var moss = Color.Lerp(pal.Grass, new Color(60, 110, 70), 0.3f);
                    _d.Rect(px, py, TS, 2, moss);
                    if ((h & 1) == 0) _d.Rect(px + (int)(h >> 3) % 10, py + 2, 4, 2, moss);
                    if ((h & 6) == 2) _d.Rect(px + (int)(h >> 5) % 12, py + 2, 1, 4, Shade(moss, -0.15f));
                }
            }
        }

        private void DrawOneWay(PipLevelState level, PipTheme theme, PipPalette pal, int x, int y, int px, int py, uint h)
        {
            bool leftEnd = level.Layout.At(x - 1, y) != PipTile.OneWay, rightEnd = level.Layout.At(x + 1, y) != PipTile.OneWay;
            if (theme == PipTheme.Sky)
            {
                // cloud: puffy top, shaded underside
                var cloud = pal.Plank;
                _d.Rect(px, py + 1, TS, 6, cloud);
                _d.Rect(px + 1 + (int)(h % 3), py - 2, 6, 4, cloud);
                _d.Rect(px + 8 + (int)(h % 2), py - 3, 6, 5, cloud);
                _d.Rect(px, py + 6, TS, 2, new Color(196, 210, 236));
                _d.Rect(px + 3, py - 1, 2, 1, Color.White);
                if (leftEnd) { _d.Rect(px - 2, py + 2, 3, 4, cloud); _d.Rect(px - 1, py + 6, 2, 1, new Color(196, 210, 236)); }
                if (rightEnd) { _d.Rect(px + TS - 1, py + 2, 3, 4, cloud); }
                return;
            }
            var plank = pal.Plank;
            _d.Rect(px, py, TS, 5, Shade(plank, -0.4f));
            _d.Rect(px, py, TS, 4, plank);
            _d.Rect(px, py, TS, 1, Shade(plank, 0.3f));
            _d.Rect(px + (int)(h % 6) + 4, py + 2, 4, 1, Shade(plank, -0.2f)); // grain
            if ((x & 1) == 0) _d.Rect(px, py, 1, 4, Shade(plank, -0.35f)); // board joint
            _d.Rect(px + 2, py + 1, 1, 1, new Color(90, 80, 80)); // nail
            if (leftEnd || rightEnd || (x % 3) == 0)
            {
                // a brace under the plank
                _d.Rect(px + 6, py + 5, 3, 4, Shade(plank, -0.3f));
                _d.Rect(px + 7, py + 9, 1, 3, Shade(plank, -0.4f));
            }
        }

        private void DrawThorns(PipTheme theme, int x, int y, int px, int py, uint h)
        {
            var vine = new Color(52, 86, 48);
            var dark = new Color(32, 56, 34);
            _d.Rect(px, py, TS, TS, dark);
            // a tangle of stems
            for (int k = 0; k < 3; k++)
            {
                uint r = TileHash(x, y, 30 + k);
                int sy = py + 2 + k * 5 + (int)(r % 2);
                _d.Rect(px, sy, TS, 2, vine);
                _d.Rect(px + (int)(r >> 3) % 12, sy - 1, 3, 1, Shade(vine, 0.2f));
            }
            // thorns
            var thorn = new Color(236, 230, 196);
            for (int k = 0; k < 5; k++)
            {
                uint r = TileHash(x, y, 40 + k);
                int tx = px + (int)(r % 14), ty = py + (int)((r >> 8) % 14);
                _d.Rect(tx, ty, 2, 2, thorn);
                _d.Rect(tx + 2, ty + 1, 1, 1, Shade(thorn, -0.3f));
            }
            // a leaf now and then
            if ((h & 7) == 1) { _d.Rect(px + 4, py + 9, 4, 2, new Color(110, 170, 80)); _d.Rect(px + 5, py + 8, 2, 1, new Color(140, 200, 100)); }
            if (theme == PipTheme.Den && (h & 15) == 4) _d.Rect(px + 9, py + 3, 3, 3, new Color(200, 60, 70)); // a red berry
        }

        /// <summary>Cave themes: a dim rock wall behind open tiles that sit inside the ground mass, so tunnels read as tunnels.</summary>
        private void DrawBackWall(PipLevelState level, PipPalette pal, Rectangle view)
        {
            var theme = level.Def.Theme;
            if (theme != PipTheme.Cave && theme != PipTheme.Hollow && theme != PipTheme.Falls && theme != PipTheme.Den) return;
            int x0 = Math.Max(0, view.Left / TS), x1 = Math.Min(level.Layout.Width - 1, view.Right / TS);
            int y0 = Math.Max(0, view.Top / TS), y1 = Math.Min(level.Layout.Height - 1, view.Bottom / TS);
            var wall = Color.Lerp(pal.SkyBottom, pal.Stone, 0.35f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (SolidLook(level, x, y)) continue;
                    uint h = TileHash(x, y, 77);
                    int px = x * TS, py = y * TS;
                    var c = Shade(wall, ((int)(h % 3) - 1) * 0.03f);
                    _d.Rect(px, py, TS, TS, c * 0.55f);
                    if ((h & 7) == 0) _d.Rect(px + (int)(h >> 4) % 12, py + (int)(h >> 9) % 12, 3, 2, Shade(c, -0.25f) * 0.6f);
                    if ((h & 31) == 9 && (theme == PipTheme.Cave || theme == PipTheme.Falls)) _d.Rect(px + 6, py + 6, 2, 3, new Color(140, 200, 255) * 0.5f); // a crystal glint
                }
        }

        /// <summary>Small decor on the ground surface: tufts, flowers, mushrooms, ferns, pebbles, by theme. Never collides.</summary>
        private void DrawDecor(PipLevelState level, PipPalette pal, Rectangle view, float time)
        {
            var theme = level.Def.Theme;
            int x0 = Math.Max(0, view.Left / TS), x1 = Math.Min(level.Layout.Width - 1, view.Right / TS);
            int y0 = Math.Max(0, view.Top / TS), y1 = Math.Min(level.Layout.Height - 1, view.Bottom / TS);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (level.Layout.At(x, y) != PipTile.Empty) continue;
                    var below = level.Layout.At(x, y + 1);
                    if (below != PipTile.Ground && below != PipTile.Stone) continue;
                    uint h = TileHash(x, y, 99);
                    int kind = (int)(h % 11);
                    int px = x * TS, py = (y + 1) * TS;
                    float sway = MathF.Sin(time * 1.6f + x * 0.7f) * 0.8f;
                    switch (theme)
                    {
                        case PipTheme.Meadow:
                        case PipTheme.Dusk:
                        case PipTheme.Grove:
                            if (kind == 0) Flower(px + 4 + (int)(h >> 4) % 8, py, sway, (h >> 9) % 3 == 0 ? new Color(250, 120, 150) : (h >> 9) % 3 == 1 ? new Color(255, 230, 110) : new Color(240, 240, 255));
                            else if (kind == 1) Tuft(px + 2 + (int)(h >> 4) % 10, py, Shade(pal.Grass, 0.1f), sway);
                            else if (kind == 2 && theme == PipTheme.Grove) Fern(px + 3, py, pal.Grass, sway);
                            else if (kind == 3) Pebble(px + 5 + (int)(h >> 4) % 6, py, pal.Stone);
                            else if (kind == 4 && theme != PipTheme.Grove) Mushroom(px + 6, py, new Color(220, 80, 70));
                            break;
                        case PipTheme.Sky:
                            if (kind == 0) Flower(px + 6, py, sway, new Color(250, 250, 255));
                            else if (kind <= 2) Tuft(px + 4, py, Shade(pal.Grass, 0.2f), sway);
                            break;
                        case PipTheme.Ridge:
                            if (kind <= 1) Tuft(px + 3 + (int)(h >> 4) % 8, py, new Color(210, 190, 100), sway * 1.6f);
                            else if (kind == 2) Pebble(px + 4, py, pal.Stone);
                            else if (kind == 3) { Pebble(px + 3, py, pal.Stone); Pebble(px + 8, py, Shade(pal.Stone, -0.1f)); }
                            break;
                        case PipTheme.Hollow:
                            if (kind == 0) Mushroom(px + 5, py, new Color(230, 180, 110));
                            else if (kind <= 2) Tuft(px + 4, py, Shade(pal.Grass, -0.1f), sway);
                            else if (kind == 3) Fern(px + 3, py, pal.Grass, sway);
                            break;
                        case PipTheme.Cave:
                        case PipTheme.Falls:
                            if (kind == 0) Crystal(px + 6, py, theme == PipTheme.Falls ? new Color(120, 220, 230) : new Color(170, 150, 250), time, x);
                            else if (kind == 1) Mushroom(px + 5, py, new Color(110, 220, 200));
                            else if (kind == 2) Pebble(px + 5, py, pal.Stone);
                            break;
                        case PipTheme.Den:
                            if (kind == 0) { _d.Rect(px + 4, py - 6, 1, 6, new Color(90, 60, 50)); _d.Rect(px + 2, py - 5, 2, 1, new Color(230, 220, 200)); _d.Rect(px + 5, py - 3, 2, 1, new Color(230, 220, 200)); }
                            else if (kind == 1) Pebble(px + 5, py, pal.Stone);
                            else if (kind == 2) Tuft(px + 4, py, new Color(150, 120, 70), sway);
                            break;
                    }
                }
        }

        private void Flower(float x, float y, float sway, Color petal)
        {
            _d.Rect(x + sway * 0.5f, y - 6, 1, 6, new Color(80, 140, 70));
            _d.Rect(x - 1 + sway, y - 8, 3, 1, petal);
            _d.Rect(x + sway, y - 9, 1, 3, petal);
            _d.Rect(x + sway, y - 8, 1, 1, new Color(255, 210, 80));
        }

        private void Tuft(float x, float y, Color c, float sway)
        {
            _d.Rect(x, y - 3, 1, 3, c);
            _d.Rect(x + 2 + sway * 0.5f, y - 5, 1, 5, c);
            _d.Rect(x + 4, y - 3, 1, 3, Shade(c, -0.15f));
        }

        private void Fern(float x, float y, Color c, float sway)
        {
            for (int k = 0; k < 4; k++)
            {
                _d.Rect(x + k * 2 + sway * (k / 3f), y - 2 - k * 2, 4 - k, 1, Shade(c, -0.05f * k));
                _d.Rect(x + 8 - k * 2 + sway * (k / 3f), y - 2 - k * 2, 4 - k, 1, Shade(c, -0.05f * k));
            }
            _d.Rect(x + 4 + sway * 0.5f, y - 9, 1, 9, Shade(c, -0.25f));
        }

        private void Pebble(float x, float y, Color c)
        {
            _d.Rect(x, y - 2, 4, 2, c);
            _d.Rect(x + 1, y - 3, 2, 1, Shade(c, 0.25f));
        }

        private void Mushroom(float x, float y, Color cap)
        {
            _d.Rect(x + 1, y - 3, 2, 3, new Color(236, 226, 206));
            _d.Rect(x - 1, y - 5, 6, 2, cap);
            _d.Rect(x, y - 6, 4, 1, cap);
            _d.Rect(x + 1, y - 5, 1, 1, Color.White);
        }

        private void Crystal(float x, float y, Color c, float time, int seed)
        {
            float glow = 0.6f + 0.4f * MathF.Sin(time * 2f + seed);
            _d.Dot(new Vector2(x + 1, y - 4), 6f, c * (0.25f * glow));
            _d.Rect(x, y - 6, 2, 6, c);
            _d.Rect(x + 2, y - 4, 2, 4, Shade(c, -0.2f));
            _d.Rect(x - 2, y - 3, 2, 3, Shade(c, 0.15f));
            _d.Rect(x, y - 6, 1, 2, Color.White * 0.8f);
        }

        /// <summary>Sun, moon, stars or drifting clouds behind the bands.</summary>
        private void DrawSkyDetail(PipTheme theme, PipPalette pal, float t)
        {
            switch (theme)
            {
                case PipTheme.Meadow:
                case PipTheme.Sky:
                case PipTheme.Grove:
                case PipTheme.Ridge:
                    {
                        var sun = theme == PipTheme.Ridge ? new Color(255, 220, 160) : new Color(255, 250, 220);
                        _d.Dot(new Vector2(1040, 120), 70f, sun * 0.18f);
                        _d.Dot(new Vector2(1040, 120), 42f, sun * 0.9f);
                        for (int k = 0; k < 5; k++)
                        {
                            float cx = (k * 310 + t * (6 + k)) % 1500 - 160, cy = 90 + (k * 53) % 150;
                            var cc = Color.White * (theme == PipTheme.Sky ? 0.85f : 0.65f);
                            _d.Rect(cx, cy, 110, 16, cc);
                            _d.Rect(cx + 18, cy - 10, 54, 14, cc);
                            _d.Rect(cx + 60, cy - 6, 34, 10, cc);
                        }
                        break;
                    }
                case PipTheme.Dusk:
                case PipTheme.Falls:
                case PipTheme.Cave:
                case PipTheme.Den:
                case PipTheme.Hollow:
                    for (int k = 0; k < 60; k++)
                    {
                        float sx = (k * 197.3f) % 1280, sy = (k * 61.7f) % 380;
                        float tw = 0.35f + 0.35f * MathF.Sin(t * 1.5f + k);
                        _d.Rect(sx, sy, 2, 2, Color.White * tw * (theme == PipTheme.Dusk || theme == PipTheme.Falls ? 0.9f : 0.35f));
                    }
                    if (theme == PipTheme.Dusk || theme == PipTheme.Falls) { _d.Dot(new Vector2(980, 130), 30f, new Color(250, 240, 210)); _d.Dot(new Vector2(992, 124), 26f, Color.Lerp(pal.SkyTop, pal.SkyBottom, 0.15f)); }
                    break;
            }
        }

        /// <summary>Tree / spire silhouettes on the middle band (screen space, parallax 0.3).</summary>
        private void DrawBandDetail(PipTheme theme, PipPalette pal, float cameraX)
        {
            var band = PipBackdrop.Mid;
            var c = Color.Lerp(pal.Far, pal.Near, 0.5f);
            float scroll = cameraX * band.Parallax;
            int first = (int)Math.Floor(scroll / 90f) - 1;
            for (int i = first; i < first + 17; i++)
            {
                uint h = TileHash(i, 7, 5);
                if ((h & 3) == 0) continue;
                float x = i * 90f - scroll + (h >> 4) % 40;
                float baseY = band.BaseY - ECS_Base.Mechanics.Rendering.ParallaxSkyline.RollingHills((i * 90f + (h >> 4) % 40), band.Period, band.Amplitude, band.Seed) + 6;
                float size = 26 + (h >> 10) % 24;
                switch (theme)
                {
                    case PipTheme.Cave:
                    case PipTheme.Falls:
                    case PipTheme.Den:
                        _d.Triangle(x, baseY - size * 1.6f, size * 0.7f, size * 1.6f + 8, Shade(c, -0.08f)); // spires
                        break;
                    case PipTheme.Sky:
                        _d.Rect(x - size * 0.6f, baseY - size * 0.5f, size * 1.2f, size * 0.5f + 8, Color.Lerp(c, Color.White, 0.3f)); _d.Rect(x - size * 0.3f, baseY - size * 0.8f, size * 0.6f, size * 0.3f, Color.Lerp(c, Color.White, 0.3f)); // cloud banks
                        break;
                    default:
                        {
                            // blocky round tree: trunk + three stacked slabs (pixel look, no soft dots)
                            var crown = Shade(c, -0.1f);
                            float w = size * 0.9f;
                            _d.Rect(x - 2, baseY - size * 0.6f, 4, size * 0.6f + 8, Shade(c, -0.22f));
                            _d.Rect(x - w * 0.35f, baseY - size * 1.25f, w * 0.7f, size * 0.2f, crown);
                            _d.Rect(x - w * 0.5f, baseY - size * 1.08f, w, size * 0.35f, crown);
                            _d.Rect(x - w * 0.4f, baseY - size * 0.75f, w * 0.8f, size * 0.18f, crown);
                            _d.Rect(x - w * 0.3f, baseY - size * 1.2f, w * 0.25f, size * 0.12f, Shade(c, 0.06f));
                            break;
                        }
                }
            }
        }
    }
}
