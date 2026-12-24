using ECS_Base.Mechanics.GameShell.Presentation;
using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DayCycle.Systems;
using ECS_Base.Mechanics.GameShell.Data;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// GARDEN CREW's 2D layer (1280x720 layout scaled by RenderResolution.Matrix): squad counts by type, the segmented
    /// day clock, dial pieces, keeper health pips, key hints, banners, the tutorial panel and every menu screen.
    /// Layout rule: each corner owns one block, nothing overlaps (top-left clock, top-right goal, bottom-left squad,
    /// bottom-right hints, top-center banners, center-left tutorial).
    /// </summary>
    public class GardenHudSystem : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private readonly SpriteFont _font;
        private readonly Texture2D _pixel;
        private readonly GardenSession _session;
        private readonly IReadOnlyList<TutorialStep> _tutorial;

        private static readonly Color Panel = new Color(20, 26, 22) * .78f;
        private static readonly Color Ink = new Color(240, 238, 226);
        private static readonly Color Dim = new Color(160, 166, 150);
        private static readonly Color Accent = new Color(250, 214, 88);

        public GardenHudSystem(GraphicsDevice device, SpriteFont font, GardenSession session, IReadOnlyList<TutorialStep> tutorial)
        {
            _device = device;
            _batch = new SpriteBatch(device);
            _font = font;
            _pixel = WhitePixel.For(device);
            _session = session;
            _tutorial = tutorial ?? Array.Empty<TutorialStep>();
        }

        public void Dispose()
        {
            _batch.Dispose();
            _mapTexture?.Dispose();
        }

        // ------------------------------------------------------------------ map screen

        private Texture2D _mapTexture;
        private Terrain3D.Data.TerrainHeightField _mapField;
        private int _mapVisited = -1;

        private void DrawMap(World world)
        {
            var field = Terrain3D.Data.TerrainGround.For(world);
            Fill(new Rectangle(0, 0, 1280, 720), new Color(16, 22, 18));
            if (field == null) return;
            int visited = _session.Progress.Visited;
            if (_mapTexture == null || !ReferenceEquals(field, _mapField) || visited != _mapVisited)
            {
                _mapTexture?.Dispose();
                const int w = 300;
                int h = (int)(w * field.Rows / (float)field.Columns);
                var pixels = GardenMapView.Pixels(field, _session.Progress, w, h);
                _mapTexture = new Texture2D(_device, w, h);
                _mapTexture.SetData(pixels);
                _mapField = field;
                _mapVisited = visited;
            }
            int mh = 640;
            int mw = (int)(mh * _mapTexture.Width / (float)_mapTexture.Height);
            var map = new Rectangle(70, 50, mw, mh);
            Fill(new Rectangle(map.X - 6, map.Y - 6, map.Width + 12, map.Height + 12), new Color(70, 58, 44));
            _batch.Draw(_mapTexture, map, Color.White);

            // Region names (unknown places stay unnamed).
            foreach (var r in GardenMap.Regions)
            {
                if (r.Area == GardenArea.Camp) continue;
                bool known = _session.Progress.HasVisited(r.Area);
                var at = Terrain3D.Presentation.TerrainMapImage.ToMap(field, r.Label, map);
                string name = known ? r.Name : "?";
                TextCentered(name, at.X + 1, at.Y - 9, Color.Black * .6f, .62f);
                TextCentered(name, at.X, at.Y - 10, known ? Ink : Dim, .62f);
            }

            // Treasures still out in places already explored.
            foreach (var e in world.Query<TreasureComponent>())
            {
                var p = world.GetComponent<Rendering3D.Components.Transform3DComponent>(e).Position;
                if (!_session.Progress.HasVisited(GardenMap.RegionAt(p).Area) && !world.HasComponent<MapMarkComponent>(e)) continue;
                var def = GardenTreasures.Get(world.GetComponent<TreasureComponent>(e).TreasureId);
                var m = Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(p.X, p.Z), map);
                Diamond(m, def.IsDialPiece ? 8 : 5, def.IsDialPiece ? Accent : new Color(220, 220, 230));
            }
            // Buried spots a leaf scout has marked.
            foreach (var e in world.Query<BuriedComponent>())
            {
                if (!world.HasComponent<MapMarkComponent>(e)) continue;
                var p = world.GetComponent<Rendering3D.Components.Transform3DComponent>(e).Position;
                var m = Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(p.X, p.Z), map);
                Fill(new Rectangle((int)m.X - 5, (int)m.Y - 1, 10, 3), new Color(200, 150, 90));
                Fill(new Rectangle((int)m.X - 1, (int)m.Y - 5, 3, 10), new Color(200, 150, 90));
            }
            // Nest.
            var nest = Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(GardenRules.NestPosition.X, GardenRules.NestPosition.Z), map);
            Fill(new Rectangle((int)nest.X - 7, (int)nest.Y - 7, 14, 14), new Color(60, 40, 24));
            Fill(new Rectangle((int)nest.X - 5, (int)nest.Y - 5, 10, 10), new Color(236, 196, 118));
            // Helpers out in the garden, then the keeper (with facing).
            foreach (var e in world.Query<Squad.Components.SquadMemberComponent>())
            {
                var p = world.GetComponent<Rendering3D.Components.Transform3DComponent>(e).Position;
                var m = Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(p.X, p.Z), map);
                Fill(new Rectangle((int)m.X - 1, (int)m.Y - 1, 3, 3), GardenKinds.ColorOf(world.GetComponent<Squad.Components.SquadMemberComponent>(e).Kind));
            }
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper != null)
            {
                var t = world.GetComponent<Rendering3D.Components.Transform3DComponent>(keeper);
                var m = Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(t.Position.X, t.Position.Z), map);
                var f = Squad.Data.SquadRules.Forward(t.Rotation.Y);
                for (int i = 0; i < 5; i++)
                    Fill(new Rectangle((int)(m.X + f.X * i * 2.4f) - 2, (int)(m.Y + f.Z * i * 2.4f) - 2, 5, 5), new Color(255, 90, 70));
                bool blink = ((int)(_session.Clock * 3f) & 1) == 0;
                Fill(new Rectangle((int)m.X - 6, (int)m.Y - 6, 12, 12), blink ? Color.White : new Color(255, 90, 70));
            }

            // Side panel: what's been found, then keys.
            int x = map.Right + 40;
            Text("THE GARDEN", x, 60, Accent, 1f);
            int pieces = 0, treasures = 0;
            foreach (var t in GardenTreasures.All)
                if (_session.Progress.HasTreasure(t.Id)) { if (t.IsDialPiece) pieces++; else treasures++; }
            Text($"DIAL PIECES {pieces} / 4", x, 110, Ink, .8f);
            Text($"TREASURES {treasures} / {GardenTreasures.All.Count - 4}", x, 140, Ink, .8f);
            int y = 190;
            foreach (var r in GardenMap.Regions)
            {
                if (r.Area == GardenArea.Camp) continue;
                bool known = _session.Progress.HasVisited(r.Area);
                int got = 0, all = 0;
                foreach (var t in GardenTreasures.All) if (t.Area == r.Area) { all++; if (_session.Progress.HasTreasure(t.Id)) got++; }
                Text(known ? r.Name : "UNEXPLORED", x, y, known ? Ink : Dim, .7f);
                if (known && all > 0) TextRight($"{got} / {all}", 1240, y, got == all ? Accent : Dim, .7f);
                y += 30;
            }
            Diamond(new Vector2(x + 6, 450), 6, Accent); Text("DIAL PIECE", x + 20, 440, Dim, .6f);
            Diamond(new Vector2(x + 6, 476), 4, new Color(220, 220, 230)); Text("TREASURE", x + 20, 466, Dim, .6f);
            Fill(new Rectangle(x, 494, 12, 12), new Color(236, 196, 118)); Text("NEST", x + 20, 492, Dim, .6f);
            Fill(new Rectangle(x, 520, 12, 12), new Color(255, 90, 70)); Text("YOU", x + 20, 518, Dim, .6f);
            Text($"{GardenControls.Label(GardenControls.MapScreen)}  CLOSE", x, 660, Dim, .62f);
        }

        private void Diamond(Vector2 c, int r, Color color)
        {
            for (int i = -r; i <= r; i++)
            {
                int half = r - Math.Abs(i);
                Fill(new Rectangle((int)c.X - half, (int)c.Y + i, half * 2 + 1, 1), color);
            }
        }

        public void Draw(World world)
        {
            if (_font == null) return;
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, DepthStencilState.None, RasterizerState.CullNone, null, RenderResolution.Matrix);
            var screen = GardenFlow.Screen(world);
            switch (screen)
            {
                case GardenScreen.Title: DrawTitle(world); break;
                case GardenScreen.Playing: DrawPlay(world); break;
                case GardenScreen.Paused:
                case GardenScreen.Settings:
                case GardenScreen.Controls:
                    if (_session.InRun) DrawPlay(world, hintsOnly: false);
                    Fill(new Rectangle(0, 0, 1280, 720), Color.Black * .55f);
                    DrawMenu(_session.ActiveMenu, 150);
                    break;
                case GardenScreen.NestPanel: DrawPlayUnderPanel(world); DrawNestPanel(world); break;
                case GardenScreen.Map: DrawMap(world); break;
                case GardenScreen.DaySummary: DrawSummary(world); break;
                case GardenScreen.Win: DrawWin(world); break;
            }
            _batch.End();
        }

        // ------------------------------------------------------------------ primitives

        private void Fill(Rectangle r, Color c) => _batch.Draw(_pixel, r, c);

        private void Text(string s, float x, float y, Color c, float scale = 1f) => UIFonts.DrawString(_batch, _font, s, new Vector2(x, y), c, scale);

        private Vector2 Measure(string s, float scale = 1f) => UIFonts.Measure(_font, s, scale);

        private void TextCentered(string s, float cx, float y, Color c, float scale = 1f) => Text(s, cx - Measure(s, scale).X / 2f, y, c, scale);

        private void TextRight(string s, float right, float y, Color c, float scale = 1f) => Text(s, right - Measure(s, scale).X, y, c, scale);

        private void Box(Rectangle r, Color fill, Color? edge = null)
        {
            Fill(r, fill);
            if (edge.HasValue)
            {
                Fill(new Rectangle(r.X, r.Y, r.Width, 2), edge.Value);
                Fill(new Rectangle(r.X, r.Bottom - 2, r.Width, 2), edge.Value);
            }
        }

        /// <summary>Wraps text into lines no wider than <paramref name="width"/>.</summary>
        private List<string> Wrap(string text, float width, float scale)
        {
            var lines = new List<string>();
            foreach (var para in (text ?? string.Empty).Split('\n'))
            {
                string line = string.Empty;
                foreach (var word in para.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (Measure(next, scale).X > width && line.Length > 0) { lines.Add(line); line = word; }
                    else line = next;
                }
                lines.Add(line);
            }
            return lines;
        }

        // ------------------------------------------------------------------ play HUD

        private void DrawPlay(World world, bool hintsOnly = true)
        {
            DrawNestLabel(world, hintsOnly);
            DrawClock(world);
            DrawGoal();
            DrawToday();
            DrawSquad(world);
            if (hintsOnly) DrawHints(world);
            DrawBanners();
            DrawTutorial(world);
        }

        /// <summary>The play HUD behind a panel: no banners or hints on top of it.</summary>
        private void DrawPlayUnderPanel(World world)
        {
            DrawClock(world);
            DrawGoal();
            DrawSquad(world);
        }

        private void DrawClock(World world)
        {
            if (!DayClockSystem.TryGet(world, out var clock)) return;
            var r = new Rectangle(20, 18, 300, 62);
            Box(r, Panel);
            Text($"DAY {_session.Progress.Day}", r.X + 12, r.Y + 6, Ink, .9f);
            string phase = clock.Phase switch
            {
                DayCycle.Components.DayPhase.Morning => "MORNING",
                DayCycle.Components.DayPhase.Afternoon => "AFTERNOON",
                DayCycle.Components.DayPhase.Evening => "EVENING",
                DayCycle.Components.DayPhase.Dusk => "DUSK",
                _ => "NIGHT",
            };
            TextRight(phase, r.Right - 12, r.Y + 6, clock.IsDusk ? new Color(255, 160, 110) : Dim, .8f);
            int segs = GardenRules.ClockSegments;
            float left = 1f - clock.Fraction;
            int lit = (int)MathF.Ceiling(left * segs - .001f);
            float w = (r.Width - 24 - (segs - 1) * 3) / (float)segs;
            for (int i = 0; i < segs; i++)
            {
                var seg = new Rectangle((int)(r.X + 12 + i * (w + 3)), r.Y + 36, (int)w, 14);
                bool on = i < lit;
                float t = i / (float)(segs - 1);
                Color c = Color.Lerp(new Color(255, 226, 120), new Color(240, 120, 80), t);
                bool duskSeg = i >= segs - (int)MathF.Round(segs * clock.DuskSeconds / MathF.Max(1f, clock.Length));
                if (!on) c = new Color(52, 56, 50);
                else if (duskSeg && clock.IsDusk && (int)(_session.Clock * 3f) % 2 == 0) c = Color.Lerp(c, Color.White, .4f);
                Fill(seg, c);
            }
        }

        /// <summary>TODAY: three goals under the clock, ticked when done.</summary>
        private void DrawToday()
        {
            var goals = _session.TodayGoals;
            if (goals == null || goals.Count == 0) return;
            float scale = .64f;
            int lineH = (int)Measure("A", scale).Y + 2;
            // Narrow enough to stay clear of the centered banners; long goals wrap (the pixel UI font is wide).
            const int Width = 320, TextW = Width - 44;
            var lines = new List<List<string>>();
            int count = 0;
            foreach (var g in goals) { var w = Wrap(g.Text, TextW, scale); lines.Add(w); count += w.Count; }
            var r = new Rectangle(20, 86, Width, 32 + count * lineH + (goals.Count - 1) * 4);
            Box(r, Panel * .85f);
            Text("TODAY", r.X + 12, r.Y + 6, _session.TodayRewarded ? Accent : Ink, .7f);
            int y = r.Y + 28;
            for (int i = 0; i < goals.Count; i++)
            {
                bool done = goals[i].Done(_session.Progress, _session.Report);
                var box = new Rectangle(r.X + 12, y + (lineH - 12) / 2, 12, 12);
                Fill(box, done ? Accent : new Color(110, 104, 84));
                if (!done) Fill(new Rectangle(box.X + 2, box.Y + 2, 8, 8), new Color(36, 40, 34));
                foreach (var line in lines[i]) { Text(line, r.X + 32, y, done ? Dim : Ink, scale); y += lineH; }
                y += 4;
            }
        }

        /// <summary>Word-wraps to lines no wider than <paramref name="width"/> (at most 2 lines; the rest is cut).</summary>
        private List<string> Wrap(string text, int width, float scale)
        {
            var result = new List<string>();
            string line = string.Empty;
            foreach (var word in text.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (Measure(next, scale).X <= width || line.Length == 0) line = next;
                else { result.Add(line); line = word; }
            }
            if (line.Length > 0) result.Add(line);
            if (result.Count > 2) { result[1] = Fit(string.Join(" ", result.GetRange(1, result.Count - 1)), width, scale); result.RemoveRange(2, result.Count - 2); }
            for (int i = 0; i < result.Count; i++) result[i] = Fit(result[i], width, scale);
            return result;
        }

        private string Fit(string text, int width, float scale)
        {
            if (Measure(text, scale).X <= width) return text;
            while (text.Length > 4 && Measure(text + "...", scale).X > width) text = text.Substring(0, text.Length - 1);
            return text.TrimEnd() + "...";
        }

        private void DrawGoal()
        {
            var p = _session.Progress;
            var r = new Rectangle(1280 - 20 - 270, 18, 270, 82);
            Box(r, Panel);
            Text("DIAL PIECES", r.X + 12, r.Y + 6, Ink, .8f);
            for (int i = 0; i < GardenTreasures.DialPieces; i++)
            {
                var pip = new Rectangle(r.X + 12 + i * 22, r.Y + 34, 18, 16);
                bool have = i < p.DialPieces;
                Fill(pip, have ? Accent : new Color(110, 104, 84));
                if (!have) Fill(new Rectangle(pip.X + 2, pip.Y + 2, pip.Width - 4, pip.Height - 4), new Color(36, 40, 34));
            }
            Text($"TREASURES {p.TreasuresFound}/{GardenTreasures.TreasureCount}", r.X + 12, r.Y + 56, Dim, .72f);
        }

        private void DrawSquad(World world)
        {
            var leaderEntity = world.Query<SquadLeaderComponent>().FirstOrDefault();
            if (leaderEntity == null) return;
            var leader = world.GetComponent<SquadLeaderComponent>(leaderEntity);
            var squad = new int[GardenKinds.Count];
            var field = new int[GardenKinds.Count];
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.Kind < 0 || m.Kind >= GardenKinds.Count) continue;
                if (m.LeaderId == leaderEntity.Id && m.State == SquadState.Following) squad[m.Kind]++;
                else field[m.Kind]++;
            }
            var kinds = Enumerable.Range(0, GardenKinds.Count).Where(k => _session.Progress.IsUnlocked((HelperKind)k) || squad[k] + field[k] > 0).ToList();
            int rowH = 30;
            // Columns go after the widest name and header (measured: the pixel UI font is wider than the SpriteFont).
            int nameW = 0;
            foreach (int k in kinds) nameW = Math.Max(nameW, (int)Measure(GardenKinds.Of(k).Name, .72f).X);
            int colW = Math.Max(52, (int)Measure("SQUAD", .65f).X + 12);
            int c0 = Math.Max(150, 34 + nameW + 14), c1 = c0 + colW, c2 = c1 + colW;
            var r = new Rectangle(20, 720 - 20 - 64 - kinds.Count * rowH, Math.Max(330, c2 + colW), 64 + kinds.Count * rowH);
            Box(r, Panel);
            Text("CREW", r.X + 12, r.Y + 8, Ink, .85f);
            Text("SQUAD", r.X + c0, r.Y + 10, Dim, .65f);
            Text("FIELD", r.X + c1, r.Y + 10, Dim, .65f);
            Text("NEST", r.X + c2, r.Y + 10, Dim, .65f);
            for (int i = 0; i < kinds.Count; i++)
            {
                int k = kinds[i];
                int y = r.Y + 36 + i * rowH;
                bool selected = leader.SelectedKind == k;
                if (selected) Fill(new Rectangle(r.X + 6, y - 2, r.Width - 12, rowH - 2), GardenKinds.ColorOf(k) * .22f);
                Fill(new Rectangle(r.X + 12, y + 5, 14, 14), GardenKinds.ColorOf(k));
                Text(GardenKinds.Of(k).Name, r.X + 34, y + 2, selected ? Ink : Dim, .72f);
                Text(squad[k].ToString(), r.X + c0, y + 2, Ink, .8f);
                Text(field[k].ToString(), r.X + c1, y + 2, Dim, .8f);
                Text(_session.Progress.Stored[k].ToString(), r.X + c2, y + 2, Dim, .8f);
            }
            int total = squad.Sum();
            Text($"{total}/{GardenRules.MaxFollowers}", r.X + 12, r.Bottom - 26, total >= GardenRules.MaxFollowers ? Accent : Dim, .7f);

            // Keeper health pips (whole pips, no ring).
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper != null && world.TryGetComponent<StatsComponent>(keeper, out var stats))
            {
                int max = (int)MathF.Ceiling(stats.MaxHealth);
                for (int i = 0; i < max; i++)
                {
                    bool on = i < (int)MathF.Ceiling(stats.Health - .001f);
                    Fill(new Rectangle(r.X + 100 + i * 22, r.Bottom - 22, 18, 12), on ? new Color(120, 220, 140) : new Color(70, 50, 50));
                }
            }
        }

        private void DrawHints(World world)
        {
            var lines = new List<(string Key, string Action)>
            {
                (GardenControls.Label(GardenControls.Throw), "THROW"),
                (GardenControls.Label(GardenControls.Whistle), "WHISTLE"),
                (GardenControls.Label(GardenControls.Swap), "SWAP TYPE"),
                (GardenControls.Label(GardenControls.Dismiss), "DISMISS"),
                (InteractText(world) == "OPEN NEST" ? GardenControls.NestLabel : GardenControls.Label(GardenControls.Interact), InteractText(world)),
                (GardenControls.Label(GardenControls.TurnLeft) + " " + GardenControls.Label(GardenControls.TurnRight), "TURN CAMERA"),
                (GardenControls.Label(GardenControls.Zoom) + " " + GardenControls.Label(GardenControls.Recenter), "ZOOM, BEHIND"),
                (GardenControls.Label(GardenControls.LockOn), "LOCK ON"),
                (GardenControls.Label(GardenControls.MapScreen), "MAP"),
                (GardenControls.PauseLabel, "PAUSE"),
            };
            float scale = .62f;
            int rowH = 20;
            var r = new Rectangle(1280 - 20 - 270, 720 - 20 - 16 - lines.Count * rowH, 270, 16 + lines.Count * rowH);
            Box(r, Panel * .8f);
            for (int i = 0; i < lines.Count; i++)
            {
                float y = r.Y + 8 + i * rowH;
                Text(lines[i].Key, r.X + 12, y, Accent, scale);
                Text(lines[i].Action, r.X + 120, y, Dim, scale);
            }
        }

        /// <summary>Over the nest in the world: helpers waiting inside per type, and the prompt when the keeper stands by it.</summary>
        private void DrawNestLabel(World world, bool prompt)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return;
            var kp = world.GetComponent<Rendering3D.Components.Transform3DComponent>(keeper).Position;
            float dist = Squad.Data.SquadRules.DistanceXZ(kp, GardenRules.NestPosition);
            if (dist > 30f) return;
            var nestTop = GardenRules.NestPosition + new Vector3(0f, Terrain3D.Data.TerrainGround.Height(world, GardenRules.NestPosition) + 2.4f, 0f);
            if (!GardenInputSystem.TryProject(world, nestTop, out var at) || at.X < 120 || at.X > 1160 || at.Y < 130 || at.Y > 640) return;
            var rows = GardenNest.Rows(_session.Progress).Where(r => r.Kind == GardenNestRowKind.Helper).ToList();
            bool near = GardenNest.InReach(kp);
            float scale = .72f;
            int cell = 66;
            int width = Math.Max(150, rows.Count * cell + 20);
            var r = new Rectangle((int)at.X - width / 2, (int)at.Y - 46, width, 40);
            Box(r, Panel * (near ? 1f : .75f), near ? Accent : (Color?)null);
            TextCentered("NEST", r.Center.X, r.Y - 22, near ? Accent : Ink, .66f);
            for (int i = 0; i < rows.Count; i++)
            {
                int k = rows[i].Helper;
                int x = r.X + 10 + i * cell + (width - 20 - rows.Count * cell) / 2;
                Fill(new Rectangle(x + 4, r.Y + 13, 14, 14), GardenKinds.ColorOf(k));
                Text(_session.Progress.Stored[k].ToString(), x + 24, r.Y + 9, _session.Progress.Stored[k] > 0 ? Ink : Dim, scale);
            }
            if (near && prompt)
            {
                string text = $"{GardenControls.NestLabel}  CALL OUT HELPERS";
                var size = Measure(text, .72f);
                var pr = new Rectangle((int)(at.X - size.X / 2f) - 12, r.Bottom + 8, (int)size.X + 24, 30);
                Box(pr, Accent * .9f);
                TextCentered(text, at.X, pr.Y + 4, new Color(30, 30, 24), .72f);
            }
        }

        private static string InteractText(World world)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return "PULL";
            var p = world.GetComponent<Rendering3D.Components.Transform3DComponent>(keeper).Position;
            if (GardenInputSystem.NearestCocoon(world, p) != null) return "PULL UP";
            if (GardenNest.InReach(p)) return "OPEN NEST";
            return "PULL / NEST";
        }

        private void DrawBanners()
        {
            float y = 96;
            foreach (var b in _session.Banners)
            {
                float a = MathHelper.Clamp(MathF.Min(b.Age / .25f, (b.Time - b.Age) / .5f), 0f, 1f);
                if (a <= 0f) continue;
                var bodyLines = Wrap(b.Body, 520, .72f);
                int h = 40 + bodyLines.Count * 22;
                var r = new Rectangle(640 - 290, (int)y, 580, h);
                Box(r, Panel * a, b.Color * a);
                TextCentered(b.Title, 640, r.Y + 8, b.Color * a, .95f);
                for (int i = 0; i < bodyLines.Count; i++) TextCentered(bodyLines[i], 640, r.Y + 36 + i * 22, Ink * a, .72f);
                y += h + 8;
            }
        }

        private void DrawTutorial(World world)
        {
            foreach (var e in world.Query<TutorialSequenceComponent>())
            {
                var t = world.GetComponent<TutorialSequenceComponent>(e);
                if (t.Finished || !t.Entered || t.StepIndex >= _tutorial.Count) continue;
                var step = _tutorial[t.StepIndex];
                var lines = Wrap(step.Body?.Invoke(world) ?? string.Empty, 290, .72f);
                int h = 70 + lines.Count * 22;
                var r = new Rectangle(20, 100, 320, h);
                Box(r, Panel, t.StepDone ? new Color(140, 230, 140) : new Color(140, 200, 230));
                Text(step.Title, r.X + 14, r.Y + 10, t.StepDone ? new Color(140, 230, 140) : Ink, .85f);
                for (int i = 0; i < lines.Count; i++) Text(lines[i], r.X + 14, r.Y + 38 + i * 22, Ink, .72f);
                // Step pips.
                var shown = _tutorial.Where(s => s.ShowInPips).ToList();
                int index = shown.IndexOf(step);
                for (int i = 0; i < shown.Count; i++)
                {
                    bool done = index < 0 ? true : i < index || (i == index && t.StepDone);
                    Fill(new Rectangle(r.X + 14 + i * 22, r.Bottom - 20, 16, 8), done ? new Color(140, 230, 140) : i == index ? Ink : new Color(70, 76, 70));
                }
                if (step.Progress != null && !t.StepDone)
                {
                    int segs = 5, lit = (int)(t.Progress * segs);
                    for (int i = 0; i < segs; i++)
                        Fill(new Rectangle(r.Right - 14 - (segs - i) * 14, r.Bottom - 20, 10, 8), i < lit ? new Color(140, 200, 230) : new Color(60, 66, 70));
                }
            }
        }

        // ------------------------------------------------------------------ menus

        private void DrawMenu(ShellMenu menu, int top)
        {
            if (menu == null) return;
            bool title = menu.Title == GardenRules.Title;
            var view = ShellMenuView.From(menu);
            view.Backdrop = false; // the screen draws its own dim
            if (title) { view.Title = string.Empty; view.CenteredRows = true; view.Width = 420; }
            for (int i = 0; i < view.Rows.Count; i++)
                if (_session.CapturingAction != null && menu.Rows[i].Id == "bind:" + _session.CapturingAction) view.Rows[i].Value = "PRESS A KEY  (ESC CANCELS)";
            var skin = GardenShellSkin.Skin;
            int rowH = Math.Clamp((720 - 150 - top) / Math.Max(1, view.Rows.Count), 30, skin.RowHeight);
            if (rowH != skin.RowHeight) { skin = skin.Clone(); skin.RowHeight = rowH; }
            var layoutHeight = skin.HeaderHeight + view.Rows.Count * rowH + skin.Padding;
            view.CenterY = Math.Max(top + 40, 30) + layoutHeight / 2f;
            view.Hint = title ? $"{GardenControls.ConfirmLabel} SELECT" : $"{GardenControls.ConfirmLabel} SELECT    {GardenControls.BackLabel} BACK";
            ShellMenuRenderer.Draw(_batch, _font, skin, view, _session.Clock);
        }

        private void DrawTitle(World world)
        {
            Fill(new Rectangle(0, 0, 1280, 720), Color.Black * .25f);
            float bob = MathF.Sin(_session.Clock * 1.5f) * 4f;
            TextCentered(GardenRules.Title, 640, 90 + bob, new Color(255, 244, 210), 2.6f);
            TextCentered("A keeper, a nest and a crew of little helpers", 640, 190, Ink, .85f);
            DrawMenu(_session.ActiveMenu, 260);
        }

        private void DrawNestPanel(World world)
        {
            var rows = GardenNest.Rows(_session.Progress);
            int sel = 0;
            foreach (var e in world.Query<GardenFlowComponent>()) sel = Math.Clamp(world.GetComponent<GardenFlowComponent>(e).PanelRow, 0, rows.Count - 1);
            int rowH = 46;
            var r = new Rectangle(640 - 300, 150, 600, 150 + rows.Count * rowH);
            Box(r, new Color(20, 26, 22) * .94f, Accent);
            TextCentered("THE NEST", 640, r.Y + 12, Accent, 1.1f);
            TextCentered("Helpers wait here between trips and from day to day.", 640, r.Y + 46, Dim, .66f);
            Text("WITH YOU", r.X + 330, r.Y + 76, Dim, .66f);
            Text("IN NEST", r.X + 460, r.Y + 76, Dim, .66f);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                int y = r.Y + 102 + i * rowH;
                bool on = i == sel;
                var line = new Rectangle(r.X + 10, y - 4, r.Width - 20, rowH - 6);
                if (row.Kind == GardenNestRowKind.Helper)
                {
                    int k = row.Helper;
                    if (on) Box(line, GardenKinds.ColorOf(k) * .25f, Accent);
                    Fill(new Rectangle(r.X + 24, y + 7, 18, 18), GardenKinds.ColorOf(k));
                    Text(GardenKinds.Of(k).Plural, r.X + 54, y + 4, on ? Ink : Dim, .8f);
                    Text(GardenNest.InSquad(world, k).ToString(), r.X + 345, y + 4, Ink, .85f);
                    Text(_session.Progress.Stored[k].ToString(), r.X + 475, y + 4, Ink, .85f);
                    if (on)
                    {
                        TextRight("<", r.X + 330, y + 4, Accent, .85f);
                        Text(">", r.X + 530, y + 4, Accent, .85f);
                    }
                }
                else
                {
                    if (i == rows.Count - 2) Fill(new Rectangle(r.X + 20, y - 8, r.Width - 40, 1), Dim * .5f);
                    if (on) Box(line, Accent * .2f, Accent);
                    string label = row.Kind == GardenNestRowKind.SendSquadIn ? "SEND MY WHOLE SQUAD IN" : "CLOSE";
                    TextCentered(label, 640, y + 4, on ? Accent : Ink, .8f);
                }
            }
            string hint = rows[sel].Kind == GardenNestRowKind.Helper
                ? (Input.InputDeviceTracker.IsGamepad ? "D-PAD RIGHT  CALL OUT 1      LEFT  SEND IN 1      A  CALL OUT 10      B  CLOSE"
                                                      : "RIGHT  CALL OUT 1      LEFT  SEND IN 1      ENTER  CALL OUT 10      ESC  CLOSE")
                : $"{GardenControls.ConfirmLabel}  SELECT      {GardenControls.BackLabel}  CLOSE";
            int hw = Math.Max(r.Width, (int)Measure(hint, .66f).X + 40);
            var hb = new Rectangle(640 - hw / 2, r.Bottom + 10, hw, 34);
            Box(hb, Panel);
            TextCentered(hint, 640, hb.Y + 6, Ink, .66f);
        }

        private static string InputDeviceHint(string keyboard, string pad) => Input.InputDeviceTracker.IsGamepad ? pad : keyboard;

        private void DrawSummary(World world)
        {
            Fill(new Rectangle(0, 0, 1280, 720), new Color(16, 18, 26) * .9f);
            var rep = _session.Report;
            TextCentered(rep.KnockedOut ? $"DAY {rep.Day}: KNOCKED OUT" : $"DAY {rep.Day} IS OVER", 640, 110, rep.KnockedOut ? new Color(255, 140, 120) : Ink, 1.5f);
            var rows = new List<(string, string)>
            {
                ("LOOT BROUGHT HOME", rep.LootDelivered.ToString()),
                ("HELPERS PULLED UP", rep.Born.ToString()),
                ("EATEN BY CREATURES", rep.Eaten.ToString()),
                ("LEFT OUT AT DUSK", rep.LostAtDusk.ToString()),
                ("SAFE FOR TOMORROW", rep.Saved.ToString()),
            };
            for (int i = 0; i < rows.Count; i++)
            {
                int y = 220 + i * 40;
                Text(rows[i].Item1, 640 - 260, y, Dim, .9f);
                TextRight(rows[i].Item2, 640 + 260, y, Ink, .9f);
            }
            int fy = 220 + rows.Count * 40 + 20;
            if (rep.Found.Count > 0)
            {
                Text("FOUND TODAY", 640 - 260, fy, Accent, .85f);
                for (int i = 0; i < rep.Found.Count; i++) Text(rep.Found[i], 640 - 240, fy + 32 + i * 28, Ink, .8f);
            }
            TextCentered($"DIAL PIECES {_session.Progress.DialPieces} OF {GardenTreasures.DialPieces}", 640, 600, Accent, .9f);
            TextCentered($"{GardenControls.ConfirmLabel}  START DAY {rep.Day + 1}", 640, 650, Ink, .8f);
        }

        private void DrawWin(World world)
        {
            Fill(new Rectangle(0, 0, 1280, 720), new Color(30, 26, 14) * .85f);
            TextCentered("THE SUNDIAL IS WHOLE", 640, 160, Accent, 1.8f);
            TextCentered("The garden keeps time again.", 640, 250, Ink, .95f);
            var p = _session.Progress;
            TextCentered($"DAYS {p.DaysToComplete}    TREASURES {p.TreasuresFound}/{GardenTreasures.TreasureCount}    HELPERS RAISED {p.TotalBorn}", 640, 340, Ink, .85f);
            TextCentered($"{GardenControls.ConfirmLabel}  BACK TO TITLE", 640, 600, Dim, .8f);
        }
    }
}
