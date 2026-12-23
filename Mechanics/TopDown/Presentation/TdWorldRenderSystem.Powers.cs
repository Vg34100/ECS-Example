using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Imprint.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Powers;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>World-scale power prototype art (round 3): rift stones, the withered tint, burrows, root cracks, braziers, the small hero, trait orbs.</summary>
    public sealed partial class TdWorldRenderSystem
    {
        private bool DrawPowerTile(TdSession session, Palette pal, int tx, int ty, char c)
        {
            float x = tx * 16, y = ty * 16;
            switch (c)
            {
                case TdTiles.Rift:
                {
                    Ground(pal, x, y, tx, ty);
                    bool withered = session.Pow.Withered;
                    var glow = withered ? new Color(240, 170, 90) : new Color(130, 240, 150);
                    float pulse = 0.5f + 0.5f * MathF.Sin(_time * 3f + tx);
                    _p.Ellipse(new Vector2(x + 8, y + 14), 6, 2, new Color(0, 0, 0, 80));
                    _p.Rect(x + 4, y + 2, 8, 12, new Color(110, 105, 120));
                    _p.Rect(x + 5, y + 1, 6, 1, new Color(140, 135, 150));
                    _p.Rect(x + 5, y + 3, 6, 10, new Color(90, 86, 100));
                    // The split down the middle, glowing with the other vale's color.
                    _p.Rect(x + 7, y + 3, 2, 10, glow * (0.6f + 0.4f * pulse));
                    _p.Disc(new Vector2(x + 8, y + 8), 7f, glow * (0.10f + 0.08f * pulse));
                    return true;
                }
                case TdTiles.Tree when session.Pow.Withered:
                    // A dead tree: bare trunk and branches.
                    Ground(pal, x, y, tx, ty);
                    _p.Rect(x + 7, y + 4, 3, 12, new Color(96, 74, 56));
                    _p.Line(new Vector2(x + 8, y + 8), new Vector2(x + 2, y + 2), new Color(96, 74, 56), 2f);
                    _p.Line(new Vector2(x + 9, y + 6), new Vector2(x + 14, y + 1), new Color(96, 74, 56), 2f);
                    _p.Line(new Vector2(x + 9, y + 10), new Vector2(x + 14, y + 7), new Color(110, 86, 64));
                    return true;
                case TdTiles.Burrow:
                    Ground(pal, x, y, tx, ty);
                    _p.Ellipse(new Vector2(x + 8, y + 9), 6, 4, new Color(110, 80, 50));
                    _p.Ellipse(new Vector2(x + 8, y + 9), 4, 2.5f, new Color(30, 20, 14));
                    _p.Rect(x + 2, y + 12, 3, 1, new Color(140, 110, 70)); _p.Rect(x + 11, y + 12, 3, 1, new Color(140, 110, 70));
                    return true;
                case TdTiles.Crack:
                    _p.Rect(x, y, 16, 16, pal.WallDark);
                    _p.Rect(x, y, 16, 3, pal.Wall);
                    // Tangled roots with a gap small enough for something tiny.
                    _p.Rect(x + 6, y + 6, 4, 10, new Color(20, 14, 10));
                    _p.Line(new Vector2(x + 1, y + 4), new Vector2(x + 6, y + 12), new Color(140, 100, 60), 2f);
                    _p.Line(new Vector2(x + 15, y + 4), new Vector2(x + 10, y + 13), new Color(140, 100, 60), 2f);
                    _p.Line(new Vector2(x + 3, y + 15), new Vector2(x + 6, y + 9), new Color(110, 80, 50));
                    return true;
                case TdTiles.Brazier:
                case TdTiles.BrazierLit:
                {
                    Ground(pal, x, y, tx, ty);
                    _p.Ellipse(new Vector2(x + 8, y + 14), 6, 2, new Color(0, 0, 0, 80));
                    _p.Rect(x + 6, y + 8, 4, 6, new Color(90, 80, 70));
                    _p.Rect(x + 3, y + 5, 10, 4, new Color(120, 105, 90));
                    _p.Rect(x + 4, y + 5, 8, 1, new Color(50, 40, 34));
                    if (c == TdTiles.BrazierLit)
                    {
                        float fl = MathF.Sin(_time * 14f + tx * 3) * 1.2f;
                        _p.Disc(new Vector2(x + 8, y + 3), 4.5f + fl * 0.3f, new Color(255, 140, 50));
                        _p.Disc(new Vector2(x + 8, y + 2 + fl * 0.3f), 2.5f, new Color(255, 230, 120));
                        _p.Disc(new Vector2(x + 8, y + 4), 14f, new Color(255, 180, 80) * 0.12f);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>The withered vale's ground: dry yellow-brown grass, dull water.</summary>
        private static void WitherPalette(ref Palette pal)
        {
            pal.Floor = TdPaint.Mix(pal.Floor, new Color(156, 132, 84), 0.75f);
            pal.FloorDot = TdPaint.Mix(pal.FloorDot, new Color(130, 106, 70), 0.75f);
            pal.Path = TdPaint.Mix(pal.Path, new Color(170, 140, 100), 0.5f);
            pal.Water = TdPaint.Mix(pal.Water, new Color(70, 80, 70), 0.5f);
        }

        /// <summary>The withered vale: a dry, sepia wash over the ground (actors are drawn after it, unwashed).</summary>
        private void DrawPowerGround(World world, TdSession session, Rectangle view)
        {
            var pow = session.Pow;
            if (pow.Active == TdPower.None) return;
            if (pow.Withered) _p.Rect(view, new Color(110, 70, 30) * 0.10f);
            if (pow.FlipFlash > 0f) _p.Rect(view, (pow.Withered ? new Color(255, 200, 140) : new Color(200, 255, 200)) * (pow.FlipFlash / 0.45f * 0.35f));
            foreach (var e in world.Query<TdTraitOrbComponent, PositionComponent>())
            {
                var o = world.GetComponent<TdTraitOrbComponent>(e);
                var at = world.GetComponent<PositionComponent>(e).Value;
                var col = TdPowerSystem.TraitColor(o.Trait);
                float bob = MathF.Sin(_time * 4f + e.Id) * 1.5f;
                float fade = Math.Min(1f, o.Life / 1.5f);
                if (o.Life < 1.5f && (int)(_time * 10f) % 2 == 0) fade *= 0.4f;
                _p.Ellipse(at + new Vector2(0, 6), 4, 1.5f, new Color(0, 0, 0, 60));
                _p.Disc(at + new Vector2(0, bob - 2), 6f, col * (0.25f * fade));
                _p.Disc(at + new Vector2(0, bob - 2), 3f, col * fade);
                _p.Disc(at + new Vector2(-1, bob - 3), 1f, Color.White * fade);
            }
        }

        /// <summary>Over the actors: trait flashes, the shell, and the trait the hero carries (a small orb over the head).</summary>
        private void DrawPowerOverlay(World world, TdSession session)
        {
            var pow = session.Pow;
            foreach (var f in pow.Flashes)
            {
                float a = 1f - f.Age / f.Life;
                _p.Line(f.A, f.B, f.Color * a, 2f);
                _p.Line(f.A, f.B, Color.White * (a * 0.8f), 1f);
            }
            var player = TdQuery.Player(world);
            if (player == null || pow.Active == TdPower.None) return;
            var c = TdQuery.Bounds(world, player).Center.ToVector2();
            if (pow.ShellTime > 0f)
            {
                float a = Math.Min(1f, pow.ShellTime / 0.5f);
                _p.Ring(c, 9f, new Color(150, 190, 230) * (0.8f * a), 2f);
                _p.Disc(c, 9f, new Color(150, 190, 230) * (0.15f * a));
            }
            if (world.TryGetComponent<ImprintCarrierComponent>(player, out var carrier) && carrier.Has)
            {
                var col = TdPowerSystem.TraitColor(carrier.Trait);
                var at = c + new Vector2(0, -15 + MathF.Sin(_time * 5f));
                _p.Disc(at, 2.5f, col);
                _p.Ring(at, 4f, col * 0.6f);
            }
            if (pow.Active == TdPower.TwoVales && PhaseNear(session, c))
            {
                // A soft halo when a rift stone is in reach.
                _p.Ring(c + new Vector2(0, 2), 12f + MathF.Sin(_time * 6f), (pow.Withered ? new Color(130, 240, 150) : new Color(240, 170, 90)) * 0.5f);
            }
        }

        private static bool PhaseNear(TdSession session, Vector2 c) =>
            WorldPhase.Data.PhaseFlipRules.NearAnchor(c, session.Pow.Rifts, TdPowerInfo.RiftReach);

        /// <summary>SHRINK: the hero at about half size.</summary>
        private void DrawSmallHero(Vector2 c, Vector2 f, Color tunic, Color hair, float bob)
        {
            c.Y -= 1;
            _p.Ellipse(c + new Vector2(0, 3), 3, 1, new Color(0, 0, 0, 80));
            _p.Rect(c.X - 2, c.Y - 1 + bob, 4, 4, tunic);
            _p.Rect(c.X - 2, c.Y + 1 + bob, 4, 1, new Color(120, 80, 40));
            _p.Rect(c.X - 2, c.Y - 4 + bob, 4, 3, new Color(240, 200, 160));
            _p.Rect(c.X - 2, c.Y - 5 + bob, 4, f.Y < -0.3f ? 4 : 1, hair);
            if (f.Y >= -0.3f) { _p.Rect(c.X - 1 + MathF.Round(f.X), c.Y - 3 + bob, 1, 1, Color.Black); _p.Rect(c.X + 1 + MathF.Round(f.X), c.Y - 3 + bob, 1, 1, Color.Black); }
            _p.Rect(c.X - f.X * 3, c.Y + bob - f.Y, 1, 2, new Color(230, 80, 70));
        }
    }
}
