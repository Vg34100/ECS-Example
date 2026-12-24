using System;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4 creatures and obstacles (programmer art in the same flat style as the round 1 critters).</summary>
    public static partial class HikeActorPainter
    {
        private static Vector2 Rot(Vector2 v, float a) => new Vector2(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));

        public static void Swift(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, SwooperComponent w, float time)
        {
            var flash = c.Flash > 0f ? Color.White : (Color?)null;
            var slate = flash ?? new Color(58, 66, 92);
            var belly = new Color(232, 226, 214);
            int d = body.Facing == 0 ? 1 : body.Facing;
            var ctr = body.Center;
            switch (w.State)
            {
                case SwoopState.Dive:
                {
                    // Wings tucked into a dart, pointing along the dive, with a short streak behind.
                    var v = w.Path == SwoopPath.Line ? w.End : new Vector2(d, 1f);
                    if (v.LengthSquared() < .01f) v = new Vector2(0, 1);
                    v.Normalize();
                    float a = MathF.Atan2(v.Y, v.X);
                    for (int i = 1; i <= 3; i++) s.Line(ctr - v * (6 + i * 4), ctr - v * (9 + i * 4), 1f, new Color(240, 248, 255) * (.5f - i * .12f));
                    s.Ellipse(ctr, 8f, 3f, slate, a);
                    s.Tri(ctr - v * 4f, 7f, 9f, slate, a - MathF.PI / 2f);
                    s.Ellipse(ctr + v * 2f + Rot(new Vector2(0, 1.2f), a), 4f, 1.4f, belly, a);
                    s.Circ(ctr + v * 6f, 1f, Color.White);
                    break;
                }
                case SwoopState.Recover:
                {
                    // Sitting on the ground, a little dazed (bonk it now).
                    var f = body.Feet();
                    s.Ellipse(f + new Vector2(0, -4.5f), 6.5f, 4.5f, slate);
                    s.Ellipse(f + new Vector2(d * 1.5f, -3.5f), 3.5f, 2.2f, belly);
                    s.Tri(f + new Vector2(-d * 6f, -4f), 5f, 6f, slate, -d * 1.2f);
                    s.Circ(f + new Vector2(d * 5f, -7f), 2.8f, slate);
                    s.Tri(f + new Vector2(d * 8.5f, -7f), 2f, 3f, new Color(230, 170, 60), d * MathF.PI / 2f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = time * 5f + i * 2.1f;
                        s.Circ(f + new Vector2(MathF.Cos(a) * 7f, -14f + MathF.Sin(a) * 2f), 1.2f, new Color(255, 236, 140));
                    }
                    break;
                }
                default:
                {
                    // Perched (wings folded) or flying home (wings beating). Wind-up: crouched, wings half open.
                    bool flying = w.State == SwoopState.Return;
                    bool winding = w.State == SwoopState.WindUp;
                    float flap = flying ? MathF.Sin(time * 22f) : winding ? .6f : 0f;
                    var at = flying ? ctr : body.Feet() + new Vector2(0, winding ? -4f : -5f);
                    if (flying || winding)
                    {
                        s.Tri(at + new Vector2(-2f, -1f), 4f, 12f, slate, -MathF.PI / 2f - .4f + flap * .7f);
                        s.Tri(at + new Vector2(2f, -1f), 4f, 12f, slate, MathF.PI / 2f + .4f - flap * .7f);
                    }
                    s.Ellipse(at, 7f, 4f, slate);
                    s.Ellipse(at + new Vector2(d * 1.5f, 1.2f), 4f, 2f, belly);
                    s.Tri(at + new Vector2(-d * 6f, 0f), 5f, 7f, slate, -d * 1.3f);
                    s.Circ(at + new Vector2(d * 5.5f, -2.5f), 3f, slate);
                    s.Circ(at + new Vector2(d * 6.5f, -3f), .9f, Color.White);
                    s.Tri(at + new Vector2(d * 9f, -2.5f), 2f, 3f, new Color(230, 170, 60), d * MathF.PI / 2f);
                    if (winding) s.Circ(at, 10f, new Color(255, 120, 90) * (.25f + .15f * MathF.Sin(time * 30f)));
                    break;
                }
            }
        }

        public static void PillBug(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, CurlRollerComponent r, int direction, float time)
        {
            var flash = c.Flash > 0f ? Color.White : (Color?)null;
            var shell = flash ?? new Color(112, 120, 138);
            var band = new Color(150, 160, 178);
            var f = body.Feet();
            if (r.Balled)
            {
                float rad = r.State == CurlState.Curl || r.State == CurlState.Uncurl ? 5.5f : 6f;
                var ctr = f + new Vector2(0, -rad);
                float spin = body.Pixel.X / rad;
                s.Circ(ctr, rad, shell);
                for (int i = 0; i < 3; i++)
                {
                    float a = spin + i * MathF.PI / 3f;
                    s.Line(ctr + Rot(new Vector2(-rad + 1, 0), a), ctr + Rot(new Vector2(rad - 1, 0), a), 1f, band);
                }
                s.Circ(ctr + new Vector2(-2f, -2f), 1.4f, new Color(200, 206, 220));
                return;
            }
            float leg = MathF.Sin(c.Anim * 16f) * 1.2f;
            for (int i = -2; i <= 2; i++) s.Line(f + new Vector2(i * 2.6f, -2f), f + new Vector2(i * 2.6f + (i % 2 == 0 ? leg : -leg), 0f), 1f, Ink);
            s.Ellipse(f + new Vector2(0, -4.5f), 7.5f, 4.5f, shell);
            for (int i = -2; i <= 2; i++) s.Rect(f.X + i * 2.8f - .5f, f.Y - 8.6f, 1f, 7f, band);
            s.Circ(f + new Vector2(direction * 7f, -3.5f), 2.2f, flash ?? new Color(84, 90, 104));
            s.Line(f + new Vector2(direction * 8f, -5f), f + new Vector2(direction * 11f, -8f), 1f, Ink);
            s.Circ(f + new Vector2(direction * 7.6f, -4f), .7f, Color.White);
        }

        public static void WallSnail(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, SurfaceCrawlerComponent w, float time)
        {
            var flash = c.Flash > 0f ? Color.White : (Color?)null;
            float a = w.DrawAngle;
            var ctr = body.Center;
            // Local frame: +y = into the surface (down when on a floor), +x = the way it crawls.
            Vector2 P(float x, float y) => ctr + Rot(new Vector2(x * w.Spin, y), a);
            float stretch = MathF.Sin(time * 3f + c.Anim) * .6f;
            s.Ellipse(P(1f, 3.5f), 6.5f + stretch, 2f, flash ?? new Color(214, 196, 150), a);
            s.Line(P(5f + stretch, 2f), P(7f + stretch, -2f), 1f, new Color(190, 170, 120));
            s.Circ(P(7f + stretch, -2.2f), 1f, Ink);
            s.Circ(P(-1f, -.5f), 5f, flash ?? new Color(196, 112, 56));
            s.Circ(P(-.6f, -.8f), 3.2f, new Color(226, 150, 80));
            s.Circ(P(-.2f, -1.1f), 1.5f, new Color(160, 86, 40));
        }

        public static void Bat(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, SwooperComponent w, float time)
        {
            var flash = c.Flash > 0f ? Color.White : (Color?)null;
            var fur = flash ?? new Color(84, 70, 104);
            var wing = flash ?? new Color(64, 52, 84);
            var ctr = body.Center;
            if (w.State == SwoopState.Home)
            {
                // Hanging upside down, wings wrapped, swaying a little.
                float sway = MathF.Sin(time * 1.6f + c.Anim) * .15f;
                var top = new Vector2(ctr.X, body.Pixel.Y);
                s.Line(top, top + new Vector2(-1.5f, 2f), 1f, Ink);
                s.Line(top, top + new Vector2(1.5f, 2f), 1f, Ink);
                s.Ellipse(top + new Vector2(0, 6f), 4f, 5.5f, wing, sway);
                s.Ellipse(top + new Vector2(0, 5.5f), 2.6f, 4f, fur, sway);
                s.Tri(top + new Vector2(-1.6f, 10f), 2f, 3f, fur, MathF.PI);
                s.Tri(top + new Vector2(1.6f, 10f), 2f, 3f, fur, MathF.PI);
                s.Circ(top + new Vector2(-1.2f, 8.6f), .7f, new Color(255, 220, 120));
                s.Circ(top + new Vector2(1.2f, 8.6f), .7f, new Color(255, 220, 120));
                return;
            }
            float flap = w.State == SwoopState.WindUp ? MathF.Sin(time * 40f) * .3f : MathF.Sin(time * 18f);
            for (int side = -1; side <= 1; side += 2)
            {
                var root = ctr + new Vector2(side * 2f, -1f);
                var tip = root + new Vector2(side * 9f, -4f * flap);
                s.Line(root, tip, 2f, wing);
                s.Tri(tip - new Vector2(side * 4.5f, -2f * flap), 9f, 5f, wing, MathF.PI + side * .2f);
            }
            s.Ellipse(ctr, 3.5f, 4f, fur);
            s.Tri(ctr + new Vector2(-1.8f, -3f), 2f, 3f, fur);
            s.Tri(ctr + new Vector2(1.8f, -3f), 2f, 3f, fur);
            s.Circ(ctr + new Vector2(-1.2f, -.8f), .7f, new Color(255, 220, 120));
            s.Circ(ctr + new Vector2(1.2f, -.8f), .7f, new Color(255, 220, 120));
        }

        public static void Jelly(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, float time)
        {
            var ctr = body.Center;
            float pulse = MathF.Sin(time * 2.4f + c.Anim);
            var bell = (c.Flash > 0f ? new Color(255, 240, 250) : new Color(240, 150, 200)) * .8f;
            for (int i = -2; i <= 2; i++)
            {
                float wave = MathF.Sin(time * 3f + i + c.Anim) * 1.5f;
                s.Line(ctr + new Vector2(i * 2f, 1f), ctr + new Vector2(i * 2f + wave, 8f + (i % 2) * 2f), 1f, new Color(250, 190, 220) * .6f);
            }
            s.Ellipse(ctr + new Vector2(0, -1f), 6.5f + pulse * .6f, 5f - pulse * .5f, bell);
            s.Ellipse(ctr + new Vector2(-1.5f, -3f), 2.4f, 1.4f, new Color(255, 230, 245) * .8f);
            s.Rect(ctr.X - 6f, ctr.Y + 1f, 12f, 1.5f, new Color(200, 100, 160) * .7f);
        }

        public static void Wisp(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, float presence, float time)
        {
            var ctr = body.Center + new Vector2(0, MathF.Sin(time * 2f + c.Anim) * 2f);
            float pulse = .8f + .2f * MathF.Sin(time * 3.3f + c.Anim);
            s.Circ(ctr, 9f * pulse, new Color(160, 255, 210) * (.12f * presence));
            s.Circ(ctr, 5f, new Color(190, 255, 225) * (.35f * presence));
            s.Circ(ctr, 2.6f, new Color(240, 255, 245) * presence);
            for (int i = 0; i < 3; i++)
            {
                float a = time * 1.7f + i * 2.09f + c.Anim;
                s.Rect(ctr.X + MathF.Cos(a) * 7f, ctr.Y + MathF.Sin(a) * 5f + 3f, 1f, 1f, new Color(210, 255, 230) * (.6f * presence));
            }
        }

        // ------------------------------------------------------------------ obstacles

        public static void Icicle(HikeShapes s, SideScrollerBodyComponent body, DropHazardComponent d, float time)
        {
            float g = d.Growth;
            if (g <= .01f) return;
            float jitter = d.State == DropHazardState.Shaking ? MathF.Sin(time * 70f) * 1.2f : 0f;
            float top = d.State == DropHazardState.Falling ? body.Pixel.Y : d.Home.Y;
            var root = new Vector2(body.Center.X + jitter, top);
            float len = body.Box.Height * g, wid = body.Box.Width * (.5f + .5f * g);
            s.Tri(root, wid + 2f, len, new Color(170, 210, 240), MathF.PI);
            s.Tri(root + new Vector2(-1f, 0f), wid * .5f, len * .8f, new Color(230, 246, 255), MathF.PI);
            s.Rect(root.X - wid / 2f - 1f, root.Y, wid + 2f, 2f, new Color(220, 238, 250));
        }

        public static void CrumbleLedge(HikeShapes s, HikeObstacleComponent o, float time)
        {
            float x = o.Tile.X * HikeTerrain.TileSize, y = o.Tile.Y * HikeTerrain.TileSize;
            if (o.State == 2)
            {
                // Gone: a faint dotted outline where it will come back.
                for (int i = 0; i < 8; i++) s.Rect(x + 2 + i * 4, y + 2, 2f, 1f, new Color(220, 200, 170) * .35f);
                return;
            }
            float jitter = o.State == 1 ? MathF.Sin(time * 60f + o.Tile.X) * 1f : 0f;
            float pop = o.Anim > 0f ? o.Anim * 4f : 0f;
            x += jitter;
            var stone = new Color(150, 128, 108);
            s.Rect(x, y - pop, 32f, 7f, stone);
            s.Rect(x, y - pop, 32f, 2f, new Color(184, 162, 132));
            // Jagged underside and cracks.
            for (int i = 0; i < 5; i++) s.Tri(new Vector2(x + 3 + i * 6.5f, y + 7 - pop), 5f, 3f + (i % 2) * 2f, stone, MathF.PI);
            var crack = new Color(84, 68, 56);
            s.Line(new Vector2(x + 9, y + 1 - pop), new Vector2(x + 12, y + 6 - pop), 1f, crack);
            s.Line(new Vector2(x + 21, y + 2 - pop), new Vector2(x + 19, y + 6 - pop), 1f, crack);
            if (o.State == 1) s.Line(new Vector2(x + 15, y - pop), new Vector2(x + 16, y + 7 - pop), 1f, crack);
        }

        public static void LogPile(HikeShapes s, HikeObstacleComponent o, bool telling, float time)
        {
            var f = o.Foot;
            int d = o.Direction;
            // A stake on the downhill side holds the pile.
            s.Rect(f.X + d * 13f - 1.5f, f.Y - 18f, 3f, 18f, new Color(100, 70, 44));
            float wobble = telling ? MathF.Sin(time * 30f) * 1.5f : 0f;
            void LogEnd(Vector2 at)
            {
                s.Circ(at, 6f, new Color(128, 86, 50));
                s.Circ(at, 4.5f, new Color(200, 160, 110));
                s.Circ(at, 2.2f, new Color(170, 128, 84));
            }
            LogEnd(f + new Vector2(-7f, -6f));
            LogEnd(f + new Vector2(5f, -6f));
            LogEnd(f + new Vector2(-1f + wobble, -16f));
            if (telling) s.Circ(f + new Vector2(-1f + wobble, -16f), 9f, new Color(255, 200, 120) * .25f);
        }

        public static void Log(HikeShapes s, SideScrollerBodyComponent body, HikeLogComponent log)
        {
            var ctr = body.Center;
            s.Circ(ctr, 7f, new Color(128, 86, 50));
            s.Circ(ctr, 5.2f, new Color(200, 160, 110));
            for (int i = 0; i < 2; i++)
            {
                float a = log.Spin + i * MathF.PI / 2f;
                s.Line(ctr + Rot(new Vector2(-4.5f, 0), a), ctr + Rot(new Vector2(4.5f, 0), a), 1f, new Color(150, 108, 66));
            }
            s.Circ(ctr, 1.5f, new Color(150, 108, 66));
        }

        public static void GustVent(HikeShapes s, HikeObstacleComponent o, ForceZoneComponent zone, float time)
        {
            var f = o.Foot;
            int d = o.Direction;
            float x = d > 0 ? f.X - 6f : f.X;
            s.Rect(x, f.Y - 15f, 6f, 30f, new Color(96, 92, 100));
            s.Rect(x + (d > 0 ? 4f : 0f), f.Y - 15f, 2f, 30f, new Color(130, 126, 136));
            var slot = zone.IsOn ? new Color(230, 245, 255) : zone.IsWarning ? new Color(200, 225, 255) * (.6f + .4f * MathF.Sin(time * 25f)) : new Color(40, 40, 50);
            for (int i = 0; i < 4; i++) s.Rect(x + 1f, f.Y - 12f + i * 7f, 4f, 3f, slot);
        }

        public static void PuffMushroom(HikeShapes s, HikeObstacleComponent o, float time)
        {
            var f = o.Foot;
            // Squash on a launch: flat first, then a stretched rebound.
            float k = o.Anim > 0f ? 1f - o.Anim / HikeObstacleTuning.PuffSquash : 1f;
            float squash = o.Anim > 0f ? (k < .35f ? .55f + k : 1f + MathF.Sin((k - .35f) / .65f * MathF.PI) * .25f) : 1f + MathF.Sin(time * 2f + o.Tile.X) * .03f;
            float stemH = 8f * squash, capW = 15f / MathF.Sqrt(squash), capH = 8f * squash;
            s.Rect(f.X - 3f, f.Y - stemH, 6f, stemH, new Color(236, 222, 200));
            s.Rect(f.X - 3f, f.Y - stemH, 2f, stemH, new Color(250, 240, 226));
            var capY = f.Y - stemH - capH * .4f;
            s.Ellipse(new Vector2(f.X, capY + 2f), capW, capH * .45f, new Color(150, 60, 110));
            s.Ellipse(new Vector2(f.X, capY), capW, capH * .75f, new Color(220, 90, 150));
            s.Circ(new Vector2(f.X - capW * .45f, capY - capH * .15f), 2f, new Color(255, 220, 236));
            s.Circ(new Vector2(f.X + capW * .3f, capY - capH * .35f), 1.6f, new Color(255, 220, 236));
            s.Circ(new Vector2(f.X + capW * .05f, capY + capH * .05f), 1.3f, new Color(255, 220, 236));
        }
    }
}
