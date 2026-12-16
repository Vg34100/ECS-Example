using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig's screens and run HUD in Dig's own UI style (Presentation/Ui: riveted gunmetal plates, hazard stripes,
    /// a stamped pixel font, prison tags, ledger paper and rubber stamps): title, prison hub, the run HUD
    /// (DigHudRenderer), notices, pause, DIVE perk cards, run summary, win. Rows come from DigMenus, so what is drawn
    /// is what the flow hit-tests. Drawn last, point-sampled, through RenderResolution.Matrix.
    /// </summary>
    public partial class DigScreenRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _ui?.Dispose();
            _batch?.Dispose();
        }

        private readonly SpriteBatch _batch;
        private readonly Func<DigMetaState> _meta;
        private readonly DigUiPainter _ui;
        private readonly DigHudRenderer _hud;
        private readonly GraphicsDevice _device;

        public DigScreenRenderSystem(GraphicsDevice device, ContentManager content, Func<DigMetaState> meta)
        {
            _batch = new SpriteBatch(device);
            _device = device;
            _meta = meta;
            _ui = new DigUiPainter(device) { Batch = _batch };
            _hud = new DigHudRenderer(_ui, Restart);
        }

        private void Begin(Matrix transform) =>
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointWrap, transformMatrix: transform * RenderResolution.Matrix);

        private void Restart(Matrix transform)
        {
            _batch.End();
            Begin(transform);
        }

        public void Draw(World world)
        {
            DigScreenComponent screen = default;
            bool found = false;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); found = true; break; }
            if (!found) return;
            var meta = _meta() ?? new DigMetaState();
            DigWorldUtils.TryGetRun(world, out _, out var run);

            Begin(Matrix.Identity);
            switch (screen.Screen)
            {
                case DigScreen.Title: DrawTitle(world, screen, meta); break;
                case DigScreen.Hub: DrawHub(screen, meta); break;
                case DigScreen.Run:
                    _hud.DrawRun(world, run, meta, showPanels: true);
                    if (!screen.Paused && !run.Ended) _hud.LiftPanel(world);
                    if (run.PerkPending) DrawPerks(run);
                    if (screen.Paused) DrawPause(screen);
                    break;
                case DigScreen.Summary:
                    _hud.DrawRun(world, run, meta, showPanels: false);
                    DrawSummary(screen, run, meta);
                    break;
                case DigScreen.Win: DrawWin(screen, meta); break;
            }
            if (screen.NoticeTime > 0f && !string.IsNullOrEmpty(screen.Notice) && (screen.Screen == DigScreen.Hub || (screen.Screen == DigScreen.Run && !screen.Paused)))
                _hud.Notice(screen.Notice.ToUpperInvariant(), screen.Screen == DigScreen.Hub ? HubNoticeY : 118f, Math.Min(1f, screen.NoticeTime * 2f));
            if (screen.Screen != DigScreen.Run) _hud.StyleLabelOutsideRun(world);
            _batch.End();
        }

        // ---------- run overlays ----------
        private void DrawPerks(DigRunComponent run)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 150));
            _hud.Notice($"{DigBiomes.Metres(run.NextPerkDepth - DigRunFactory.DivePerkEvery)}M  -  PICK A PERK", 196f, 1f);
            int[] options = { run.PerkOptionA, run.PerkOptionB, run.PerkOptionC };
            for (int i = 0; i < 3; i++)
            {
                var card = DigMenus.PerkCard(i);
                _ui.Plate(card);
                if (i == run.PerkIndex) _ui.Frame(card, DigUiPalette.Orange, 3);
                string key = DigPrompts.PerkKey(DigPrompts.Pad, i);
                if (key != null) _ui.Key(new Rectangle(card.Center.X - 14, card.Y + 12, 28, 28), key);
                string name = DigVariantRules.PerkName((DigPerk)options[i]).ToUpperInvariant();
                _ui.TextCentered(name, new Vector2(card.Center.X, card.Y + 70), DigUiPalette.Hazard, DigUiPainter.FitScale(name, card.Width - 20, 2));
                var lines = DigPixelFont.Wrap(DigVariantRules.PerkText((DigPerk)options[i]).ToUpperInvariant(), card.Width - 24, 2);
                for (int l = 0; l < lines.Count && l < 3; l++) _ui.TextCentered(lines[l], new Vector2(card.Center.X, card.Y + 102 + l * 20), DigUiPalette.Ink, 2);
                _ui.TextCentered($"+{DigVariantRules.PerkAirRefill:0}S AIR", new Vector2(card.Center.X, card.Y + 168), DigUiPalette.Amber, 2);
            }
            _ui.Prompts(DigPrompts.Perks(DigPrompts.Pad), new Vector2(640, 470), DigUiPalette.Ink, 2);
        }

        private void DrawPause(DigScreenComponent screen)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 160));
            var panel = new Rectangle(420, 250, 440, 280);
            _ui.HeaderPlate(panel, "SHIFT PAUSED");
            for (int i = 0; i < DigMenus.Pause.Length; i++) Row(DigMenus.PauseRow(i), DigMenus.Pause[i], screen.PauseIndex == i);
            _ui.TextCentered("ABANDONING LOSES WHAT YOU CARRY.", new Vector2(640, 494), DigUiPalette.Dim, 2);
        }

        private void DrawWin(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(10, 12, 12, 240));
            _ui.Hazard(new Rectangle(0, 0, 1280, 14));
            _ui.Hazard(new Rectangle(0, 706, 1280, 14));
            var sheet = new Rectangle(300, 90, 680, 340);
            _ui.Paper(sheet, 1f, 30);
            _ui.Font.Draw(_batch, "RELEASE ORDER", new Vector2(sheet.X + 52, sheet.Y + 10), DigUiPalette.Stamp, 3);
            _ui.Font.Draw(_batch, "SENTENCE SERVED", new Vector2(sheet.X + 52, sheet.Y + 64), DigUiPalette.PaperInk, 4);
            _ui.Font.Draw(_batch, $"DEBT OF {meta.DebtTotal} GOLD PAID IN {meta.Runs} SHIFTS.", new Vector2(sheet.X + 52, sheet.Y + 130), DigUiPalette.PaperInk, 2);
            int next = (int)(MathF.Round(meta.DebtTotal * DigMetaState.NextSentenceDebtFactor / 50f) * 50f);
            var lines = DigPixelFont.Wrap($"THE WARDEN OFFERS A HARDER SENTENCE: {next} GOLD, TOUGHER THINGS BELOW. UPGRADES CARRY OVER.", sheet.Width - 80, 2);
            for (int i = 0; i < lines.Count; i++) _ui.Font.Draw(_batch, lines[i], new Vector2(sheet.X + 52, sheet.Y + 170 + i * 22), new Color(100, 86, 74), 2);
            _ui.Stamp("RELEASED", new Vector2(sheet.Right - 170, sheet.Bottom - 60), 5, -0.18f, DigUiPalette.StampGreen * 0.85f);
            Menu(DigScreen.Win, DigMenus.Win, screen.MenuIndex);
        }

        // ---------- primitives ----------
        private void Menu(DigScreen screen, string[] rows, int selected)
        {
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(screen, i), rows[i], selected == i);
        }

        private void Row(Rectangle r, string label, bool selected, float alpha = 1f) => _ui.MenuRow(r, label, selected, alpha);

        private static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
