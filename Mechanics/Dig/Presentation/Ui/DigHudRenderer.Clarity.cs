using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>The clarity pass's HUD (2026-12-13): screen-edge tremor dust, the pocket hint, first-sighting callout
    /// tags and pickup popups, all in Dig's own stencil style.</summary>
    public sealed partial class DigHudRenderer
    {
        private static readonly Color Dust = new Color(196, 160, 118);
        private static readonly Color DustDark = new Color(54, 40, 30);

        private void Clarity(World world, DigRunComponent run, Vector2 playerCenter, DigAidView aids)
        {
            EdgeDust(world, run.Time);
            CaveInFront(world, run.Time);
            foreach (var hint in DigClaritySystem.PocketHints(world, playerCenter, aids.PocketRange)) PocketHint(world, hint);
            Popups(world);
            Callout(world);
            TremorBanner(world, run.Time);
        }

        /// <summary>While the mine starts shaking (warning, until the first slab is down): a big hazard banner.</summary>
        private void TremorBanner(World world, float time)
        {
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                bool show = t.Phase == DigTremorPhase.Warning || (t.Phase == DigTremorPhase.Falling && t.SinceStart < DigReasonsRules.TremorWarning + 2.5f);
                if (!show) return;
                float alpha = Math.Min(1f, t.SinceStart * 4f);
                string text = DigTremorPressure.BannerText(t.Style);
                var size = DigPixelFont.Measure(text, 3);
                int shake = ((int)(time * 30f) & 1) == 0 ? 1 : -1;
                var r = new Rectangle((int)(640 - size.X / 2 - 40) + shake, 158, (int)size.X + 80, (int)size.Y + 20);
                _ui.Rect(new Rectangle(r.X + 4, r.Y + 4, r.Width, r.Height), DigUiPalette.Shadow * (0.7f * alpha));
                _ui.Rect(r, DigUiPalette.Edge * alpha);
                _ui.Hazard(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), alpha, 3);
                var label = new Rectangle(r.X + 24, r.Y + 4, r.Width - 48, r.Height - 8);
                _ui.Rect(label, DigUiPalette.Edge * alpha);
                bool flash = ((int)(time * 4f) & 1) == 0;
                _ui.Rect(new Rectangle(label.X + 2, label.Y + 2, label.Width - 4, label.Height - 4), (flash ? new Color(120, 24, 16) : DigUiPalette.HazardDark) * alpha);
                _ui.TextCentered(text, label.Center.ToVector2(), (flash ? Color.White : DigUiPalette.Amber) * alpha, 3);
                return;
            }
        }

        /// <summary>
        /// Rockfall C (CAVE-IN FRONT): the front drawn over the world (a dark band of settling dust behind a bright edge)
        /// and a gauge of how far behind the player it is (red when close, flashing when the player is inside it).
        /// </summary>
        private void CaveInFront(World world, float time)
        {
            if (!DigTremorPressure.TryGetFront(world, out var t, out float gap)) return;
            if (t.Style == DigTremorStyle.CaveIn) { CaveInDust(world, t, gap, time); return; }
            var axis = t.FrontAxis;
            var side = new Vector2(-axis.Y, axis.X);
            var view = CameraSystem.ScreenToWorld(world, new Vector2(640f, 360f));
            float lateral = Vector2.Dot(view - t.FrontLift, side);
            Vector2 P(float along, float lat) => CameraSystem.WorldToScreen(world, t.FrontLift + axis * along + side * lat);
            const float Step = 6f, Reach = 1200f;
            for (int k = 15; k >= 0; k--)
            {
                float along = t.FrontAt - k * Step;
                var a = P(along, lateral - Reach);
                var b = P(along, lateral + Reach);
                float thick = Vector2.Distance(P(along, lateral), P(along - Step, lateral)) + 1f;
                _ui.Line(a, b, thick, DustDark * (0.55f - k * 0.025f));
            }
            bool flicker = ((int)(time * 12f) & 1) == 0;
            _ui.Line(P(t.FrontAt, lateral - Reach), P(t.FrontAt, lateral + Reach), 4f, (flicker ? Dust : new Color(230, 200, 150)) * 0.9f);

            // Gauge: CAVE-IN and the distance, bottom centre.
            bool caught = gap < 0f;
            bool close = gap < DigTremorRules.FrontCloseDistance;
            var r = new Rectangle(640 - 170, 612, 340, 40);
            _ui.Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * 0.7f);
            _ui.Rect(r, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), caught && flicker ? new Color(120, 24, 16) : DigUiPalette.HazardDark);
            string label = caught ? "INSIDE THE CAVE-IN" : $"CAVE-IN {DigBiomes.Metres(gap)}M BEHIND";
            _ui.Text(label, new Vector2(r.X + 12, r.Y + 6), caught || close ? Color.White : DigUiPalette.Amber, 2);
            float fraction = caught ? 0f : Math.Clamp(gap / 240f, 0f, 1f);
            _ui.Gauge(new Rectangle(r.X + 12, r.Y + 26, r.Width - 24, 8), fraction, close ? new Color(220, 60, 40) : DigUiPalette.Amber, 12);
        }

        /// <summary>
        /// Rockfall D (CAVE-IN): dust over the world from <see cref="DigCaveInRules.Fog"/> (thickening toward the line,
        /// thinner over the pour band so falling rock shows through, clearing over the refilled rock), a ragged bright
        /// edge on the line, whole-screen haze while the player is inside the dust, and the distance gauge with 1-3
        /// speed chevrons.
        /// </summary>
        private void CaveInDust(World world, DigTremorComponent t, float gap, float time)
        {
            var axis = t.FrontAxis;
            var side = new Vector2(-axis.Y, axis.X);
            var view = CameraSystem.ScreenToWorld(world, new Vector2(640f, 360f));
            float lateral = Vector2.Dot(view - t.FrontLift, side);
            Vector2 P(float along, float lat) => CameraSystem.WorldToScreen(world, t.FrontLift + axis * along + side * lat);
            // Smooth dust bands (screen rects, 2 world px deep, no seams); the drifting grit is particles (DigTremorPressure).
            const float Step = 2f, Reach = 1400f; // the row spans the whole view at any zoom
            float from = t.FrontAt - DigCaveInRules.CaveSettleDepth - DigCaveInRules.CaveDustClear;
            float to = t.FrontAt + DigCaveInRules.CaveFogAhead;
            Rectangle Band(float a0, float a1, float l0, float l1)
            {
                var p = P(a0, l0);
                var q = P(a1, l1);
                // Rounded edges, so neighbouring bands share an edge exactly (no overlap seams).
                int x0 = (int)MathF.Round(Math.Min(p.X, q.X)), y0 = (int)MathF.Round(Math.Min(p.Y, q.Y));
                int x1 = (int)MathF.Round(Math.Max(p.X, q.X)), y1 = (int)MathF.Round(Math.Max(p.Y, q.Y));
                return new Rectangle(x0, y0, x1 - x0, y1 - y0);
            }
            for (float along = from; along < to; along += Step)
            {
                float fog = DigCaveInRules.Fog(along + Step * 0.5f - t.FrontAt);
                if (fog <= 0.01f) continue;
                var band = Band(along, along + Step, lateral - Reach, lateral + Reach);
                if (band.Width <= 0 || band.Height <= 0) continue;
                _ui.Rect(band, Color.Lerp(DustDark, Dust, along > t.FrontAt ? 0.5f : 0.2f) * fog);
            }
            // The line: a ragged lighter edge (rock face breaking).
            const float Seg = 6f;
            for (float lat = lateral - Reach; lat < lateral + Reach; lat += Seg)
            {
                uint h = (uint)((int)MathF.Floor(lat / Seg) * 2654435761u) ^ (uint)((int)(time * 10f) * 40503);
                float jag = ((h >> 8) & 7) - 3f;
                _ui.Line(P(t.FrontAt + jag, lat), P(t.FrontAt + jag, lat + Seg), 3f, new Color(210, 180, 140) * 0.75f);
            }
            if (gap < DigCaveInRules.CaveFogAhead)
            {
                float haze = DigCaveInRules.CaveHazeMax * Math.Clamp(1f - gap / DigCaveInRules.CaveFogAhead, 0f, 1f);
                _ui.Rect(new Rectangle(0, 0, 1280, 720), Dust * haze);
            }

            // Gauge: CAVE-IN, the distance and the speed, bottom centre.
            bool flicker = ((int)(time * 12f) & 1) == 0;
            bool caught = gap < 0f;
            bool close = gap < DigCaveInRules.CaveCloseDistance;
            var r = new Rectangle(640 - 170, 612, 340, 40);
            _ui.Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * 0.7f);
            _ui.Rect(r, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), caught && flicker ? new Color(120, 24, 16) : DigUiPalette.HazardDark);
            string label = caught ? "INSIDE THE CAVE-IN" : $"CAVE-IN {DigBiomes.Metres(gap)}M ABOVE";
            _ui.Text(label, new Vector2(r.X + 12, r.Y + 6), caught || close ? Color.White : DigUiPalette.Amber, 2);
            int tier = DigCaveInRules.SpeedTier(t.FrontSpeed);
            for (int i = 0; i < 3; i++)
            {
                var a = new Vector2(r.Right - 52 + i * 13, r.Y + 8);
                var col = i < tier ? (tier == 3 ? new Color(220, 60, 40) : DigUiPalette.Amber) : DigUiPalette.Edge;
                _ui.Line(a, a + new Vector2(6, 6), 3f, col);
                _ui.Line(a + new Vector2(6, 6), a + new Vector2(0, 12), 3f, col);
            }
            float fraction = caught ? 0f : Math.Clamp(gap / DigCaveInRules.CaveGaugeRange, 0f, 1f);
            _ui.Gauge(new Rectangle(r.X + 12, r.Y + 26, r.Width - 24, 8), fraction, close ? new Color(220, 60, 40) : DigUiPalette.Amber, 12);
        }

        /// <summary>Tremor dust at the screen edges: dark bands breathing in from the top and sides, grit falling.</summary>
        private void EdgeDust(World world, float time)
        {
            float k = DigTremorPressure.EdgeDust(world);
            if (k <= 0.01f) return;
            int band = (int)(18 + 46 * k + MathF.Sin(time * 18f) * 6f * k);
            for (int i = 0; i < 5; i++)
            {
                int h = band - i * band / 5;
                var c = Color.Lerp(DustDark, Dust, i / 6f) * (0.2f * k);
                _ui.Rect(new Rectangle(0, 0, 1280, h), c);
                _ui.Rect(new Rectangle(0, 0, h * 2 / 3, 720), c);
                _ui.Rect(new Rectangle(1280 - h * 2 / 3, 0, h * 2 / 3, 720), c);
                _ui.Rect(new Rectangle(0, 720 - h / 3, 1280, h / 3), c * 0.6f);
            }
            int specks = (int)(140 * k);
            for (int i = 0; i < specks; i++)
            {
                uint hsh = (uint)(i * 2654435761u);
                float fx = (hsh & 0xffff) / 65535f;
                float speed = 120f + ((hsh >> 16) & 0xff) * 1.2f;
                float fall = (time * speed + ((hsh >> 8) & 0x3ff)) % 260f;
                int size = 3 + (int)((hsh >> 24) & 3);
                float x, y;
                if ((i & 3) == 0) { x = (i & 4) == 0 ? 4f + fx * 40f : 1236f + fx * 40f; y = fall * 2.6f; }
                else { x = fx * 1280f; y = fall * 0.7f; }
                var c = ((i & 1) == 0 ? Dust : DustDark) * Math.Min(1f, k * 1.4f) * (1f - fall / 300f);
                _ui.Rect(new Rectangle((int)x, (int)y, size, size), c);
            }
        }

        /// <summary>A pocket with ore left (scanner ping / dev view only): a value tag over it on screen, an arrow at the edge off screen.</summary>
        private void PocketHint(World world, DigPocketHint hint)
        {
            var color = hint.Kind == DigPocketKind.HardShell ? DigClarityRules.Gem : DigClarityRules.Vein;
            var screen = CameraSystem.WorldToScreen(world, hint.Center);
            string label = hint.Label;
            if (DigClaritySystem.OnScreen(world, hint.Center))
            {
                // While its callout is up, the callout names it.
                if (DigClaritySystem.TryActiveCallout(world, out var active) && active.TargetId == hint.PocketId) return;
                // While the miner is digging it out, the pickup popups tell the story (the tag would cover them).
                if (hint.Distance < DigClarityRules.HintHideNear) return;
                var r = DigClarityLayout.ValueTag(screen, label, UIScaling.Scale);
                int bob = (int)MathF.Round(MathF.Sin(Environment.TickCount64 / 260f) * 2f);
                r.Y += bob;
                Leader(new Vector2(r.Center.X, r.Bottom), screen, color * 0.7f);
                _ui.Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * 0.6f);
                _ui.Rect(r, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.HazardDark);
                Diamond(new Vector2(r.X + 12, r.Center.Y), color);
                _ui.Text(label, new Vector2(r.X + 22, r.Y + 5), color, 2);
                return;
            }
            var area = new Rectangle(30, 110, 1220, 500);
            var center = new Vector2(640, 360);
            var dir = screen - center;
            if (dir.LengthSquared() < 1f) return;
            dir.Normalize();
            float t = Math.Min(area.Width / 2f / Math.Max(0.001f, Math.Abs(dir.X)), area.Height / 2f / Math.Max(0.001f, Math.Abs(dir.Y)));
            var edge = center + dir * t;
            var perp = new Vector2(-dir.Y, dir.X);
            float pulse = 0.75f + 0.25f * MathF.Sin(Environment.TickCount64 / 200f);
            for (int pass = 0; pass < 2; pass++)
            {
                Color c = pass == 0 ? DigUiPalette.Edge : color * pulse;
                float w = pass == 0 ? 8f : 5f;
                _ui.Line(edge - dir * 12f + perp * 11f, edge, w, c);
                _ui.Line(edge - dir * 12f - perp * 11f, edge, w, c);
            }
            int metres = (int)MathF.Round(hint.Distance / DigBiomes.PixelsPerMetre);
            string text = $"{label} {metres}M";
            var size = DigPixelFont.Measure(text, 2);
            var at = edge - dir * 44f;
            var tag = new Rectangle((int)(at.X - size.X / 2 - 8), (int)(at.Y - size.Y / 2 - 5), (int)size.X + 16, (int)size.Y + 10);
            tag.X = Math.Clamp(tag.X, 8, 1272 - tag.Width);
            _ui.Rect(tag, DigUiPalette.HazardDark * 0.85f);
            _ui.Text(text, new Vector2(tag.X + 8, tag.Y + 5), color, 2);
        }

        private void Diamond(Vector2 c, Color color)
        {
            for (int i = 0; i < 5; i++)
            {
                int w = i < 3 ? 1 + i * 2 : 1 + (4 - i) * 2;
                _ui.Rect(new Rectangle((int)c.X - w - 1, (int)c.Y - 6 + i * 3 - 1, w * 2 + 2, 5), DigUiPalette.Edge);
            }
            for (int i = 0; i < 5; i++)
            {
                int w = i < 3 ? 1 + i * 2 : 1 + (4 - i) * 2;
                _ui.Rect(new Rectangle((int)c.X - w, (int)c.Y - 6 + i * 3, w * 2, 3), i == 1 ? Color.White : color);
            }
        }

        private void Leader(Vector2 from, Vector2 to, Color color)
        {
            if (Vector2.Distance(from, to) < 6f) return;
            _ui.Line(from, to, 4f, DigUiPalette.Edge * 0.8f);
            _ui.Line(from, to, 2f, color);
            _ui.Rect(new Rectangle((int)to.X - 3, (int)to.Y - 3, 6, 6), DigUiPalette.Edge);
            _ui.Rect(new Rectangle((int)to.X - 2, (int)to.Y - 2, 4, 4), color);
        }

        /// <summary>"+12" rising over each pickup in the ore's colour (gems bigger), "-24" in red when gold is stolen.</summary>
        private void Popups(World world)
        {
            foreach (var e in world.Query<DigPopupComponent>())
            {
                var p = world.GetComponent<DigPopupComponent>(e);
                float life = p.Age / DigClarityRules.PopupLife;
                float alpha = life < 0.7f ? 1f : Math.Max(0f, 1f - (life - 0.7f) / 0.3f);
                var screen = CameraSystem.WorldToScreen(world, p.At) + new Vector2(0f, -18f - 46f * MathF.Sqrt(life));
                string text = p.Amount > 0 ? $"+{p.Amount}" : $"{p.Amount}";
                int scale = p.Kind == DigPopupKind.Gem || Math.Abs(p.Amount) >= 40 ? 4 : 3;
                if (p.Age < 0.12f) scale += 1; // pop in
                var color = DigClarityRules.PopupColor(p.Kind) * alpha;
                var size = DigPixelFont.Measure(text, scale);
                var at = new Vector2(screen.X - size.X / 2f, screen.Y - size.Y / 2f);
                var edge = DigUiPalette.Edge * alpha;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (dx != 0 || dy != 0) _ui.Font.Draw(_ui.Batch, text, at + new Vector2(dx * 2, dy * 2), edge, scale);
                _ui.Font.Draw(_ui.Batch, text, at, color, scale);
            }
        }

        /// <summary>The first-sighting callout: a stencil tag in the thing's colour with its name and job, a leader to it.</summary>
        private void Callout(World world)
        {
            if (!DigClaritySystem.TryActiveCallout(world, out var c)) return;
            float alpha = Math.Min(1f, c.Age / 0.2f) * Math.Min(1f, (DigClarityRules.CalloutTime - c.Age) / 0.5f);
            if (alpha <= 0f) return;
            var screen = CameraSystem.WorldToScreen(world, c.At);
            var size = DigClarityLayout.CalloutSize(c.Name, c.Job);
            var r = DigClarityLayout.CalloutTag(screen, size, UIScaling.Scale);
            int pop = c.Age < 0.15f ? (int)((0.15f - c.Age) * 40f) : 0;
            r.Y -= pop;
            var leaderFrom = new Vector2(r.Center.X, screen.Y < r.Y ? r.Y : r.Bottom);
            Leader(leaderFrom, screen, c.Color * alpha);
            _ui.Rect(new Rectangle(r.X + 4, r.Y + 4, r.Width, r.Height), DigUiPalette.Shadow * (0.7f * alpha));
            _ui.Rect(r, DigUiPalette.Edge * alpha);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.HazardDark * (0.96f * alpha));
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, DigClarityLayout.Stripe, r.Height - 4), c.Color * alpha);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 2), Color.White * (0.12f * alpha));
            int x = r.X + DigClarityLayout.Stripe + DigClarityLayout.Pad;
            _ui.Text(c.Name, new Vector2(x, r.Y + DigClarityLayout.Pad), c.Color * alpha, DigClarityLayout.NameScale);
            int nameH = (int)DigPixelFont.Measure(c.Name, DigClarityLayout.NameScale).Y;
            _ui.Text(c.Job, new Vector2(x, r.Y + DigClarityLayout.Pad + nameH + DigClarityLayout.LineGap), DigUiPalette.Ink * alpha, DigClarityLayout.JobScale);
        }

        /// <summary>The wrist's tremor countdown: "TREMORS IN 0:24" and one pip per 3 s left (the last three blink).</summary>
        private void TremorCountdown(Vector2 at, float right, float secondsLeft, Color amber, Color glow)
        {
            string text = $"TREMORS IN {Clock(secondsLeft)}";
            _ui.Font.Draw(_ui.Batch, text, at, amber, 2, glow);
            int pips = DigClarityRules.TremorPips, lit = DigTremorPressure.CountdownPips(secondsLeft);
            const int w = 8, gap = 3;
            int x0 = (int)right - pips * (w + gap) + gap;
            bool blink = ((int)(secondsLeft * 4f) & 1) == 0;
            for (int i = 0; i < pips; i++)
            {
                var pip = new Rectangle(x0 + i * (w + gap), (int)at.Y, w, 14);
                bool on = i < lit;
                Color c = !on ? DigUiPalette.AmberDim * 0.6f : lit <= 3 ? (blink ? DigUiPalette.Bad : amber) : amber;
                _ui.Rect(pip, c);
            }
        }
    }
}
