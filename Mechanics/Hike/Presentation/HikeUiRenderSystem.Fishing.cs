using System;
using ECS_Base.Mechanics.Fishing.Data;
using ECS_Base.Mechanics.Hike.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4 fishing HUD: power meter, tension meter, pop-ups over the bobber, the catch card, prompts.</summary>
    public sealed partial class HikeUiRenderSystem
    {
        private static readonly Color Danger = new Color(240, 100, 80);

        private void Fishing(HikeGame game)
        {
            var f = game.Fishing;
            if (f == null) return;
            var p = game.Progress;

            // Corner tag: where, and what you've caught.
            Box(980, 104, 284, 58);
            Write("FISHING", 996, 112, 1.2f, Accent);
            Write(game.FishRegion, 1248, 114, .9f, Dim, 1f);
            Write(p.Has(HikeFlags.FishingDone) ? $"CAUGHT {p.FishCaught}" : $"FOR FERRIS {Math.Min(p.FishCaught, HikeTuning.FishNeeded)} OF {HikeTuning.FishNeeded}", 996, 136, 1f, Text);

            string jump = game.Controls.Prompt(HikeControls.Jump);
            string hint = f.State switch
            {
                FishingState.Aiming => $"{game.Controls.Prompt(HikeControls.Up)} {game.Controls.Prompt(HikeControls.Down)}  AIM      HOLD {jump}  CHARGE, LET GO TO CAST",
                FishingState.Charging => $"LET GO OF {jump} TO CAST",
                FishingState.Flying => "",
                FishingState.Waiting => $"WAIT FOR THE FLOAT TO GO UNDER, THEN PRESS {jump}      TAP {jump}  TWITCH THE LURE",
                FishingState.Hooked => $"HOLD {jump}  REEL      LET GO WHEN IT PULLS",
                _ => "",
            };

            // Power meter beside Moss while charging (and empty while aiming, so it's clear what's coming).
            if (game.HasPlayer && f.State is FishingState.Aiming or FishingState.Charging)
            {
                var at = ToScreen(game, game.PlayerBody.Center) + new Vector2(-f.Facing * 46f - 9f, -70f);
                Box(at.X, at.Y, 18, 92);
                float fill = f.State == FishingState.Charging ? f.Power : 0f;
                for (int i = 0; i < 8; i++)
                {
                    bool on = fill * 8f > i + .25f;
                    var c = Color.Lerp(new Color(120, 200, 120), new Color(255, 196, 90), i / 7f);
                    _s.Rect(at.X + 4, at.Y + 84 - (i + 1) * 10, 10, 8, on ? c : new Color(50, 56, 66));
                }
                Write("POWER", at.X + 9, at.Y + 94, .75f, Dim, .5f);
            }

            // Tension meter while a fish is on.
            if (f.State == FishingState.Hooked)
            {
                float x = 440, y = 56, w = 400, h = 22;
                Box(x - 16, y - 40, w + 32, 96);
                Write("TENSION", x, y - 32, 1f, Text);
                bool warn = f.Fight != FightPhase.Calm;
                if (warn) Write(f.Fight == FightPhase.Tell ? "IT'S ABOUT TO PULL" : "IT'S PULLING!", x + w, y - 32, 1f, Danger, 1f);
                else if (f.Slack01 > .25f) Write("SLACK! REEL IN", x + w, y - 32, 1f, Accent, 1f);
                _s.Rect(x, y, w, h, new Color(40, 46, 58));
                // Slack band on the left, safe band, danger band on the right.
                _s.Rect(x, y, w * f.Tuning.SlackLevel, h, new Color(110, 100, 60));
                _s.Rect(x + w * f.Tuning.SlackLevel, y, w * (.85f - f.Tuning.SlackLevel), h, new Color(70, 130, 90));
                _s.Rect(x + w * .85f, y, w * .15f, h, new Color(150, 60, 50));
                float t = Math.Clamp(f.Tension, 0f, 1f);
                bool flash = f.Snap01 > 0f && (int)(game.Time * 12f) % 2 == 0;
                _s.Rect(x + t * w - 3, y - 6, 6, h + 12, flash ? Danger : Text);
                // How far the fish still is.
                Write("LINE OUT", x, y + 30, .9f, Dim);
                for (int i = 0; i < 10; i++)
                    _s.Rect(x + 90 + i * 20, y + 32, 16, 10, f.Distance01 * 10f > i ? new Color(140, 190, 230) : new Color(50, 56, 66));
            }

            // Pop-up over the bobber.
            if (game.FishPopTime > 0f && !string.IsNullOrEmpty(game.FishPop) && f.LureOut)
            {
                var at = ToScreen(game, f.Lure) + new Vector2(0, -46f - (1f - game.FishPopTime) * 16f);
                bool good = game.FishPop is "BITE!" or "HOOKED!";
                Write(game.FishPop, at.X, at.Y, 1.3f, (good ? Accent : game.FishPop == "NIBBLE" ? Text : Danger) * Math.Min(1f, game.FishPopTime * 3f), .5f);
            }

            // Catch / loss card.
            if (game.FishResultTime > 0f)
            {
                float a = Math.Min(1f, (game.FishResultLength - game.FishResultTime) * 5f);
                var fish = game.FishResultFish;
                float bw = fish != null ? 660 : 460, bh = fish != null ? 160 : 90;
                float bx = 640 - bw / 2f, by = 250;
                Box(bx, by, bw, bh, new Color(24, 30, 40, (int)(230 * a)));
                if (fish != null)
                {
                    FishIcon(new Vector2(bx + 80, by + 80), fish, 110f / (HikeFish.ShadowLength((fish.MinSize + fish.MaxSize) * .5f) * 1.35f), true);
                    Write(game.FishResultTitle, bx + 160, by + 22, 1.5f, Accent * a);
                    Write(game.FishResultLine, bx + 160, by + 60, 1.1f, Text * a);
                    Paragraph(fish.Text, bx + 160, by + 94, bw - 180, .95f, Dim * a, 22);
                    if (game.FishResultNew)
                    {
                        _s.Rect(bx + bw - 86, by - 14, 74, 28, Accent * a);
                        Write("NEW!", bx + bw - 49, by - 10, 1.1f, new Color(60, 30, 10) * a, .5f, false);
                    }
                }
                else
                {
                    Write(game.FishResultTitle, 640, by + 16, 1.5f, Danger * a, .5f);
                    Write(game.FishResultLine, 640, by + 54, 1f, Text * a, .5f);
                }
            }
            else if (hint.Length > 0) Write(hint, 640, 650, 1.05f, Text, .5f);

            Footer(game, f.State == FishingState.Hooked ? "" : Hint(game, "ESC  STOP FISHING", "B  STOP FISHING"));
        }

        /// <summary>A fish drawn from the side (for the catch card and the journal); unknown = a dark silhouette.</summary>
        private void FishIcon(Vector2 c, HikeFishInfo fish, float scale, bool known)
        {
            float len = HikeFish.ShadowLength((fish.MinSize + fish.MaxSize) * .5f) * scale;
            float h = len * .38f;
            var body = known ? FishColor(fish) : new Color(30, 34, 44);
            var belly = known ? HikeShapes.Lighten(body, .45f) : new Color(36, 40, 52);
            float tail = len * .34f;
            _s.Tri(c + new Vector2(-(len * .5f + tail - 2f), 0), h * 1.05f, tail, HikeShapes.Darken(body, .15f), MathF.PI / 2f);
            _s.Ellipse(c, len * .5f, h * .5f, body);
            _s.Ellipse(c + new Vector2(len * .05f, h * .14f), len * .38f, h * .26f, belly);
            _s.Tri(c + new Vector2(-len * .05f, -h * .4f), len * .3f, h * .45f, HikeShapes.Darken(body, .2f));
            if (known) _s.Circ(c + new Vector2(len * .3f, -h * .08f), Math.Max(1.5f, h * .1f), new Color(20, 20, 30));
            else Write("?", c.X, c.Y - 12 * scale / 2.6f, 1.2f, Dim, .5f, false);
        }

        private static Color FishColor(HikeFishInfo f) => f.Id switch
        {
            "silverside" => new Color(190, 200, 210),
            "flounder" => new Color(170, 140, 100),
            "perch" => new Color(120, 160, 90),
            "mooneel" => new Color(200, 200, 230),
            "kingfin" => new Color(220, 170, 60),
            "minnow" => new Color(160, 180, 170),
            "trout" => new Color(150, 130, 110),
            "frostpike" => new Color(170, 210, 240),
            "cavefish" => new Color(230, 220, 214),
            "glowloach" => new Color(140, 230, 170),
            "springgar" => new Color(110, 150, 150),
            "blindcarp" => new Color(160, 150, 170),
            "goby" => new Color(200, 150, 110),
            "gurnard" => new Color(200, 90, 80),
            _ => new Color(140, 170, 200),
        };
    }
}
