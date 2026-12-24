using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Pitches;
using ECS_Base.Mechanics.TopDown.Systems;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>
    /// Round 4 pitch screens over the game: the pitch objective line, the title's PITCHES picker, the CHANGELING lineup
    /// (three designs, idle + walk + their borrowed shapes) and THE WALKING TOWN scene (side view of the beast crossing the
    /// vale, then top down over the real vale map with the camera pulling out to show its size).
    /// </summary>
    public sealed class TdPitchScreenRenderSystem : IDisposable
    {
        private const float W = 1280f, H = 720f;
        private static readonly Color Paper = new Color(244, 236, 214), Gold = new Color(255, 214, 110), Dim = new Color(170, 160, 150);
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private readonly TdPaint _p;
        private readonly SpriteFont _font;
        private char[,] _vale;

        public TdPitchScreenRenderSystem(GraphicsDevice device, ContentManager content)
        {
            _device = device;
            _batch = new SpriteBatch(device);
            _p = new TdPaint(_batch, WhitePixel.For(device));
            _font = content.Load<SpriteFont>("Default");
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            var s = TdQuery.Session(world);
            if (s == null) return;
            bool picker = s.Screen == TdScreen.Title && s.Pitch.Picker;
            bool live = s.Pitch.Active != TdPitch.None && s.Screen != TdScreen.Title;
            if (!picker && !live) return;
            _p.Pixel = WhitePixel.For(_device);
            if (live && s.Pitch.Scene) { DrawScene(s); return; }
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, null, null, null, RenderResolution.Matrix);
            if (picker) DrawPicker(s);
            else if (s.Pitch.Lineup) DrawLineup(s);
            else
            {
                DrawBarks(world, s);
                if (s.Dialogue == null && s.Screen == TdScreen.Play && s.ToastTime <= 0f && s.BannerTime <= 0f) DrawObjective(world, s);
            }
            _batch.End();
        }

        private void Text(string text, float x, float y, Color c, float scale = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            UIFonts.DrawString(_batch, _font, text, new Vector2(x + 2, y + 2), new Color(0, 0, 0, 170), scale);
            UIFonts.DrawString(_batch, _font, text, new Vector2(x, y), c, scale);
        }

        private void Centered(string text, float cx, float y, Color c, float scale = 1f)
        {
            var size = UIFonts.Measure(_font, text ?? "", scale);
            Text(text, MathF.Round(cx - size.X / 2f), y, c, scale);
        }

        // ------------------------------------------------------------------ objective, barks

        private void DrawObjective(World world, TdSession s)
        {
            var (main, side) = TdPitchSystem.Objective(world, s);
            if (main == null) return;
            float y = TdTuning.HudWorldHeight * TdTuning.Zoom + 10;
            float w = Math.Max(UIFonts.Measure(_font, main, 0.8f).X, side == null ? 0 : UIFonts.Measure(_font, side, 0.72f).X) + 28;
            _p.Rect(W - w - 14, y, w, side == null ? 34 : 60, new Color(20, 18, 26, 190));
            _p.Rect(W - w - 14, y, 4, side == null ? 34 : 60, Gold);
            Text(main, W - w, y + 7, Paper, 0.8f);
            if (side != null) Text(side, W - w, y + 34, new Color(170, 220, 160), 0.72f);
        }

        private void DrawBarks(World world, TdSession s)
        {
            if (s.Pitch.Barks.Count == 0) return;
            foreach (var b in s.Pitch.Barks)
            {
                var screen = TdScreenMath.WorldToScreen(world, b.At - new Vector2(0, b.Age * 6f));
                if (screen == null) continue;
                float a = MathHelper.Clamp(1.6f - b.Age, 0f, 1f);
                var size = UIFonts.Measure(_font, b.Text, 0.72f);
                var at = screen.Value - new Vector2(size.X / 2f, 0);
                _p.Rect(at.X - 8, at.Y - 4, size.X + 16, size.Y + 8, new Color(250, 246, 236) * (0.9f * a));
                _p.Rect(at.X + size.X / 2f - 3, at.Y + size.Y + 4, 6, 5, new Color(250, 246, 236) * (0.9f * a));
                UIFonts.DrawString(_batch, _font, b.Text, at, TdPaint.Shade(b.Color, 0.45f) * a, 0.72f);
            }
        }

        // ------------------------------------------------------------------ picker

        private void DrawPicker(TdSession s)
        {
            _p.Rect(0, 0, W, H, new Color(10, 10, 16, 235));
            Centered("DIRECTION PITCHES", W / 2f, 70, Gold, 1.6f);
            Centered("Three directions THORNVALE could grow into. Each is a short playable slice.", W / 2f, 128, Dim, 0.85f);
            var entries = TdPitchMenu.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                bool on = i == s.SubIndex;
                float y = 190 + i * 74;
                if (on) _p.Rect(260, y - 8, 760, 66, new Color(60, 48, 36, 220));
                Text(entries[i].Label, 290, y, on ? Gold : Paper, 1.05f);
                if (!string.IsNullOrEmpty(entries[i].Sub)) Text(entries[i].Sub, 290, y + 30, Dim, 0.72f);
            }
            Centered(TdPrompts.MenuHint(), W / 2f, H - 56, Dim, 0.85f);
        }

        // ------------------------------------------------------------------ CHANGELING lineup

        private void DrawLineup(TdSession s)
        {
            float t = s.Pitch.LineupTime;
            // a soft dusk backdrop with a hill line
            for (int i = 0; i < 18; i++) _p.Rect(0, i * 40, W, 40, TdPaint.Mix(new Color(46, 40, 70), new Color(150, 110, 110), i / 17f));
            _p.Ellipse(new Vector2(W / 2f, H + 260), 900, 420, new Color(70, 96, 64));
            _p.Ellipse(new Vector2(W / 2f, H + 300), 980, 420, new Color(58, 82, 54));
            Centered("CHANGELING: THE THREE HEROES", W / 2f, 34, Gold, 1.5f);
            Centered("Not human. Each can take the shape of whatever creature it touches.", W / 2f, 86, Paper, 0.85f);
            var all = TdChangelingArt.All;
            for (int i = 0; i < all.Length; i++)
            {
                var d = all[i];
                bool on = d == s.Pitch.Design;
                float cx = 240 + i * 400, cy = 318;
                if (on) { _p.Ellipse(new Vector2(cx, cy + 104), 130, 24, TdChangelingArt.Accent(d) * 0.35f); }
                _p.Ellipse(new Vector2(cx, cy + 100), 80, 15, new Color(0, 0, 0, 70));
                // idle, big, facing down; every few seconds it turns and walks in place
                float phase = (t + i * 1.3f) % 6f;
                Vector2 facing = phase < 3f ? Vector2.UnitY : phase < 4.5f ? Vector2.UnitX : -Vector2.UnitX;
                float walk = phase < 3f ? 0f : t * 1.0f + 0.01f;
                string expr = phase is > 2.2f and < 3f ? "happy" : null;
                TdChangelingArt.Draw(_p, d, new Vector2(cx, cy), facing, walk, t, 9.5f, false, expr);
                Centered(TdChangelingArt.Name(d), cx, cy + 128, on ? Gold : Paper, 1.4f);
                Centered(TdChangelingArt.Kind(d), cx, cy + 172, new Color(200, 210, 230), 0.85f);
                float ly = cy + 204;
                foreach (var line in Wrap(TdChangelingArt.Personality(d), 340, 0.8f)) { Centered(line, cx, ly, new Color(226, 218, 204), 0.8f); ly += 27; }
                // its borrowed shapes, small, at the side: the same creature with its mark (eyes, colors)
                float sx = cx - 84;
                foreach (var trait in new[] { Powers.TdPowerInfo.Hop, Powers.TdPowerInfo.Spark, Powers.TdPowerInfo.Shell })
                {
                    TdChangelingArt.DrawShape(_p, d, trait, new Vector2(sx, cy - 150), Vector2.UnitY, t + 0.01f, t, 3.4f);
                    sx += 84;
                }
            }
            Centered("Above each: its borrowed shapes (mossling, wisp, shellback) keep the hero's eyes and colors.", W / 2f, 124, new Color(226, 218, 204), 0.78f);
            if (s.Pitch.Stage != "lineup")
                Centered($"{TdPrompts.LeftRight()}  CHOOSE     {TdPrompts.Confirm()}  START", W / 2f, H - 44, Gold, 0.9f);
        }

        private List<string> Wrap(string text, float width, float scale)
        {
            var lines = new List<string>();
            string line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (UIFonts.Measure(_font, next, scale).X > width && line.Length > 0) { lines.Add(line); line = word; }
                else line = next;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }

        // ------------------------------------------------------------------ THE WALKING TOWN scene

        private void DrawScene(TdSession s)
        {
            float t = s.Pitch.SceneTime % TdTownTuning.SceneSeconds;
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, null, null, null, RenderResolution.Matrix);
            if (t < TdTownScene.SideSeconds) DrawSideView(t);
            else { _batch.End(); DrawTopDown(t - TdTownScene.SideSeconds); _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, null, null, null, RenderResolution.Matrix); }
            // caption bar under the picture, fades between shots
            float fade = Math.Min(1f, Math.Min(t / 0.8f, Math.Abs(t - TdTownScene.SideSeconds) / 0.5f));
            if (fade < 1f) _p.Rect(0, 0, W, H, Color.Black * (1f - fade));
            string caption = t < TdTownScene.SideSeconds ? "THE WALKING TOWN: a village that lives on the back of a beast" : "She walks the whole vale. Every stop is a new region to scout.";
            if (t > TdTownScene.SideSeconds + 9f) caption = "THORNVALE's real overworld (120 x 70 tiles), and her, to scale";
            Centered(caption, W / 2f, H - 50, Paper, 0.9f);
            if (s.Pitch.Stage != "scene") Centered($"{TdPrompts.Confirm()}  SKIP", W - 120, 20, Dim, 0.7f);
            _batch.End();
        }

        private void DrawSideView(float t)
        {
            // sky, far mountains, hills, ground: the beast stays near the middle, the land slides past
            for (int i = 0; i < 12; i++) _p.Rect(0, i * 40, W, 40, TdPaint.Mix(new Color(120, 160, 210), new Color(240, 210, 170), i / 11f));
            _p.Disc(new Vector2(1040, 120), 46, new Color(255, 240, 200));
            float travel = t * 70f;
            Hills(travel * 0.15f, 360, 140, new Color(130, 150, 180), 3);
            Hills(travel * 0.35f, 420, 90, new Color(96, 132, 96), 7);
            _p.Rect(0, 520, W, 200, new Color(84, 120, 70));
            for (int i = 0; i < 40; i++)
            {
                float x = ((i * 137f - travel) % (W + 80) + W + 80) % (W + 80) - 40;
                _p.Rect(x, 530 + (i * 37) % 120, 10 + i % 3 * 6, 3, new Color(70, 104, 58));
                if (i % 5 == 0) { _p.Rect(x + 4, 470 + (i * 37) % 40, 6, 60, new Color(90, 64, 44)); _p.Disc(new Vector2(x + 7, 462 + (i * 37) % 40), 22, new Color(60, 110, 60)); }
            }
            // a tiny traveler on the road for scale
            float wx = 300 - (travel * 1f) % 1500 + 1300;
            _p.Rect(wx, 548, 4, 10, new Color(60, 170, 150)); _p.Rect(wx, 543, 4, 4, new Color(240, 200, 160));
            DrawBeastSide(new Vector2(560, 250), t, 1f);
            Centered("THE WALKING TOWN", W / 2f, 40, Gold, 1.6f);
        }

        private void Hills(float shift, float baseY, float height, Color c, int seed)
        {
            for (float x = -40; x < W + 40; x += 8)
            {
                float wx = x + shift;
                float h = height * (0.55f + 0.25f * MathF.Sin(wx * 0.004f + seed) + 0.2f * MathF.Sin(wx * 0.011f + seed * 2));
                _p.Rect(x, baseY - h, 9, h + 200, c);
            }
        }

        /// <summary>The beast from the side: a shaggy dome of a back with houses, stalls, lanterns and ropes; four slow legs.</summary>
        private void DrawBeastSide(Vector2 at, float t, float scale)
        {
            float stride = t * 1.1f;
            float bob = MathF.Sin(stride * MathF.Tau) * 4f;
            var hide = new Color(118, 98, 80);
            var dark = TdPaint.Shade(hide, 0.7f);
            var body = at + new Vector2(0, bob);
            // legs (far pair darker), each swinging with its own phase
            (float x, float ph, bool far)[] legs = { (-170, 0.5f, true), (150, 0f, true), (-140, 0f, false), (180, 0.5f, false) };
            foreach (var (lx, ph, far) in legs)
            {
                float sw = MathF.Sin((stride + ph) * MathF.Tau);
                var hip = body + new Vector2(lx, 90);
                var knee = hip + new Vector2(sw * 30f, 95);
                var foot = new Vector2(knee.X + sw * 10f, 520 + MathF.Max(0, -MathF.Cos((stride + ph) * MathF.Tau)) * -14f);
                var c = far ? dark : hide;
                _p.Line(hip, knee, c, 46f);
                _p.Line(knee, foot, c, 40f);
                _p.Ellipse(foot + new Vector2(0, 4), 30, 10, TdPaint.Shade(c, 0.85f));
            }
            _p.Ellipse(body + new Vector2(0, 40), 300, 105, hide);
            _p.Ellipse(body + new Vector2(0, 75), 280, 60, dark);
            _p.Ellipse(body + new Vector2(-40, 10), 230, 50, TdPaint.Shade(hide, 1.12f));
            for (int i = 0; i < 30; i++) _p.Rect(body.X - 280 + i * 19, body.Y + 108 + (i % 3) * 6, 6, 22, dark); // shaggy fringe
            // head and horns at the front (right), tail at the back
            var head = body + new Vector2(320, 70 + MathF.Sin(stride * MathF.Tau + 1f) * 6f);
            _p.Ellipse(head, 70, 56, hide);
            _p.Ellipse(head + new Vector2(40, 20), 40, 30, TdPaint.Shade(hide, 1.12f));
            _p.Line(head + new Vector2(-10, -40), head + new Vector2(30, -96), new Color(230, 220, 196), 12f);
            _p.Line(head + new Vector2(30, -96), head + new Vector2(70, -100), new Color(230, 220, 196), 10f);
            _p.Rect(head.X + 22, head.Y - 10, 10, 8, new Color(30, 24, 20));
            _p.Line(body + new Vector2(-290, 40), body + new Vector2(-340, 120 + MathF.Sin(t * 1.5f) * 16f), hide, 16f);
            // the town on top: a deck, houses of different heights, a stall, a tower, ropes and lanterns between
            _p.Rect(body.X - 250, body.Y - 70, 500, 14, new Color(150, 112, 74));
            (float x, float w, float h, Color roof)[] houses =
            {
                (-230, 70, 80, new Color(70, 120, 150)), (-150, 60, 110, new Color(170, 80, 60)), (-80, 90, 70, new Color(90, 140, 80)),
                (20, 50, 150, new Color(130, 90, 140)), (80, 80, 90, new Color(200, 150, 70)), (170, 64, 60, new Color(170, 80, 60)),
            };
            var lanterns = new List<Vector2>();
            foreach (var (hx, hw, hh, roof) in houses)
            {
                float x = body.X + hx, top = body.Y - 70 - hh;
                _p.Rect(x, top, hw, hh, new Color(220, 200, 160));
                _p.Rect(x - 6, top - 22, hw + 12, 24, roof);
                _p.Rect(x + hw / 2f - 8, top + hh * 0.35f, 16, 18, new Color(255, 200, 110));
                lanterns.Add(new Vector2(x + hw, top + 6));
            }
            _p.Rect(body.X - 40, body.Y - 110, 54, 40, new Color(190, 60, 60)); // a market stall awning
            for (int i = 0; i < 5; i++) _p.Rect(body.X - 40 + i * 11, body.Y - 110, 6, 40, new Color(240, 230, 210));
            for (int i = 0; i + 1 < lanterns.Count; i++)
            {
                var a = lanterns[i]; var b = lanterns[i + 1];
                var mid = (a + b) / 2f + new Vector2(0, 18 + MathF.Sin(t * 2f + i) * 3f);
                _p.Line(a, mid, new Color(60, 50, 40), 2f); _p.Line(mid, b, new Color(60, 50, 40), 2f);
                _p.Disc(mid + new Vector2(0, 6), 6, new Color(255, 200, 100));
                _p.Disc(mid + new Vector2(0, 6), 16, new Color(255, 200, 110) * 0.18f);
            }
            // smoke from a chimney
            for (int i = 0; i < 6; i++)
            {
                float k = (t * 0.4f + i / 6f) % 1f;
                _p.Disc(body + new Vector2(45 - k * 60, -260 - k * 90), 8 + k * 16, new Color(230, 230, 236) * (0.5f * (1 - k)));
            }
            // people: tiny figures on the deck
            for (int i = 0; i < 5; i++)
            {
                float px = body.X - 200 + i * 95 + MathF.Sin(t * 0.7f + i) * 14f;
                _p.Rect(px, body.Y - 86, 6, 14, new Color(80 + i * 30, 100, 150 - i * 15));
                _p.Rect(px, body.Y - 93, 6, 6, new Color(240, 200, 160));
            }
        }

        private char[,] Vale()
        {
            if (_vale != null) return _vale;
            var area = TdWorld.Get(TdWorld.StartArea);
            int w = area.RoomsW * TdTiles.RoomW, h = area.RoomsH * TdTiles.RoomH;
            _vale = new char[w, h];
            foreach (var room in area.Rooms.Values)
                for (int y = 0; y < TdTiles.RoomH && y < room.Rows.Length; y++)
                    for (int x = 0; x < TdTiles.RoomW && x < room.Rows[y].Length; x++)
                        _vale[room.Cell.X * TdTiles.RoomW + x, room.Cell.Y * TdTiles.RoomH + y] = room.Rows[y][x];
            return _vale;
        }

        private static Color ValeColor(char c, int x, int y)
        {
            float n = TdPaint.Hash(x, y, 3) * 0.08f + 0.96f;
            Color col = c switch
            {
                TdTiles.Water => new Color(60, 110, 170),
                TdTiles.Tree => new Color(40, 96, 50),
                TdTiles.Wall or 'W' => new Color(120, 110, 100),
                TdTiles.Path => new Color(196, 170, 120),
                TdTiles.Bridge => new Color(150, 110, 70),
                TdTiles.Pit => new Color(30, 26, 30),
                TdTiles.HouseWall => new Color(220, 200, 160),
                TdTiles.Roof => new Color(160, 70, 60),
                TdTiles.Flowers => new Color(110, 160, 90),
                '\0' => new Color(20, 22, 30),
                _ => new Color(92, 150, 80),
            };
            return TdPaint.Shade(col, n);
        }

        /// <summary>Top down over the real vale: the beast crosses it on a gentle curve while the camera pulls out.</summary>
        private void DrawTopDown(float t)
        {
            var vale = Vale();
            int w = vale.GetLength(0), h = vale.GetLength(1);
            float pull = MathHelper.Clamp(t / TdTownScene.PullSeconds, 0f, 1f);
            pull = pull * pull * (3f - 2f * pull);
            float fit = Math.Min((W - 40) / w, (H - 90) / h);
            float cell = MathHelper.Lerp(TdTownScene.CloseCell, fit, pull);
            // the beast's path: west to east across the middle of the vale, gently curving
            float k = MathHelper.Clamp(t / (TdTownScene.TopSeconds), 0f, 1f);
            var beast = new Vector2(MathHelper.Lerp(18f, w - 22f, k), h * 0.5f + MathF.Sin(k * 3.2f) * 9f);
            var focus = Vector2.Lerp(beast, new Vector2(w / 2f, h / 2f), pull);
            var origin = new Vector2(W / 2f, (H - 60) / 2f) - focus * cell;
            var m = Matrix.CreateScale(cell, cell, 1f) * Matrix.CreateTranslation(origin.X, origin.Y, 0f) * RenderResolution.Matrix;
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, m);
            _p.Rect(-200, -200, w + 400, h + 400, new Color(20, 22, 30));
            int x0 = Math.Max(0, (int)(-origin.X / cell) - 1), y0 = Math.Max(0, (int)(-origin.Y / cell) - 1);
            int x1 = Math.Min(w, (int)((W - origin.X) / cell) + 2), y1 = Math.Min(h, (int)((H - origin.Y) / cell) + 2);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    _p.Rect(x, y, 1.02f, 1.02f, ValeColor(vale[x, y], x, y));
            // footprints behind her
            for (float b = 0.02f; b < k; b += 0.025f)
            {
                var fp = new Vector2(MathHelper.Lerp(18f, w - 22f, b), h * 0.5f + MathF.Sin(b * 3.2f) * 9f);
                _p.Ellipse(fp + new Vector2(0, (int)(b * 80) % 2 == 0 ? -3f : 3f), 0.7f, 0.45f, new Color(60, 80, 46));
            }
            DrawBeastTop(beast, k * 60f, t);
            // a person, one tile, standing by the road for scale
            var hero = new Vector2(30f, h * 0.5f + 7f);
            _p.Rect(hero.X - 0.3f, hero.Y - 0.4f, 0.6f, 0.8f, new Color(60, 170, 150));
            _p.Rect(hero.X - 0.25f, hero.Y - 0.75f, 0.5f, 0.4f, new Color(240, 200, 160));
            _batch.End();
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, null, null, null, RenderResolution.Matrix);
            if (pull < 0.35f)
            {
                var heroScreen = origin + hero * cell;
                _p.Line(heroScreen + new Vector2(14, -14), heroScreen + new Vector2(60, -60), Paper, 2f);
                Text("A PERSON", heroScreen.X + 64, heroScreen.Y - 84, Paper, 0.75f);
            }
            _batch.End();
        }

        /// <summary>The beast from above in tile units: an oval back of houses and lanterns, legs, head and tail. ~16 x 10 tiles.</summary>
        private void DrawBeastTop(Vector2 c, float travel, float t)
        {
            var hide = new Color(118, 98, 80);
            float step = travel * 0.6f;
            (float x, float y, float ph)[] legs = { (-5f, -4.6f, 0f), (4.5f, -4.6f, 0.5f), (-5f, 4.6f, 0.5f), (4.5f, 4.6f, 0f) };
            foreach (var (lx, ly, ph) in legs)
            {
                float sw = MathF.Sin((step + ph) * MathF.Tau) * 1.4f;
                _p.Ellipse(c + new Vector2(lx + sw, ly * 1.12f), 1.5f, 1.2f, TdPaint.Shade(hide, 0.75f));
            }
            _p.Line(c + new Vector2(-8f, 0), c + new Vector2(-10.5f, MathF.Sin(t * 1.5f) * 1.2f), hide, 0.9f);
            _p.Ellipse(c, 8.5f, 5.2f, hide);
            _p.Ellipse(c, 7.2f, 4.1f, new Color(150, 112, 74));
            var head = c + new Vector2(9.6f, MathF.Sin(step * MathF.Tau) * 0.3f);
            _p.Ellipse(head, 2.2f, 2f, hide);
            _p.Line(head + new Vector2(0.4f, -1.5f), head + new Vector2(2f, -3f), new Color(230, 220, 196), 0.45f);
            _p.Line(head + new Vector2(0.4f, 1.5f), head + new Vector2(2f, 3f), new Color(230, 220, 196), 0.45f);
            Color[] roofs = { new Color(70, 120, 150), new Color(170, 80, 60), new Color(90, 140, 80), new Color(200, 150, 70), new Color(130, 90, 140) };
            (float x, float y, float w, float h)[] houses = { (-5.5f, -2.6f, 2.2f, 1.8f), (-2.8f, -3.2f, 2f, 1.6f), (0.2f, -2.8f, 2.6f, 1.7f), (3.4f, -2.2f, 1.8f, 1.5f), (-5f, 1f, 2f, 1.7f), (-1.8f, 1.4f, 2.4f, 1.6f), (1.6f, 1f, 2f, 1.9f), (4.2f, 0.6f, 1.6f, 1.4f) };
            for (int i = 0; i < houses.Length; i++)
            {
                var (hx, hy, hw, hh) = houses[i];
                _p.Rect(c.X + hx, c.Y + hy, hw, hh, roofs[i % roofs.Length]);
                _p.Rect(c.X + hx, c.Y + hy + hh * 0.5f, hw, 0.12f, TdPaint.Shade(roofs[i % roofs.Length], 0.7f));
            }
            for (int i = 0; i < 6; i++)
            {
                var lp = c + new Vector2(-5f + i * 2f, -0.3f);
                _p.Disc(lp, 0.28f, new Color(255, 200, 100));
                _p.Disc(lp, 0.9f, new Color(255, 200, 110) * 0.15f);
            }
        }
    }

    /// <summary>World position to 1280x720 screen coordinates through the THORNVALE camera (for bark bubbles).</summary>
    public static class TdScreenMath
    {
        public static Vector2? WorldToScreen(World world, Vector2 worldPos) => Camera.Systems.CameraSystem.WorldToScreen(world, worldPos);
    }

    /// <summary>Pitch screen prompts, following the last-used device.</summary>
    public static class TdPrompts
    {
        private static bool Pad => Input.InputDeviceTracker.IsGamepad;
        public static string MenuHint() => Pad ? "STICK  MOVE      A  CHOOSE      B  BACK" : "ARROWS  MOVE      ENTER  CHOOSE      ESC  BACK";
        public static string LeftRight() => Pad ? "LEFT / RIGHT" : "LEFT / RIGHT";
        public static string Confirm() => Pad ? "A" : "ENTER";
    }

    public static class TdTownScene
    {
        public const float SideSeconds = 9f, TopSeconds = 17f, PullSeconds = 9f, CloseCell = 22f;
    }
}
