using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Minigames.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Screen-space UI: HUD (stamina, coins, gear, carried items, prompts, banners, toasts, tutorial, race clock),
    /// dialogue box, and the title / pause / map / settings / controls / shop / fishing / ending / credits screens.
    /// Prompts follow the last-used device.
    /// </summary>
    public sealed partial class HikeUiRenderSystem : IDisposable
    {
        private readonly SpriteBatch _batch;
        private readonly HikeShapes _s;
        private readonly SpriteFont _font;
        private readonly TutorialSequenceSystem _tutorial;

        public static readonly Color Panel = new Color(24, 30, 40, 220), PanelLine = new Color(240, 230, 200, 60),
            Text = new Color(244, 238, 222), Dim = new Color(170, 170, 170), Accent = new Color(255, 196, 90), Good = new Color(140, 220, 140);

        public HikeUiRenderSystem(GraphicsDevice device, SpriteFont font, TutorialSequenceSystem tutorial)
        {
            _batch = new SpriteBatch(device);
            _s = new HikeShapes(device) { Batch = _batch };
            _font = font;
            _tutorial = tutorial;
        }

        public void Draw(World world)
        {
            var game = HikeGame.Of(world);
            if (game == null || _font == null) return;
            _batch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.AlphaBlend, transformMatrix: RenderResolution.Matrix);
            switch (game.Mode)
            {
                case HikeMode.Title: TitleScreen(game); break;
                case HikeMode.Ending: Ending(game); break;
                case HikeMode.Credits: Credits(game); break;
                default:
                    Hud(world, game);
                    if (game.Mode == HikeMode.Dialogue) DialogueBox(game);
                    if (game.Mode == HikeMode.Shop) Shop(game);
                    if (game.Mode == HikeMode.Campfire) CampfireMenu(game);
                    if (game.Mode == HikeMode.Fishing) Fishing(game);
                    if (game.Mode == HikeMode.Pause) Menu(game, "PAUSED", HikeFlowSystem.PauseItems, game.MenuIndex);
                    if (game.Mode == HikeMode.Map) Map(world, game);
                    if (game.Mode == HikeMode.Settings) Settings(game);
                    if (game.Mode == HikeMode.Controls) Controls(game);
                    break;
            }
            if (game.Mode == HikeMode.Settings && game.SettingsReturn == HikeMode.Title) { }
            float fade = game.Fade;
            if (game.HasPlayer)
            {
                var hero = world.GetComponent<HikePlayerComponent>(game.Player);
                if (hero.Respawning) fade = Math.Max(fade, 1f - Math.Abs(hero.RespawnTimer - .25f) / .25f);
            }
            if (fade > 0f) _s.Rect(0, 0, 1280, 720, Color.Black * Math.Clamp(fade, 0f, 1f));
            _batch.End();
        }

        // ------------------------------------------------------------------ text helpers

        private Vector2 Measure(string text, float scale) => UIFonts.Measure(_font, text ?? "", scale);

        private void Write(string text, float x, float y, float scale, Color color, float align = 0f, bool shadow = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            var size = Measure(text, scale);
            var p = new Vector2(MathF.Round(x - size.X * align), MathF.Round(y));
            if (shadow) UIFonts.DrawString(_batch, _font, text, p + new Vector2(0, 2), new Color(0, 0, 0, (int)(color.A * .6f)), scale);
            UIFonts.DrawString(_batch, _font, text, p, color, scale);
        }

        /// <summary>Word-wraps to <paramref name="width"/> virtual pixels.</summary>
        private List<string> Wrap(string text, float scale, float width)
        {
            var lines = new List<string>();
            foreach (var para in (text ?? "").Split('\n'))
            {
                string line = "";
                foreach (var word in para.Split(' '))
                {
                    string trial = line.Length == 0 ? word : line + " " + word;
                    if (Measure(trial, scale).X > width && line.Length > 0) { lines.Add(line); line = word; }
                    else line = trial;
                }
                lines.Add(line);
            }
            return lines;
        }

        private void Box(float x, float y, float w, float h, Color? fill = null)
        {
            _s.Rect(x, y, w, h, fill ?? Panel);
            _s.Frame(x, y, w, h, 2, PanelLine);
        }

        private string Hint(HikeGame game, string keyboard, string pad) => InputDeviceTracker.IsGamepad ? pad : keyboard;

        private Vector2 ToScreen(HikeGame game, Vector2 world) => (world - game.Camera) * game.Zoom + new Vector2(640f, 360f);

        // ------------------------------------------------------------------ HUD

        private void Hud(World world, HikeGame game)
        {
            if (!game.HasPlayer) return;
            var stamina = world.GetComponent<StaminaComponent>(game.Player);
            var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            var p = game.Progress;

            // Stamina seeds + coins.
            int segs = stamina.SegmentCount;
            Box(16, 16, Math.Max(150, 30 + segs * 26), 78);
            for (int i = 0; i < segs; i++)
            {
                var c = new Vector2(38 + i * 26, 40);
                float fill = Math.Clamp(stamina.CurrentStamina / stamina.StaminaPerSegment - i, 0f, 1f);
                _s.Circ(c, 10f, new Color(60, 50, 40));
                if (fill > 0f)
                {
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * MathF.PI / 3f;
                        _s.Circ(c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 5.5f * fill, 3.4f * fill, new Color(255, 210, 80));
                    }
                    _s.Circ(c, 4f * fill + 1f, fill >= 1f ? new Color(200, 120, 40) : new Color(160, 110, 60));
                }
            }
            _s.Circ(new Vector2(38, 72), 8f, new Color(196, 140, 30));
            _s.Circ(new Vector2(38, 72), 6f, new Color(252, 210, 80));
            Write(p.Coins.ToString(), 54, 61, 1.4f, Text);
            SnackHud(game, 16 + Math.Max(150, 30 + segs * 26) + 8);

            // Carried errand items.
            var carried = new List<string>();
            if (p.Has(HikeFlags.LunchCarried) && !p.Has(HikeFlags.LunchDelivered)) carried.Add("BRAM'S LUNCH");
            if (p.Has(HikeFlags.SpoolCarried) && !p.Has(HikeFlags.SpoolDelivered)) carried.Add("JUNIPER'S SPOOL");
            if (p.Has(HikeFlags.KiteCarried) && !p.Has(HikeFlags.KiteDelivered)) carried.Add("PEBBLE'S KITE");
            if (p.Has(HikeFlags.LetterCarried) && !p.Has(HikeFlags.LetterDelivered)) carried.Add("WREN'S LETTER");
            if (p.Has(HikeFlags.BellCarried) && !p.Has(HikeFlags.BellDelivered)) carried.Add("TANSY'S BELL");
            int bees = HikeContent.BeesFound(p);
            if (bees > 0 && !p.Has(HikeFlags.BeesDelivered)) carried.Add($"{bees} LOST BEE{(bees == 1 ? "" : "S")}");
            for (int i = 0; i < carried.Count; i++) Write("CARRYING " + carried[i], 20, 102 + i * 22, 1f, Accent);

            // Gear slots.
            for (int i = 0; i < HikeContent.GearOrder.Length; i++)
            {
                var gear = HikeContent.GearOrder[i];
                var c = new Vector2(1250 - (HikeContent.GearOrder.Length - 1 - i) * 40, 38);
                bool owned = p.HasGear(HikeContent.AbilityOf(gear));
                _s.Circ(c, 17f, owned ? new Color(40, 50, 64, 230) : new Color(20, 24, 32, 160));
                GearIcon(c, gear, owned);
            }

            // Prompt over whatever [TALK] would use.
            if (game.Mode == HikeMode.Play && body.Grounded)
            {
                var target = HikePlayerSystem.FindTarget(world, game, body.Center);
                if (target.kind != HikePlayerSystem.TargetKind.None)
                {
                    string verb = target.kind switch
                    {
                        HikePlayerSystem.TargetKind.Npc => "TALK",
                        HikePlayerSystem.TargetKind.Campfire => "REST",
                        HikePlayerSystem.TargetKind.Lookout => "SIT",
                        _ => "READ",
                    };
                    float lift = target.kind == HikePlayerSystem.TargetKind.Npc ? (HikeContent.Npc(target.npc)?.Height ?? 20) + 14 : 30;
                    Pill(ToScreen(game, target.at - new Vector2(0, lift)), game.Controls.Prompt(HikeControls.Talk), verb);
                }
            }
            // Menus that cover the screen hide everything anchored to the world (it showed through behind their titles).
            bool covered = game.Mode is HikeMode.Shop or HikeMode.Map or HikeMode.Pause or HikeMode.Settings or HikeMode.Controls or HikeMode.Campfire;

            // Over NPCs: a name tag when you're near (so they read from a distance), "!" when they have something for you.
            foreach (var e in world.Query<HikeNpcComponent>())
            {
                if (covered) break;
                var npc = world.GetComponent<HikeNpcComponent>(e);
                var data = HikeContent.Npc(npc.Id);
                if (data == null || npc.Hidden) continue;
                var at = ToScreen(game, npc.Foot - new Vector2(0, data.Height + 10));
                if (at.X < -60 || at.X > 1340 || at.Y < -20 || at.Y > 760) continue;
                float near = Vector2.Distance(npc.Foot, body.Center);
                float tag = Math.Clamp((HikeTuning.NameTagRange - near) / 60f, 0f, 1f);
                bool news = HikeContent.Talk(npc.Id, p).HasNews;
                if (tag > 0f && game.Mode == HikeMode.Play)
                {
                    float ty = at.Y - (news ? 34f : 14f);
                    var size = Measure(data.Name, .95f);
                    _s.Rect(at.X - size.X / 2f - 6f, ty - 2f, size.X + 12f, size.Y + 2f, new Color(20, 24, 34, (int)(150 * tag)));
                    Write(data.Name, at.X, ty, .95f, Text * tag, .5f, false);
                }
                if (!news) continue;
                float bob = MathF.Sin(game.Time * 4f) * 3f;
                _s.Circ(at + new Vector2(0, bob), 9f, Accent);
                Write("!", at.X, at.Y + bob - 10, 1.2f, new Color(60, 30, 10), .5f, false);
            }

            // Region banner.
            if (!covered && game.RegionBanner > 0f && !string.IsNullOrEmpty(game.RegionName))
            {
                float a = Math.Min(1f, Math.Min(game.RegionBanner, 3f - game.RegionBanner) * 2f);
                var c = Text * a;
                Write(game.RegionName, 640, 118, 2.2f, c, .5f);
                var w = Measure(game.RegionName, 2.2f).X;
                _s.Rect(640 - w / 2f, 158, w, 2, Accent * a);
            }

            // Toasts (not over a menu: they used to show through behind the shop title).
            for (int i = 0; i < game.Toasts.Count && !covered; i++)
            {
                var t = game.Toasts[i];
                float a = Math.Min(1f, Math.Min(t.Time * 4f, (4f - t.Time) * 2f));
                var w = Measure(t.Text, 1.2f).X;
                _s.Rect(640 - w / 2f - 14, 186 + i * 36, w + 28, 30, new Color(24, 30, 40, (int)(200 * a)));
                Write(t.Text, 640, 191 + i * 36, 1.2f, Text * a, .5f);
            }

            // Race clock.
            if (game.Race.State == RaceClock.Phase.Countdown)
                Write(Math.Ceiling(game.Race.Countdown).ToString(), 640, 250, 5f, Accent, .5f);
            else if (game.Race.State == RaceClock.Phase.Running)
            {
                if (game.Race.Elapsed < .8f) Write("GO", 640, 250, 5f, Good, .5f);
                Box(560, 16, 160, 44);
                Write($"{game.Race.Elapsed:0.0} / {game.Race.Limit:0}", 640, 26, 1.4f, game.Race.Limit - game.Race.Elapsed < 5f ? Accent : Text, .5f);
            }

            // Tutorial prompt.
            foreach (var e in world.Query<TutorialSequenceComponent>())
            {
                var seq = world.GetComponent<TutorialSequenceComponent>(e);
                if (seq.Finished || !seq.Entered || _tutorial == null || seq.StepIndex >= _tutorial.Steps.Count || game.Mode != HikeMode.Play) continue;
                var step = _tutorial.Steps[seq.StepIndex];
                string bodyText = step.Body?.Invoke(world) ?? "";
                Box(390, 600, 500, 86);
                Write(step.Title, 410, 610, 1.3f, seq.StepDone ? Good : Accent);
                foreach (var (line, i) in Wrap(bodyText, 1.1f, 460).Select((l, i) => (l, i)))
                    Write(line, 410, 640 + i * 20, 1.1f, Text);
            }
        }

        private void Pill(Vector2 at, string key, string verb)
        {
            float kw = Measure(key, 1f).X + 12, vw = Measure(verb, 1f).X;
            float w = kw + vw + 18;
            _s.Rect(at.X - w / 2f, at.Y - 14, w, 26, new Color(24, 30, 40, 220));
            _s.Rect(at.X - w / 2f + 4, at.Y - 11, kw, 20, Text);
            Write(key, at.X - w / 2f + 4 + kw / 2f, at.Y - 10, 1f, new Color(30, 30, 30), .5f, false);
            Write(verb, at.X - w / 2f + kw + 12, at.Y - 10, 1f, Text);
        }

        private void GearIcon(Vector2 c, HikeGearItem gear, bool owned)
        {
            var dim = new Color(70, 76, 90);
            switch (gear)
            {
                case HikeGearItem.Claws:
                    for (int i = -1; i <= 1; i++) _s.Line(c + new Vector2(i * 5f, 7f), c + new Vector2(i * 5f + 3f, -8f), 2.5f, owned ? Color.White : dim);
                    break;
                case HikeGearItem.Cape:
                    _s.Ellipse(c, 13f, 5f, owned ? HikeActorPainter.Cape : dim, -.3f);
                    break;
                case HikeGearItem.Goggles:
                    _s.Circ(c + new Vector2(-6, 0), 5.5f, owned ? new Color(120, 200, 240) : dim);
                    _s.Circ(c + new Vector2(6, 0), 5.5f, owned ? new Color(120, 200, 240) : dim);
                    break;
                case HikeGearItem.Boots:
                    _s.Rect(c.X - 6, c.Y - 9, 8, 14, owned ? new Color(150, 150, 164) : dim);
                    _s.Rect(c.X - 6, c.Y + 1, 14, 6, owned ? new Color(150, 150, 164) : dim);
                    break;
                case HikeGearItem.Charm:
                    _s.Circ(c, 7f, owned ? new Color(120, 220, 250) : dim);
                    if (owned) _s.Circ(c + new Vector2(-2, -2), 2.5f, Color.White);
                    break;
            }
        }

        // ------------------------------------------------------------------ dialogue

        private void DialogueBox(HikeGame game)
        {
            var talk = game.Talk;
            if (talk == null || talk.Lines.Length == 0) return;
            string line = game.Keys(talk.Lines[Math.Min(game.TalkLine, talk.Lines.Length - 1)]);
            string shown = line.Substring(0, Math.Min(line.Length, (int)game.TalkReveal));
            Box(190, 530, 900, 150);
            var npc = HikeContent.Npc(game.TalkNpc);
            if (npc != null)
            {
                var w = Measure(npc.Name, 1.3f).X + 30;
                // Name plate in the NPC's color, darkened enough that white text always reads (Lumen is white).
                var plate = npc.Body;
                if (plate.R * .3f + plate.G * .59f + plate.B * .11f > 140f) plate = HikeShapes.Darken(npc.Accent, .25f);
                _s.Rect(210, 512, w, 30, plate);
                Write(npc.Name, 225, 515, 1.3f, Color.White);
            }
            foreach (var (l, i) in Wrap(shown, 1.35f, 850).Select((l, i) => (l, i))) Write(l, 215, 558 + i * 28, 1.35f, Text);
            if (game.TalkReveal >= line.Length)
            {
                float bob = MathF.Sin(game.Time * 6f) * 2f;
                string key = game.Controls.Prompt(HikeControls.Talk);
                Write(key, 1070, 650 + bob, 1f, Accent, 1f);
            }
        }

        // ------------------------------------------------------------------ menus

        private void Menu(HikeGame game, string title, IReadOnlyList<string> items, int selected, float y = 220f)
        {
            _s.Rect(0, 0, 1280, 720, new Color(0, 0, 0, 120));
            float h = 90 + items.Count * 44;
            Box(440, y - 30, 400, h);
            Write(title, 640, y - 16, 2f, Accent, .5f);
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == selected;
                if (sel) _s.Rect(460, y + 40 + i * 44, 360, 36, new Color(255, 196, 90, 50));
                Write(items[i], 640, y + 46 + i * 44, 1.4f, sel ? Accent : Text, .5f);
            }
            Footer(game, Hint(game, "W S  CHOOSE    ENTER  SELECT    ESC  BACK", "D-PAD  CHOOSE    A  SELECT    B  BACK"));
        }

        private void Footer(HikeGame game, string text) => Write(text, 640, 690, 1f, Dim, .5f);

        private void TitleScreen(HikeGame game)
        {
            float a = Math.Clamp(game.ModeTime / 1.2f, 0f, 1f);
            _s.Rect(0, 0, 520, 720, new Color(16, 22, 32, (int)(150 * a)));
            Write(HikeContent.Title, 70, 110, 4.6f, Text * a);
            Write("A HIKE TO THE TOP OF THE ISLAND", 74, 210, 1.2f, Accent * a);
            var items = HikeFlowSystem.TitleItems(game);
            for (int i = 0; i < items.Count; i++)
            {
                bool sel = i == game.MenuIndex;
                if (sel) _s.Rect(64, 290 + i * 48, 300, 38, new Color(255, 196, 90, 50));
                Write(items[i], 80, 296 + i * 48, 1.5f, (sel ? Accent : Text) * a);
            }
            Footer(game, Hint(game, "W S  CHOOSE    ENTER  SELECT", "D-PAD  CHOOSE    A  SELECT"));
        }

        private void Settings(HikeGame game)
        {
            if (game.SettingsReturn == HikeMode.Title) _s.Rect(0, 0, 1280, 720, new Color(10, 14, 22, 200));
            else _s.Rect(0, 0, 1280, 720, new Color(0, 0, 0, 120));
            Box(380, 150, 520, 420);
            Write("SETTINGS", 640, 166, 2f, Accent, .5f);
            var s = game.Settings;
            for (int i = 0; i < HikeFlowSystem.SettingsItems.Length; i++)
            {
                float y = 236 + i * 50;
                bool sel = i == game.MenuIndex;
                if (sel) _s.Rect(400, y - 6, 480, 40, new Color(255, 196, 90, 50));
                Write(HikeFlowSystem.SettingsItems[i], 420, y, 1.3f, sel ? Accent : Text);
                float value = i == 0 ? s.Master : i == 1 ? s.Music : i == 2 ? s.Effects : -1f;
                if (value >= 0f)
                {
                    for (int k = 0; k < 10; k++)
                        _s.Rect(680 + k * 18, y + 4, 14, 20, k < MathF.Round(value * 10f) ? (sel ? Accent : Text) : new Color(70, 70, 80));
                }
                else if (i == 3) Write(s.Fullscreen ? "ON" : "OFF", 860, y, 1.3f, sel ? Accent : Text, 1f);
            }
            Footer(game, Hint(game, "W S  CHOOSE    A D  CHANGE    ENTER  SELECT    ESC  BACK", "D-PAD  CHOOSE / CHANGE    A  SELECT    B  BACK"));
        }

        private void Controls(HikeGame game)
        {
            _s.Rect(0, 0, 1280, 720, new Color(10, 14, 22, 210));
            Box(300, 60, 680, 610);
            Write("CONTROLS", 640, 72, 2f, Accent, .5f);
            Write("KEY 1", 690, 116, 1f, Dim, .5f);
            Write("KEY 2", 830, 116, 1f, Dim, .5f);
            Write("PAD", 940, 116, 1f, Dim, .5f);
            var map = game.Controls.Bindings;
            int rows = HikeFlowSystem.ControlsRowCount;
            for (int i = 0; i < rows; i++)
            {
                float y = 142 + i * 40;
                bool sel = i == game.MenuIndex;
                if (sel) _s.Rect(320, y - 4, 640, 34, new Color(255, 196, 90, 40));
                if (i < HikeControls.Actions.Length)
                {
                    var action = HikeControls.Actions[i];
                    Write(action.ToUpperInvariant(), 340, y, 1.2f, sel ? Accent : Text);
                    for (int slot = 0; slot < 2; slot++)
                    {
                        bool waiting = game.Rebinding && sel && game.RebindSlot == slot;
                        bool slotSel = sel && game.RebindSlot == slot;
                        string label = waiting ? "PRESS A KEY" : map.Get(action, slot).IsNone ? "-" : map.Get(action, slot).Label;
                        if (slotSel) _s.Frame(625 + slot * 140, y - 2, 130, 30, 2, Accent);
                        Write(label, 690 + slot * 140, y, 1.1f, waiting ? Accent : Text, .5f);
                    }
                    Write(HikeControls.PadLabel(action), 940, y, 1.1f, Dim, .5f);
                }
                else Write(i == HikeControls.Actions.Length ? "RESET DEFAULTS" : "BACK", 640, y, 1.2f, sel ? Accent : Text, .5f);
            }
            Footer(game, game.Rebinding ? "PRESS THE NEW KEY    ESC  CANCEL" : Hint(game, "W S  CHOOSE    A D  KEY 1 / KEY 2    ENTER  REBIND    ESC  BACK", "THE PAD LAYOUT IS FIXED    B  BACK"));
        }

        private void Shop(HikeGame game)
        {
            _s.Rect(0, 0, 1280, 720, new Color(0, 0, 0, 150));
            Box(330, 150, 620, 400);
            var shop = HikeShops.Of(game.ShopKind);
            var wares = shop.Wares;
            Write(shop.Title, 640, 166, 2f, Accent, .5f);
            Write($"COINS  {game.Progress.Coins}", 920, 220, 1.2f, Text, 1f);
            float rowH = wares.Length > 4 ? 50 : 66;
            for (int i = 0; i <= wares.Length; i++)
            {
                float y = 250 + i * rowH;
                bool sel = i == game.MenuIndex;
                if (sel) _s.Rect(350, y - 6, 580, rowH - 8, new Color(255, 196, 90, 45));
                if (i == wares.Length) { Write("LEAVE", 640, y + 6, 1.4f, sel ? Accent : Text, .5f); continue; }
                var w = wares[i];
                bool owned = w.Owned(game.Progress);
                string status = w.Wear != null && owned ? (w.Worn(game.Progress) ? "WEARING" : "PUT ON")
                    : w.Repeat ? (owned ? "FULL" : w.Price + " COINS") : owned ? "SOLD" : w.Price + " COINS";
                bool dim = owned && w.Wear == null;
                Write(w.Name, 370, y, 1.3f, dim ? Dim : sel ? Accent : Text);
                Write(game.Keys(w.Text), 370, y + 24, .95f, Dim);
                Write(status, 910, y + 6, 1.25f, dim ? Dim : owned || game.Progress.Coins >= w.Price ? Good : new Color(230, 120, 110), 1f);
            }
            Footer(game, Hint(game, "W S  CHOOSE    ENTER  BUY    ESC  LEAVE", "D-PAD  CHOOSE    A  BUY    B  LEAVE"));
        }

        private void Fishing(HikeGame game)
        {
            Box(390, 470, 500, 150);
            Write("FISHING", 410, 480, 1.4f, Accent);
            Write($"CAUGHT {game.Progress.FishCaught}", 870, 482, 1.1f, Text, 1f);
            float x = 420, y = 540, w = 440, h = 26;
            if (game.FishPhase == 0)
            {
                string dots = new string('.', 1 + (int)(game.ModeTime * 2f) % 3);
                Write("WAITING FOR A BITE" + dots, 640, 545, 1.3f, Text, .5f);
            }
            else
            {
                _s.Rect(x, y, w, h, new Color(50, 60, 76));
                _s.Rect(x + game.Needle.ZoneStart * w, y, (game.Needle.ZoneEnd - game.Needle.ZoneStart) * w, h, new Color(90, 190, 110));
                _s.Rect(x + game.Needle.Position * w - 2, y - 6, 4, h + 12, Text);
                if (game.FishPhase == 1) Write("A BITE. PRESS " + game.Controls.Prompt(HikeControls.Jump) + " IN THE GREEN", 640, 576, 1.1f, Accent, .5f);
                else Write(game.FishResult, 640, 576, 1.2f, game.FishResult == "IT GOT AWAY" ? new Color(230, 140, 120) : Good, .5f);
            }
            Footer(game, Hint(game, "ESC  STOP FISHING", "B  STOP FISHING"));
        }

        // ------------------------------------------------------------------ map

        private void Map(World world, HikeGame game)
        {
            var t = game.Terrain;
            _s.Rect(0, 0, 1280, 720, new Color(12, 16, 24, 235));
            // Fit the whole island left of the side panel.
            float scale = MathF.Floor(Math.Min(900f / t.TilesWide, 560f / t.TilesHigh) * 4f) / 4f;
            float ox = 40f, oy = 90f + (560f - t.TilesHigh * scale) / 2f;
            Write("MAP", 40, 30, 2f, Accent);
            Write($"{(int)MathF.Round(game.Discovery.Fraction * 100f)}% EXPLORED", 930, 40, 1.2f, Text, 1f);
            Write($"DAY {game.DaysPassed + 1}  {ECS_Base.Mechanics.DayCycle.Data.TimeOfDay.PartOfDay(game.TimeOfDay)}", 930, 64, 1f, Dim, 1f);
            _s.Rect(ox - 6, oy - 6, t.TilesWide * scale + 12, t.TilesHigh * scale + 12, new Color(30, 38, 52));
            for (int ty = 0; ty < t.TilesHigh; ty++)
                for (int tx = 0; tx < t.TilesWide; tx++)
                {
                    float wx = tx * HikeTerrain.TileSize + 16, wy = ty * HikeTerrain.TileSize + 16;
                    if (!game.Discovery.IsSeenAt(wx, wy)) continue;
                    var tile = t.TileAt(tx, ty);
                    Color c;
                    if (tile == HikeTile.Water) c = new Color(60, 120, 180);
                    else if (HikeLegend.IsSolidTile(tile)) c = tile == HikeTile.CrackFloor || tile == HikeTile.CrackWall ? new Color(200, 170, 120) : HikeLegend.IsSolidTile(t.TileAt(tx, ty - 1)) ? HikeShapes.Darken(HikeContent.RockAt(ty, t.TilesHigh), .15f) : HikeContent.RegionAt(tx, ty).Top;
                    else if (tile == HikeTile.OneWay) c = new Color(170, 120, 80);
                    else c = t.IsCovered(tx, ty) ? new Color(46, 44, 50) : new Color(64, 80, 104);
                    _s.Rect(ox + tx * scale, oy + ty * scale, scale, scale, c);
                }

            Vector2 M(Vector2 worldPos) => new Vector2(ox + worldPos.X / HikeTerrain.TileSize * scale, oy + worldPos.Y / HikeTerrain.TileSize * scale);
            var p = game.Progress;
            _mapLabels.Clear();
            foreach (var spot in t.Markers)
            {
                var at = M(spot.Foot - new Vector2(0, 8));
                bool seen = game.Discovery.IsSeenAt(spot.Center.X, spot.Center.Y);
                switch (spot.Kind)
                {
                    case HikeMarker.Bench:
                        if (!seen) break;
                        bool lit = p.Campfires.Contains(spot.Id);
                        _s.Tri(at + new Vector2(0, 5), 11f, 12f, lit ? new Color(255, 150, 60) : new Color(140, 110, 90));
                        break;
                    case HikeMarker.Npc:
                        int id = HikeLegend.NpcId(spot.Char);
                        if (!p.Has(HikeFlags.Met(id)) && !seen) break;
                        var npc = HikeContent.Npc(id);
                        _s.Circ(at, 5f, npc.Body);
                        _s.Frame(at.X - 5, at.Y - 5, 10, 10, 1, Color.White * .6f);
                        if (HikeContent.Talk(id, p).HasNews) _s.Circ(at + new Vector2(6, -6), 3.5f, Accent);
                        break;
                    case HikeMarker.Summit:
                        HikeActorPainter.Flag(_s, at + new Vector2(0, 8), new Color(214, 58, 48), game.Time, 16f);
                        break;
                    case HikeMarker.Seed:
                        if (p.Has(HikeFlags.CompassBought) && !p.Collected.Contains(spot.Id)) _s.Circ(at, 4f, new Color(255, 210, 80));
                        break;
                    case HikeMarker.Spool:
                        if (p.Has(HikeFlags.SpoolAsked) && !p.Has(HikeFlags.SpoolCarried) && !p.Has(HikeFlags.SpoolDelivered)) Pin(at, "SPOOL");
                        break;
                    case HikeMarker.Kite:
                        if (p.Has(HikeFlags.KiteAsked) && !p.Has(HikeFlags.KiteCarried) && !p.Has(HikeFlags.KiteDelivered)) Pin(at, "KITE");
                        break;
                    case HikeMarker.Bell:
                        if (p.Has(HikeFlags.BellAsked) && !p.Has(HikeFlags.BellCarried) && !p.Has(HikeFlags.BellDelivered)) Pin(at, "BELL");
                        break;
                    case HikeMarker.Cairn:
                        if (!seen) break;
                        _s.Tri(at + new Vector2(0, 4), 7f, 8f, p.Collected.Contains(spot.Id) ? new Color(250, 220, 120) : new Color(190, 186, 176));
                        break;
                    case HikeMarker.Lookout:
                        if (!seen) break;
                        _s.Rect(at.X - 4, at.Y, 8, 2.5f, p.Collected.Contains(spot.Id) ? new Color(250, 220, 120) : new Color(190, 150, 110));
                        break;
                    case HikeMarker.Landmark:
                        if (!seen) break;
                        _s.Circ(at, 3.5f, new Color(255, 248, 230));
                        MapLabel(HikeContent.LandmarkName(spot), at + new Vector2(0, -14), .75f, new Color(255, 248, 230));
                        break;
                    case HikeMarker.Lens:
                        if (p.Has(HikeFlags.Met(14)) && !p.Collected.Contains(spot.Id) && !p.Has(HikeFlags.LensesDone)) Pin(at, "LENS");
                        break;
                }
            }
            if (game.HasPlayer && (int)(game.Time * 3f) % 3 != 0)
            {
                var at = M(game.PlayerBody.Center);
                _s.Circ(at, 6f, Color.White);
                _s.Circ(at, 4f, HikeActorPainter.Scarf);
            }

            // Side panel: stats and campfire travel.
            float px = 960;
            Box(px, 90, 290, 504);
            Write("PROGRESS", px + 16, 102, 1.3f, Accent);
            int seedsFound = p.Seeds;
            Write($"SUNSEEDS  {seedsFound} OF {HikeContent.SeedTotal(t)}", px + 16, 134, 1.1f, Text);
            Write($"STAMINA  {p.Segments}", px + 16, 158, 1.1f, Text);
            Write($"GEAR  {HikeContent.GearOrder.Count(g => p.HasGear(HikeContent.AbilityOf(g)))} OF 5", px + 16, 182, 1.1f, Text);
            Write($"COINS  {p.Coins}", px + 16, 206, 1.1f, Text);
            Write($"CAMPFIRES  {p.Campfires.Count} OF {t.Markers.Count(m => m.Kind == HikeMarker.Bench)}", px + 16, 230, 1.1f, Text);
            var here = HikeFlowSystem.CampfireHere(game);
            if (here != null)
            {
                Write("TRAVEL", px + 16, 274, 1.3f, Accent);
                var fires = HikeFlowSystem.TravelTargets(game);
                const int rows = 11;
                int first = Math.Clamp(game.MenuIndex - rows / 2, 0, Math.Max(0, fires.Count - rows));
                for (int i = first; i < Math.Min(fires.Count, first + rows); i++)
                {
                    bool sel = i == game.MenuIndex;
                    float ry = 302 + (i - first) * 26;
                    if (sel) _s.Rect(px + 10, ry, 270, 25, new Color(255, 196, 90, 50));
                    string name = HikeContent.CampfireName(fires[i]) + (fires[i].Id == here ? "  (HERE)" : "");
                    Write(name, px + 20, ry + 4, .9f, sel ? Accent : Text);
                    if (sel) { var at = M(fires[i].Foot - new Vector2(0, 8)); _s.Frame(at.X - 8, at.Y - 8, 16, 16, 2, Accent); }
                }
            }
            else Write("REST AT A CAMPFIRE TO TRAVEL", px + 16, 274, 1f, Dim);
            Footer(game, here != null ? Hint(game, "W S  CHOOSE    ENTER  TRAVEL    M  CLOSE", "D-PAD  CHOOSE    A  TRAVEL    B  CLOSE")
                : Hint(game, game.Controls.Prompt(HikeControls.Map) + "  CLOSE", "B  CLOSE"));
        }

        private void Pin(Vector2 at, string label)
        {
            float bob = MathF.Sin(Environment.TickCount / 300f) * 1.5f;
            _s.Circ(at + new Vector2(0, -6 + bob), 5f, Accent);
            _s.Tri(at + new Vector2(0, 2 + bob), 6f, 6f, Accent, MathF.PI);
            MapLabel(label, at + new Vector2(8 + Measure(label, .9f).X / 2f, -16), .9f, Accent);
        }

        /// <summary>Map labels placed this frame (so names never print over each other).</summary>
        private readonly System.Collections.Generic.List<Rectangle> _mapLabels = new System.Collections.Generic.List<Rectangle>();

        /// <summary>A map label centered on <paramref name="at"/>, moved up/down/sideways until it overlaps no earlier one.</summary>
        private void MapLabel(string text, Vector2 at, float scale, Color color)
        {
            var size = Measure(text, scale);
            var r = HikeLabelPlacer.Place(_mapLabels, new Rectangle((int)(at.X - size.X / 2f - 3), (int)(at.Y - 2), (int)size.X + 6, (int)size.Y + 2));
            _mapLabels.Add(r);
            _s.Rect(r.X, r.Y, r.Width, r.Height, new Color(12, 16, 24, 170));
            Write(text, r.X + r.Width / 2f, r.Y + 1, scale, color, .5f);
        }

        // ------------------------------------------------------------------ ending

        private void Ending(HikeGame game)
        {
            float bars = Math.Clamp(game.EndingTime / 1.5f, 0f, 1f) * 80f;
            _s.Rect(0, 0, 1280, bars, Color.Black);
            _s.Rect(0, 720 - bars, 1280, bars, Color.Black);
            float band = Math.Clamp((game.EndingTime - 1.5f) / 1f, 0f, 1f);
            if (band > 0f) _s.Rect(0, 500, 1280, 140, new Color(10, 14, 22, (int)(150 * band)));
            for (int i = 0; i < HikeContent.Ending.Length; i++)
            {
                float a = Math.Clamp((game.EndingTime - 2f - i * 2.2f) / 1f, 0f, 1f);
                Write(HikeContent.Ending[i], 640, 520 + i * 34, 1.4f, Text * a, .5f);
            }
            if (game.EndingTime < 3f) Write("THE SUMMIT", 640, 120, 3f, Accent * Math.Clamp(game.EndingTime, 0f, 1f), .5f);
        }

        private void Credits(HikeGame game)
        {
            _s.Rect(0, 0, 1280, 720, new Color(8, 10, 16, (int)(Math.Clamp(game.ModeTime, 0f, 1f) * 200)));
            float scroll = 720 - game.ModeTime * 55f;
            for (int i = 0; i < HikeContent.Credits.Length; i++)
            {
                float y = scroll + i * 44;
                if (y < -60 || y > 740) continue;
                Write(HikeContent.Credits[i], 640, y, i == 0 ? 3f : 1.4f, i == 0 ? Accent : Text, .5f);
            }
            var p = game.Progress;
            float sy = scroll + HikeContent.Credits.Length * 44 + 40;
            Write($"TIME {(int)(p.PlayTime / 60)}:{(int)(p.PlayTime % 60):00}    SUNSEEDS {p.Seeds} OF {HikeContent.SeedTotal(game.Terrain)}    MAP {(int)MathF.Round(game.Discovery.Fraction * 100f)}%", 640, Math.Max(sy, 330), 1.2f, Accent, .5f);
        }

        public void Dispose()
        {
            _s.Dispose();
            _batch.Dispose();
        }
    }
}
