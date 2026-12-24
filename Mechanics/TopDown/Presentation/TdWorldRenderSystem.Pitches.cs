using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Imprint.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Pitches;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>
    /// Round 4 pitch art: the Hush (grey ground, fog walls, drifting mist, the restore wave), lamps and the lantern, dark
    /// rooms, THE HUSH WARDEN, pitch people, memory objects, the changeling hero, and the walking town (plank deck, rim,
    /// the ground sliding past far below, the beast's legs and head; the beast's underside at the first stop).
    /// </summary>
    public sealed partial class TdWorldRenderSystem
    {
        private static readonly Color HushFog = new Color(206, 210, 222);

        private static Color Desaturate(Color c, float amount)
        {
            if (amount <= 0f) return c;
            int l = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
            var grey = new Color((int)(l * 0.78f + 52), (int)(l * 0.78f + 54), (int)(l * 0.78f + 62), c.A);
            return Color.Lerp(c, grey, MathHelper.Clamp(amount, 0f, 1f));
        }

        /// <summary>MERRYWICK's palette fades with the Hush (and comes back with the wave); other pitch themes are untouched.</summary>
        private void PitchPalette(TdSession session, ref Palette pal, int tx, int ty)
        {
            if (session.Area?.Id != TdWorld.LampVale) return;
            float grey = 1f - TdLamplighter.RestoreAmount(session, new Point(tx, ty));
            if (session.Pow.Withered || grey < 1f)
            {
                // undo the TWO VALES wither tint the faded layer would bring: this is the Hush, not a dry vale
                var basePal = PaletteFor(TdTheme.Vale);
                var tint = RegionTint(session)[tx, ty];
                pal = basePal;
                pal.Floor = tint; pal.FloorDot = TdPaint.Shade(tint, 1.1f);
            }
            if (grey <= 0f) return;
            pal.Floor = Desaturate(pal.Floor, grey); pal.FloorDot = Desaturate(pal.FloorDot, grey); pal.Path = Desaturate(pal.Path, grey);
            pal.Wall = Desaturate(pal.Wall, grey); pal.WallTop = Desaturate(pal.WallTop, grey); pal.WallDark = Desaturate(pal.WallDark, grey);
            pal.Water = Desaturate(pal.Water, grey); pal.Accent = Desaturate(pal.Accent, grey);
        }

        private static Palette PitchThemePalette(TdTheme theme) => theme switch
        {
            TdTheme.Lamp => new Palette
            {
                Floor = new Color(70, 74, 92), FloorDot = new Color(80, 84, 104), Path = new Color(96, 96, 112),
                Wall = new Color(92, 96, 118), WallTop = new Color(124, 128, 150), WallDark = new Color(46, 48, 62),
                Water = new Color(50, 70, 110), Accent = new Color(255, 210, 120),
            },
            _ => new Palette
            {
                Floor = new Color(150, 112, 74), FloorDot = new Color(130, 96, 62), Path = new Color(170, 130, 86),
                Wall = new Color(120, 100, 84), WallTop = new Color(150, 128, 106), WallDark = new Color(70, 56, 46),
                Water = new Color(60, 110, 170), Accent = new Color(255, 200, 110),
            },
        };

        private bool DrawPitchTile(TdSession session, Palette pal, int tx, int ty, char c)
        {
            if (!TdPitchRules.IsPitchArea(session) && c is not (TdTiles.Lamp or TdTiles.LampLit)) return false;
            float x = tx * 16, y = ty * 16;
            string area = session.Area.Id;
            float grey = area == TdWorld.LampVale ? 1f - TdLamplighter.RestoreAmount(session, new Point(tx, ty)) : 0f;
            switch (c)
            {
                case TdTiles.Fog:
                {
                    Ground(pal, x, y, tx, ty);
                    float thin = LanternThin(session, x + 8, y + 8);
                    for (int i = 0; i < 3; i++)
                    {
                        float ox = MathF.Sin(_time * 0.6f + tx * 1.7f + i * 2.1f) * 3f, oy = MathF.Cos(_time * 0.5f + ty * 1.3f + i) * 2f;
                        _p.Ellipse(new Vector2(x + 4 + i * 4 + ox, y + 6 + (i % 2) * 5 + oy), 7f, 5f, HushFog * (0.75f - thin * 0.45f));
                    }
                    _p.Rect(x + 2, y + 3, 12, 10, HushFog * (0.45f - thin * 0.3f));
                    return true;
                }
                case TdTiles.Lamp:
                case TdTiles.LampLit:
                {
                    Ground(pal, x, y, tx, ty);
                    bool lit = c == TdTiles.LampLit;
                    _p.Ellipse(new Vector2(x + 8, y + 14), 6, 2, new Color(0, 0, 0, 80));
                    _p.Rect(x + 5, y + 12, 6, 3, Desaturate(new Color(70, 66, 76), grey));
                    _p.Rect(x + 7, y - 6, 2, 19, Desaturate(new Color(60, 56, 66), grey));
                    _p.Rect(x + 3, y - 14, 10, 9, Desaturate(new Color(70, 64, 72), grey));
                    _p.Rect(x + 4, y - 13, 8, 7, lit ? new Color(255, 210, 110) : new Color(150, 154, 166));
                    _p.Rect(x + 4, y - 16, 8, 2, Desaturate(new Color(90, 84, 92), grey));
                    if (lit)
                    {
                        float fl = MathF.Sin(_time * 9f) * 0.6f;
                        _p.Rect(x + 6, y - 12 + fl, 4, 4, new Color(255, 248, 210));
                        _p.Disc(new Vector2(x + 8, y - 9), 26f, new Color(255, 210, 120) * 0.10f);
                        _p.Disc(new Vector2(x + 8, y - 9), 14f, new Color(255, 220, 140) * 0.14f);
                    }
                    return true;
                }
                case TdTiles.HouseWall:
                {
                    var wall = TownHouseColor(area, tx, ty, false);
                    _p.Rect(x, y, 16, 16, Desaturate(wall, grey));
                    _p.Rect(x, y + 15, 16, 1, Desaturate(TdPaint.Shade(wall, 0.7f), grey));
                    if ((tx + ty) % 3 == 0)
                    {
                        bool glow = area == TdWorld.TownBack || (area == TdWorld.LampVale && grey < 0.5f);
                        _p.Rect(x + 4, y + 4, 8, 7, Desaturate(glow ? new Color(250, 200, 110) : new Color(80, 120, 160), grey));
                        _p.Rect(x + 7, y + 4, 2, 7, Desaturate(wall, grey));
                    }
                    return true;
                }
                case TdTiles.Roof:
                {
                    var roof = TownHouseColor(area, tx, ty, true);
                    _p.Rect(x, y, 16, 16, Desaturate(roof, grey));
                    for (int i = 0; i < 4; i++) _p.Rect(x, y + 3 + i * 4, 16, 1, Desaturate(TdPaint.Shade(roof, 0.75f), grey));
                    return true;
                }
                case TdTiles.Npc:
                {
                    if (area == TdWorld.TownBack) Planks(x, y, tx, ty); else Ground(pal, x, y, tx, ty);
                    session.Npcs.TryGetValue(new Point(tx, ty), out var id);
                    DrawPitchPerson(session, id, new Vector2(x + 8, y + 9), grey);
                    return true;
                }
                case TdTiles.Chest when session.Chests.TryGetValue(new Point(tx, ty), out var contents) && contents.StartsWith("memory:"):
                {
                    // A memory: a small glimmer, not a box.
                    Ground(pal, x, y, tx, ty);
                    float pulse = 0.5f + 0.5f * MathF.Sin(_time * 3f + tx);
                    _p.Disc(new Vector2(x + 8, y + 8), 9f + pulse * 2f, new Color(255, 240, 200) * 0.12f);
                    _p.Diamond(new Vector2(x + 8, y + 8 - pulse), 3, 4, new Color(255, 244, 210));
                    _p.Rect(x + 7, y + 3 - pulse, 2, 1, Color.White);
                    return true;
                }
                case TdTiles.ChestOpen when session.Chests.TryGetValue(new Point(tx, ty), out var opened) && opened.StartsWith("memory:"):
                    Ground(pal, x, y, tx, ty);
                    return true;
                case TdTiles.Tree when area == TdWorld.LampVale:
                    // the faded layer is the "withered" phase: keep living trees, just grey them (DrawTile with this palette)
                    if (!session.Pow.Withered) return false;
                    DrawTreeFaded(pal, x, y, tx, ty, grey);
                    return true;
                case TdTiles.Grass when area == TdWorld.LampVale && grey > 0f:
                    Ground(pal, x, y, tx, ty);
                    for (int i = 0; i < 4; i++)
                    {
                        float gx = x + 1 + i * 4, gy = y + 4 + (i % 2) * 5;
                        _p.Rect(gx, gy, 1, 6, Desaturate(new Color(50, 120, 50), grey));
                        _p.Rect(gx + 1, gy - 2, 1, 8, Desaturate(new Color(70, 150, 60), grey));
                        _p.Rect(gx + 2, gy + 1, 1, 5, Desaturate(new Color(50, 120, 50), grey));
                    }
                    return true;
                case TdTiles.Floor when area == TdWorld.TownBack:
                    Planks(x, y, tx, ty);
                    return true;
                case TdTiles.Post2:
                    if (area == TdWorld.TownBack) Planks(x, y, tx, ty); else Ground(pal, x, y, tx, ty);
                    _p.Ellipse(new Vector2(x + 8, y + 14), 4, 1.5f, new Color(0, 0, 0, 80));
                    _p.Rect(x + 7, y - 4, 2, 18, new Color(80, 60, 44));
                    _p.Rect(x + 4, y - 9, 8, 6, new Color(60, 48, 40));
                    _p.Rect(x + 5, y - 8, 6, 4, new Color(255, 200, 100));
                    _p.Disc(new Vector2(x + 8, y - 6), 16f, new Color(255, 200, 110) * 0.10f);
                    return true;
                case TdTiles.Rim:
                    DrawRim(session, x, y, tx, ty);
                    return true;
                case TdTiles.Pit when area == TdWorld.TownScout:
                    DrawChasm(session, x, y, tx, ty);
                    return true;
                case TdTiles.Drop:
                    if (area == TdWorld.TownScout) DrawUnderside(x, y, tx, ty);
                    else DrawGroundBelow(session, x, y, tx, ty);
                    return true;
            }
            return false;
        }

        private static Color TownHouseColor(string area, int tx, int ty, bool roof)
        {
            if (area != TdWorld.TownBack) return roof ? new Color(160, 70, 60) : new Color(210, 190, 150);
            // each house of the town gets its own colors (keyed by its block, so a house is one color)
            int key = tx / 4 * 7 + ty / 5 * 13;
            Color[] roofs = { new Color(70, 120, 150), new Color(170, 80, 60), new Color(90, 140, 80), new Color(200, 150, 70), new Color(130, 90, 140) };
            Color[] walls = { new Color(220, 200, 160), new Color(200, 170, 130), new Color(230, 220, 190), new Color(190, 160, 120) };
            return roof ? roofs[key % roofs.Length] : walls[key % walls.Length];
        }

        private void DrawTreeFaded(Palette pal, float x, float y, int tx, int ty, float grey)
        {
            Ground(pal, x, y, tx, ty);
            var leaf = Desaturate(new Color(56, 120, 60), grey);
            _p.Ellipse(new Vector2(x + 8, y + 14), 6, 2, new Color(0, 0, 0, 70));
            _p.Rect(x + 7, y + 9, 3, 6, Desaturate(new Color(100, 70, 46), grey));
            _p.Disc(new Vector2(x + 8, y + 7), 7f, leaf);
            _p.Disc(new Vector2(x + 6, y + 5), 3f, TdPaint.Shade(leaf, 1.2f));
        }

        private void Planks(float x, float y, int tx, int ty)
        {
            var wood = new Color(150, 112, 74);
            _p.Rect(x, y, 16, 16, wood);
            for (int i = 0; i < 4; i++) _p.Rect(x, y + i * 4 + 3, 16, 1, new Color(118, 86, 56));
            int seam = (int)(TdPaint.Hash(tx, ty, 5) * 12) + 2;
            _p.Rect(x + seam, y + (ty % 2) * 4, 1, 4, new Color(118, 86, 56));
            if (TdPaint.Hash(tx, ty, 9) > 0.8f) _p.Rect(x + 4, y + 9, 2, 1, new Color(90, 66, 44));
        }

        /// <summary>The edge of the beast's back: shaggy hide and a rope railing on posts.</summary>
        private void DrawRim(TdSession session, float x, float y, int tx, int ty)
        {
            if (session.Area.Id != TdWorld.TownBack) { _p.Rect(x, y, 16, 16, new Color(90, 76, 64)); return; }
            DrawGroundBelow(session, x, y, tx, ty);
            var hide = new Color(118, 98, 80);
            _p.Rect(x, y, 16, 16, hide);
            for (int i = 0; i < 4; i++)
            {
                float h = TdPaint.Hash(tx, ty, i);
                _p.Rect(x + i * 4, y + 10 + (int)(h * 4), 3, 6 - (int)(h * 4), TdPaint.Shade(hide, 0.75f));
            }
            _p.Rect(x, y + 2, 16, 1, new Color(200, 170, 110)); // rope
            if ((tx + ty) % 3 == 0) { _p.Rect(x + 7, y, 2, 8, new Color(90, 64, 44)); _p.Rect(x + 6, y - 1, 4, 2, new Color(110, 80, 54)); }
        }

        /// <summary>The ground far below the rim, sliding west as the beast walks east (small details: it is a long way down).</summary>
        private void DrawGroundBelow(TdSession session, float x, float y, int tx, int ty)
        {
            float travel = session.Pitch.Travel;
            var grass = new Color(76, 118, 66);
            _p.Rect(x, y, 16, 16, grass);
            // detail on a world-fixed grid that scrolls: features are 8 px apart and move with the ground
            float shift = travel % 8f;
            int baseCell = (int)MathF.Floor(travel / 8f);
            for (int cy = 0; cy < 2; cy++)
                for (int cx = -1; cx < 3; cx++)
                {
                    int gx = tx * 2 + cx + baseCell, gy = ty * 2 + cy;
                    float h = TdPaint.Hash(gx, gy, 31);
                    float px = x + cx * 8 - shift + 3, py = y + cy * 8 + 3;
                    if (px < x - 1 || px > x + 14) continue;
                    if (h > 0.85f) _p.Rect(px, py, 3, 2, new Color(110, 104, 96));      // a rock
                    else if (h > 0.62f) _p.Rect(px, py, 2, 2, new Color(96, 146, 80));  // a tuft
                    else if (h < 0.08f) _p.Rect(px, py, 4, 1, new Color(170, 150, 104)); // a bit of path
                }
            _p.Rect(x, y, 16, 16, new Color(20, 24, 40) * 0.25f); // haze: it is far below
        }

        /// <summary>THE SPLIT: a cliff face on the near side, mist in the depths, the far wall in shadow.</summary>
        private void DrawChasm(TdSession session, float x, float y, int tx, int ty)
        {
            bool nearEdge = session.Tile(tx, ty - 1) != TdTiles.Pit, farEdge = session.Tile(tx, ty + 1) != TdTiles.Pit;
            _p.Rect(x, y, 16, 16, new Color(14, 14, 24));
            if (nearEdge)
            {
                // the near cliff face, banded rock falling away
                _p.Rect(x, y, 16, 10, new Color(104, 86, 66));
                _p.Rect(x, y + 3, 16, 2, new Color(84, 68, 52));
                _p.Rect(x, y + 7, 16, 3, new Color(66, 54, 44));
                if (TdPaint.Hash(tx, ty, 3) > 0.6f) _p.Rect(x + (int)(TdPaint.Hash(tx, ty, 4) * 12), y + 10, 3, 3, new Color(66, 54, 44));
            }
            if (farEdge) { _p.Rect(x, y + 11, 16, 5, new Color(40, 36, 40)); _p.Rect(x, y + 15, 16, 1, new Color(70, 62, 60)); }
            // drifting mist in the depths
            float drift = (_time * 6f + tx * 16f) % 64f;
            float a = 0.12f + 0.1f * MathF.Sin(_time * 0.7f + tx * 0.9f + ty);
            if (!nearEdge) _p.Ellipse(new Vector2(x + drift / 4f, y + 8), 12f, 4f, new Color(190, 196, 214) * a);
        }

        /// <summary>At the first stop: the beast's belly overhead (fur, ribs of shadow).</summary>
        private void DrawUnderside(float x, float y, int tx, int ty)
        {
            var fur = new Color(92, 76, 64);
            float depth = Math.Clamp(ty / 6f, 0f, 1f);
            _p.Rect(x, y, 16, 16, TdPaint.Shade(fur, 0.55f + depth * 0.35f));
            for (int i = 0; i < 3; i++)
            {
                float h = TdPaint.Hash(tx, ty, i + 40);
                _p.Rect(x + (int)(h * 13), y + 3 + i * 5, 2, 4, TdPaint.Shade(fur, 0.45f + depth * 0.3f));
            }
            if (ty == 5) { _p.Rect(x, y + 12, 16, 4, new Color(60, 48, 40)); for (int i = 0; i < 4; i++) _p.Rect(x + i * 4 + 1, y + 14, 2, 3, new Color(70, 58, 48)); }
        }

        private float LanternThin(TdSession session, float wx, float wy)
        {
            float r = TdLamplighter.LanternRadius(session);
            if (r <= 0f || _heroCenter == null) return 0f;
            float d = Vector2.Distance(new Vector2(wx, wy), _heroCenter.Value);
            return MathHelper.Clamp(1f - d / (r * 1.2f), 0f, 1f);
        }

        private Vector2? _heroCenter;

        /// <summary>In the faded MERRYWICK creatures are Hush-made: grey, a little see-through.</summary>
        private Color HushTint(TdSession session, Entity e, Color c)
        {
            if (session.Area?.Id is not (TdWorld.LampVale or TdWorld.LampHouse) || session.Has(TdPitchRules.Restored)) return c;
            return Desaturate(c, 0.85f) * 0.85f;
        }

        // ------------------------------------------------------------------ pitch people

        private void DrawPitchPerson(TdSession session, string id, Vector2 c, float grey)
        {
            float bob = MathF.Sin(_time * 2f + c.X) > 0.6f ? -1 : 0;
            if (id == TdWorld.MotherId)
            {
                float squash = MathF.Abs(MathF.Sin(_time * 4f));
                _p.Ellipse(c + new Vector2(0, 6), 5, 2, new Color(0, 0, 0, 70));
                _p.Ellipse(c + new Vector2(0, 2 + squash), 6f, 4.5f - squash * 0.5f, new Color(110, 190, 80));
                _p.Rect(c.X - 3, c.Y + 1, 2, 2, Color.Black); _p.Rect(c.X + 1, c.Y + 1, 2, 2, Color.Black);
                _p.Rect(c.X - 4, c.Y + 3, 1, 2, new Color(140, 200, 255)); // a tear
                return;
            }
            var look = TdPortraits.People.TryGetValue(id ?? "", out var l) ? l : new TdPortraitLook(new Color(240, 200, 160), new Color(90, 70, 50), new Color(160, 160, 160), TdHair.Short);
            bool faded = session.Area.Id == TdWorld.LampVale && !TdLamplighter.NameKnown(session, id) || grey > 0.5f && session.Area.Id == TdWorld.LampVale;
            float g = faded ? 0.8f : 0f;
            bool small = id is TdWorld.TamsinId or TdWorld.DillyId or TdWorld.KitId;
            float s = small ? 0.8f : 1f;
            var body = Desaturate(look.Cloth, g);
            var skin = Desaturate(look.Skin, g);
            var hair = Desaturate(look.Hair, g);
            _p.Ellipse(c + new Vector2(0, 6), 5 * s, 2, new Color(0, 0, 0, 70));
            _p.Rect(c.X - 4 * s, c.Y - 2 * s + bob + (small ? 2 : 0), 8 * s, 7 * s, body);
            _p.Rect(c.X - 4 * s, c.Y + 4 * s + bob + (small ? 2 : 0), 8 * s, 1, TdPaint.Shade(body, 0.7f));
            float hy = c.Y - 7 * s + bob + (small ? 2 : 0);
            _p.Rect(c.X - 3 * s, hy, 6 * s, 5 * s, skin);
            switch (look.Style)
            {
                case TdHair.Cap: _p.Rect(c.X - 4 * s, hy - 1, 8 * s, 2, hair); break;
                case TdHair.Hood: _p.Rect(c.X - 4 * s, hy - 1, 8 * s, 2, body); _p.Rect(c.X - 4 * s, hy, 1, 5 * s, body); _p.Rect(c.X + 3 * s, hy, 1, 5 * s, body); break;
                case TdHair.Bun: _p.Rect(c.X - 3 * s, hy - 1, 6 * s, 2, hair); _p.Rect(c.X - 1, hy - 3, 2, 2, hair); break;
                case TdHair.Braids: _p.Rect(c.X - 3 * s, hy - 1, 6 * s, 2, hair); _p.Rect(c.X - 4 * s, hy + 1, 1, 4, hair); _p.Rect(c.X + 3 * s, hy + 1, 1, 4, hair); break;
                case TdHair.Wild: _p.Rect(c.X - 4 * s, hy - 2, 8 * s, 3, hair); break;
                default: _p.Rect(c.X - 3 * s, hy - 1, 6 * s, 2, hair); break;
            }
            if ((look.Extras & TdFaceExtra.Beard) != 0) _p.Rect(c.X - 3 * s, hy + 3 * s, 6 * s, 2, hair);
            if ((look.Extras & TdFaceExtra.Ribbon) != 0 && TdLamplighter.NameKnown(session, id)) _p.Rect(c.X + 2, hy - 2, 2, 2, new Color(90, 200, 110));
            _p.Rect(c.X - 2 * s, hy + 2 * s, 1, 1, Color.Black); _p.Rect(c.X + 1 * s, hy + 2 * s, 1, 1, Color.Black);
            if (id == TdWorld.AnselId && !session.Has(TdPitchRules.Lantern))
            {
                _p.Rect(c.X + 5, c.Y - 1 + bob, 3, 4, new Color(255, 200, 100));
                _p.Disc(new Vector2(c.X + 6.5f, c.Y + bob), 9f, new Color(255, 200, 110) * 0.12f);
            }
        }

        // ------------------------------------------------------------------ items

        private void DrawPitchItemIcon(string kind, Vector2 c)
        {
            switch (kind)
            {
                case "flame":
                {
                    float fl = MathF.Sin(_time * 12f) * 0.8f;
                    _p.Disc(c, 10f, new Color(255, 200, 100) * 0.18f);
                    _p.Disc(c + new Vector2(0, 1), 4f, new Color(255, 140, 50));
                    _p.Disc(c + new Vector2(0, -1 + fl * 0.3f), 2.6f, new Color(255, 230, 120));
                    _p.Rect(c.X - 0.5f, c.Y - 5 + fl, 1, 2, new Color(255, 250, 220));
                    break;
                }
                case "lantern":
                case "oil":
                    _p.Rect(c.X - 3, c.Y - 4, 6, 8, new Color(70, 64, 72));
                    _p.Rect(c.X - 2, c.Y - 3, 4, 6, kind == "oil" ? new Color(220, 170, 80) : new Color(255, 210, 110));
                    _p.Rect(c.X - 1, c.Y - 6, 2, 2, new Color(90, 84, 92));
                    break;
                case "ribbon":
                    _p.Line(c + new Vector2(-5, -2), c + new Vector2(0, 1), new Color(90, 200, 110), 2f);
                    _p.Line(c + new Vector2(5, -2), c + new Vector2(0, 1), new Color(90, 200, 110), 2f);
                    _p.Line(c + new Vector2(0, 1), c + new Vector2(-3, 6), new Color(70, 170, 90), 2f);
                    _p.Line(c + new Vector2(0, 1), c + new Vector2(3, 6), new Color(70, 170, 90), 2f);
                    break;
                case "musicbox":
                    _p.Rect(c.X - 5, c.Y - 3, 10, 7, new Color(150, 100, 60));
                    _p.Rect(c.X - 5, c.Y - 4, 10, 2, new Color(190, 140, 80));
                    _p.Rect(c.X + 4, c.Y - 1, 3, 1, new Color(220, 210, 160));
                    break;
            }
        }

        // ------------------------------------------------------------------ the hero in a pitch

        /// <summary>The changeling replaces the human hero. True when it drew the hero.</summary>
        private bool DrawPitchHero(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 c)
        {
            if (session.Pitch.Active != TdPitch.Changeling) return false;
            var f = pc.Facing.LengthSquared() > 0.01f ? pc.Facing : Vector2.UnitY;
            bool moving = pc.Action == TdPlayerAction.Free && world.GetComponent<VelocityComponent>(player).Value.LengthSquared() > 1f;
            float walk = moving ? Math.Max(0.01f, pc.StepTime) : 0f;
            string trait = world.TryGetComponent<ImprintCarrierComponent>(player, out var carrier) && carrier.Has ? carrier.Trait : null;
            if (trait != null) TdChangelingArt.DrawShape(_p, session.Pitch.Design, trait, c, f, walk, _time);
            else TdChangelingArt.Draw(_p, session.Pitch.Design, c + new Vector2(0, -1), f, walk, _time);
            if (pc.Action == TdPlayerAction.ItemGet && pc.HeldItem != null) DrawItemIcon(pc.HeldItem, c + new Vector2(0, -16));
            return true;
        }

        // ------------------------------------------------------------------ THE HUSH WARDEN

        private void DrawWarden(World world, Entity e, Vector2 c, Rectangle r, Color body, float tell)
        {
            if (!world.TryGetComponent<TdWardenComponent>(e, out var w)) return;
            bool solid = TdWarden.Tangible(w);
            float a = solid ? 1f : 0.55f + 0.15f * MathF.Sin(_time * 6f);
            if (w.State == TdWardenState.Dead) a *= Math.Max(0f, w.Timer / TdWardenTuning.DeathSeconds);
            float lift = 4f + MathF.Sin(_time * 2.4f + (w.Decoy ? w.Angle : 0f)) * 1.5f;
            if (!w.Decoy) _p.Ellipse(c + new Vector2(0, 10), 7, 2.2f, new Color(0, 0, 0, 110)); // only the real one casts a shadow
            var col = body;
            if (w.State == TdWardenState.Tell) col = TdPaint.Mix(body, new Color(255, 120, 110), 0.5f + 0.3f * MathF.Sin(_time * 30f));
            var top = c + new Vector2(0, -lift);
            // a tattered hood of fog: layered drifting rows, a dark face, two cold eyes
            for (int i = 0; i < 6; i++)
            {
                float wv = MathF.Sin(_time * 3f + i * 0.9f) * 1.5f;
                float wdt = 7f - MathF.Abs(i - 2.5f) * 0.6f + i * 0.4f;
                _p.Rect(top.X - wdt + wv, top.Y - 6 + i * 3, wdt * 2, 3, col * (a * (0.95f - i * 0.08f)));
            }
            _p.Ellipse(top + new Vector2(0, -5), 6f, 6f, col * a);
            _p.Ellipse(top + new Vector2(0, -3), 4f, 4.2f, new Color(40, 42, 58) * a);
            var eye = w.State == TdWardenState.Tell ? new Color(255, 120, 110) : new Color(190, 230, 255);
            _p.Rect(top.X - 3, top.Y - 4, 2, 2, eye * a); _p.Rect(top.X + 1, top.Y - 4, 2, 2, eye * a);
            if (!w.Decoy && solid)
            {
                // the stolen first flame glows inside it when it takes shape
                float fl = MathF.Sin(_time * 10f) * 0.5f;
                _p.Disc(top + new Vector2(0, 4), 5f + fl, new Color(255, 170, 70) * 0.35f);
                _p.Disc(top + new Vector2(0, 4), 2.2f, new Color(255, 230, 140));
            }
            for (int i = 0; i < 3; i++)
            {
                float t = (_time * 0.8f + i * 0.33f + (w.Decoy ? 0.5f : 0f)) % 1f;
                _p.Rect(top.X - 5 + i * 5, top.Y + 12 + t * 6, 2, 2, col * (a * (1f - t)));
            }
        }

        // ------------------------------------------------------------------ overlay: lantern, mist, darkness, fog walls

        private void DrawPitchOverlay(World world, TdSession session, Rectangle view)
        {
            var player = TdQuery.Player(world);
            _heroCenter = player != null ? TdQuery.Center(world, player) : null;
            if (session.Pitch.Active == TdPitch.None && !TdPitchRules.IsPitchArea(session)) return;
            string area = session.Area.Id;
            float lantern = TdLamplighter.LanternRadius(session);
            if (_heroCenter is Vector2 hc && lantern > 0f && session.Pitch.Active == TdPitch.Lamplighter)
            {
                // the lantern at the hero's side
                var pc = world.GetComponent<TdPlayerComponent>(player);
                float side = pc.Facing.X < -0.3f ? -6f : 6f;
                var at = hc + new Vector2(side, 1);
                _p.Rect(at.X - 1.5f, at.Y - 2, 3, 4, new Color(255, 210, 110));
                _p.Rect(at.X - 1.5f, at.Y - 3, 3, 1, new Color(70, 64, 72));
                _p.Disc(at, lantern * 0.55f, new Color(255, 214, 140) * 0.06f);
                _p.Disc(at, lantern * 0.3f, new Color(255, 220, 150) * 0.08f);
            }
            if (area == TdWorld.LampVale && !session.Has(TdPitchRules.Restored))
            {
                // drifting mist over the faded vale (thinner where the wave has passed and by the lantern)
                for (int i = 0; i < 26; i++)
                {
                    float px = view.Left + ((i * 97 + _time * (6 + i % 5)) % (view.Width + 60)) - 30;
                    float py = view.Top + (i * 53 % Math.Max(1, view.Height));
                    var tile = TdSession.TileAt(new Vector2(px, py));
                    float grey = 1f - TdLamplighter.RestoreAmount(session, tile);
                    float alpha = 0.16f * grey * (1f - LanternThin(session, px, py));
                    if (alpha > 0.01f) _p.Ellipse(new Vector2(px, py), 22f, 6f, HushFog * alpha);
                }
                if (session.Pitch.Restoring)
                {
                    // the wave front: a ring of warm light spreading from the lamp
                    float reach = session.Pitch.RestoreTime * TdLampTuning.WaveSpeed * TdTiles.Size;
                    var lamp = TdSession.TileCenter(TdWorld.LampSpot);
                    _p.Ring(lamp, reach, new Color(255, 230, 160) * 0.5f, 3f, 64);
                    _p.Ring(lamp, Math.Max(1f, reach - 10f), new Color(255, 230, 160) * 0.22f, 2f, 64);
                }
            }
            if (area == TdWorld.TownBack) DrawBeastParts(session, view);
            if (area == TdWorld.TownScout) DrawScoutBeast(session);
            // darkness: the dark stair, and the lamp room once the warden drinks the light
            TdWardenComponent? warden = null;
            foreach (var e in world.Query<TdWardenComponent>()) { var w = world.GetComponent<TdWardenComponent>(e); if (!w.Decoy) warden = w; }
            bool dark = TdLamplighter.IsDarkRoom(session) || (warden is { } wd && wd.Phase == 3 && wd.State != TdWardenState.Dead && area == TdWorld.LampHouse);
            if (dark) DrawDarkness(world, session, view, lantern, warden);
            if (warden is { WaveOn: true } wave) DrawFogWall(session, wave);
        }

        private void DrawDarkness(World world, TdSession session, Rectangle view, float lantern, TdWardenComponent? warden)
        {
            var lights = new List<(Vector2 at, float r)>();
            if (_heroCenter is Vector2 hc) lights.Add((hc, lantern > 0f ? lantern : 18f));
            var room = TdSession.RoomRect(session.Room);
            for (int ty = room.Top / 16; ty < room.Bottom / 16; ty++)
                for (int tx = room.Left / 16; tx < room.Right / 16; tx++)
                    if (session.Tile(tx, ty) is TdTiles.BrazierLit or TdTiles.LampLit) lights.Add((TdSession.TileCenter(new Point(tx, ty)), 30f));
            if (warden is { State: TdWardenState.Drink })
                foreach (var e in world.Query<TdWardenComponent>())
                    if (!world.GetComponent<TdWardenComponent>(e).Decoy) lights.Add((TdQuery.Center(world, e), 22f));
            const int Cell = 4;
            var r = Rectangle.Intersect(view, room);
            for (int y = r.Top - r.Top % Cell; y < r.Bottom; y += Cell)
                for (int x = r.Left - r.Left % Cell; x < r.Right; x += Cell)
                {
                    float best = 9f;
                    var p = new Vector2(x + Cell / 2f, y + Cell / 2f);
                    foreach (var (at, rad) in lights) best = Math.Min(best, Vector2.Distance(p, at) / rad);
                    float a = MathHelper.Clamp((best - 0.55f) / 0.45f, 0f, 1f) * 0.93f;
                    if (a > 0.02f) _p.Rect(x, y, Cell, Cell, new Color(6, 6, 14) * a);
                }
        }

        private void DrawFogWall(TdSession session, TdWardenComponent w)
        {
            var room = TdSession.RoomRect(session.Room);
            float span = w.WaveVertical ? room.Height : room.Width;
            for (float t = 4f; t < span; t += 6f)
            {
                if (MathF.Abs(t - w.WaveGap) < TdWardenTuning.WaveGapHalf) continue;
                float wob = MathF.Sin(_time * 5f + t * 0.3f) * 2f;
                var at = w.WaveVertical ? new Vector2(room.Left + w.WavePos + wob, room.Top + t) : new Vector2(room.Left + t, room.Top + w.WavePos + wob);
                _p.Ellipse(at, 6f, 5f, HushFog * 0.85f);
                _p.Ellipse(at + new Vector2(1, -1), 3f, 2.5f, Color.White * 0.6f);
            }
        }

        // ------------------------------------------------------------------ the beast under the town

        /// <summary>The beast's legs on both sides of the town and its head at the front (east), stepping as it walks.</summary>
        private void DrawBeastParts(TdSession session, Rectangle view)
        {
            float travel = session.Pitch.Travel;
            float stride = TdTownTuning.Stride;
            var hide = new Color(118, 98, 80);
            // legs: two each side, in diagonal pairs; a planted foot slides back with the ground, a lifted one swings forward
            (float x, float side, float phase)[] legs = { (9f, -1f, 0f), (29f, -1f, 0.5f), (11f, 1f, 0.5f), (27f, 1f, 0f) };
            foreach (var (lx, side, phase) in legs)
            {
                float t = ((travel / (stride * 2f)) + phase) % 1f;
                bool lifted = t > 0.5f;
                float off = lifted ? MathHelper.Lerp(-10f, 10f, (t - 0.5f) * 2f) : MathHelper.Lerp(10f, -10f, t * 2f);
                if (session.Pitch.Speed < 0.5f) { off = 0f; lifted = false; }
                float baseY = side < 0 ? 2 * 16f : 17 * 16f;
                var hip = new Vector2(lx * 16f, baseY + side * 4f);
                var foot = hip + new Vector2(off, side * (lifted ? 20f : 26f));
                _p.Line(hip, foot, TdPaint.Shade(hide, 0.85f), 12f);
                _p.Ellipse(foot + new Vector2(0, side * 2f), 9f, 5f, TdPaint.Shade(hide, lifted ? 0.8f : 0.7f));
                for (int k = -1; k <= 1; k++) _p.Rect(foot.X + k * 4 - 1, foot.Y + side * 5f, 2, 3, new Color(220, 210, 190));
            }
            // head at the front, swaying a little with each stride
            float sway = MathF.Sin(travel / stride * MathF.PI) * 2f * Math.Min(1f, session.Pitch.Speed / 5f);
            var head = new Vector2(39.2f * 16f, 9.5f * 16f + sway);
            _p.Ellipse(head, 24f, 30f, hide);
            _p.Ellipse(head + new Vector2(10f, 0), 14f, 18f, TdPaint.Shade(hide, 1.1f));
            _p.Line(head + new Vector2(4f, -22f), head + new Vector2(22f, -38f), new Color(230, 220, 196), 4f); // horns
            _p.Line(head + new Vector2(4f, 22f), head + new Vector2(22f, 38f), new Color(230, 220, 196), 4f);
            _p.Rect(head.X + 14, head.Y - 9, 4, 4, new Color(30, 24, 20)); _p.Rect(head.X + 14, head.Y + 5, 4, 4, new Color(30, 24, 20));
            // tail at the back
            float tail = MathF.Sin(_time * 1.3f) * 10f;
            _p.Line(new Vector2(0.6f * 16f, 9.5f * 16f), new Vector2(-1f * 16f, 9.5f * 16f + tail), hide, 8f);
        }

        /// <summary>At the first stop: two of the beast's legs coming down beside the ladder, and its head over the chasm.</summary>
        private void DrawScoutBeast(TdSession session)
        {
            var hide = new Color(110, 92, 76);
            foreach (float lx in new[] { 8f, 31f })
            {
                var top = new Vector2(lx * 16f, 5 * 16f);
                _p.Rect(top.X - 9, top.Y, 18, 30, TdPaint.Shade(hide, 0.8f));
                _p.Ellipse(top + new Vector2(0, 32), 13f, 6f, TdPaint.Shade(hide, 0.7f));
                for (int k = -1; k <= 1; k++) _p.Rect(top.X + k * 6 - 1, top.Y + 35, 3, 3, new Color(220, 210, 190));
            }
            // the rope ladder
            for (int i = 0; i < 6; i++) _p.Rect(20 * 16f + 3, 5 * 16f + 4 + i * 2, 10, 1, new Color(200, 170, 110));
            // the head, lowered at the near edge, sniffing at the drop
            float sniff = MathF.Sin(_time * 1.7f) * 2f;
            var head = new Vector2(36f * 16f, 11f * 16f + sniff);
            _p.Ellipse(head + new Vector2(0, 3), 26f, 6f, new Color(0, 0, 0, 70));
            _p.Ellipse(head, 22f, 18f, hide);
            _p.Ellipse(head + new Vector2(-6, 10), 12f, 9f, TdPaint.Shade(hide, 1.1f));
            _p.Line(head + new Vector2(-14, -12), head + new Vector2(-30, -26), new Color(230, 220, 196), 4f);
            _p.Line(head + new Vector2(14, -12), head + new Vector2(30, -26), new Color(230, 220, 196), 4f);
            float lid = MathF.Max(0f, MathF.Sin(_time * 0.6f)) * 2f;
            _p.Rect(head.X - 12, head.Y - 4, 5, 4 - lid, new Color(30, 24, 20)); _p.Rect(head.X + 7, head.Y - 4, 5, 4 - lid, new Color(30, 24, 20));
        }
    }
}
