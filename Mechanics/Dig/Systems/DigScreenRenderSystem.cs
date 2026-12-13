using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig's screens and run HUD panel, drawn last (over the shared HUD): title, prison hub, run panel (depth, biome,
    /// objective, variant clocks), objective / lift markers, notices, pause, DIVE perk cards, run summary, win.
    /// Rows come from DigMenus, so what is drawn is what the flow hit-tests.
    /// </summary>
    public class DigScreenRenderSystem
    {
        private readonly SpriteBatch _batch;
        private readonly ContentManager _content;
        private readonly Func<DigMetaState> _meta;
        private readonly Texture2D _pixel;
        private SpriteFont _font;

        private static readonly Color Panel = new Color(10, 9, 14, 225);
        private static readonly Color Ink = new Color(236, 230, 218);
        private static readonly Color Dim = new Color(150, 144, 136);
        private static readonly Color Gold = new Color(255, 206, 92);
        private static readonly Color Mint = new Color(120, 240, 200);
        private static readonly Color Bad = new Color(255, 110, 100);

        public DigScreenRenderSystem(GraphicsDevice device, ContentManager content, Func<DigMetaState> meta)
        {
            _batch = new SpriteBatch(device);
            _content = content;
            _meta = meta;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            DigScreenComponent screen = default;
            bool found = false;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); found = true; break; }
            if (!found) return;
            _font ??= _content.Load<SpriteFont>("Default");
            var meta = _meta();
            DigWorldUtils.TryGetRun(world, out _, out var run);

            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, transformMatrix: RenderResolution.Matrix);
            switch (screen.Screen)
            {
                case DigScreen.Title: DrawTitle(screen, meta); break;
                case DigScreen.Hub: DrawHub(screen, meta); break;
                case DigScreen.Run:
                    DrawRunHud(world, run, meta);
                    if (run.PerkPending) DrawPerks(run);
                    if (screen.Paused) DrawPause(screen);
                    break;
                case DigScreen.Summary: DrawRunHud(world, run, meta); DrawSummary(screen, run, meta); break;
                case DigScreen.Win: DrawWin(screen, meta); break;
            }
            if (screen.NoticeTime > 0f && !string.IsNullOrEmpty(screen.Notice) && (screen.Screen == DigScreen.Hub || (screen.Screen == DigScreen.Run && !screen.Paused)))
            {
                float a = Math.Min(1f, screen.NoticeTime * 2f);
                float y = screen.Screen == DigScreen.Hub ? 668f : 104f;
                var size = UIFonts.Measure(_font, screen.Notice, 1.2f);
                Rect(new Rectangle((int)(640 - size.X / 2 - 14), (int)y - 6, (int)size.X + 28, (int)size.Y + 12), Panel * a);
                TextCentered(screen.Notice, new Vector2(640, y), Gold * a, 1.2f);
            }
            _batch.End();
        }

        // ---------- title ----------
        private void DrawTitle(DigScreenComponent screen, DigMetaState meta)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(6, 5, 9, 150));
            TextCentered("DIG", new Vector2(640, 150), Gold, 7f);
            TextCentered("SENTENCED TO THE MINES. DIG YOUR WAY OUT OF DEBT.", new Vector2(640, 300), Ink, 1.3f);
            Menu(DigScreen.Title, DigMenus.Title, screen.MenuIndex);
            string records = $"DEBT {meta.DebtPaid}/{meta.DebtTotal}   SENTENCE {meta.Sentence}   BEST DEPTH {meta.BestDepthMetres} m   DIVE BEST {meta.DiveBestMetres} m   CONTRACTS {meta.ContractBest}";
            TextCentered(records, new Vector2(640, 630), Dim, 1f);
            TextCentered("W/S or mouse to choose   ENTER / SPACE / click to confirm", new Vector2(640, 664), Dim, 0.9f);
        }

        // ---------- hub ----------
        private void DrawHub(DigScreenComponent screen, DigMetaState meta)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(14, 12, 18));
            for (int x = 20; x < 1280; x += 64) Rect(new Rectangle(x, 0, 6, 720), new Color(26, 24, 32)); // cell bars
            Rect(new Rectangle(0, 0, 1280, 76), new Color(8, 7, 11));
            Text($"CELL BLOCK D   SENTENCE {meta.Sentence}", new Vector2(40, 18), Ink, 1.7f);

            // Debt bar
            var bar = new Rectangle(640, 22, 600, 30);
            Rect(bar, new Color(30, 28, 36));
            float paid = meta.DebtTotal <= 0 ? 1f : MathHelper.Clamp(meta.DebtPaid / (float)meta.DebtTotal, 0f, 1f);
            Rect(new Rectangle(bar.X, bar.Y, (int)(bar.Width * paid), bar.Height), new Color(70, 170, 140));
            TextCentered($"DEBT PAID {meta.DebtPaid} / {meta.DebtTotal}", new Vector2(bar.Center.X, bar.Y + 6), Ink, 1.1f);

            Text("WORKSHOP", new Vector2(300, 100), Dim, 1.1f);
            Text($"IRON {meta.Iron}", new Vector2(640, 100), new Color(214, 160, 128), 1.1f);
            Text($"RELICS {meta.Relics}", new Vector2(760, 100), Mint, 1.1f);
            for (int i = 0; i < DigUpgrades.All.Count; i++)
            {
                var u = DigUpgrades.All[i];
                var r = DigMenus.Row(DigScreen.Hub, i);
                bool sel = screen.MenuIndex == i;
                int rank = meta.RankOf(u.Id);
                int cost = DigRunRules.NextCost(meta, u);
                bool afford = cost >= 0 && (u.Currency == DigCurrency.Iron ? meta.Iron >= cost : meta.Relics >= cost);
                Rect(r, sel ? new Color(48, 42, 30, 240) : new Color(22, 20, 28, 230));
                if (sel) Frame(r, Gold, 2);
                Text(u.Name, new Vector2(r.X + 14, r.Y + 6), Ink, 1.05f);
                Text(u.Description, new Vector2(r.X + 14, r.Y + 23), Dim, 0.8f);
                for (int p = 0; p < u.MaxRank; p++)
                {
                    var pip = new Rectangle(r.X + 300 + p * 18, r.Y + 13, 12, 12);
                    Rect(pip, p < rank ? Gold : new Color(60, 56, 66));
                }
                string price = cost < 0 ? "MAX" : $"{cost} {(u.Currency == DigCurrency.Iron ? "IRON" : "RELIC")}";
                Text(price, new Vector2(r.Right - 120, r.Y + 11), cost < 0 ? Dim : afford ? new Color(214, 160, 128) : Bad, 1f);
            }
            var start = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex);
            bool startSel = screen.MenuIndex == DigMenus.HubStartIndex;
            Rect(start, startSel ? new Color(40, 90, 72, 250) : new Color(28, 56, 48, 240));
            if (startSel) Frame(start, Mint, 2);
            TextCentered("START SHIFT", new Vector2(start.Center.X, start.Y + 14), Ink, 1.6f);
            var back = DigMenus.Row(DigScreen.Hub, DigMenus.HubTitleIndex);
            Rect(back, screen.MenuIndex == DigMenus.HubTitleIndex ? new Color(48, 42, 30, 240) : new Color(22, 20, 28, 230));
            TextCentered("BACK TO TITLE", new Vector2(back.Center.X, back.Y + 11), Dim, 1f);

            // Next shift + last shift panels.
            var next = new Rectangle(900, 132, 340, 190);
            Rect(next, Panel);
            Text("NEXT SHIFT", new Vector2(next.X + 16, next.Y + 12), Dim, 1f);
            Text($"{DigShiftRules.Biomes.Length} BIOMES x {DigShiftRules.LevelsPerBiome} LEVELS", new Vector2(next.X + 16, next.Y + 40), Gold, 1.1f);
            Text($"A lift ends each level. +{(int)MathF.Round(DigShiftRules.DepthBonusPerLevel * 100f)}% gold per level.", new Vector2(next.X + 16, next.Y + 66), Ink, 0.8f);
            Text("CLOCK OUT at any lift banks it all;", new Vector2(next.X + 16, next.Y + 100), Dim, 0.85f);
            Text("GO DEEPER risks it. Dying loses", new Vector2(next.X + 16, next.Y + 118), Dim, 0.85f);
            Text("everything you carry.", new Vector2(next.X + 16, next.Y + 136), Dim, 0.85f);
            Text($"Seed {screen.NextSeed}", new Vector2(next.X + 16, next.Y + 162), new Color(90, 86, 96), 0.8f);

            var last = new Rectangle(900, 340, 340, 190);
            Rect(last, Panel);
            Text("LAST SHIFT", new Vector2(last.X + 16, last.Y + 12), Dim, 1f);
            var report = meta.LastRun;
            if (report == null) Text("No shifts worked yet.", new Vector2(last.X + 16, last.Y + 44), Ink, 0.9f);
            else
            {
                Text(report.Outcome + (string.IsNullOrEmpty(report.Cause) ? "" : $"  ({report.Cause})"), new Vector2(last.X + 16, last.Y + 40), report.Outcome == "EXTRACTED" ? Mint : Bad, 1f);
                Text($"Gold banked {report.GoldBanked}   lost {report.GoldLost}", new Vector2(last.X + 16, last.Y + 70), Ink, 0.9f);
                Text($"Iron {report.IronBanked}   Relics {report.RelicsBanked}", new Vector2(last.X + 16, last.Y + 94), Ink, 0.9f);
                Text($"Depth {report.DepthMetres} m   Time {Clock(report.Seconds)}", new Vector2(last.X + 16, last.Y + 118), Ink, 0.9f);
                Text($"Levels descended {report.LevelsDescended}   Depth bonus {report.DepthBonus}", new Vector2(last.X + 16, last.Y + 146), Dim, 0.8f);
            }
            Text($"Runs {meta.Runs}   Extracted {meta.Extractions}   Died {meta.Deaths}   Best {meta.BestDepthMetres} m", new Vector2(900, 550), Dim, 0.85f);
        }

        // ---------- run ----------
        private void DrawRunHud(World world, DigRunComponent run, DigMetaState meta)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var pos = world.GetComponent<PositionComponent>(player).Value + new Vector2(3, 5);
            float depth = Math.Max(0f, pos.Y - map.SurfaceY);
            if (DigShiftSystem.TryGetLevel(world, out _, out var shiftLevel)) depth += shiftLevel.Shift?.DepthOffset ?? 0f; // shift: metres across levels
            var biome = DigBiomes.At(map, pos.Y);

            var panel = new Rectangle(420, 10, 440, run.Mode == DigMode.Main ? 64 : 76);
            Rect(panel, Panel);
            Text($"{DigBiomes.Metres(depth)} m", new Vector2(panel.X + 14, panel.Y + 8), Ink, 1.5f);
            Text(depth < 4f ? "SURFACE" : biome.Name, new Vector2(panel.X + 110, panel.Y + 12), depth < 4f ? Mint : biome.Accent, 1.1f);
            Text($"BOMBS {dig.Bombs}", new Vector2(panel.Right - 92, panel.Y + 12), new Color(255, 150, 90), 0.95f);

            string line;
            Color lineColor = Ink;
            switch (run.Mode)
            {
                case DigMode.Dive:
                {
                    float f = run.OxygenMax <= 0 ? 0 : run.Oxygen / run.OxygenMax;
                    var bar = new Rectangle(panel.X + 14, panel.Y + 44, panel.Width - 28, 14);
                    Rect(bar, new Color(30, 30, 40));
                    Rect(new Rectangle(bar.X, bar.Y, (int)(bar.Width * f), bar.Height), f < 0.25f ? Bad : new Color(110, 200, 255));
                    TextCentered($"AIR {run.Oxygen:0} s   NEXT PERK {DigBiomes.Metres(run.NextPerkDepth)} m", new Vector2(bar.Center.X, bar.Y - 1), new Color(8, 10, 18), 0.85f);
                    line = null;
                    break;
                }
                case DigMode.Contract:
                {
                    float left = DigVariantRules.ContractTimeLeft(run);
                    bool met = DigVariantRules.QuotaMet(run, dig);
                    line = $"CONTRACT {run.ContractLevel}   TIME {Clock(left)}   BANKED {run.GoldBanked}/{run.Quota}{(dig.Gold > 0 ? $" +{dig.Gold}" : "")}{(met ? "  -  TO THE LIFT" : "")}";
                    lineColor = left < 20f ? Bad : met ? Mint : Ink;
                    break;
                }
                case DigMode.Main:
                    line = null; // shift: level counter, fuel and the lift panel are drawn by DigShiftRenderSystem
                    break;
                default:
                {
                    string state = run.ObjectiveDone ? "DONE - EXTRACT" : dig.CarryingRelic ? "CARRYING - EXTRACT" : "";
                    string extra = run.Objective == DigObjectiveType.Depth && !run.ObjectiveDone ? $"  ({DigBiomes.Metres(run.ObjectiveDepth)} m)" : "";
                    line = $"{DigRunRules.ObjectiveName(run.Objective)}{extra}   {state}";
                    lineColor = run.ObjectiveDone || dig.CarryingRelic ? Mint : Gold;
                    break;
                }
            }
            if (line != null) Text(line, new Vector2(panel.X + 14, panel.Y + (run.Mode == DigMode.Main ? 40 : 46)), lineColor, 0.9f);

            // Markers: the objective (relic, nest) and, once there is a reason to go home, the surface lift.
            foreach (var e in world.Query<DigRelicComponent, PositionComponent>()) Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(2, 3), Mint, "RELIC");
            foreach (var e in world.Query<DigNestHeartComponent, PositionComponent>()) Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(5, 5), new Color(255, 90, 130), "NEST");
            foreach (var e in world.Query<DigLiftComponent, PositionComponent>())
                Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(5, 7), new Color(140, 255, 215), world.GetComponent<DigLiftComponent>(e).Station ? "STATION LIFT" : "LIFT");
            bool goHome = run.Mode != DigMode.Dive && (run.ObjectiveDone || dig.CarryingRelic || dig.Gold >= dig.CarryCap || (run.Mode == DigMode.Contract && DigVariantRules.QuotaMet(run, dig)));
            if (goHome)
                foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
                    if (world.GetComponent<DigDepositPointComponent>(e).IsSurface)
                        Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 5), new Color(140, 255, 215), "LIFT");
        }

        private void Marker(World world, Vector2 worldPoint, Color color, string label)
        {
            var screen = CameraSystem.WorldToScreen(world, worldPoint);
            var area = new Rectangle(30, 90, 1220, 520);
            if (area.Contains(screen.ToPoint()))
            {
                float bob = (float)Math.Sin(Environment.TickCount64 / 180.0) * 3f;
                var at = screen + new Vector2(0, -26 + bob);
                Diamond(at, 7f, color);
                TextCentered(label, at + new Vector2(0, -26), color, 0.8f);
                return;
            }
            var center = new Vector2(640, 360);
            var dir = screen - center;
            if (dir.LengthSquared() < 1f) return;
            dir.Normalize();
            float t = Math.Min(area.Width / 2f / Math.Max(0.001f, Math.Abs(dir.X)), area.Height / 2f / Math.Max(0.001f, Math.Abs(dir.Y)));
            var edge = center + dir * t;
            Diamond(edge, 8f, color);
            Arrow(edge - dir * 16f, dir, color);
            TextCentered(label, edge - dir * 40f - new Vector2(0, 8), color, 0.8f);
        }

        private void DrawPerks(DigRunComponent run)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 150));
            TextCentered($"{DigBiomes.Metres(run.NextPerkDepth - DigRunFactory.DivePerkEvery)} m  -  PICK A PERK", new Vector2(640, 190), Gold, 1.6f);
            int[] options = { run.PerkOptionA, run.PerkOptionB, run.PerkOptionC };
            for (int i = 0; i < 3; i++)
            {
                var card = DigMenus.PerkCard(i);
                Rect(card, Panel);
                Frame(card, new Color(110, 200, 255), 2);
                TextCentered($"{i + 1}", new Vector2(card.Center.X, card.Y + 16), Dim, 1.2f);
                TextCentered(DigVariantRules.PerkName((DigPerk)options[i]), new Vector2(card.Center.X, card.Y + 70), Ink, 1.4f);
                TextCentered(DigVariantRules.PerkText((DigPerk)options[i]), new Vector2(card.Center.X, card.Y + 112), Dim, 0.95f);
                TextCentered($"+{DigVariantRules.PerkAirRefill:0} s air", new Vector2(card.Center.X, card.Y + 150), new Color(110, 200, 255), 0.85f);
            }
            TextCentered("1 / 2 / 3 or click", new Vector2(640, 470), Dim, 1f);
        }

        private void DrawPause(DigScreenComponent screen)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 160));
            TextCentered("PAUSED", new Vector2(640, 240), Ink, 2.2f);
            for (int i = 0; i < DigMenus.Pause.Length; i++) Row(DigMenus.PauseRow(i), DigMenus.Pause[i], screen.PauseIndex == i);
            TextCentered("Abandoning loses what you carry.", new Vector2(640, 490), Dim, 0.9f);
        }

        private void DrawSummary(DigScreenComponent screen, DigRunComponent run, DigMetaState meta)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 2.5f, 0f, 1f);
            Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, (int)(170 * fade)));
            var panel = new Rectangle(360, 110, 560, 430);
            Rect(panel, Panel * fade);
            bool good = run.Outcome == DigRunOutcome.Extracted;
            string title = run.Mode switch
            {
                DigMode.Dive => "DIVE OVER",
                DigMode.Contract => good ? $"CONTRACT {run.ContractLevel} COMPLETE" : "CONTRACT FAILED",
                _ => good ? "SHIFT COMPLETE" : run.Outcome == DigRunOutcome.Abandoned ? "SHIFT ABANDONED" : "YOU DIED",
            };
            TextCentered(title, new Vector2(640, panel.Y + 24), (good || run.Mode == DigMode.Dive ? Mint : Bad) * fade, 2f);
            if (!good && !string.IsNullOrEmpty(run.Cause))
                TextCentered(run.Outcome == DigRunOutcome.Abandoned ? "Walked away: everything carried is lost"
                    : run.Outcome == DigRunOutcome.TimeUp ? "The contract clock ran out"
                    : run.Mode == DigMode.Dive && run.Cause == "no air" ? "Out of air" : $"Killed by {run.Cause}", new Vector2(640, panel.Y + 74), Dim * fade, 1.1f);

            int y = panel.Y + 116;
            void Line(string label, string value, Color c)
            {
                Text(label, new Vector2(panel.X + 60, y), Dim * fade, 1.1f);
                var size = UIFonts.Measure(_font, value, 1.1f);
                Text(value, new Vector2(panel.Right - 60 - size.X, y), c * fade, 1.1f);
                y += 34;
            }
            if (run.Mode == DigMode.Dive)
            {
                Line("DEPTH", $"{DigBiomes.Metres(run.MaxDepth)} m", Gold);
                Line("BEST", $"{meta.DiveBestMetres} m", Ink);
                Line("PERKS TAKEN", run.PerksTaken.ToString(), Ink);
            }
            else
            {
                Line(run.Mode == DigMode.Contract ? "GOLD BANKED" : "GOLD BANKED (DEBT)", run.GoldBanked.ToString(), Gold);
                Line("GOLD LOST", run.GoldLost.ToString(), run.GoldLost > 0 ? Bad : Dim);
                if (run.Mode == DigMode.Main) Line("IRON BANKED", run.IronBanked.ToString(), new Color(214, 160, 128));
                if (run.Mode == DigMode.Contract) Line("QUOTA", $"{run.GoldBanked}/{run.Quota}", Ink);
                Line("DEPTH REACHED", $"{DigBiomes.Metres(run.MaxDepth)} m", Ink);
                if (run.Mode == DigMode.Main)
                {
                    Line("LEVELS DESCENDED", $"{run.LevelsDescended} / {DigShiftRules.LevelCount}", Ink);
                    Line("DEPTH BONUS", good ? $"+{run.DepthBonusGold}  ({run.LevelsDescended * (int)MathF.Round(DigShiftRules.DepthBonusPerLevel * 100f)}%)" : "-", good && run.DepthBonusGold > 0 ? Mint : Dim);
                }
            }
            Line("TIME", Clock(run.Time), Ink);
            Line("KILLS", run.Kills.ToString(), Ink);
            if (run.Mode == DigMode.Main) Line("DEBT LEFT", meta.DebtRemaining.ToString(), meta.DebtRemaining == 0 ? Mint : Ink);
            var rows = DigMenus.Summary(run, meta);
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(DigScreen.Summary, i), rows[i], screen.MenuIndex == i, fade);
        }

        private void DrawWin(DigScreenComponent screen, DigMetaState meta)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(8, 14, 12, 235));
            TextCentered("SENTENCE SERVED", new Vector2(640, 170), Mint, 3.4f);
            TextCentered($"Debt of {meta.DebtTotal} gold paid in {meta.Runs} shifts.", new Vector2(640, 300), Ink, 1.3f);
            int next = (int)(MathF.Round(meta.DebtTotal * DigMetaState.NextSentenceDebtFactor / 50f) * 50f);
            TextCentered($"The warden offers a harder sentence: {next} gold, tougher things below. Upgrades carry over.", new Vector2(640, 350), Dim, 1f);
            Menu(DigScreen.Win, DigMenus.Win, screen.MenuIndex);
        }

        // ---------- primitives ----------
        private void Menu(DigScreen screen, string[] rows, int selected)
        {
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(screen, i), rows[i], selected == i);
        }

        private void Row(Rectangle r, string label, bool selected, float alpha = 1f)
        {
            Rect(r, (selected ? new Color(56, 46, 28, 240) : new Color(18, 16, 24, 220)) * alpha);
            if (selected) Frame(r, Gold * alpha, 2);
            TextCentered(label, new Vector2(r.Center.X, r.Y + r.Height / 2f - 9), (selected ? Gold : Ink) * alpha, 1.25f);
        }

        private void Rect(Rectangle r, Color c) => _batch.Draw(_pixel, r, c);

        private void Frame(Rectangle r, Color c, int t)
        {
            Rect(new Rectangle(r.X, r.Y, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Y, t, r.Height), c);
            Rect(new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        private void Diamond(Vector2 at, float size, Color c) =>
            _batch.Draw(_pixel, at, null, c, MathF.PI / 4f, new Vector2(0.5f, 0.5f), size, SpriteEffects.None, 0f);

        private void Arrow(Vector2 at, Vector2 dir, Color c)
        {
            float a = MathF.Atan2(dir.Y, dir.X);
            _batch.Draw(_pixel, at, null, c, a, new Vector2(0f, 0.5f), new Vector2(12f, 3f), SpriteEffects.None, 0f);
        }

        private void Text(string text, Vector2 pos, Color c, float scale) => UIFonts.DrawString(_batch, _font, text, pos, c, scale);

        private void TextCentered(string text, Vector2 pos, Color c, float scale)
        {
            var size = UIFonts.Measure(_font, text, scale);
            UIFonts.DrawString(_batch, _font, text, new Vector2(MathF.Round(pos.X - size.X / 2f), pos.Y), c, scale);
        }

        private static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
