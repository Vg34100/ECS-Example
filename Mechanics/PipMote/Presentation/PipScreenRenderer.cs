using ECS_Base.Mechanics.GameShell.Presentation;
using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>
    /// Everything in screen space: the level HUD (hearts, coat, seeds, sunstones, time), popups, Mote's aim pips, sign
    /// text, the tutorial panel, dialogue, the level intro card, menus (pause, settings, controls, shop, confirm),
    /// results, and the title / world map / ending screens. Key labels follow the last used device.
    /// </summary>
    public sealed class PipScreenRenderer : IDisposable
    {
        private readonly PipContext _ctx;
        private readonly SpriteBatch _batch;
        private readonly PipDraw _d;
        private readonly Func<PipMapSystem> _map;

        public PipScreenRenderer(PipContext ctx, GraphicsDevice device, SpriteFont font, Func<PipMapSystem> map)
        {
            _ctx = ctx;
            _batch = new SpriteBatch(device);
            _d = new PipDraw(_batch, device, font);
            _map = map;
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            _batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: RenderResolution.Matrix);
            switch (_ctx.Screen)
            {
                case PipScreen.Title: DrawTitle(); break;
                case PipScreen.Map: DrawMap(); break;
                case PipScreen.Level: DrawLevelHud(world); break;
                case PipScreen.Ending: DrawEnding(); break;
            }
            DrawOverlay();
            if (_ctx.DialogueOpen) DrawDialogue();
            if (_ctx.ToastTime > 0f && !string.IsNullOrEmpty(_ctx.Toast))
            {
                var size = _d.Measure(_ctx.Toast, 1.4f);
                int toastY = _ctx.Overlay == PipOverlay.None ? 96 : 620;
                var r = new Rectangle((int)(640 - size.X / 2 - 20), toastY, (int)size.X + 40, 44);
                _d.Panel(r, PipPalette.PanelFill, PipPalette.Accent);
                _d.TextCentered(_ctx.Toast, r.Center.ToVector2(), PipPalette.TextMain, 1.4f);
            }
            _batch.End();
        }

        // ------------------------------------------------------------------ key labels

        private string Key(string action) => _ctx.Input.Label(action);
        private string MoveKeys => InputDeviceTracker.IsGamepad ? "the stick" : $"{Key(PipControls.Left)} / {Key(PipControls.Right)}";

        public string Expand(string text) => (text ?? "")
            .Replace("{JUMP}", Key(PipControls.Jump))
            .Replace("{THROW}", Key(PipControls.Throw))
            .Replace("{DIVE}", Key(PipControls.Dive))
            .Replace("{DOWN}", InputDeviceTracker.IsGamepad ? "down" : Key(PipControls.Down))
            .Replace("{MOVE}", MoveKeys);

        private string ConfirmKey => InputDeviceTracker.IsGamepad ? "A" : "ENTER";
        private string BackKey => InputDeviceTracker.IsGamepad ? "B" : "ESC";

        private void Hints(params string[] pairs)
        {
            // pairs: key, label, key, label...
            float x = 640f, total = 0f;
            var parts = new List<(string key, string label, float w)>();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                float w = _d.Measure(pairs[i], 1f).X + 16 + _d.Measure(pairs[i + 1], 1f).X + 28;
                parts.Add((pairs[i], pairs[i + 1], w));
                total += w;
            }
            x -= total / 2f;
            foreach (var (key, label, w) in parts)
            {
                var ks = _d.Measure(key, 1f);
                _d.Panel(new Rectangle((int)x, 680, (int)ks.X + 12, 26), new Color(250, 244, 230), new Color(120, 110, 100));
                _d.Text(key, new Vector2(x + 6, 683), PipPalette.Ink, 1f, false);
                _d.Text(label, new Vector2(x + ks.X + 18, 683), PipPalette.TextMain, 1f);
                x += w;
            }
        }

        // ------------------------------------------------------------------ level HUD

        private void DrawLevelHud(World world)
        {
            var level = _ctx.Level;
            if (level == null) return;

            // Popups (world text) and the aim pips
            foreach (var e in world.Query<PipPopupComponent>())
            {
                var p = world.GetComponent<PipPopupComponent>(e);
                var s = CameraSystem.WorldToScreen(world, p.Position);
                _d.TextCentered(p.Text, s, p.Color * Math.Min(1f, p.Life * 2f), 1.1f);
            }
            if (PipWorld.TryMote(world, out _, out var mote) && mote.State == CompanionState.Aiming && PipWorld.TryHero(world, out _, out var hb))
            {
                for (int k = 1; k <= 6; k++)
                {
                    var wp = hb.Center + mote.AimDirection * (k * PipTuning.MoteRange / 6f);
                    var sp = CameraSystem.WorldToScreen(world, wp);
                    float size = k == 6 ? 10 : 6;
                    _d.Rect(sp.X - size / 2, sp.Y - size / 2, size, size, PipPalette.Mote * (k == 6 ? 1f : 0.75f));
                }
            }

            // Hearts + coat
            if (PipWorld.TryHero(world, out var hero, out var body))
            {
                var stats = world.GetComponent<StatsComponent>(hero);
                var h = world.GetComponent<PipHeroComponent>(hero);
                _d.Panel(new Rectangle(16, 14, 46 + (int)stats.MaxHealth * 38 + (h.Coat ? 40 : 0), 50), new Color(30, 24, 36, 180), new Color(0, 0, 0, 0));
                for (int i = 0; i < (int)stats.MaxHealth; i++)
                {
                    var at = new Vector2(28 + i * 38, 24);
                    DrawHeart(at, 2.5f, new Color(60, 40, 50));
                    if (i < (int)Math.Ceiling(stats.Health)) DrawHeart(at, 2.5f, PipPalette.Heart);
                }
                if (h.Coat)
                {
                    float cx = 28 + stats.MaxHealth * 38;
                    _d.Rect(cx, 28, 26, 20, PipPalette.Coat);
                    for (int k = 0; k < 3; k++) _d.Triangle(cx + k * 9, 20, 8, 8, Color.Lerp(PipPalette.Coat, Color.White, 0.4f));
                }
            }

            // Seeds
            _d.Panel(new Rectangle(16, 70, 150, 38), new Color(30, 24, 36, 180), new Color(0, 0, 0, 0));
            _d.Rect(30, 80, 10, 16, PipPalette.Seed);
            _d.Rect(27, 85, 16, 7, PipPalette.Seed);
            _d.Text((_ctx.Save.Seeds + level.Seeds).ToString(), new Vector2(54, 76), PipPalette.TextMain, 1.4f);

            // Sunstones + time (top right)
            _d.Panel(new Rectangle(1080, 14, 184, 50), new Color(30, 24, 36, 180), new Color(0, 0, 0, 0));
            for (int i = 0; i < 3; i++)
            {
                var c = new Vector2(1112 + i * 50, 39);
                bool now = (level.SunstonesThisRun & (1 << i)) != 0;
                bool before = (level.SunstonesBefore & (1 << i)) != 0;
                var col = now ? PipPalette.Sunstone : before ? new Color(200, 170, 110) : new Color(70, 60, 70);
                _batch.Draw(_d.Pixel, c, null, col, MathF.PI / 4f, new Vector2(0.5f), 24f, SpriteEffects.None, 0f);
                if (now) _batch.Draw(_d.Pixel, c, null, new Color(255, 245, 200), MathF.PI / 4f, new Vector2(0.5f), 10f, SpriteEffects.None, 0f);
            }
            _d.TextCentered(FormatTime(level.Time), new Vector2(1172, 84), PipPalette.TextDim, 1.1f);

            // Level name (top center, small)
            _d.TextCentered($"{level.Def.Id}  {level.Def.Name}", new Vector2(640, 28), new Color(255, 255, 255, 200), 1.1f);

            // Boss bar
            if (PipBoss.TryBoss(world, out var be, out var boss) && boss.Started)
            {
                var en = world.GetComponent<PipEnemyComponent>(be);
                var r = new Rectangle(390, 640, 500, 22);
                _d.Panel(new Rectangle(r.X - 4, r.Y - 30, r.Width + 8, r.Height + 36), new Color(30, 24, 36, 200), new Color(0, 0, 0, 0));
                _d.Text(PipStory.Thornback, new Vector2(r.X + 4, r.Y - 26), PipPalette.TextMain, 1f);
                for (int i = 0; i < PipTuning.BossHealth; i++)
                {
                    float segW = (r.Width - (PipTuning.BossHealth - 1) * 6) / (float)PipTuning.BossHealth;
                    var seg = new Rectangle((int)(r.X + i * (segW + 6)), r.Y, (int)segW, r.Height);
                    _d.Rect(seg, i < en.Health ? new Color(230, 110, 70) : new Color(70, 50, 50));
                }
            }

            // Sign / NPC prompt
            if (PipWorld.TryHero(world, out _, out var hb2) && _ctx.Overlay == PipOverlay.None && !_ctx.DialogueOpen)
            {
                foreach (var e in world.Query<PipSignComponent>())
                {
                    var s = world.GetComponent<PipSignComponent>(e);
                    var center = new Vector2(s.Tile.X * 16 + 8, s.Tile.Y * 16 + 8);
                    if (Math.Abs(center.X - hb2.Center.X) > 40 || Math.Abs(center.Y - hb2.Center.Y) > 40) continue;
                    DrawTextBox(Expand(s.Text), null);
                    break;
                }
                foreach (var e in world.Query<PipNpcComponent>())
                {
                    var n = world.GetComponent<PipNpcComponent>(e);
                    var center = new Vector2(n.Tile.X * 16 + 8, n.Tile.Y * 16 + 8);
                    if (Vector2.Distance(center, hb2.Center) > 28) continue;
                    var sp = CameraSystem.WorldToScreen(world, center - new Vector2(0, 22));
                    _d.TextCentered($"{(InputDeviceTracker.IsGamepad ? "UP" : Key(PipControls.Up))}: TALK", sp, PipPalette.TextMain, 1f);
                }
            }

            DrawTutorial(world);

            // Intro card
            if (level.Phase == PipLevelPhase.Intro)
            {
                float a = Math.Clamp((PipFlowSystem.IntroCard - level.PhaseTime) * 2f, 0f, 1f);
                _d.Rect(0, 250, 1280, 200, new Color(20, 16, 26) * (0.8f * a));
                _d.TextCentered($"LEVEL {level.Def.Id}", new Vector2(640, 290), PipPalette.Accent * a, 1.4f);
                _d.TextCentered(level.Def.Name, new Vector2(640, 345), PipPalette.TextMain * a, 3.2f);
                _d.TextCentered(level.Def.Gimmick, new Vector2(640, 408), PipPalette.TextDim * a, 1.3f);
            }
            if (level.Phase == PipLevelPhase.Clearing && level.PhaseTime > 0f)
                _d.TextCentered(level.Def.Boss ? "THORNBACK IS BEATEN" : "LEVEL CLEAR", new Vector2(640, 300), PipPalette.Accent, 3.2f);
            if (PipWorld.TryHero(world, out var h3, out _) && world.GetComponent<PipHeroComponent>(h3).Dead)
                _d.TextCentered("BACK TO THE FLAG", new Vector2(640, 320), PipPalette.TextMain, 2f);

            if (_ctx.Overlay == PipOverlay.Results) DrawResults();
        }

        private void DrawHeart(Vector2 at, float s, Color c)
        {
            _d.Rect(at.X + 1 * s, at.Y, 4 * s, 3 * s, c);
            _d.Rect(at.X + 7 * s, at.Y, 4 * s, 3 * s, c);
            _d.Rect(at.X, at.Y + 1 * s, 12 * s, 4 * s, c);
            _d.Rect(at.X + 1 * s, at.Y + 5 * s, 10 * s, 2 * s, c);
            _d.Rect(at.X + 3 * s, at.Y + 7 * s, 6 * s, 2 * s, c);
            _d.Rect(at.X + 5 * s, at.Y + 9 * s, 2 * s, 1 * s, c);
        }

        public static string FormatTime(float seconds)
        {
            int s = (int)seconds;
            return $"{s / 60}:{s % 60:00}";
        }

        private void DrawTextBox(string text, string speaker)
        {
            var lines = _d.Wrap(text, 860, 1.3f);
            int h = 36 + lines.Count * 30 + (speaker != null ? 30 : 0);
            var r = new Rectangle(190, 690 - h - 20, 900, h);
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            float y = r.Y + 16;
            if (speaker != null) { _d.Text(speaker, new Vector2(r.X + 20, y), PipPalette.Accent, 1.2f); y += 30; }
            foreach (var line in lines) { _d.Text(line, new Vector2(r.X + 20, y), PipPalette.TextMain, 1.3f); y += 30; }
        }

        private void DrawTutorial(World world)
        {
            foreach (var e in world.Query<TutorialSequenceComponent>())
            {
                if (!world.TryGetComponent<UITutorialPromptComponent>(e, out var prompt) || !prompt.Visible) continue;
                var seq = world.GetComponent<TutorialSequenceComponent>(e);
                var r = new Rectangle(440, 60, 400, 84);
                _d.Panel(r, new Color(30, 24, 36, 220), seq.StepDone ? new Color(140, 230, 120) : PipPalette.Accent);
                _d.Text(prompt.Title, new Vector2(r.X + 16, r.Y + 10), seq.StepDone ? new Color(140, 230, 120) : PipPalette.Accent, 1.2f);
                _d.Text(Expand(prompt.Body), new Vector2(r.X + 16, r.Y + 44), PipPalette.TextMain, 1.1f);
                // progress pips
                for (int i = 0; i < 5; i++)
                {
                    bool done = seq.StepIndex > i || (seq.StepIndex == i && seq.StepDone);
                    _d.Rect(r.Right - 16 - (5 - i) * 14, r.Y + 14, 10, 10, done ? new Color(140, 230, 120) : new Color(80, 70, 90));
                }
            }
        }

        private void DrawDialogue()
        {
            var line = _ctx.Dialogue[_ctx.DialogueIndex];
            int chars = Math.Min(line.Text.Length, (int)_ctx.DialogueChars);
            var lines = _d.Wrap(line.Text, 860, 1.3f);
            // Wrap the full text (stable layout), then reveal characters.
            int h = 36 + lines.Count * 30 + 30;
            var r = new Rectangle(190, 690 - h - 20, 900, h);
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.Text(line.Speaker, new Vector2(r.X + 20, r.Y + 14), SpeakerColor(line.Speaker), 1.2f);
            float y = r.Y + 46;
            int left = chars;
            foreach (var l in lines)
            {
                var shown = l.Substring(0, Math.Min(l.Length, Math.Max(0, left)));
                _d.Text(shown, new Vector2(r.X + 20, y), PipPalette.TextMain, 1.3f);
                left -= l.Length + 1;
                y += 30;
            }
            if (chars >= line.Text.Length && (int)(_ctx.Clock * 3) % 2 == 0)
                _d.Triangle(r.Right - 30, r.Bottom - 22, 12, 8, PipPalette.Accent, down: true);
        }

        private static Color SpeakerColor(string speaker) => speaker switch
        {
            PipStory.Wren => new Color(140, 200, 255),
            PipStory.Burr => new Color(240, 190, 110),
            PipStory.Thornback => new Color(240, 120, 90),
            _ => PipPalette.Accent,
        };

        // ------------------------------------------------------------------ menus

        private void DrawOverlay()
        {
            var ov = _ctx.Overlay;
            if (ov == PipOverlay.None || ov == PipOverlay.Results || ov == PipOverlay.Credits) return;
            if (ov is PipOverlay.Pause or PipOverlay.Settings or PipOverlay.Confirm) { DrawSkinnedOverlay(ov); return; }
            _d.Rect(0, 0, 1280, 720, new Color(10, 8, 16) * 0.55f);
            string title = ov switch
            {
                PipOverlay.Pause => "PAUSED",
                PipOverlay.Settings => "SETTINGS",
                PipOverlay.Controls => _ctx.Rebinding ? "PRESS A KEY" : "CONTROLS",
                PipOverlay.Shop => "BURR'S BADGES",
                PipOverlay.Confirm => "START A NEW GAME?",
                _ => "",
            };
            var items = PipMenus.For(_ctx, ov);
            bool wide = ov == PipOverlay.Shop || ov == PipOverlay.Controls;
            int w = wide ? 760 : 520;
            int rowH = 46;
            int extra = ov == PipOverlay.Shop ? 100 : ov == PipOverlay.Confirm ? 50 : 0;
            int h = 110 + items.Count * rowH + extra;
            var r = new Rectangle(640 - w / 2, 360 - h / 2, w, h);
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.TextCentered(title, new Vector2(640, r.Y + 40), PipPalette.Accent, 2f);
            float y = r.Y + 84;
            if (ov == PipOverlay.Shop)
            {
                int used = PipBadges.PointsUsed(_ctx.Save.BadgesEquipped);
                _d.Text($"SEEDS {_ctx.Save.Seeds}", new Vector2(r.X + 30, y), PipPalette.Seed, 1.2f);
                _d.Text($"BADGE POINTS {used}/{PipBadges.MaxPoints}", new Vector2(r.Right - 30 - _d.Measure($"BADGE POINTS {used}/{PipBadges.MaxPoints}", 1.2f).X, y), PipPalette.TextMain, 1.2f);
                y += 40;
            }
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                bool sel = i == _ctx.SubIndex;
                var row = new Rectangle(r.X + 20, (int)y, r.Width - 40, rowH - 6);
                if (sel) _d.Panel(row, new Color(250, 230, 170, 60), PipPalette.Accent);
                var col = sel ? PipPalette.TextMain : PipPalette.TextDim;
                if (ov == PipOverlay.Shop && i < PipBadges.All.Length)
                {
                    var badge = PipBadges.All[i];
                    bool worn = ModifierFlags.Has(_ctx.Save.BadgesEquipped, badge.Index);
                    _d.Rect(row.X + 12, row.Y + 7, 22, 22, worn ? PipPalette.Accent : new Color(120, 110, 130));
                    _d.Outline(row.X + 12, row.Y + 7, 22, 22, PipPalette.Ink, 2);
                    for (int p = 0; p < badge.Points; p++) _d.Rect(row.X + 12 + p * 9, row.Y + 33, 5, 4, PipPalette.Accent);
                    _d.Text(item.Label, new Vector2(row.X + 44, row.Y + 4), col, 1.3f);
                }
                else _d.Text(item.Label, new Vector2(row.X + 16, row.Y + 7), col, 1.3f);
                if (!string.IsNullOrEmpty(item.Value))
                {
                    string v = item.Adjust != null && sel ? $"<  {item.Value}  >" : item.Value;
                    if (_ctx.Rebinding && sel && ov == PipOverlay.Controls) v = "...";
                    var vs = _d.Measure(v, 1.3f);
                    _d.Text(v, new Vector2(row.Right - 16 - vs.X, row.Y + 7), sel ? PipPalette.Accent : PipPalette.TextDim, 1.3f);
                }
                y += rowH;
            }
            var detail = _ctx.SubIndex >= 0 && _ctx.SubIndex < items.Count ? items[_ctx.SubIndex].Detail : null;
            if (!string.IsNullOrEmpty(detail)) _d.TextCentered(detail, new Vector2(640, r.Bottom - 34), PipPalette.TextMain, 1.1f);
            if (ov == PipOverlay.Controls)
                _d.TextCentered(InputDeviceTracker.IsGamepad ? "Gamepad: stick move, A jump, X / B throw, START pause." : "Select a row and press a new key.", new Vector2(640, r.Bottom - 26), PipPalette.TextDim, 1f);
            Hints(ConfirmKey, "SELECT", BackKey, "BACK");
        }

        private float _menuTime;

        /// <summary>Pause / settings / confirm through the shared shell renderer with PIP's storybook skin.</summary>
        private void DrawSkinnedOverlay(PipOverlay ov)
        {
            _menuTime += 1f / 60f;
            string title = ov switch { PipOverlay.Pause => "PAUSED", PipOverlay.Settings => "SETTINGS", _ => "START A NEW GAME?" };
            var items = PipMenus.For(_ctx, ov);
            var view = new ShellMenuView(title) { Selected = _ctx.SubIndex, CenteredRows = ov != PipOverlay.Settings, Width = ov == PipOverlay.Confirm ? 600 : 560 };
            foreach (var item in items)
            {
                string v = item.Value ?? string.Empty;
                ShellViewRow row;
                if (v == "ON" || v == "OFF") row = ShellViewRow.Toggle(item.Label, v == "ON");
                else if (item.Adjust != null && v.EndsWith("%") && int.TryParse(v.TrimEnd('%'), out int pct)) row = ShellViewRow.Slider(item.Label, pct / 100f);
                else if (item.Adjust != null) row = ShellViewRow.Choice(item.Label, v);
                else row = ShellViewRow.Button(item.Label, v);
                row.Enabled = item.Enabled;
                view.Add(row);
            }
            view.Detail = _ctx.SubIndex >= 0 && _ctx.SubIndex < items.Count ? items[_ctx.SubIndex].Detail : null;
            ShellMenuRenderer.Draw(_batch, _d.Font, PipShellSkin.Skin, view, _menuTime);
            Hints(ConfirmKey, "SELECT", BackKey, "BACK");
        }

        private void DrawResults()
        {
            var level = _ctx.Level;
            _d.Rect(0, 0, 1280, 720, new Color(10, 8, 16) * 0.6f);
            var r = new Rectangle(380, 150, 520, 400);
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.TextCentered(level.Def.Boss ? "CHAPTER CLEAR" : "LEVEL CLEAR", new Vector2(640, r.Y + 46), PipPalette.Accent, 2.2f);
            _d.TextCentered(level.Def.Name, new Vector2(640, r.Y + 96), PipPalette.TextMain, 1.4f);
            var rec = _ctx.Save.Record(level.Def.Id);
            float y = r.Y + 150;
            void Row(string label, string value, Color c)
            {
                _d.Text(label, new Vector2(r.X + 60, y), PipPalette.TextDim, 1.3f);
                var vs = _d.Measure(value, 1.3f);
                _d.Text(value, new Vector2(r.Right - 60 - vs.X, y), c, 1.3f);
                y += 44;
            }
            Row("TIME", FormatTime(level.Time) + (level.Time <= level.Def.Par ? "  PAR" : ""), PipPalette.TextMain);
            Row("BEST", FormatTime(rec.BestTime), PipPalette.TextMain);
            Row("SEEDS", $"+{level.Seeds}", PipPalette.Seed);
            Row("FAINTS", level.Deaths.ToString(), PipPalette.TextMain);
            _d.Text("SUNSTONES", new Vector2(r.X + 60, y + 6), PipPalette.TextDim, 1.3f);
            for (int i = 0; i < 3; i++)
            {
                bool have = (rec.Sunstones & (1 << i)) != 0;
                bool isNew = (level.SunstonesThisRun & (1 << i)) != 0 && (level.SunstonesBefore & (1 << i)) == 0;
                var c = new Vector2(r.Right - 160 + i * 44, y + 18);
                _batch.Draw(_d.Pixel, c, null, have ? PipPalette.Sunstone : new Color(70, 60, 70), MathF.PI / 4f, new Vector2(0.5f), 22f, SpriteEffects.None, 0f);
                if (isNew) _d.TextCentered("NEW", c + new Vector2(0, 28), PipPalette.Accent, 0.8f);
            }
            if (_ctx.ScreenTime > 0.6f) Hints(ConfirmKey, "CONTINUE");
        }

        // ------------------------------------------------------------------ screens

        private void DrawTitle()
        {
            var pal = PipPalette.For(PipTheme.Meadow);
            for (int i = 0; i < 12; i++) _d.Rect(0, i * 60, 1280, 61, Color.Lerp(pal.SkyTop, pal.SkyBottom, i / 11f));
            float t = _ctx.Clock;
            for (int k = 0; k < 8; k++)
            {
                float x = (k * 190 + t * 12) % 1500 - 120;
                _d.Rect(x, 120 + (k % 3) * 40, 120, 18, new Color(255, 255, 255, 200));
                _d.Rect(x + 20, 108 + (k % 3) * 40, 60, 14, new Color(255, 255, 255, 200));
            }
            for (int x = 0; x < 1280; x += 160) _d.Rect(x, 520 - 60 * MathF.Abs(MathF.Sin(x * 0.013f)), 161, 300, pal.Far);
            _d.Rect(0, 600, 1280, 120, pal.Dirt);
            _d.Rect(0, 600, 1280, 14, pal.Grass);
            // Pip + Mote on the hill, right of the menu
            float bob = MathF.Sin(t * 2f) * 3f;
            float px = 900f;
            _d.Rect(px, 548, 48, 52, PipPalette.Hero);
            _d.Rect(px + 4, 536, 14, 14, PipPalette.HeroEar);
            _d.Rect(px + 30, 536, 14, 14, PipPalette.HeroEar);
            _d.Rect(px + 30, 560, 7, 10, PipPalette.Ink);
            _d.Rect(px + 22, 576, 22, 20, PipPalette.HeroBelly);
            _d.Rect(px - 20, 586, 20, 4, PipPalette.HeroEar);
            _d.Dot(new Vector2(px + 90, 520 + bob), 40f, PipPalette.MoteGlow * 0.5f);
            _batch.Draw(_d.Pixel, new Vector2(px + 90, 520 + bob), null, PipPalette.Mote, MathF.PI / 4f, new Vector2(0.5f), 18f, SpriteEffects.None, 0f);

            _d.TextCentered("PIP & MOTE", new Vector2(640, 200), PipPalette.TextMain, 5f);
            _d.TextCentered("CHAPTER 1: MOSSY VALE", new Vector2(640, 270), new Color(60, 70, 90), 1.4f, false);

            var items = PipMenus.Title(_ctx);
            if (_ctx.Overlay == PipOverlay.None)
            {
                var r = new Rectangle(500, 330, 280, 40 + items.Count * 46);
                _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
                for (int i = 0; i < items.Count; i++)
                {
                    bool sel = i == _ctx.MenuIndex;
                    var row = new Rectangle(r.X + 16, r.Y + 20 + i * 46, r.Width - 32, 40);
                    if (sel) _d.Panel(row, new Color(250, 230, 170, 60), PipPalette.Accent);
                    _d.TextCentered(items[i].Label, row.Center.ToVector2(), sel ? PipPalette.TextMain : PipPalette.TextDim, 1.4f);
                }
                Hints(ConfirmKey, "SELECT");
            }
            if (ECS_Base.Mechanics.SaveLoad.SafeSaveFile.Notices.Count > 0)
                _d.TextCentered("Your save file was damaged; the backup was loaded.", new Vector2(640, 650), new Color(255, 200, 160), 1f);
        }

        private void DrawMap()
        {
            var map = _map?.Invoke();
            var pal = PipPalette.For(PipTheme.Meadow);
            _d.Rect(0, 0, 1280, 720, new Color(120, 180, 110));
            float t = _ctx.Clock;
            // water + regions
            _d.Rect(0, 600, 1280, 120, new Color(90, 150, 210));
            for (int k = 0; k < 10; k++) _d.Rect((k * 150 + t * 20) % 1300 - 20, 640 + (k % 3) * 20, 40, 3, new Color(200, 230, 250));
            _d.Rect(820, 120, 460, 300, new Color(150, 120, 90)); // ridge / hollow
            _d.Rect(980, 400, 300, 200, new Color(80, 60, 70));   // cave + den
            _d.Rect(380, 230, 300, 120, new Color(200, 225, 250)); // clouds
            if (map == null) return;
            var g = map.Graph;
            foreach (var (a, b) in g.Paths)
            {
                bool open = g.IsOpen(a, map.IsCleared) && g.IsOpen(b, map.IsCleared);
                // A secret level and its paths stay hidden until its secret exit is found.
                if (!open && (PipMapData.IsSecretLevel(g.Nodes[a].Id) || PipMapData.IsSecretLevel(g.Nodes[b].Id))) continue;
                bool secretPath = PipMapData.IsSecretLevel(g.Nodes[a].Id) || PipMapData.IsSecretLevel(g.Nodes[b].Id);
                var pa = g.Nodes[a].Position; var pb = g.Nodes[b].Position;
                int dots = (int)(Vector2.Distance(pa, pb) / 18f);
                for (int i = 1; i < dots; i++)
                {
                    var p = Vector2.Lerp(pa, pb, i / (float)dots);
                    _d.Rect(p.X - 4, p.Y - 4, 8, 8, !open ? new Color(90, 110, 80) : secretPath ? new Color(200, 150, 240) : new Color(250, 240, 200));
                }
            }
            for (int i = 0; i < g.Nodes.Count; i++)
            {
                var n = g.Nodes[i];
                bool open = g.IsOpen(i, map.IsCleared);
                bool cleared = _ctx.Save.IsCleared(n.Id);
                var p = n.Position;
                if (n.Id == PipMapData.Home)
                {
                    _d.Rect(p.X - 22, p.Y - 14, 44, 30, new Color(200, 160, 110));
                    _d.Triangle(p.X - 28, p.Y - 38, 56, 24, new Color(170, 70, 60));
                    _d.Rect(p.X - 6, p.Y, 12, 16, new Color(90, 60, 40));
                }
                else if (n.Id == PipMapData.Shop)
                {
                    _d.Rect(p.X - 22, p.Y - 16, 44, 32, open ? new Color(230, 190, 90) : new Color(110, 110, 100));
                    _d.Rect(p.X - 26, p.Y - 22, 52, 8, new Color(200, 80, 80));
                }
                else if (PipMapData.IsSecretLevel(n.Id) && !open)
                {
                    continue;
                }
                else
                {
                    bool secret = PipMapData.IsSecretLevel(n.Id);
                    var c = !open ? new Color(90, 100, 90) : cleared ? new Color(250, 210, 90) : secret ? new Color(180, 120, 230) : new Color(240, 100, 90);
                    var def = PipLevels.Get(n.Id);
                    bool boss = def != null && def.Boss;
                    int half = boss ? 24 : 18;
                    _d.Rect(p.X - half, p.Y - half, half * 2, half * 2, PipPalette.Ink);
                    _d.Rect(p.X - half + 3, p.Y - half + 3, half * 2 - 6, half * 2 - 6, c);
                    if (secret)
                    {
                        // star cross
                        _d.Rect(p.X - 2, p.Y - 10, 4, 20, PipPalette.Ink);
                        _d.Rect(p.X - 10, p.Y - 2, 20, 4, PipPalette.Ink);
                    }
                    if (boss)
                    {
                        // spiked shell
                        _d.Rect(p.X - 14, p.Y - 2, 28, 12, PipPalette.Ink);
                        for (int k = 0; k < 4; k++) _d.Triangle(p.X - 14 + k * 7, p.Y - 10, 7, 8, PipPalette.Ink);
                    }
                    // Levels with a secret exit show a purple pip once it is found (and a hollow one before).
                    foreach (var (sec, from) in PipMapData.SecretExits)
                        if (from == n.Id && open)
                        {
                            bool found = _ctx.Save.Levels.TryGetValue(n.Id, out var srec) && srec.SecretExit;
                            _d.Rect(p.X + 14, p.Y - 26, 12, 12, PipPalette.Ink);
                            _d.Rect(p.X + 16, p.Y - 24, 8, 8, found ? new Color(200, 150, 240) : new Color(60, 50, 70));
                        }
                    if (open && !boss)
                    {
                        int stones = def != null ? PipPickupSystem.CountBits(_ctx.Save.Levels.TryGetValue(n.Id, out var rr) ? rr.Sunstones : 0) : 0;
                        for (int s = 0; s < 3; s++) _d.Rect(p.X - 16 + s * 12, p.Y + 22, 8, 8, s < stones ? PipPalette.Sunstone : new Color(60, 70, 60));
                    }
                }
            }
            // Pip on the map
            var cp = map.Cursor.Position;
            float hop = map.Cursor.Moving ? MathF.Abs(MathF.Sin(t * 14f)) * 6f : MathF.Abs(MathF.Sin(t * 3f)) * 2f;
            _d.Rect(cp.X - 10, cp.Y - 34 - hop, 20, 22, PipPalette.Hero);
            _d.Rect(cp.X - 9, cp.Y - 40 - hop, 6, 6, PipPalette.HeroEar);
            _d.Rect(cp.X + 3, cp.Y - 40 - hop, 6, 6, PipPalette.HeroEar);
            _d.Rect(cp.X + 3, cp.Y - 29 - hop, 3, 4, PipPalette.Ink);
            _d.Dot(new Vector2(cp.X - 18, cp.Y - 44 + MathF.Sin(t * 4f) * 3f), 12f, PipPalette.MoteGlow * 0.5f);
            _batch.Draw(_d.Pixel, new Vector2(cp.X - 18, cp.Y - 44 + MathF.Sin(t * 4f) * 3f), null, PipPalette.Mote, MathF.PI / 4f, new Vector2(0.5f), 7f, SpriteEffects.None, 0f);

            // Info panel
            var id = map.CurrentId;
            var lvl = PipLevels.Get(id);
            var r = new Rectangle(30, 24, 460, 130);
            string best = "";
            if (lvl != null)
            {
                var rec = _ctx.Save.Levels.TryGetValue(id, out var rr) ? rr : null;
                best = rec != null && rec.Cleared ? (lvl.Boss ? $"BEST {FormatTime(rec.BestTime)}" : $"BEST {FormatTime(rec.BestTime)}   SUNSTONES {PipPickupSystem.CountBits(rec.Sunstones)}/3") : "NOT CLEARED YET";
                foreach (var (sec, from) in PipMapData.SecretExits)
                    if (from == id && rec != null && rec.Cleared) best += rec.SecretExit ? "   SECRET EXIT FOUND" : "   SECRET EXIT ?";
                // The panel grows to fit the longest line (round 2's fixed width let long descriptions spill out).
                float widest = Math.Max(_d.Measure(lvl.Gimmick, 1.05f).X, Math.Max(_d.Measure(best, 1.05f).X, _d.Measure($"{lvl.Id}  {lvl.Name}", 1.5f).X));
                r.Width = Math.Max(r.Width, (int)MathF.Ceiling(widest) + 40);
            }
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.Text("MOSSY VALE", new Vector2(r.X + 20, r.Y + 12), PipPalette.TextDim, 1f);
            if (lvl != null)
            {
                _d.Text($"{lvl.Id}  {lvl.Name}", new Vector2(r.X + 20, r.Y + 36), PipPalette.Accent, 1.5f);
                _d.Text(lvl.Gimmick, new Vector2(r.X + 20, r.Y + 72), PipPalette.TextMain, 1.05f);
                _d.Text(best, new Vector2(r.X + 20, r.Y + 98), PipPalette.TextDim, 1.05f);
            }
            else if (id == PipMapData.Shop)
            {
                _d.Text("BURR'S BADGES", new Vector2(r.X + 20, r.Y + 36), PipPalette.Accent, 1.5f);
                _d.Text("Badges that change your moves.", new Vector2(r.X + 20, r.Y + 72), PipPalette.TextMain, 1.05f);
            }
            else
            {
                _d.Text("ELDER WREN'S HOUSE", new Vector2(r.X + 20, r.Y + 36), PipPalette.Accent, 1.5f);
                _d.Text("Talk to Wren for a hint.", new Vector2(r.X + 20, r.Y + 72), PipPalette.TextMain, 1.05f);
            }
            // Totals
            var tr = new Rectangle(1040, 24, 210, 80);
            _d.Panel(tr, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.Text($"SEEDS {_ctx.Save.Seeds}", new Vector2(tr.X + 18, tr.Y + 12), PipPalette.Seed, 1.2f);
            _d.Text($"SUNSTONES {_ctx.Save.TotalSunstones()}/{PipLevels.TotalSunstones}", new Vector2(tr.X + 18, tr.Y + 44), PipPalette.Sunstone, 1.2f);
            if (_ctx.Overlay == PipOverlay.None && !_ctx.DialogueOpen) Hints(InputDeviceTracker.IsGamepad ? "STICK" : "ARROWS", "WALK", Key(PipControls.Jump), "GO", InputDeviceTracker.IsGamepad ? "START" : Key(PipControls.Pause), "MENU");
        }

        private void DrawEnding()
        {
            _d.Rect(0, 0, 1280, 720, new Color(24, 20, 36));
            float t = _ctx.ScreenTime;
            for (int k = 0; k < 40; k++)
            {
                float x = (k * 97.3f) % 1280, y = (k * 53.1f + t * 10f) % 720;
                _d.Rect(x, y, 2, 2, new Color(255, 230, 150) * (0.3f + 0.3f * MathF.Sin(t * 2f + k)));
            }
            float y0 = 160;
            _d.TextCentered("THE MEADOW WAKES UP", new Vector2(640, y0), PipPalette.Accent, 2.6f);
            _d.TextCentered($"Sunstones found: {_ctx.Save.TotalSunstones()} of {PipLevels.TotalSunstones}", new Vector2(640, y0 + 70), PipPalette.TextMain, 1.4f);
            float yy = y0 + 140;
            foreach (var line in PipStory.Credits)
            {
                _d.TextCentered(line, new Vector2(640, yy), PipPalette.TextDim, 1.3f);
                yy += 36;
            }
            if (t > 3f) Hints(ConfirmKey, "BACK TO THE MAP");
        }
    }
}
