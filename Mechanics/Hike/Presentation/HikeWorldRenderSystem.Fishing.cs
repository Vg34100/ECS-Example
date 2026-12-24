using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Fishing.Data;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Round 4 fishing in the world: a little post at every fishing spot, fish shadows under the real water (drawn
    /// before the water so it tints them), and the rod, line, bobber and cast preview over it.
    /// </summary>
    public sealed partial class HikeWorldRenderSystem
    {
        private readonly Dictionary<string, int> _fishSpotFacing = new Dictionary<string, int>();

        private int FishSpotFacing(HikeTerrain t, HikeMarkerSpot spot)
        {
            if (_fishSpotFacing.TryGetValue(spot.Id, out int f)) return f;
            HikeFlowSystem.FishingWaterFor(t, spot, out f);
            _fishSpotFacing[spot.Id] = f;
            return f;
        }

        /// <summary>Fishing spot posts (a post with a fish sign, set back from the water so Moss stands in front of it).</summary>
        private void DrawFishingProps(HikeGame game)
        {
            var t = game.Terrain;
            float vw = 1280f / game.Zoom, vh = 720f / game.Zoom;
            foreach (var spot in t.Markers)
            {
                if (spot.Kind != HikeMarker.FishingSpot) continue;
                var f = spot.Foot;
                if (Math.Abs(f.X - game.Camera.X) > vw || Math.Abs(f.Y - game.Camera.Y) > vh) continue;
                int facing = FishSpotFacing(t, spot);
                var post = f + new Vector2(-facing * 11f, 0f);
                _s.Rect(post.X - 1.5f, post.Y - 18f, 3f, 18f, new Color(120, 84, 56));
                _s.Rect(post.X - 1.5f, post.Y - 18f, 1f, 18f, new Color(150, 110, 76));
                // The sign: a little fish.
                var sign = post + new Vector2(0, -20f);
                _s.Ellipse(sign, 6f, 3.2f, new Color(120, 190, 230));
                _s.Tri(sign + new Vector2(-facing * 9f, 0), 6f, 4f, new Color(120, 190, 230), facing * MathF.PI / 2f);
                _s.Circ(sign + new Vector2(facing * 3f, -.8f), .9f, new Color(30, 40, 60));
            }
        }

        /// <summary>Fish shadows: dark soft ellipses under the surface (drawn before the water layer tints them).</summary>
        private void DrawFishingUnder(HikeGame game)
        {
            var session = game.Mode == HikeMode.Fishing ? game.Fishing : null;
            if (session == null) return;
            foreach (var fish in session.Fish) DrawShadow(fish, session, game.Time, 1f);
        }

        private void DrawShadow(FishShadow fish, FishingSession session, float time, float strength)
        {
            float len = HikeFish.ShadowLength(fish.Size);
            float h = len * .36f;
            float alpha = strength * (fish.Mood switch { FishMood.Flee => .5f, FishMood.Hooked => .95f, _ => .8f });
            float wiggle = MathF.Sin(time * (fish.Mood == FishMood.Hooked ? 22f : 7f) + fish.Position.X * .1f);
            if (fish.Mood == FishMood.Hooked && session.Fight == FightPhase.Burst) wiggle *= 2f;
            var c = fish.Position + (fish.Mood == FishMood.Hooked && session.Fight != FightPhase.Calm ? new Vector2(wiggle * 1.5f, 0) : Vector2.Zero);
            var color = new Color(10, 28, 52) * alpha;
            int face = fish.Facing;
            _s.Ellipse(c, len * .5f + 2f, h * .5f + 1.5f, color * .35f);
            _s.Ellipse(c, len * .5f, h * .5f, color);
            float tail = len * .32f;
            _s.Tri(c + new Vector2(-face * (len * .5f + tail - 1f), wiggle * 1.5f), h * .9f, tail, color, face * MathF.PI / 2f);
        }

        /// <summary>Rod, line, bobber, the lure in flight and the aim preview.</summary>
        private void DrawFishingOver(World world, HikeGame game)
        {
            var session = game.Mode == HikeMode.Fishing ? game.Fishing : null;
            if (session == null || !game.HasPlayer) return;
            // A second, lighter shadow pass over the water tint so the fish read clearly as dark shapes under it.
            foreach (var fish in session.Fish) DrawShadow(fish, session, game.Time, .55f);
            var body = game.PlayerBody;
            int face = body.Facing;
            var hands = body.Center + new Vector2(face * 5f, -2f);
            var tip = session.RodTip;
            if (session.State == FishingState.Charging)
            {
                // Rod drawn back while charging.
                tip = body.Center + new Vector2(-face * 6f, -26f);
            }
            if (session.State == FishingState.Hooked)
            {
                var toward = session.Lure - tip;
                if (toward.LengthSquared() > 1f) tip += Vector2.Normalize(toward) * (4f + session.Tension * 6f);
            }
            _s.Line(hands, tip, 2f, new Color(110, 76, 48));
            _s.Line(hands + new Vector2(0, -1f), Vector2.Lerp(hands, tip, .5f) + new Vector2(0, -1f), 1f, new Color(160, 120, 80));

            // Aim preview: dots along the arc for the current power (a faint middle arc while aiming).
            if (session.State is FishingState.Aiming or FishingState.Charging)
            {
                float power = session.State == FishingState.Charging ? session.Power : .5f;
                float a = session.State == FishingState.Charging ? .9f : .4f;
                var points = session.Trajectory(power, 40, .05f);
                for (int i = 1; i < points.Count; i += 2)
                    _s.Rect(points[i].X - 1f, points[i].Y - 1f, 2f, 2f, new Color(255, 246, 220) * (a * (1f - i / 60f)));
                if (points.Count > 0)
                {
                    var end = points[points.Count - 1];
                    bool water = session.Water.IsWater(new Vector2(end.X, session.Water.Surface + 3f)) && end.Y >= session.Water.Surface - 1f;
                    _s.Ellipse(new Vector2(end.X, Math.Min(end.Y, session.Water.Surface)), 5f, 1.6f, (water ? new Color(200, 255, 210) : new Color(255, 150, 130)) * a);
                }
                return;
            }

            var lure = session.Lure;
            float bob = session.State == FishingState.Waiting ? MathF.Sin(game.Time * 3f) * 1f : 0f;
            float dip = session.Dip;
            var bobber = lure + new Vector2(0, bob + dip * 4f - 2f);
            if (session.State == FishingState.Flying) bobber = lure;

            // Line: a sagging curve while waiting, straight and tight (redder with tension) on a fish.
            var lineColor = session.State == FishingState.Hooked
                ? Color.Lerp(new Color(240, 240, 230), new Color(255, 90, 70), Math.Clamp((session.Tension - .5f) * 2f, 0f, 1f))
                : new Color(235, 235, 225) * .85f;
            float sag = session.State == FishingState.Waiting ? 10f : session.State == FishingState.Hooked ? Math.Max(0f, (.3f - session.Tension) * 30f) : 0f;
            var prev = tip;
            for (int i = 1; i <= 8; i++)
            {
                float k = i / 8f;
                var p = Vector2.Lerp(tip, bobber, k) + new Vector2(0, MathF.Sin(k * MathF.PI) * sag);
                _s.Line(prev, p, 2f, lineColor);
                prev = p;
            }
            if (session.State is FishingState.Lost or FishingState.Caught) return;

            // Ripples on nibbles and bites.
            if (session.State == FishingState.Waiting && dip > .2f)
                _s.Ellipse(new Vector2(lure.X, session.Water.Surface + 1f), 6f + (1f - dip) * 10f, 1.6f, new Color(220, 240, 255) * (dip * .7f));
            if (session.State == FishingState.Hooked)
                _s.Ellipse(new Vector2(lure.X, session.Water.Surface + 1f), 7f + MathF.Sin(game.Time * 12f) * 2f, 1.8f, new Color(230, 245, 255) * .6f);

            // Bobber: red top, white bottom; pulled half under on a bite.
            float under = session.State == FishingState.Hooked ? .7f : dip;
            _s.Circ(bobber, 3.2f, Color.White * (1f - under * .5f));
            _s.Ellipse(bobber + new Vector2(0, -1.2f), 3.2f, 2f, new Color(230, 60, 50) * (1f - under * .3f));
            _s.Rect(bobber.X - .5f, bobber.Y - 6f, 1f, 3f, new Color(40, 40, 40));
        }
    }
}
