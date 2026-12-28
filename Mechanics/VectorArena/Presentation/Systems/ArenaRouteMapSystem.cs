using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// Round 2 routes: draws the ROUTE MAP (screen 27) in vector line style (straight segments, hexagon nodes,
    /// segmented pips, no smooth rings), the in-mission secret banner (SIGNAL TRACE / ROUTE OPEN) and the faint ring of
    /// a hidden relay (LAST RELAY). The map model is <see cref="StoryRouteView"/>; input is ArenaMetaSystem.RouteMap.
    /// </summary>
    public sealed class ArenaRouteMapSystem : IDisposable
    {
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _camera;
        private readonly ContentManager _content;
        private SpriteFont _font;
        private bool _fontTried;
        private float _time;

        private static readonly Color Backdrop = new(10, 13, 24, 250);
        private static readonly Color Ink = new(226, 232, 244), Dim = new(96, 104, 128), Faint = new(120, 128, 160, 150);
        private static readonly Color Played = new(130, 232, 255), Cleared = new(255, 222, 120), Secret = new(214, 150, 255), Panel = new(14, 12, 24, 228);

        public ArenaRouteMapSystem(GraphicsDevice graphicsDevice, CameraSystem camera, ContentManager content)
        {
            _camera = camera;
            _content = content;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = WhitePixel.For(graphicsDevice);
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null) return;
            _time += 1f / 60f;
            if (ArenaMetaSystem.IsHomeOpen(world) && CurrentScreen(world) == ArenaMetaSystem.RouteMapScreen) { DrawMap(); return; }
            if (!ArenaMetaSystem.IsHomeOpen(world) && ArenaStorySystem.IsInStoryRun(world))
            {
                DrawFaintZones(world);
                DrawBanner(world);
            }
        }

        private static int CurrentScreen(World world)
        {
            foreach (var e in world.Query<Components.ArenaMetaProgressionComponent>()) return world.GetComponent<Components.ArenaMetaProgressionComponent>(e).FrontEndScreen;
            return -1;
        }

        // ---------------- map ----------------

        private void DrawMap()
        {
            var save = StoryProgress.Save;
            var campaign = StoryProgress.Campaign;
            int act = ArenaMetaSystem.RouteMapAct;
            var nodes = StoryRouteView.Nodes(save, campaign, act);
            var edges = StoryRouteView.Edges(save, campaign, act);
            int maxColumn = StoryRouteView.MaxColumn(nodes);
            string selected = ArenaMetaSystem.RouteMapNode;
            var font = Font();

            // Opaque backdrop: the home screen's moving demo must not run through the map.
            _spriteBatch.Begin(transformMatrix: RenderResolution.Matrix);
            Fill(new Rectangle(-200, -200, 1680, 1120), Backdrop);
            _spriteBatch.End();
            _spriteBatch.Begin(transformMatrix: UIScaling.MenuMatrix() * RenderResolution.Matrix, samplerState: SamplerState.LinearClamp);
            // Header: ROUTE MAP, the act, page arrows, the LIST button.
            var actData = campaign.Act(act);
            Text(font, "ROUTE MAP", new Vector2(70, 34), Dim, .7f);
            string actLine = actData != null ? $"{actData.Kicker}  {actData.Title}" : "ACT " + StoryCampaign.Roman(act);
            TextCentered(font, actLine, new Vector2(640, 90), Ink, 1.05f);
            var acts = ArenaMetaSystem.RouteMapActs();
            int page = Array.IndexOf(acts, act);
            if (page > 0) Chevron(StoryRouteView.ActArrow(-1).Center.ToVector2(), -1, Ink);
            if (page < acts.Length - 1) Chevron(StoryRouteView.ActArrow(1).Center.ToVector2(), 1, Ink);
            // Act pips under the title (segmented, one per act).
            for (int i = 0; i < acts.Length; i++)
                Fill(new Rectangle(640 - acts.Length * 14 + i * 28 + 4, 118, 20, 4), i == page ? Ink : Dim);
            Outline(StoryRouteView.ListButton, Dim, 2);
            var listHint = ArenaMetaSystem.RouteMapHints()[3];
            TextCentered(font, $"{listHint.key}  MISSION LIST", StoryRouteView.ListButton.Center.ToVector2(), Ink * .8f, .6f);

            // Lines first, then nodes on top.
            foreach (var edge in edges)
            {
                if (edge.State == RouteEdgeState.Hidden) continue;
                var from = nodes.First(n => n.Id == edge.From);
                var to = nodes.First(n => n.Id == edge.To);
                Vector2 a = StoryRouteView.NodeCenter(from, maxColumn), b = StoryRouteView.NodeCenter(to, maxColumn);
                Vector2 dir = b - a; if (dir.LengthSquared() < 1f) continue; dir.Normalize();
                a += dir * (StoryRouteView.NodeHalf + 6); b -= dir * (StoryRouteView.NodeHalf + 6);
                switch (edge.State)
                {
                    case RouteEdgeState.Played: Line(a, b, edge.Secret ? Secret : Played, 4); break;
                    case RouteEdgeState.Open: Dashed(a, b, edge.Secret ? Secret : Ink, 2, 18, 8); break;
                    case RouteEdgeState.Hinted: Dashed(a, b, Faint, 2, 5, 9); break; // faint dotted: a secret path seen, not open
                    default: Line(a, b, Dim * .7f, 2); break;
                }
            }
            foreach (var node in nodes)
            {
                if (!node.Visible) continue;
                Vector2 c = StoryRouteView.NodeCenter(node, maxColumn);
                bool isSelected = node.Id == selected;
                Color color = node.State switch
                {
                    RouteNodeState.Completed => node.Secret ? Secret : Cleared,
                    RouteNodeState.Open => node.Secret ? Secret : Played,
                    RouteNodeState.Hinted => Faint,
                    _ => Dim,
                };
                float r = StoryRouteView.NodeHalf - 4;
                if (node.State == RouteNodeState.Hinted) DashedHexagon(c, r, color);
                else Hexagon(c, r, color, node.State == RouteNodeState.Completed ? 4 : 2);
                if (node.State == RouteNodeState.Completed) Hexagon(c, r * .45f, color, 3);
                if (isSelected) Brackets(c, StoryRouteView.NodeHalf + 8, Ink, _time);
                int index = node.Index;
                string code = node.State == RouteNodeState.Hinted || node.State == RouteNodeState.Locked ? "?" : campaign.Code(index);
                TextCentered(font, code, c, node.State == RouteNodeState.Hinted || node.State == RouteNodeState.Locked ? color : Ink, .7f);
                string label = node.State == RouteNodeState.Hinted ? "UNKNOWN SIGNAL" : node.State == RouteNodeState.Locked ? "LOCKED" : campaign[index].Name;
                TextCentered(font, label, c + new Vector2(0, StoryRouteView.NodeHalf + 18), isSelected ? Ink : color, .62f, wrap: 150f);
            }
            DrawDetail(font, nodes, selected, campaign, save);
            // Hints along the bottom, for the last device used.
            DrawHints(font, ArenaMetaSystem.RouteMapHints(), 676f);
            _spriteBatch.End();
        }

        private void DrawDetail(SpriteFont font, RouteMapNode[] nodes, string selected, StoryCampaign campaign, VectorStorySaveData save)
        {
            var panel = StoryRouteView.DetailPanel;
            Fill(panel, Panel);
            Outline(panel, Dim, 2);
            var node = nodes.FirstOrDefault(n => n.Id == selected);
            if (node.Id == null) return;
            var mission = campaign[node.Index];
            string title, body, status;
            if (node.State == RouteNodeState.Hinted)
            {
                title = "UNKNOWN SIGNAL";
                body = string.IsNullOrEmpty(mission.MapHint) ? "Something is off the map here." : mission.MapHint;
                var edge = campaign.Graph.Incoming(node.Id).FirstOrDefault(e => e.IsSecret);
                var from = edge != null ? campaign.ById(edge.From) : null;
                status = from != null ? $"FOUND IN {from.Name}" : "HIDDEN";
            }
            else if (node.State == RouteNodeState.Locked)
            {
                title = "LOCKED";
                body = VectorDemo.AllowsAct(mission.Act) ? "Clear the mission before it to unlock." : VectorDemo.LockedLine;
                status = string.Empty;
            }
            else
            {
                title = $"{campaign.Code(node.Index)}  {mission.Name}";
                body = mission.BriefingFor(StoryProgress.GetRoute(save, campaign, node.Index));
                var record = StoryProgress.Find(save, mission.Id);
                status = record != null && record.Completed ? $"BEST {FormatTime(record.BestTime)}" : node.Secret ? "SECRET ROUTE" : "NEW";
            }
            Text(font, title, new Vector2(panel.X + 20, panel.Y + 14), node.Secret ? Secret : Ink, .85f);
            if (!string.IsNullOrEmpty(status))
            {
                var size = UIFonts.Measure(font, status, .65f);
                Text(font, status, new Vector2(panel.Right - 20 - size.X, panel.Y + 18), Dim, .65f);
            }
            Wrapped(font, body, new Vector2(panel.X + 20, panel.Y + 54), panel.Width - 40, Ink * .85f, .72f, 3);
            // SP bonuses as segmented pips (cleared missions only).
            var rec = StoryProgress.Find(save, mission.Id);
            if (rec != null && rec.Completed)
            {
                int earned = StoryProgress.CountBits(rec.BonusMask);
                for (int i = 0; i < StoryProgress.AllBonuses.Length; i++)
                    Fill(new Rectangle(panel.Right - 20 - (StoryProgress.AllBonuses.Length - i) * 26, panel.Bottom - 22, 20, 6), i < earned ? Cleared : Dim);
            }
        }

        /// <summary>Key chips along the bottom, like the other menus: an outlined key, then its action.</summary>
        private void DrawHints(SpriteFont font, (string key, string action)[] hints, float y)
        {
            if (font == null) return;
            const float scale = .6f, gap = 28f, pad = 6f;
            float width = 0f;
            foreach (var (key, action) in hints) width += UIFonts.Measure(font, key, scale).X + pad * 2 + 8f + UIFonts.Measure(font, action, scale).X + gap;
            float x = 640f - (width - gap) / 2f;
            foreach (var (key, action) in hints)
            {
                var ks = UIFonts.Measure(font, key, scale);
                var box = new Rectangle((int)x, (int)(y - ks.Y / 2f - 3), (int)(ks.X + pad * 2), (int)(ks.Y + 6));
                Outline(box, Ink * .7f, 1);
                Text(font, key, new Vector2(x + pad, y - ks.Y / 2f), Ink, scale);
                x += box.Width + 8f;
                Text(font, action, new Vector2(x, y - ks.Y / 2f), Ink * .75f, scale);
                x += UIFonts.Measure(font, action, scale).X + gap;
            }
        }

        private static string FormatTime(float seconds) => seconds <= 0f ? "--" : $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        // ---------------- in mission ----------------

        private void DrawBanner(World world)
        {
            var run = StorySecrets.Run(world);
            if (run.BannerRemaining <= 0f || string.IsNullOrEmpty(run.BannerTitle)) return;
            var font = Font();
            float t = run.BannerRemaining, total = StorySecretRunComponent.BannerSeconds;
            float alpha = MathHelper.Clamp(Math.Min(t / .4f, (total - t) / .25f), 0f, 1f);
            _spriteBatch.Begin(transformMatrix: UIScaling.MenuMatrix() * RenderResolution.Matrix, samplerState: SamplerState.LinearClamp);
            // A slim strip under the boss bar, mostly see-through: it must not hide shots or shapes.
            var box = new Rectangle(470, 114, 340, 50);
            Fill(box, Panel * (alpha * .55f));
            Outline(box, Secret * (alpha * .8f), 1);
            TextCentered(font, run.BannerKicker ?? string.Empty, new Vector2(640, box.Y + 13), Secret * alpha, .55f);
            TextCentered(font, run.BannerTitle, new Vector2(640, box.Y + 33), Ink * alpha, .8f);
            _spriteBatch.End();
        }

        /// <summary>Hidden rings (StoryFaintZoneComponent) are drawn faint and dashed, so they are findable but not shouted.</summary>
        private void DrawFaintZones(World world)
        {
            var zones = world.Query<StoryFaintZoneComponent, UplinkZoneComponent, PositionComponent>().ToList();
            var fields = world.Query<PullFieldComponent, PositionComponent>().ToList();
            if ((zones.Count == 0 && fields.Count == 0) || _camera == null) return;
            _spriteBatch.Begin(transformMatrix: _camera.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);
            // Pull fields (SCRAP FIELD magnets): a dashed ring at the edge of the pull, a solid segmented core. Static.
            foreach (var e in fields)
            {
                var field = world.GetComponent<PullFieldComponent>(e);
                Vector2 c = ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);
                Color tint = field.Pulls == ECS_Base.Mechanics.AI.Components.Faction.Player ? new Color(236, 120, 90) : Played;
                SegmentRing(c, field.Radius, 40, .35f, tint * (field.Active ? .38f : .15f), 2);
                SegmentRing(c, field.CoreRadius + 10f, 12, .7f, tint * .8f, 2);
            }
            foreach (var e in zones)
            {
                var zone = world.GetComponent<UplinkZoneComponent>(e);
                Vector2 c = world.GetComponent<PositionComponent>(e).Value + new Vector2(12f);
                Color color = zone.IsCaptured ? Cleared * .8f : Secret * .35f;
                int segments = 24, lit = (int)MathF.Round(zone.Progress / 100f * segments);
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * MathF.Tau / segments, a1 = a0 + MathF.Tau / segments * .55f;
                    Vector2 p0 = c + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * zone.Radius, p1 = c + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * zone.Radius;
                    Line(p0, p1, i < lit ? Cleared * .85f : color, 2);
                }
            }
            _spriteBatch.End();
        }

        // ---------------- primitives ----------------

        private void SegmentRing(Vector2 c, float radius, int segments, float fill, Color color, float thickness)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathF.Tau / segments, a1 = a0 + MathF.Tau / segments * fill;
                Line(c + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, c + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        private SpriteFont Font()
        {
            if (_font != null || _fontTried || _content == null) return _font;
            _fontTried = true;
            try { _font = _content.Load<SpriteFont>("Default"); } catch (ContentLoadException) { _font = null; }
            return _font;
        }

        private void Fill(Rectangle r, Color c) => _spriteBatch.Draw(_pixel, r, c);
        private void Outline(Rectangle r, Color c, int t)
        {
            Fill(new Rectangle(r.X, r.Y, r.Width, t), c); Fill(new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            Fill(new Rectangle(r.X, r.Y, t, r.Height), c); Fill(new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        private void Line(Vector2 a, Vector2 b, Color c, float thickness)
        {
            Vector2 d = b - a; float len = d.Length(); if (len < .01f) return;
            _spriteBatch.Draw(_pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0f, .5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
        }

        private void Dashed(Vector2 a, Vector2 b, Color c, float thickness, float dash, float gap)
        {
            Vector2 d = b - a; float len = d.Length(); if (len < .01f) return;
            Vector2 u = d / len;
            for (float s = 0f; s < len; s += dash + gap) Line(a + u * s, a + u * Math.Min(len, s + dash), c, thickness);
        }

        private static Vector2 Corner(Vector2 c, float r, int i) { float a = MathF.PI / 6f + i * MathF.PI / 3f; return c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; }
        private void Hexagon(Vector2 c, float r, Color color, float t) { for (int i = 0; i < 6; i++) Line(Corner(c, r, i), Corner(c, r, i + 1), color, t); }
        private void DashedHexagon(Vector2 c, float r, Color color) { for (int i = 0; i < 6; i++) Dashed(Corner(c, r, i), Corner(c, r, i + 1), color, 2, 5, 6); }

        /// <summary>Selection: four corner brackets that step in and out (no smooth ring).</summary>
        private void Brackets(Vector2 c, float half, Color color, float time)
        {
            float h = half + ((int)(time * 3f) % 2) * 3f, arm = 10f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector2 p = c + new Vector2(sx * h, sy * h);
                    Line(p, p - new Vector2(sx * arm, 0f), color, 2);
                    Line(p, p - new Vector2(0f, sy * arm), color, 2);
                }
        }

        private void Chevron(Vector2 c, int direction, Color color)
        {
            Vector2 tip = c + new Vector2(direction * 8f, 0f), back = c - new Vector2(direction * 8f, 0f);
            Line(back + new Vector2(0, -12), tip, color, 3);
            Line(back + new Vector2(0, 12), tip, color, 3);
        }

        private void Text(SpriteFont font, string text, Vector2 at, Color color, float scale)
        {
            if (font == null || string.IsNullOrEmpty(text)) return;
            UIFonts.DrawString(_spriteBatch, font, text, at, color, scale);
        }

        private void TextCentered(SpriteFont font, string text, Vector2 center, Color color, float scale, float wrap = 0f)
        {
            if (font == null || string.IsNullOrEmpty(text)) return;
            if (wrap > 0f && UIFonts.Measure(font, text, scale).X > wrap && text.Contains(' '))
            {
                int split = text.LastIndexOf(' ', text.Length / 2 + 3);
                if (split <= 0) split = text.IndexOf(' ');
                TextCentered(font, text[..split], center, color, scale);
                TextCentered(font, text[(split + 1)..], center + new Vector2(0, UIFonts.Measure(font, "A", scale).Y), color, scale);
                return;
            }
            var size = UIFonts.Measure(font, text, scale);
            UIFonts.DrawString(_spriteBatch, font, text, center - size / 2f, color, scale);
        }

        private void Wrapped(SpriteFont font, string text, Vector2 at, float width, Color color, float scale, int maxLines)
        {
            if (font == null || string.IsNullOrEmpty(text)) return;
            float lineHeight = UIFonts.Measure(font, "A", scale).Y + 2f;
            string line = string.Empty; int lines = 0;
            foreach (var word in text.Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (UIFonts.Measure(font, next, scale).X > width && line.Length > 0)
                {
                    Text(font, line, at + new Vector2(0, lines * lineHeight), color, scale);
                    if (++lines >= maxLines) return;
                    line = word;
                }
                else line = next;
            }
            if (line.Length > 0) Text(font, line, at + new Vector2(0, lines * lineHeight), color, scale);
        }
    }
}
