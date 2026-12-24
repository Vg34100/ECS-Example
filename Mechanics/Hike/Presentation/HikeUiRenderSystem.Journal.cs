using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// The journal screen (round 4): a tab row on top (Q/E, LB/RB), a list on the left, a detail pane on the right with
    /// a big picture (NPC portrait, gear icon, creature or fish), plain text, counts as pips and, for quests, a map crop
    /// with a pin. Fits the 1280x720 virtual frame.
    /// </summary>
    public sealed partial class HikeUiRenderSystem
    {
        private const float ListX = 56, ListY = 120, ListW = 430, ListRow = 34, PaneX = 512, PaneY = 120, PaneW = 712, PaneH = 532;
        private const int ListRows = 15;
        /// <summary>Text on a selected (bright) row or tab.</summary>
        private static readonly Color SelectedInk = new Color(44, 30, 14);

        private void Journal(World world, HikeGame game)
        {
            var p = game.Progress;
            var state = game.Journal;
            _s.Rect(0, 0, 1280, 720, new Color(10, 13, 20, 236));

            // Tabs.
            float tabW = 176, tabsX = 640 - HikeJournal.Tabs.Length * tabW / 2f;
            bool pad = InputDeviceTracker.IsGamepad;
            Write(pad ? "LB" : "Q", tabsX - 34, 44, 1.1f, Dim, .5f);
            Write(pad ? "RB" : "E", tabsX + HikeJournal.Tabs.Length * tabW + 34, 44, 1.1f, Dim, .5f);
            for (int i = 0; i < HikeJournal.Tabs.Length; i++)
            {
                bool sel = i == (int)state.Tab;
                float x = tabsX + i * tabW;
                if (sel) _s.Rect(x + 6, 36, tabW - 12, 40, new Color(255, 196, 90, 40));
                Write(HikeJournal.Tabs[i], x + tabW / 2f, 44, 1.25f, sel ? SelectedInk : Dim, .5f, !sel);
                if (sel) _s.Rect(x + 20, 76, tabW - 40, 3, Accent);
            }
            _s.Rect(56, 92, 1168, 1, PanelLine);

            var rows = HikeJournal.Rows(state.Tab, p, game.Terrain);
            int selected = Math.Clamp(state.Selected, 0, Math.Max(0, rows.Count - 1));

            // List.
            Box(ListX - 12, ListY - 12, ListW + 24, PaneH + 24 - 2);
            if (rows.Count == 0)
                Write(state.Tab == HikeJournalTab.KeyItems ? "NOTHING CARRIED" : "NOTHING YET", ListX + ListW / 2f, ListY + 20, 1.1f, Dim, .5f);
            int first = Math.Clamp(selected - ListRows / 2, 0, Math.Max(0, rows.Count - ListRows));
            for (int i = first; i < Math.Min(rows.Count, first + ListRows); i++)
            {
                var r = rows[i];
                float y = ListY + (i - first) * ListRow;
                if (r.Header)
                {
                    Write(r.Title, ListX + 4, y + 8, .9f, Accent);
                    _s.Rect(ListX + 4 + Measure(r.Title, .9f).X + 10, y + 17, ListW - Measure(r.Title, .9f).X - 18, 1, PanelLine);
                    continue;
                }
                bool sel = i == selected;
                if (sel) _s.Rect(ListX - 4, y + 1, ListW + 8, ListRow - 3, new Color(255, 196, 90, 46));
                var color = sel ? SelectedInk : !r.Known ? new Color(110, 110, 116) : r.Done ? Dim : Text;
                Write(r.Title, ListX + 12, y + 6, 1.1f, color, 0f, !sel);
                if (!string.IsNullOrEmpty(r.Note)) Write(r.Note, ListX + ListW - 6, y + 7, 1f, sel ? SelectedInk : r.Done ? Good : Dim, 1f, !sel);
            }
            if (first > 0) _s.Tri(new Vector2(ListX + ListW / 2f, ListY - 2), 14, 7, Dim);
            if (first + ListRows < rows.Count) _s.Tri(new Vector2(ListX + ListW / 2f, ListY + ListRows * ListRow + 2), 14, 7, Dim, MathF.PI);

            // Detail pane.
            Box(PaneX - 12, PaneY - 12, PaneW + 24, PaneH + 22);
            if (rows.Count > 0 && !rows[selected].Header)
            {
                var row = rows[selected];
                switch (state.Tab)
                {
                    case HikeJournalTab.Quests: QuestPane(game, HikeQuests.All[row.Index]); break;
                    case HikeJournalTab.Gear: GearPane(game, row.Index); break;
                    case HikeJournalTab.Collections: CollectionPane(HikeJournal.Collections(p, game.Terrain)[row.Index]); break;
                    case HikeJournalTab.KeyItems: KeyItemPane(game, HikeKeyItems.All[row.Index]); break;
                    case HikeJournalTab.Creatures:
                        if (row.Index >= 1000) FishPane(game, HikeFish.All[row.Index - 1000]);
                        else CritterPane(game, HikeJournal.CritterAt(row.Index));
                        break;
                }
            }
            Footer(game, Hint(game,
                $"Q E  TABS    W S  CHOOSE    {game.Controls.Prompt(HikeControls.Journal)} / ESC  CLOSE",
                "LB RB  TABS    D-PAD  CHOOSE    B  CLOSE"));
        }

        /// <summary>Draws with a scale around a screen point (for big portraits and icons from the world painters).</summary>
        private void Scaled(Vector2 at, float scale, Action draw)
        {
            _batch.End();
            _batch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.AlphaBlend,
                transformMatrix: Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateTranslation(at.X, at.Y, 0f) * RenderResolution.Matrix);
            draw();
            _batch.End();
            _batch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.AlphaBlend, transformMatrix: RenderResolution.Matrix);
        }

        private float Paragraph(string text, float x, float y, float width, float scale, Color color, float lineHeight)
        {
            foreach (var line in Wrap(text, scale, width)) { Write(line, x, y, scale, color); y += lineHeight; }
            return y;
        }

        private void Pips(float x, float y, int filled, int total, float size = 14f, int perRow = 16)
        {
            for (int i = 0; i < total; i++)
            {
                float px = x + (i % perRow) * (size + 6), py = y + (i / perRow) * (size + 8);
                _s.Circ(new Vector2(px + size / 2f, py + size / 2f), size / 2f, new Color(60, 56, 52));
                if (i < filled) _s.Circ(new Vector2(px + size / 2f, py + size / 2f), size / 2f - 2.5f, Accent);
            }
        }

        // ------------------------------------------------------------------ panes

        private void QuestPane(HikeGame game, HikeQuest q)
        {
            var p = game.Progress;
            var npc = HikeContent.Npc(q.Giver);
            var state = q.State(p);
            float x = PaneX + 8, y = PaneY + 4;
            // Portrait plate.
            _s.Rect(x, y, 150, 150, new Color(36, 44, 58));
            _s.Rect(x, y + 118, 150, 32, new Color(30, 36, 48));
            if (npc != null)
            {
                Scaled(new Vector2(x + 75, y + 126), 3.6f, () => HikeActorPainter.Npc(_s, npc, Vector2.Zero, 1, game.Time));
                Write(npc.Name, x + 75, y + 124, 1f, Text, .5f);
            }
            float tx = x + 172;
            Write(q.Title, tx, y + 2, 1.7f, state == HikeQuestState.Done ? Good : Accent);
            if (npc != null) Write($"FROM {npc.Name}, {npc.Role.ToUpperInvariant()}", tx, y + 42, 1f, Dim);
            var pin = QuestPin(game, q.PinFor(p));
            if (pin.HasValue)
            {
                var region = HikeContent.RegionAt((int)(pin.Value.X / HikeTerrain.TileSize), (int)(pin.Value.Y / HikeTerrain.TileSize));
                Write("WHERE  " + region.Name, tx, y + 64, 1f, Dim);
            }
            Write(state == HikeQuestState.Done ? "DONE" : q.Main ? "MAIN QUEST" : "ACTIVE", tx, y + 86, 1f, state == HikeQuestState.Done ? Good : Text);
            Paragraph(game.Keys(q.Step(p)), tx, y + 116, PaneW - 180, 1.15f, Text, 24);
            if (pin.HasValue) MapCrop(game, pin.Value, PaneX + 8, PaneY + 236, PaneW - 16, PaneH - 244);
        }

        /// <summary>A pin name -> world point ("marker:X" = first marker with that char).</summary>
        private static Vector2? QuestPin(HikeGame game, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith("marker:") && name.Length > 7)
            {
                foreach (var m in game.Terrain.Markers) if (m.Char == name[7]) return m.Center;
                return null;
            }
            foreach (var (n, tile) in HikeWorldMap.Spots)
                if (n == name) return new Vector2(tile.X * HikeTerrain.TileSize + 16, tile.Y * HikeTerrain.TileSize + 16);
            return null;
        }

        /// <summary>A small map crop around a point with a pin (unexplored tiles stay dark).</summary>
        private void MapCrop(HikeGame game, Vector2 at, float x, float y, float w, float h)
        {
            var t = game.Terrain;
            const float cell = 5f;
            int cols = (int)(w / cell), rows = (int)(h / cell);
            int tx0 = Math.Clamp((int)(at.X / HikeTerrain.TileSize) - cols / 2, 0, Math.Max(0, t.TilesWide - cols));
            int ty0 = Math.Clamp((int)(at.Y / HikeTerrain.TileSize) - rows / 2, 0, Math.Max(0, t.TilesHigh - rows));
            _s.Rect(x, y, cols * cell, rows * cell, new Color(18, 22, 30));
            for (int ty = ty0; ty < Math.Min(t.TilesHigh, ty0 + rows); ty++)
                for (int tx = tx0; tx < Math.Min(t.TilesWide, tx0 + cols); tx++)
                {
                    float wx = tx * HikeTerrain.TileSize + 16, wy = ty * HikeTerrain.TileSize + 16;
                    if (!game.Discovery.IsSeenAt(wx, wy)) continue;
                    var tile = t.TileAt(tx, ty);
                    Color c;
                    if (tile == HikeTile.Water) c = new Color(60, 120, 180);
                    else if (HikeLegend.IsSolidTile(tile)) c = HikeLegend.IsSolidTile(t.TileAt(tx, ty - 1)) ? HikeShapes.Darken(HikeContent.RockAt(ty, t.TilesHigh), .15f) : HikeContent.RegionAt(tx, ty).Top;
                    else if (tile == HikeTile.OneWay) c = new Color(170, 120, 80);
                    else c = t.IsCovered(tx, ty) ? new Color(46, 44, 50) : new Color(64, 80, 104);
                    _s.Rect(x + (tx - tx0) * cell, y + (ty - ty0) * cell, cell, cell, c);
                }
            _s.Frame(x - 2, y - 2, cols * cell + 4, rows * cell + 4, 2, PanelLine);
            var pin = new Vector2(x + (at.X / HikeTerrain.TileSize - tx0) * cell, y + (at.Y / HikeTerrain.TileSize - ty0) * cell);
            float bob = MathF.Sin(game.Time * 4f) * 2f;
            _s.Circ(pin + new Vector2(0, -12 + bob), 7f, Accent);
            _s.Circ(pin + new Vector2(0, -12 + bob), 3f, new Color(60, 30, 10));
            _s.Tri(pin + new Vector2(0, -4 + bob), 8f, 8f, Accent, MathF.PI);
            if (game.HasPlayer)
            {
                var me = game.PlayerBody.Center;
                var mp = new Vector2(x + (me.X / HikeTerrain.TileSize - tx0) * cell, y + (me.Y / HikeTerrain.TileSize - ty0) * cell);
                if (mp.X > x && mp.X < x + cols * cell && mp.Y > y && mp.Y < y + rows * cell)
                {
                    _s.Circ(mp, 5f, Color.White);
                    _s.Circ(mp, 3.5f, HikeActorPainter.Scarf);
                }
            }
        }

        private void GearPane(HikeGame game, int index)
        {
            var p = game.Progress;
            float x = PaneX + 8, y = PaneY + 4;
            _s.Rect(x, y, 150, 150, new Color(36, 44, 58));
            if (index >= HikeContent.GearOrder.Length)
            {
                // Stamina.
                Write("STAMINA", x + 172, y + 2, 1.7f, Accent);
                Write($"{p.Segments} SEGMENTS", x + 172, y + 42, 1.1f, Text);
                _s.Circ(new Vector2(x + 75, y + 75), 34f, new Color(60, 50, 40));
                for (int k = 0; k < 6; k++)
                {
                    float a = k * MathF.PI / 3f;
                    _s.Circ(new Vector2(x + 75, y + 75) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 18f, 11f, new Color(255, 210, 80));
                }
                _s.Circ(new Vector2(x + 75, y + 75), 13f, new Color(200, 120, 40));
                Paragraph("Climbing uses stamina. It refills when you stand on the ground. Every sunseed adds a segment.", x + 172, y + 74, PaneW - 180, 1.1f, Text, 24);
                Write("SEGMENTS", x, y + 190, 1f, Dim);
                Pips(x, y + 216, p.Segments, HikeTuning.StartSegments + (game.Terrain == null ? p.Seeds : HikeContent.SeedTotal(game.Terrain)), 22f, 14);
                return;
            }
            var gear = HikeContent.GearOrder[index];
            bool owned = p.HasGear(HikeContent.AbilityOf(gear));
            Scaled(new Vector2(x + 75, y + 75), 3.6f, () => GearIcon(Vector2.Zero, gear, owned));
            Write(owned ? HikeContent.GearName(gear) : "?", x + 172, y + 2, 1.7f, owned ? Accent : Dim);
            Write(owned ? "YOU HAVE IT" : "NOT FOUND YET", x + 172, y + 42, 1f, owned ? Good : Dim);
            if (owned) Paragraph(game.Keys(HikeContent.GearHelp(gear)), x + 172, y + 74, PaneW - 180, 1.15f, Text, 24);
            else Paragraph("Somebody on the island has one. Check your quests.", x + 172, y + 74, PaneW - 180, 1.1f, Dim, 24);
            Write("GEAR", x, y + 190, 1f, Dim);
            for (int i = 0; i < HikeContent.GearOrder.Length; i++)
            {
                var g = HikeContent.GearOrder[i];
                var c = new Vector2(x + 24 + i * 52, y + 240);
                bool have = p.HasGear(HikeContent.AbilityOf(g));
                _s.Circ(c, 20f, i == index ? new Color(90, 76, 40) : new Color(40, 50, 64));
                GearIcon(c, g, have);
            }
        }

        private void CollectionPane(HikeCollection c)
        {
            float x = PaneX + 8, y = PaneY + 4;
            Write(c.Name, x, y + 2, 1.7f, Accent);
            Write($"{c.Found} OF {c.Total}", x, y + 44, 1.4f, c.Total > 0 && c.Found >= c.Total ? Good : Text);
            Paragraph(c.Text, x, y + 86, PaneW - 16, 1.15f, Text, 24);
            Pips(x, y + 150, c.Found, Math.Min(c.Total, 64), 18f, 20);
        }

        private void KeyItemPane(HikeGame game, HikeKeyItem item)
        {
            float x = PaneX + 8, y = PaneY + 4;
            _s.Rect(x, y, 150, 150, new Color(36, 44, 58));
            // A plain bundle icon.
            _s.Rect(x + 45, y + 55, 60, 50, new Color(196, 150, 96));
            _s.Rect(x + 45, y + 55, 60, 8, new Color(160, 116, 70));
            _s.Rect(x + 71, y + 45, 8, 60, new Color(220, 70, 60));
            Write(item.Name, x + 172, y + 2, 1.7f, Accent);
            Paragraph(game.Keys(item.Text), x + 172, y + 50, PaneW - 180, 1.15f, Text, 24);
        }

        private void CritterPane(HikeGame game, HikeCritterKind kind)
        {
            var p = game.Progress;
            int n = HikeJournal.CritterCount(p, kind);
            var entry = HikeCritterBook.Of(kind);
            float x = PaneX + 8, y = PaneY + 4;
            _s.Rect(x, y, 150, 150, new Color(36, 44, 58));
            if (n > 0)
            {
                var feet = new Vector2(0, 0);
                var body = new SideScrollerBodyComponent { Pixel = new Point(-8, -12), Box = new PixelHitbox(16, 12, 2, 2), Grounded = true, Facing = 1 };
                var critter = new HikeCritterComponent { Kind = kind, Anim = game.Time };
                Scaled(new Vector2(x + 75, y + 100), 4.5f, () => HikeActorPainter.Critter(_s, critter, body, 1, game.Time));
                Write(entry.Name, x + 172, y + 2, 1.7f, Accent);
                Write("LIVES  " + entry.Where.ToUpperInvariant() + (entry.NightOnly ? "  (NIGHT)" : ""), x + 172, y + 42, 1f, Dim);
                Paragraph(entry.Text, x + 172, y + 74, PaneW - 180, 1.15f, Text, 24);
                Write($"KNOCKED OUT  {n}", x, y + 190, 1.2f, Text);
            }
            else
            {
                Write("?", x + 75, y + 50, 3f, Dim, .5f);
                Write("???", x + 172, y + 2, 1.7f, Dim);
                Paragraph("You haven't met this creature yet. Bonk one to add it to the journal.", x + 172, y + 50, PaneW - 180, 1.1f, Dim, 24);
            }
        }

        private void FishPane(HikeGame game, HikeFishInfo fish)
        {
            int n = HikeJournal.FishCount(game.Progress, fish.Id);
            float x = PaneX + 8, y = PaneY + 4;
            _s.Rect(x, y, 150, 150, new Color(30, 56, 80));
            FishIcon(new Vector2(x + 80, y + 75), fish, Math.Clamp(120f / (HikeFish.ShadowLength((fish.MinSize + fish.MaxSize) * .5f) * 1.4f), 2f, 5f), n > 0);
            string when = fish.Time == HikeFishTime.Night ? "NIGHT" : fish.Time == HikeFishTime.Day ? "DAY" : "ANY TIME";
            Write(n > 0 ? fish.Name : "???", x + 172, y + 2, 1.7f, n > 0 ? Accent : Dim);
            Write("WHERE  " + string.Join(", ", fish.Where.Length > 3 ? new[] { "THE SEA" } : fish.Where), x + 172, y + 42, 1f, Dim);
            Write("WHEN  " + when + (fish.Rare ? "    RARE" : ""), x + 172, y + 64, 1f, fish.Rare ? Accent : Dim);
            if (n > 0)
            {
                Paragraph(fish.Text, x + 172, y + 96, PaneW - 180, 1.15f, Text, 24);
                Write($"CAUGHT  {n}", x, y + 190, 1.2f, Text);
                Write($"SIZE  {fish.MinSize:0} TO {fish.MaxSize:0} CM", x + 180, y + 190, 1.2f, Text);
            }
            else Paragraph("Not caught yet. Look for fishing posts by the water.", x + 172, y + 96, PaneW - 180, 1.1f, Dim, 24);
        }
    }
}
