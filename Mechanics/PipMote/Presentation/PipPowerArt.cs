using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>Round 4: power-up items, pedestals, and how Pip looks wearing each power-up (cape, burr coat, acorn helm, firefly).</summary>
    public sealed partial class PipWorldRenderer
    {
        /// <summary>A power-up as an item in the world (pedestal top, dropped pickup), about 14 px across.</summary>
        private void DrawPowerItem(PipPower p, Vector2 c, float t, float alpha = 1f)
        {
            if (p == PipPower.None) return;
            var info = PipPowers.Info(p);
            var main = info.Main * alpha;
            var accent = info.Accent * alpha;
            _d.Dot(c, 11f + MathF.Sin(t * 4f) * 1.2f, accent * 0.28f);
            switch (p)
            {
                case PipPower.Cape:
                    _d.Rect(c.X - 6, c.Y - 5, 12, 2, accent);
                    _d.Triangle(c.X - 7, c.Y - 3, 14, 10, main, down: true);
                    _d.Rect(c.X - 1, c.Y - 3, 2, 6, Color.Lerp(info.Main, Color.Black, 0.25f) * alpha);
                    break;
                case PipPower.Burr:
                    _d.Dot(c, 5.5f, main);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * MathF.PI / 4f + t * 0.8f;
                        var tip = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 8f;
                        _d.Rect(tip.X - 1, tip.Y - 1, 2, 2, accent);
                    }
                    _d.Rect(c.X - 2, c.Y - 2, 2, 2, Color.White * 0.5f * alpha);
                    break;
                case PipPower.Helm:
                    _d.Dot(c + new Vector2(0, 2), 6f, main);
                    _d.Rect(c.X - 7, c.Y - 2, 14, 4, accent);
                    for (int k = 0; k < 4; k++) _d.Rect(c.X - 6 + k * 4, c.Y - 1, 2, 1, Color.Lerp(info.Accent, Color.Black, 0.3f) * alpha);
                    _d.Rect(c.X - 1, c.Y - 6, 2, 4, accent);
                    break;
                case PipPower.Firefly:
                    {
                        float glow = 0.7f + 0.3f * MathF.Sin(t * 7f);
                        _d.Dot(c, 9f, accent * 0.4f * glow);
                        _d.Rect(c.X - 2, c.Y - 3, 4, 6, Color.Lerp(info.Main, Color.Black, 0.5f) * alpha);
                        _d.Rect(c.X - 2, c.Y + 1, 4, 3, main * glow);
                        float flap = MathF.Sin(t * 30f) * 2f;
                        _d.Rect(c.X - 6, c.Y - 4 - flap, 4, 3, Color.White * 0.6f * alpha);
                        _d.Rect(c.X + 2, c.Y - 4 - flap, 4, 3, Color.White * 0.6f * alpha);
                        break;
                    }
            }
        }

        /// <summary>Pedestals: a mossy stump with the power-up floating over it (an empty dish while it regrows).</summary>
        private void DrawPedestals(World world, float t)
        {
            foreach (var e in world.Query<PipPedestalComponent>())
            {
                var p = world.GetComponent<PipPedestalComponent>(e);
                int px = p.Tile.X * TS, py = (p.Tile.Y + 1) * TS;
                var wood = new Color(130, 90, 58);
                _d.Rect(px + 2, py - 10, 12, 10, wood);
                _d.Rect(px + 2, py - 10, 2, 10, Color.Lerp(wood, Color.White, 0.2f));
                _d.Rect(px + 11, py - 10, 3, 10, Color.Lerp(wood, Color.Black, 0.25f));
                _d.Rect(px, py - 12, 16, 3, new Color(170, 126, 84));
                _d.Rect(px + 3, py - 12, 10, 1, new Color(200, 160, 110));
                _d.Rect(px + 1, py - 13, 5, 1, new Color(100, 170, 80)); // moss
                var info = PipPowers.Info(p.Power);
                _d.Rect(px + 6, py - 7, 4, 4, info.Accent * 0.8f); // emblem
                if (p.Ready) DrawPowerItem(p.Power, new Vector2(px + 8, py - 24 + MathF.Sin(t * 2.5f + p.Tile.X) * 2f), t);
                else
                {
                    float grown = 1f - Math.Clamp(p.Regrow / PipPowers.PedestalRegrow, 0f, 1f);
                    _d.Dot(new Vector2(px + 8, py - 20), 2f + grown * 4f, info.Main * 0.5f);
                }
            }
        }

        /// <summary>Behind Pip: the cape (spread wide while gliding), the firefly's halo.</summary>
        private void DrawPowerBehind(PipHeroComponent h, Vector2 p, float sw, float sh, int f, SideMove move, float t)
        {
            if (h.Power == PipPower.None) return;
            var info = PipPowers.Info(h.Power);
            switch (h.Power)
            {
                case PipPower.Cape:
                    if (move == SideMove.Glide)
                    {
                        float flap = MathF.Sin(t * 14f) * 1.5f;
                        float back = f > 0 ? p.X - 10 : p.X + sw - 4;
                        _d.Rect(back, p.Y - 2 + flap, 14, 3, info.Main);
                        _d.Rect(back + (f > 0 ? -4 : 4), p.Y + flap, 14, 3, Color.Lerp(info.Main, Color.Black, 0.2f));
                        _d.Rect(back + (f > 0 ? -8 : 8), p.Y + 2 + flap * 1.4f, 12, 2, Color.Lerp(info.Main, Color.Black, 0.35f));
                    }
                    else
                    {
                        float sway = MathF.Sin(t * 6f) * 1f;
                        float bx = f > 0 ? p.X - 4 : p.X + sw - 2;
                        _d.Rect(bx, p.Y + 2, 6, sh - 3, info.Main);
                        _d.Rect(f > 0 ? bx - 2 + sway : bx + 2 + sway, p.Y + sh - 5, 6, 4, Color.Lerp(info.Main, Color.Black, 0.2f));
                    }
                    break;
                case PipPower.Firefly:
                    _d.Dot(new Vector2(p.X + sw / 2f, p.Y + sh / 2f), 26f + MathF.Sin(t * 3f) * 2f, info.Accent * 0.12f);
                    break;
            }
        }

        /// <summary>In front of Pip: the cape's clasp, burr spikes on the back, the acorn helm, the firefly circling.</summary>
        private void DrawPowerFront(PipHeroComponent h, Vector2 p, float sw, float sh, int f, SideMove move, float t)
        {
            if (h.Power == PipPower.None) return;
            var info = PipPowers.Info(h.Power);
            switch (h.Power)
            {
                case PipPower.Cape:
                    _d.Rect(p.X + 2, p.Y + 2, sw - 4, 2, info.Accent);
                    break;
                case PipPower.Burr:
                    {
                        float bx = f > 0 ? p.X - 1 : p.X + sw - 5;
                        _d.Rect(bx, p.Y + 1, 6, sh - 3, info.Main);
                        for (int k = 0; k < 4; k++) _d.Rect(f > 0 ? bx - 2 : bx + 6, p.Y + 1 + k * 3, 2, 2, info.Accent);
                        _d.Rect(bx + 2, p.Y - 1, 2, 2, info.Accent);
                        if (move == SideMove.Climb)
                        {
                            // paws on the wall
                            float wx = f > 0 ? p.X + sw : p.X - 2;
                            float reach = MathF.Sin(t * 12f) * 2f;
                            _d.Rect(wx, p.Y + 2 + reach, 2, 3, PipPalette.HeroEar);
                            _d.Rect(wx, p.Y + 8 - reach, 2, 3, PipPalette.HeroEar);
                        }
                        break;
                    }
                case PipPower.Helm:
                    {
                        bool cracked = h.PowerHits <= 1 && PipPowers.Info(PipPower.Helm).Hits > 1;
                        _d.Rect(p.X - 1, p.Y - 4, sw + 2, 5, info.Main);
                        _d.Rect(p.X - 1, p.Y - 1, sw + 2, 2, info.Accent);
                        for (int k = 0; k < 3; k++) _d.Rect(p.X + 1 + k * 4, p.Y - 3, 2, 1, Color.Lerp(info.Main, Color.Black, 0.3f));
                        _d.Rect(p.X + sw / 2f - 1, p.Y - 7, 2, 3, info.Accent);
                        if (cracked) _d.Line(new Vector2(p.X + 3, p.Y - 4), new Vector2(p.X + 6, p.Y), PipPalette.Ink);
                        break;
                    }
                case PipPower.Firefly:
                    {
                        float a = t * 3.2f;
                        var c = new Vector2(p.X + sw / 2f + MathF.Cos(a) * 12f, p.Y + 2 + MathF.Sin(a * 1.3f) * 5f);
                        _d.Dot(c, 5f, info.Accent * 0.45f);
                        _d.Rect(c.X - 1, c.Y - 1, 3, 3, info.Main);
                        break;
                    }
            }
        }
    }
}
