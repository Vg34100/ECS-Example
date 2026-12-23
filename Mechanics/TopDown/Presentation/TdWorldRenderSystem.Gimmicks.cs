using System;
using System.Linq;
using ECS_Base.Mechanics.BodyWeight.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PositionSwap.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Gimmicks;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>Gimmick prototype art: plates, gates, crumbling floor, vine bridges, props, bolts, vines, wind, the hero's weight.</summary>
    public sealed partial class TdWorldRenderSystem
    {
        private static readonly Color VineGreen = new Color(110, 200, 90), SwapViolet = new Color(200, 170, 255);

        private bool DrawGimmickTile(TdSession session, Palette pal, int tx, int ty, char c)
        {
            float x = tx * 16, y = ty * 16;
            switch (c)
            {
                case TdTiles.Plate:
                case TdTiles.HeavyPlate:
                {
                    Ground(pal, x, y, tx, ty);
                    bool down = TdPlates.IsPressed(session, new Point(tx, ty));
                    bool heavy = c == TdTiles.HeavyPlate;
                    var rim = heavy ? new Color(90, 90, 100) : new Color(120, 110, 90);
                    var top = heavy ? new Color(150, 150, 165) : new Color(200, 180, 120);
                    _p.Rect(x + 1, y + 1, 14, 14, rim);
                    _p.Rect(x + 2, y + (down ? 3 : 2), 12, down ? 11 : 11, down ? TdPaint.Shade(top, 0.7f) : top);
                    if (heavy) { _p.Rect(x + 5, y + 6, 6, 1, rim); _p.Rect(x + 5, y + 9, 6, 1, rim); }
                    return true;
                }
                case TdTiles.Gate:
                    _p.Rect(x, y, 16, 16, pal.WallDark);
                    for (int i = 0; i < 4; i++) _p.Rect(x + 1 + i * 4, y, 2, 16, new Color(190, 160, 90));
                    _p.Rect(x, y + 3, 16, 2, new Color(150, 120, 70));
                    _p.Rect(x, y + 11, 16, 2, new Color(150, 120, 70));
                    return true;
                case TdTiles.GateOpen:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x, y, 16, 2, new Color(150, 120, 70));
                    return true;
                case TdTiles.Crumble:
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 1, y + 1, 14, 14, TdPaint.Shade(pal.Floor, 0.78f));
                    _p.Line(new Vector2(x + 3, y + 4), new Vector2(x + 9, y + 9), TdPaint.Shade(pal.Floor, 0.5f));
                    _p.Line(new Vector2(x + 9, y + 9), new Vector2(x + 13, y + 6), TdPaint.Shade(pal.Floor, 0.5f));
                    _p.Line(new Vector2(x + 9, y + 9), new Vector2(x + 7, y + 14), TdPaint.Shade(pal.Floor, 0.5f));
                    return true;
                case TdTiles.VineBridge:
                {
                    char under = session.Gim.Bridge != null && session.Gim.Bridge.Under.TryGetValue(new Point(tx, ty), out var u) ? u : TdTiles.Pit;
                    if (under == TdTiles.Water) _p.Rect(x, y, 16, 16, pal.Water); else _p.Rect(x, y, 16, 16, new Color(8, 6, 10));
                    var b = session.Gim.Bridge;
                    bool horizontal = b == null || MathF.Abs(b.B.X - b.A.X) >= MathF.Abs(b.B.Y - b.A.Y);
                    // Woven vines, edge to edge (the bridge is two tiles wide).
                    _p.Rect(x, y, 16, 16, new Color(64, 128, 54));
                    for (int i = 0; i < 4; i++)
                    {
                        if (horizontal) _p.Rect(x + i * 4 + 1, y, 2, 16, new Color(100, 180, 80));
                        else _p.Rect(x, y + i * 4 + 1, 16, 2, new Color(100, 180, 80));
                    }
                    return true;
                }
            }
            return false;
        }

        private void DrawGimmickGround(World world, TdSession session)
        {
            // Wind: drifting streaks inside each zone.
            foreach (var w in session.Winds)
            {
                var dir = w.Force == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(w.Force);
                var area = w.Area;
                int n = Math.Max(6, area.Width * area.Height / 420);
                for (int i = 0; i < n; i++)
                {
                    float hx = TdPaint.Hash(i, area.X, 3), hy = TdPaint.Hash(i, area.Y, 5);
                    float along = ((_time * w.Force.Length() * 0.9f + hx * 997f) % (dir.X != 0 ? area.Width : area.Height));
                    var p = dir.X != 0
                        ? new Vector2(dir.X > 0 ? area.Left + along : area.Right - along, area.Top + hy * area.Height)
                        : new Vector2(area.Left + hx * area.Width, dir.Y > 0 ? area.Top + along : area.Bottom - along);
                    _p.Line(p, p + dir * 12f, new Color(220, 240, 255) * 0.65f);
                    _p.Rect(p.X, p.Y - 1, 2, 1, Color.White * 0.5f);
                }
            }
        }

        private void DrawProps(World world, TdSession session)
        {
            foreach (var e in TdProps.All(world).ToList())
            {
                var prop = world.GetComponent<TdPropComponent>(e);
                var at = TdProps.DrawPosition(world, e);
                float sink = prop.FallAtEnd && !prop.Sliding ? Math.Min(1f, prop.FallTime / 0.35f) : 0f;
                float s = 1f - sink * 0.6f;
                float cx = at.X + 8, cy = at.Y + 8;
                switch (prop.Kind)
                {
                    case TdPropKind.Totem:
                        _p.Ellipse(new Vector2(cx, cy + 6), 6 * s, 2.5f * s, Color.Black * 0.25f);
                        _p.Rect(cx - 5 * s, cy - 7 * s, 10 * s, 14 * s, new Color(150, 120, 200));
                        _p.Rect(cx - 5 * s, cy - 7 * s, 10 * s, 3 * s, new Color(190, 160, 240));
                        _p.Rect(cx - 3 * s, cy - 2 * s, 2 * s, 2 * s, new Color(40, 30, 60));
                        _p.Rect(cx + 1 * s, cy - 2 * s, 2 * s, 2 * s, new Color(40, 30, 60));
                        _p.Rect(cx - 2 * s, cy + 2 * s, 4 * s, 1 * s, new Color(40, 30, 60));
                        break;
                    case TdPropKind.Crate:
                        _p.Ellipse(new Vector2(cx, cy + 6), 7 * s, 2.5f * s, Color.Black * 0.25f);
                        _p.Rect(cx - 7 * s, cy - 7 * s, 14 * s, 14 * s, new Color(170, 120, 70));
                        _p.Outline(cx - 7 * s, cy - 7 * s, 14 * s, 14 * s, new Color(110, 70, 40));
                        _p.Line(new Vector2(cx - 6 * s, cy - 6 * s), new Vector2(cx + 6 * s, cy + 6 * s), new Color(110, 70, 40));
                        _p.Line(new Vector2(cx + 6 * s, cy - 6 * s), new Vector2(cx - 6 * s, cy + 6 * s), new Color(110, 70, 40));
                        break;
                    default:
                        _p.Ellipse(new Vector2(cx, cy + 6), 8 * s, 3 * s, Color.Black * 0.3f);
                        _p.Disc(new Vector2(cx, cy), 7.5f * s, new Color(110, 105, 100));
                        _p.Disc(new Vector2(cx - 2 * s, cy - 2 * s), 4.5f * s, new Color(150, 145, 138));
                        _p.Rect(cx + 1 * s, cy + 2 * s, 3 * s, 1, new Color(70, 66, 62));
                        break;
                }
            }
        }

        /// <summary>
        /// Boss phase 2 tells on the ground (drawn under every body): rubble shadows growing until the rock lands, and the
        /// moth's dive mark.
        /// </summary>
        private void DrawBossGroundTells(World world)
        {
            foreach (var e in world.Query<TdRubbleComponent>())
            {
                var rock = world.GetComponent<TdRubbleComponent>(e);
                float t = 1f - MathHelper.Clamp(rock.Timer / rock.Fall, 0f, 1f);
                _p.Ellipse(rock.At, 4f + 7f * t, 2f + 3.5f * t, Color.Black * (0.25f + 0.35f * t));
                _p.Ring(rock.At, 11f, new Color(255, 120, 90) * (0.3f + 0.5f * t), 1f, 20);
            }
            foreach (var e in world.Query<TdBossComponent>())
            {
                var boss = world.GetComponent<TdBossComponent>(e);
                if (boss.State != TdBossState.DiveTell && boss.State != TdBossState.Dive) continue;
                float pulse = 0.6f + 0.4f * MathF.Sin(_time * 18f);
                _p.Ring(boss.Target, 14f, new Color(220, 255, 140) * pulse, 1.5f, 24);
                _p.Line(boss.Target - new Vector2(6, 0), boss.Target + new Vector2(6, 0), new Color(220, 255, 140) * pulse);
                _p.Line(boss.Target - new Vector2(0, 6), boss.Target + new Vector2(0, 6), new Color(220, 255, 140) * pulse);
            }
        }

        /// <summary>The rocks themselves, in the last moment of their fall (drawn above bodies: they come from above).</summary>
        private void DrawFallingRubble(World world)
        {
            foreach (var e in world.Query<TdRubbleComponent>())
            {
                var rock = world.GetComponent<TdRubbleComponent>(e);
                if (rock.Timer >= 0.3f) continue;
                float h = rock.Timer / 0.3f * 60f;
                _p.Disc(rock.At - new Vector2(0, h), 5f, new Color(120, 100, 84));
                _p.Disc(rock.At - new Vector2(1, h + 1), 3f, new Color(160, 140, 120));
            }
        }

        private void DrawGimmickOverlay(World world, TdSession session)
        {
            DrawFallingRubble(world);
            var gim = session.Gim;
            var player = TdQuery.Player(world);
            // Pending vine: from its end to the hero.
            if (gim.Pending.IsSet && player != null)
            {
                var a = TdGimmickSystem.EndPosition(world, gim.Pending);
                var b = TdQuery.Center(world, player);
                DrawVine(a, b, 0.55f);
                _p.Ring(a, 6f + MathF.Sin(_time * 8f), VineGreen, 1f, 16);
            }
            foreach (var f in gim.Flashes)
            {
                float alpha = 1f - f.Age / f.Life;
                if (session.Gimmick == TdGimmick.Swap) _p.Line(f.A, f.B, SwapViolet * alpha, 2f);
                else DrawVine(f.A, f.B, alpha);
            }
            if (gim.Bridge != null) { _p.Disc(gim.Bridge.A, 2f, VineGreen); _p.Disc(gim.Bridge.B, 2f, VineGreen); }
            foreach (var e in world.Query<SwapBoltComponent>())
            {
                var bolt = world.GetComponent<SwapBoltComponent>(e);
                _p.Disc(bolt.Position, 3f, SwapViolet);
                _p.Disc(bolt.Position - bolt.Direction * 4f, 2f, SwapViolet * 0.5f);
            }
            foreach (var e in world.Query<TdVineBoltComponent>())
            {
                var bolt = world.GetComponent<TdVineBoltComponent>(e);
                if (player != null) DrawVine(TdQuery.Center(world, player), bolt.Position, 0.8f);
                _p.Disc(bolt.Position, 3f, VineGreen);
            }
            foreach (var e in world.Query<TdPullComponent>())
            {
                var pull = world.GetComponent<TdPullComponent>(e);
                DrawVine(TdQuery.Center(world, e), pull.Anchor, 1f);
            }
            if (player != null && world.TryGetComponent<WeightStateComponent>(player, out var weight))
            {
                var c = TdQuery.Center(world, player);
                if (weight.Heavy)
                {
                    _p.Outline(c.X - 7, c.Y - 8, 14, 15, new Color(90, 90, 100), 2f);
                    _p.Rect(c.X - 5, c.Y + 6, 3, 2, new Color(120, 120, 130));
                    _p.Rect(c.X + 2, c.Y + 6, 3, 2, new Color(120, 120, 130));
                }
                else
                {
                    float bob = MathF.Sin(_time * 5f) * 1.5f;
                    _p.Line(new Vector2(c.X + 6, c.Y - 9 + bob), new Vector2(c.X + 10, c.Y - 14 + bob), new Color(240, 250, 255), 2f);
                    _p.Rect(c.X + 7, c.Y - 12 + bob, 2, 1, new Color(200, 220, 240));
                }
            }
        }

        private void DrawVine(Vector2 a, Vector2 b, float alpha)
        {
            _p.Line(a, b, new Color(50, 110, 40) * alpha, 2f);
            float len = Vector2.Distance(a, b);
            if (len < 1f) return;
            var dir = (b - a) / len;
            var side = new Vector2(-dir.Y, dir.X);
            for (float t = 6f; t < len; t += 9f)
            {
                var p = a + dir * t;
                _p.Rect(p.X + side.X * 2 - 1, p.Y + side.Y * 2 - 1, 2, 2, VineGreen * alpha);
            }
        }
    }
}
