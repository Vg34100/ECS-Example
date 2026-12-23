using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>Screen-space THORNVALE: HUD band, prompts, banners, dialogue, tutorial, boss bar, menus, map, ending.</summary>
    public sealed class TdHudRenderSystem : IDisposable
    {
        private const float W = 1280f, H = 720f, Band = TdTuning.HudWorldHeight * TdTuning.Zoom;
        private static readonly Color Ink = new Color(20, 18, 24), Paper = new Color(244, 236, 214), Gold = new Color(255, 214, 110),
            Dim = new Color(160, 150, 140), Focus = new Color(255, 196, 90), PanelC = new Color(28, 24, 34, 235);

        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private readonly TdPaint _p;
        private readonly SpriteFont _font;
        private readonly IReadOnlyList<TutorialStep> _tutorial;
        private float _clock;

        public TdHudRenderSystem(GraphicsDevice device, ContentManager content, IReadOnlyList<TutorialStep> tutorial)
        {
            _device = device;
            _batch = new SpriteBatch(device);
            _p = new TdPaint(_batch, WhitePixel.For(device));
            _font = content.Load<SpriteFont>("Default");
            _tutorial = tutorial;
        }

        public void Dispose() => _batch.Dispose();

        public void Draw(World world)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            _clock += 1f / 60f;
            _p.Pixel = WhitePixel.For(_device);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, null, null, null, RenderResolution.Matrix);
            var hero = TdQuery.Player(world);
            _heroTile = hero != null ? TdQuery.Center(world, hero) / TdTiles.Size - new Vector2(0.5f) : null;
            if (session.Screen == TdScreen.Title) DrawTitle(session);
            else
            {
                DrawFloatingText(world);
                DrawInteractPrompt(world, session);
                DrawBand(world, session);
                DrawBossBar(session);
                DrawAreaTitle(session);
                DrawTutorial(world, session);
                DrawBanner(session);
                DrawToast(session);
                DrawDialogue(session);
                DrawFade(session);
                switch (session.Screen)
                {
                    case TdScreen.Pause: DrawMenuPanel("PAUSED", TdMenus.PauseItems, session.MenuIndex, PauseFooter(session)); break;
                    case TdScreen.Settings: DrawSettings(session); break;
                    case TdScreen.Controls: DrawControls(session); break;
                    case TdScreen.Map: DrawMap(session); break;
                    case TdScreen.Dead: DrawDead(session); break;
                    case TdScreen.Ending: DrawEnding(session); break;
                }
            }
            _batch.End();
        }

        // ------------------------------------------------------------------ text helpers

        private Vector2 Measure(string text, float scale) => UIFonts.Measure(_font, text, scale);

        private void Text(string text, float x, float y, Color c, float scale = 1f, bool shadow = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (shadow) UIFonts.DrawString(_batch, _font, text, new Vector2(x + 2, y + 2), new Color(0, 0, 0, 160), scale);
            UIFonts.DrawString(_batch, _font, text, new Vector2(x, y), c, scale);
        }

        private void TextCentered(string text, float cx, float y, Color c, float scale = 1f)
        {
            var size = Measure(text, scale);
            Text(text, MathF.Round(cx - size.X / 2f), y, c, scale);
        }

        private void Panel(float x, float y, float w, float h, Color? border = null)
        {
            _p.Rect(x, y, w, h, PanelC);
            _p.Outline(x, y, w, h, border ?? new Color(120, 100, 80), 3f);
        }

        /// <summary>Word wrap to a pixel width.</summary>
        private List<string> Wrap(string text, float width, float scale)
        {
            var lines = new List<string>();
            foreach (var paragraph in (text ?? "").Split('\n'))
            {
                string line = "";
                foreach (var word in paragraph.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (Measure(next, scale).X > width && line.Length > 0) { lines.Add(line); line = word; }
                    else line = next;
                }
                lines.Add(line);
            }
            return lines;
        }

        // ------------------------------------------------------------------ HUD band

        private void DrawBand(World world, TdSession session)
        {
            var save = session.Save;
            _p.Rect(0, 0, W, Band, new Color(22, 20, 28));
            _p.Rect(0, Band - 3, W, 3, new Color(90, 76, 60));

            // Hearts: 2 rows of up to 10
            for (int i = 0; i < save.Hearts; i++)
            {
                int row = i / 10, col = i % 10;
                float fill = Math.Clamp((save.Health - i * 2) / 2f, 0f, 1f);
                _p.Heart(new Vector2(20 + col * 30, 12 + row * 30), 3.5f, new Color(240, 60, 80), new Color(70, 40, 50), fill);
            }
            if (save.HeartPieces > 0)
            {
                Text($"+{save.HeartPieces}/4", 20 + Math.Min(save.Hearts, 10) * 30 + 4, 14, new Color(240, 150, 160), 0.9f);
            }

            // Glints, seeds, keys
            float x = 380;
            _p.Diamond(new Vector2(x + 8, 28), 7, 11, new Color(120, 230, 255));
            Text(save.Glints.ToString("000"), x + 24, 16, Paper, 1.6f);
            x += 120;
            if (save.HasSeeds)
            {
                _p.Disc(new Vector2(x + 9, 30), 8, new Color(230, 120, 50));
                _p.Rect(x + 7, 14, 4, 6, new Color(80, 160, 60));
                Text($"{save.Seeds}", x + 26, 16, save.Seeds == 0 ? new Color(240, 120, 120) : Paper, 1.6f);
                x += 100;
            }
            if (session.IsDungeon)
            {
                var keys = save.Keys();
                int small = save.SmallKeys.TryGetValue(session.Area.Dungeon, out var k) ? k : 0;
                _p.Rect(x, 22, 9, 9, new Color(200, 200, 210)); _p.Rect(x + 9, 25, 14, 4, new Color(200, 200, 210)); _p.Rect(x + 18, 29, 3, 5, new Color(200, 200, 210));
                Text($"{small}", x + 30, 16, Paper, 1.6f);
                x += 70;
                if (keys.HasGreat(session.Area.Dungeon))
                {
                    _p.Rect(x, 20, 12, 13, Gold); _p.Rect(x + 12, 24, 16, 5, Gold); _p.Rect(x + 22, 29, 3, 6, Gold);
                    x += 40;
                }
            }

            // Item slots with prompts
            float sx = W - 20;
            void Slot(string label, string action, string icon, bool owned)
            {
                if (!owned) return;
                sx -= 96;
                _p.Rect(sx, 8, 88, 62, new Color(40, 36, 48));
                _p.Outline(sx, 8, 88, 62, new Color(110, 96, 80), 2f);
                _p.Rect(sx + 30, 16, 28, 28, new Color(30, 26, 36));
                DrawIconScaled(icon, new Vector2(sx + 44, 30), 2.5f);
                TextCentered($"{TdControls.Prompt(action)}", sx + 44, 46, Gold, 0.85f);
            }
            if (session.Gimmick != Gimmicks.TdGimmick.None)
            {
                // Prototype verb: name (HEFT shows the current weight) and its button.
                sx -= 116;
                var violet = new Color(200, 170, 255);
                _p.Rect(sx, 8, 108, 62, new Color(44, 34, 60));
                _p.Outline(sx, 8, 108, 62, violet, 2f);
                // Round 3: the gimmicks are dungeon tools (item name on top, HEFT's weight under it).
                bool lab = session.Area?.Prototype == true;
                string name = lab ? Gimmicks.TdGimmickInfo.Name(session.Gimmick) : Gimmicks.TdGimmickInfo.ToolName(session.Gimmick);
                TextCentered(name, sx + 54, 14, violet, lab ? 1f : 0.75f);
                if (session.Gimmick == Gimmicks.TdGimmick.Heft) TextCentered(session.HeroWadesWater ? "STONE" : "FEATHER", sx + 54, 31, session.HeroWadesWater ? new Color(200, 200, 215) : new Color(230, 250, 255), 0.8f);
                if (session.Gimmick == Gimmicks.TdGimmick.Bind && session.Gim.Pending.IsSet) TextCentered("TIED: 1", sx + 54, 31, new Color(150, 230, 120), 0.7f);
                if (!lab && session.Save.Tools.Count > 1) Text($"{TdControls.Prompt(TdControls.NextTool)}", sx + 4, 50, Dim, 0.6f);
                TextCentered($"{TdControls.Prompt(TdControls.Gimmick)}", sx + 54, 48, Gold, 0.85f);
            }
            if (session.Pow.Active != Powers.TdPower.None)
            {
                // Round 3 world-scale power prototype: name, its state, its button.
                var pow = session.Pow;
                sx -= 116;
                var gold = new Color(240, 200, 110);
                _p.Rect(sx, 8, 108, 62, new Color(54, 44, 30));
                _p.Outline(sx, 8, 108, 62, gold, 2f);
                TextCentered(Powers.TdPowerInfo.Name(pow.Active), sx + 54, 14, gold, 0.85f);
                string state = null;
                var stateColor = Paper;
                var player = TdQuery.Player(world);
                switch (pow.Active)
                {
                    case Powers.TdPower.TwoVales: state = pow.Withered ? "WITHERED" : "WAKING"; stateColor = pow.Withered ? new Color(230, 180, 120) : new Color(150, 240, 140); break;
                    case Powers.TdPower.Shrink: state = session.HeroSmall ? "SMALL" : "NORMAL"; break;
                    case Powers.TdPower.Imprint:
                        if (player != null && world.TryGetComponent<Imprint.Components.ImprintCarrierComponent>(player, out var carrier) && carrier.Has)
                        { state = carrier.Trait; stateColor = Powers.TdPowerSystem.TraitColor(carrier.Trait); }
                        else { state = "NO TRAIT"; stateColor = Dim; }
                        break;
                }
                if (state != null) TextCentered(state, sx + 54, 31, stateColor, 0.8f);
                TextCentered($"{TdControls.Prompt(TdControls.Power)}", sx + 54, 48, Gold, 0.85f);
            }
            Slot("HOOK", TdControls.Hook, "hook", save.HasHook);
            Slot("DASH", TdControls.Dash, "boots", save.HasBoots);
            Slot("SEEDS", TdControls.Seeds, "seeds", save.HasSeeds);
            Slot("SWORD", TdControls.Sword, "sword", true);
            // wardstones
            for (int i = 0; i < TdTuning.WardstonesNeeded; i++)
                _p.Diamond(new Vector2(sx - 26 - i * 22, 40), 7, 12, i < save.Wardstones ? new Color(190, 120, 255) : new Color(60, 52, 70));
        }

        private void DrawIconScaled(string kind, Vector2 center, float scale)
        {
            // Icons are drawn with a small world painter on a scaled matrix: emulate with rects here.
            switch (kind)
            {
                case "sword":
                    _p.Line(center + new Vector2(-9, 9), center + new Vector2(9, -9), new Color(230, 236, 245), 4f);
                    _p.Line(center + new Vector2(-9, 9), center + new Vector2(-4, 4), new Color(150, 100, 50), 5f);
                    _p.Line(center + new Vector2(-8, 0), center + new Vector2(0, 8), new Color(200, 170, 80), 3f);
                    break;
                case "seeds":
                    _p.Disc(center + new Vector2(0, 2), 8, new Color(230, 120, 50)); _p.Rect(center.X - 2, center.Y - 12, 4, 6, new Color(80, 160, 60));
                    break;
                case "boots":
                    _p.Rect(center.X - 10, center.Y - 8, 7, 14, new Color(150, 90, 50)); _p.Rect(center.X - 10, center.Y + 4, 11, 5, new Color(110, 60, 30));
                    _p.Rect(center.X + 2, center.Y - 8, 7, 14, new Color(150, 90, 50)); _p.Rect(center.X + 2, center.Y + 4, 11, 5, new Color(110, 60, 30));
                    _p.Rect(center.X - 10, center.Y - 8, 19, 2, new Color(240, 220, 120));
                    break;
                case "hook":
                    _p.Line(center + new Vector2(-10, 10), center + new Vector2(6, -6), new Color(80, 160, 70), 4f);
                    _p.Rect(center.X + 4, center.Y - 12, 8, 8, new Color(220, 220, 200));
                    break;
            }
        }

        /// <summary>The keeper's health sits in the HUD band (round 1 drew it over the room's bottom door).</summary>
        private void DrawBossBar(TdSession session)
        {
            if (!session.BossAlive || session.Screen != TdScreen.Play) return;
            var r = BossBarRect;
            _p.Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6, Ink);
            _p.Rect(r.X, r.Y, r.Width, r.Height, new Color(70, 30, 30));
            _p.Rect(r.X, r.Y, r.Width * session.BossHealthFraction, r.Height, new Color(220, 60, 60));
            for (int i = 1; i < 10; i++) _p.Rect(r.X + r.Width * i / 10f, r.Y, 2, r.Height, Ink);
            TextCentered(session.BossName, r.Center.X, r.Y - 1, new Color(255, 225, 210), 0.7f);
        }

        /// <summary>Screen rectangle of the boss bar: inside the HUD band, under the counters.</summary>
        public static readonly Rectangle BossBarRect = new Rectangle(380, 52, 400, 18);

        private void DrawAreaTitle(TdSession session)
        {
            if (session.AreaTitleTime <= 0f || session.Screen != TdScreen.Play) return;
            float a = Math.Min(1f, session.AreaTitleTime / 0.5f);
            TextCentered(session.AreaTitle, W / 2f, Band + 40, Paper * a, 2.2f);
        }

        private void DrawFloatingText(World world)
        {
            foreach (var e in world.Query<TdFxComponent>())
            {
                var fx = world.GetComponent<TdFxComponent>(e);
                if (fx.Kind != TdFxKind.Text) continue;
                var p = CameraSystem.WorldToScreen(world, fx.Position);
                var size = Measure(fx.Text, 1f);
                Text(fx.Text, p.X - size.X / 2f, p.Y - size.Y, fx.Color * (1f - fx.T * fx.T), 1f);
            }
        }

        private void DrawInteractPrompt(World world, TdSession session)
        {
            if (session.Screen != TdScreen.Play || TdQuery.Frozen(world, session)) return;
            var player = TdQuery.Player(world);
            if (player == null) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            if (pc.Action != TdPlayerAction.Free) return;
            var center = TdQuery.Center(world, player);
            var target = TdPlayerSystem.InteractTarget(session, center, pc.Facing);
            if (!target.HasValue) return;
            char c = session.Tile(target.Value);
            string verb = c switch
            {
                TdTiles.Chest => "OPEN", TdTiles.Npc => "TALK", TdTiles.Sign => "READ", TdTiles.Pedestal => "SHRINE",
                TdTiles.Locked or TdTiles.GreatDoor => "UNLOCK", TdTiles.Ware => WareVerb(session, target.Value), _ => null,
            };
            if (verb == null) return;
            var tileTop = CameraSystem.WorldToScreen(world, TdSession.TileCenter(target.Value) - new Vector2(0, 14));
            string text = $"{TdControls.Prompt(TdControls.Interact)}  {verb}";
            var size = Measure(text, 1f);
            float x = tileTop.X - size.X / 2f - 8, y = tileTop.Y - size.Y - 8;
            _p.Rect(x, y, size.X + 16, size.Y + 8, new Color(20, 18, 24, 220));
            Text(text, x + 8, y + 4, Gold, 1f);
        }

        private static string WareVerb(TdSession session, Point tile)
        {
            if (!session.Wares.TryGetValue(tile, out var ware) || !TdRules.WareAvailable(session, tile, ware)) return null;
            var (kind, price) = TdRules.ParseWare(ware);
            return $"BUY {TdText.WareName(kind)}: {price}";
        }

        // ------------------------------------------------------------------ banners, toast, dialogue, tutorial

        private void DrawBanner(TdSession session)
        {
            if (session.BannerTime <= 0f || string.IsNullOrEmpty(session.Banner)) return;
            float a = Math.Min(1f, session.BannerTime / 0.4f);
            float h = string.IsNullOrEmpty(session.BannerSub) ? 70 : 104;
            float y = 200;
            _p.Rect(0, y, W, h, new Color(16, 14, 20) * (0.85f * a));
            _p.Rect(0, y, W, 3, Gold * a); _p.Rect(0, y + h - 3, W, 3, Gold * a);
            TextCentered(session.Banner, W / 2f, y + 14, Gold * a, 2f);
            if (!string.IsNullOrEmpty(session.BannerSub)) TextCentered(session.BannerSub, W / 2f, y + 64, Paper * a, 1.1f);
        }

        private void DrawToast(TdSession session)
        {
            if (session.ToastTime <= 0f || string.IsNullOrEmpty(session.Toast) || session.Screen != TdScreen.Play) return;
            float a = Math.Min(1f, session.ToastTime / 0.3f);
            var size = Measure(session.Toast, 1.1f);
            float x = (W - size.X) / 2f - 16, y = Band + 14;
            _p.Rect(x, y, size.X + 32, size.Y + 14, new Color(20, 18, 24) * (0.85f * a));
            Text(session.Toast, x + 16, y + 7, Paper * a, 1.1f);
        }

        private void DrawDialogue(TdSession session)
        {
            var d = session.Dialogue;
            if (d == null) return;
            float x = 120, w = W - 240, h = 168, y = H - h - 24;
            Panel(x, y, w, h, new Color(200, 170, 110));
            Text(d.Speaker, x + 24, y + 14, Gold, 1.2f);
            var lines = Wrap(d.Pages[Math.Min(d.Page, d.Pages.Length - 1)], w - 48, 1.25f);
            for (int i = 0; i < lines.Count && i < 3; i++) Text(lines[i], x + 24, y + 52 + i * 32, Paper, 1.25f);
            string more = d.Page < d.Pages.Length - 1 ? "NEXT" : "CLOSE";
            string hint = $"{TdControls.Prompt(TdControls.Interact)}  {more}";
            var size = Measure(hint, 0.9f);
            float blink = (int)(_clock * 2f) % 2 == 0 ? 1f : 0.6f;
            Text(hint, x + w - size.X - 20, y + h - size.Y - 12, Gold * blink, 0.9f);
        }

        private void DrawTutorial(World world, TdSession session)
        {
            if (session.Screen != TdScreen.Play || session.Dialogue != null) return;
            foreach (var e in world.Query<TutorialSequenceComponent>())
            {
                var seq = world.GetComponent<TutorialSequenceComponent>(e);
                if (seq.Finished || !seq.Entered || seq.StepIndex >= _tutorial.Count) continue;
                var step = _tutorial[seq.StepIndex];
                float w = 420, x = W - w - 20, y = Band + 16;
                string body = step.Body?.Invoke(world) ?? "";
                var lines = Wrap(body, w - 32, 1f);
                float h = 52 + lines.Count * 24 + 12;
                Panel(x, y, w, h, seq.StepDone ? new Color(120, 200, 120) : new Color(120, 100, 80));
                Text(step.Title, x + 16, y + 12, seq.StepDone ? new Color(160, 240, 160) : Gold, 1.1f);
                for (int i = 0; i < lines.Count; i++) Text(lines[i], x + 16, y + 46 + i * 24, Paper, 1f);
                if (step.ShowInPips)
                {
                    int pips = _tutorial.Count(s => s.ShowInPips);
                    for (int i = 0; i < pips; i++)
                        _p.Rect(x + w - 20 - (pips - i) * 16, y + 18, 10, 10, i < seq.StepIndex || (i == seq.StepIndex && seq.StepDone) ? new Color(160, 240, 160) : new Color(70, 64, 80));
                }
                break;
            }
        }

        private void DrawFade(TdSession session)
        {
            if (session.Transition != TdTransition.FadeOut && session.Transition != TdTransition.FadeIn) return;
            float a = Math.Clamp(session.TransitionTime / TdTuning.FadeSeconds, 0f, 1f);
            _p.Rect(0, 0, W, H, Color.Black * a);
        }

        // ------------------------------------------------------------------ screens

        private void DrawTitle(TdSession session)
        {
            _p.Rect(0, 0, W, H, new Color(26, 40, 34));
            // simple scene: hills, a path, thorny hedge
            for (int i = 0; i < 12; i++) _p.Disc(new Vector2(i * 120 + 40, 640), 120, new Color(40, 70, 50));
            _p.Rect(0, 600, W, 120, new Color(40, 70, 50));
            for (int i = 0; i < 40; i++)
            {
                float x = i * 34 + 6, y = 560 + (i % 3) * 6;
                _p.Line(new Vector2(x, y + 40), new Vector2(x + 12, y), new Color(30, 54, 40), 4f);
                _p.Line(new Vector2(x + 6, y + 20), new Vector2(x + 14, y + 16), new Color(30, 54, 40), 3f);
            }
            for (int i = 0; i < 30; i++)
            {
                float x = (i * 97 % 1280), y = (i * 53 % 300) + 20;
                float tw = (MathF.Sin(_clock * 2f + i) + 1f) * 0.5f;
                _p.Rect(x, y, 2, 2, new Color(255, 250, 220) * (0.3f + tw * 0.6f));
            }
            TextCentered(TdText.Title, W / 2f, 130, Gold, 4f);
            TextCentered("a small adventure in the vale", W / 2f, 250, Paper, 1.2f);
            var items = TdMenus.TitleItems(TdSaveStore.HasSave());
            int index = Math.Clamp(session.MenuIndex, 0, items.Count - 1);
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == index;
                float y = 330 + i * 52;
                if (sel) _p.Rect(W / 2f - 180, y - 6, 360, 44, new Color(255, 196, 90, 40));
                TextCentered(items[i], W / 2f, y, sel ? Focus : Dim, 1.5f);
            }
            string hint = InputDeviceTracker.IsGamepad ? "STICK  MOVE      A  CHOOSE" : "ARROWS  MOVE      ENTER  CHOOSE";
            TextCentered(hint, W / 2f, H - 50, Dim, 0.9f);
        }

        private string PauseFooter(TdSession session)
        {
            var s = session.Save;
            return $"{session.Area?.Name}    TIME {TdText.FormatTime(s.PlaySeconds)}    WARDSTONES {s.Wardstones}/2";
        }

        private void DrawMenuPanel(string title, IReadOnlyList<string> items, int index, string footer = null)
        {
            _p.Rect(0, 0, W, H, new Color(0, 0, 0, 150));
            float w = 460, h = 120 + items.Count * 52, x = (W - w) / 2f, y = (H - h) / 2f;
            Panel(x, y, w, h);
            TextCentered(title, W / 2f, y + 22, Gold, 1.8f);
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == index;
                float iy = y + 90 + i * 52;
                if (sel) _p.Rect(x + 30, iy - 6, w - 60, 42, new Color(255, 196, 90, 40));
                TextCentered(items[i], W / 2f, iy, sel ? Focus : Dim, 1.3f);
            }
            if (footer != null) TextCentered(footer, W / 2f, y + h + 16, Paper, 1f);
        }

        private void DrawSettings(TdSession session)
        {
            _p.Rect(0, 0, W, H, new Color(0, 0, 0, 170));
            var st = TdSaveStore.Settings;
            float w = 600, h = 400, x = (W - w) / 2f, y = (H - h) / 2f;
            Panel(x, y, w, h);
            TextCentered("SETTINGS", W / 2f, y + 22, Gold, 1.8f);
            var items = TdMenus.SettingsItems;
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == session.SubIndex;
                float iy = y + 96 + i * 56;
                if (sel) _p.Rect(x + 24, iy - 8, w - 48, 44, new Color(255, 196, 90, 40));
                Text(items[i], x + 48, iy, sel ? Focus : Dim, 1.2f);
                float value = items[i] switch { TdMenus.Master => st.Master, TdMenus.Music => st.Music, TdMenus.Sfx => st.Sfx, _ => -1f };
                if (value >= 0f)
                {
                    // segmented bar (10 pips)
                    for (int k = 0; k < 10; k++)
                        _p.Rect(x + w - 48 - (10 - k) * 22, iy + 4, 16, 20, k < (int)MathF.Round(value * 10f) ? (sel ? Focus : Paper) : new Color(60, 56, 70));
                }
            }
            string hint = InputDeviceTracker.IsGamepad ? "LEFT / RIGHT  CHANGE      B  BACK" : "LEFT / RIGHT  CHANGE      ESC  BACK";
            TextCentered(hint, W / 2f, y + h - 40, Dim, 0.9f);
        }

        private void DrawControls(TdSession session)
        {
            _p.Rect(0, 0, W, H, new Color(0, 0, 0, 190));
            float w = 760, h = 560, x = (W - w) / 2f, y = (H - h) / 2f;
            Panel(x, y, w, h);
            TextCentered("CONTROLS", W / 2f, y + 18, Gold, 1.6f);
            Text("ACTION", x + 40, y + 70, Dim, 0.9f);
            Text("KEYS", x + 330, y + 70, Dim, 0.9f);
            Text("PAD", x + 610, y + 70, Dim, 0.9f);
            var actions = TdControls.Actions;
            for (int i = 0; i < actions.Count + 2; i++)
            {
                bool sel = i == session.SubIndex;
                float iy = y + 96 + i * 36; // 12 rows (round 3 added NEXT TOOL and POWER)
                if (sel) _p.Rect(x + 20, iy - 5, w - 40, 32, new Color(255, 196, 90, 40));
                if (i < actions.Count)
                {
                    string a = actions[i];
                    Text(TdControls.Label(a), x + 40, iy, sel ? Focus : Paper, 1.0f);
                    string keys = session.RebindAction == a ? "PRESS A KEY..." : string.Join("  ", Enumerable.Range(0, InputBindingMap.SlotsPerAction)
                        .Select(s => TdControls.Bindings.Get(a, s)).Where(b => !b.IsNone).Select(b => TdControls.Short(b.Label)));
                    Text(keys, x + 330, iy, session.RebindAction == a ? Gold : Paper, 1.0f);
                    Text(TdControls.PadLabel(a), x + 610, iy, Dim, 1.0f);
                }
                else Text(i == actions.Count ? "RESET TO DEFAULTS" : "BACK", x + 40, iy, sel ? Focus : Dim, 1.0f);
            }
            TextCentered("MOVE: WASD / ARROWS / LEFT STICK / D-PAD", W / 2f, y + h - 44, Dim, 0.9f);
        }

        private void DrawMap(TdSession session)
        {
            _p.Rect(0, 0, W, H, new Color(10, 12, 16, 230));
            var area = session.Area;
            if (area.Open) { DrawOpenMap(session); return; }
            TextCentered(area.Name, W / 2f, 60, Gold, 1.8f);
            float cell = Math.Min(140f, Math.Min(900f / area.RoomsW, 440f / area.RoomsH));
            float cw = cell, ch = cell * 0.5f;
            float gx = (W - cw * area.RoomsW) / 2f, gy = 140 + (440 - ch * area.RoomsH) / 2f;
            foreach (var room in area.Rooms.Values)
            {
                bool seen = session.Save.Visited.Contains(session.RoomVisitKey(room.Cell));
                float x = gx + room.Cell.X * cw, y = gy + room.Cell.Y * ch;
                if (!seen) { _p.Outline(x + 3, y + 3, cw - 6, ch - 6, new Color(50, 50, 60), 2f); continue; }
                _p.Rect(x + 3, y + 3, cw - 6, ch - 6, area.Dungeon != null ? new Color(110, 86, 66) : new Color(70, 120, 70));
                bool here = room.Cell == session.Room;
                if (here && (int)(_clock * 3f) % 2 == 0) _p.Outline(x + 1, y + 1, cw - 2, ch - 2, Gold, 3f);
                if (room.Name != null && cw >= 120) TextCentered(room.Name, x + cw / 2f, y + ch / 2f - 8, Paper, 0.7f);
                if (area.BossKind != null && room.BossExitTile.HasValue)
                    _p.Disc(new Vector2(x + cw - 14, y + 14), 6, session.IsBossRoomDone(room.Cell) ? new Color(90, 90, 90) : new Color(220, 60, 60));
            }
            string legend = area.Dungeon != null ? "RED DOT: GUARDIAN" : "";
            TextCentered(legend, W / 2f, H - 110, Dim, 0.9f);
            TextCentered($"{TdControls.Prompt(TdControls.Map)}  CLOSE", W / 2f, H - 70, Gold, 1f);
        }

        /// <summary>The open overworld's map: the real tiles, revealed where the hero has looked (DiscoveryGrid fog).</summary>
        private void DrawOpenMap(TdSession session)
        {
            var area = session.Area;
            TextCentered(area.Name, W / 2f, 34, Gold, 1.6f);
            float cell = MathF.Floor(Math.Min(1100f / session.Width, 560f / session.Height));
            float mw = cell * session.Width, mh = cell * session.Height;
            float gx = MathF.Round((W - mw) / 2f), gy = 96;
            _p.Rect(gx - 4, gy - 4, mw + 8, mh + 8, new Color(40, 34, 30));
            for (int ty = 0; ty < session.Height; ty++)
                for (int tx = 0; tx < session.Width; tx++)
                {
                    bool seen = session.Seen == null || session.Seen.IsSeenAt(tx * TdTiles.Size + 8, ty * TdTiles.Size + 8);
                    if (!seen) { _p.Rect(gx + tx * cell, gy + ty * cell, cell, cell, new Color(24, 24, 30)); continue; }
                    _p.Rect(gx + tx * cell, gy + ty * cell, cell, cell, MapColor(session, tx, ty));
                }
            // Region names where something of the region has been seen.
            foreach (var region in area.Regions)
            {
                var r = region.Tiles;
                bool any = false;
                for (int y = r.Top; y < r.Bottom && !any; y += 2)
                    for (int x = r.Left; x < r.Right && !any; x += 2)
                        any = session.Seen == null || session.Seen.IsSeenAt(x * TdTiles.Size + 8, y * TdTiles.Size + 8);
                if (!any) continue;
                TextCentered(region.Name, gx + (r.Center.X) * cell, gy + r.Center.Y * cell - 10, Paper * 0.9f, 0.62f);
            }
            if ((int)(_clock * 3f) % 2 == 0)
            {
                var tile = new Vector2(session.Save.TileX, session.Save.TileY);
                if (_heroTile.HasValue) tile = _heroTile.Value;
                _p.Disc(new Vector2(gx + (tile.X + 0.5f) * cell, gy + (tile.Y + 0.5f) * cell), cell * 0.9f + 2f, Gold);
            }
            int percent = session.Seen == null ? 100 : (int)MathF.Round(session.Seen.Fraction * 100f);
            TextCentered($"EXPLORED {percent}%    GOLD DOT: YOU    {TdControls.Prompt(TdControls.Map)}  CLOSE", W / 2f, H - 48, Dim, 0.9f);
        }

        private Vector2? _heroTile;

        private static Color MapColor(TdSession session, int tx, int ty)
        {
            char c = session.Tile(tx, ty);
            return c switch
            {
                TdTiles.Water => new Color(60, 110, 190),
                TdTiles.Bridge => new Color(150, 110, 70),
                TdTiles.Tree => new Color(30, 80, 40),
                TdTiles.Wall or TdTiles.Cracked or TdTiles.Ledge => new Color(120, 116, 108),
                TdTiles.Brittle => new Color(150, 130, 110),
                TdTiles.Path => new Color(196, 174, 120),
                TdTiles.Roof or TdTiles.HouseWall => new Color(170, 80, 64),
                TdTiles.Stairs or TdTiles.BushStairs => new Color(250, 240, 200),
                TdTiles.Pit => new Color(10, 8, 12),
                TdTiles.Chest => new Color(255, 214, 110),
                TdTiles.Post => new Color(200, 200, 120),
                TdTiles.Npc => new Color(240, 150, 200),
                TdTiles.Statue or TdTiles.Pedestal => new Color(190, 190, 200),
                _ => session.Area.RegionAt(new Point(tx, ty))?.Tint ?? new Color(90, 150, 70),
            };
        }

        private void DrawDead(TdSession session)
        {
            _p.Rect(0, 0, W, H, new Color(30, 0, 0, (int)(Math.Min(1f, session.DeadTime / 0.6f) * 190)));
            if (session.DeadTime < 0.6f) return;
            TextCentered("YOU FELL", W / 2f, 200, new Color(255, 170, 160), 3f);
            var items = TdMenus.DeadItems;
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == session.MenuIndex;
                TextCentered(items[i], W / 2f, 340 + i * 54, sel ? Focus : Dim, 1.4f);
            }
            TextCentered("Try again starts you at the entrance with three hearts.", W / 2f, 480, Dim, 0.9f);
        }

        private void DrawEnding(TdSession session)
        {
            float a = Math.Min(1f, session.EndingTime / 1.5f);
            _p.Rect(0, 0, W, H, new Color(20, 16, 30) * a);
            for (int i = 0; i < 60; i++)
            {
                float x = (i * 211 % 1280), y = (H - ((session.EndingTime * (20 + i % 7 * 6) + i * 37) % (H + 40)));
                _p.Rect(x, y, 3, 3, new Color(200, 160, 255) * (0.5f * a));
            }
            var s = session.Save;
            TextCentered("THE THORNS RECEDE", W / 2f, 120, Gold * a, 2.6f);
            if (session.EndingTime > 1f)
            {
                var lines = new[]
                {
                    "Both wardstones sit in the shrine again.",
                    "The vale is quiet, and the path is open.",
                    "",
                    $"TIME  {TdText.FormatTime(s.PlaySeconds)}",
                    $"HEARTS  {s.Hearts}      {TdText.Currency}  {s.Glints}      FALLS  {s.Deaths}",
                    "",
                    "THANKS FOR PLAYING",
                };
                for (int i = 0; i < lines.Length; i++) TextCentered(lines[i], W / 2f, 240 + i * 40, Paper, 1.2f);
            }
            if (session.EndingTime > TdMenus.EndingMinSeconds)
                TextCentered($"{TdControls.Prompt(TdControls.Interact)}  BACK TO TITLE", W / 2f, H - 70, Gold, 1f);
        }
    }
}
