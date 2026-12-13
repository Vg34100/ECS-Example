using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>Original pixel masks for the styled actors (one char per world pixel, '.' = empty).</summary>
    public static class DigActorSprites
    {
        // Miner facing right, 8x11, bottom row = feet. H helmet, L lamp, V visor, S suit, s suit shade, P pack, B boots.
        public static readonly string[] MinerStand =
        {
            "..HHHH..",
            ".HHHHHL.",
            ".HHVVV..",
            "..SSSS..",
            ".PSSSSS.",
            ".PSsSSS.",
            ".PSSSS..",
            "..ssss..",
            "..S..S..",
            "..S..S..",
            "..BB.BB.",
        };

        public static readonly string[] MinerWalk =
        {
            "..HHHH..",
            ".HHHHHL.",
            ".HHVVV..",
            "..SSSS..",
            ".PSSSSS.",
            ".PSsSSS.",
            ".PSSSS..",
            "..ssss..",
            "..S.S...",
            ".S...S..",
            ".BB..BB.",
        };

        // Bat, 7x5. B body, W wing, E eye.
        public static readonly string[] BatUp =
        {
            "W.....W",
            "WW...WW",
            ".WEBEW.",
            "..BBB..",
            "...B...",
        };

        public static readonly string[] BatDown =
        {
            ".......",
            "..B.B..",
            ".WEBEW.",
            "WWBBBWW",
            "W..B..W",
        };

        // Deposit beacon, 6x10. C core, G glow, B base.
        public static readonly string[] Deposit =
        {
            "..CC..",
            ".CGGC.",
            ".CGGC.",
            "..CC..",
            "..BB..",
            "..BB..",
            "..BB..",
            ".BBBB.",
            "BBBBBB",
            "BBBBBB",
        };

        // Bomb, 4x4. B body, F fuse.
        public static readonly string[] Bomb =
        {
            "..F.",
            ".BB.",
            "BBBB",
            ".BB.",
        };
    }

    /// <summary>
    /// Draws the miner, bats, ore bars, deposits and bombs in the active style's palette (inside an open,
    /// camera-transformed SpriteBatch). The matching ShapeComponent rectangles are hidden with ShapeHiddenComponent.
    /// </summary>
    public sealed class DigActorPainter
    {
        private readonly Texture2D _pixel;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public DigActorPainter(GraphicsDevice graphicsDevice)
        {
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(SpriteBatch batch, World world, IDigArtStyle style)
        {
            var p = style.Actors;
            float time = (float)_clock.Elapsed.TotalSeconds;

            foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(e).Value;
                float pulse = 0.5f + 0.5f * MathF.Sin(time * 3f + pos.X * 0.1f);
                Color glow = DigArtMath.Mix(p.DepositGlow, p.DepositCore, pulse * 0.6f);
                DrawMask(batch, DigActorSprites.Deposit, (int)pos.X, (int)pos.Y, false,
                    ch => ch == 'C' ? glow : ch == 'G' ? p.DepositCore : p.DepositBase, Color.Transparent);
            }

            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent>())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                Vector2 size = world.TryGetComponent<ShapeComponent>(e, out var shape) ? shape.Size : new Vector2(6, 3);
                DrawBar(batch, bar, pos, size, p, time);
            }

            foreach (var e in world.Query<DigBombComponent, PositionComponent>())
            {
                var bomb = world.GetComponent<DigBombComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                bool blink = bomb.Fuse < 0.6f && ((int)(time * 16f) & 1) == 0;
                DrawMask(batch, DigActorSprites.Bomb, (int)pos.X, (int)pos.Y, false,
                    ch => ch == 'F' ? (blink ? Color.White : p.BombFuse) : (bomb.Fuse < 0.28f ? p.BombFuse : p.BombBody), Color.Transparent);
            }

            foreach (var e in world.Query<DigBatComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(e).Value;
                bool up = ((int)(time * 8f + e.Id) & 1) == 0;
                bool flash = IsFlashing(world, e);
                DrawMask(batch, up ? DigActorSprites.BatUp : DigActorSprites.BatDown, (int)pos.X, (int)pos.Y - 1, false,
                    ch => flash ? Color.White : ch == 'E' ? p.BatEye : ch == 'W' ? p.BatWing : p.BatBody, Color.Transparent);
            }

            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                var bounds = world.TryGetComponent<ColliderComponent>(e, out var collider) ? collider.Bounds : new Rectangle(0, 0, 6, 10);
                float vx = world.TryGetComponent<VelocityComponent>(e, out var vel) ? vel.Value.X : 0f;
                bool walking = MathF.Abs(vx) > 1f && player.IsGrounded && (((int)(pos.X / 3f)) & 1) == 1;
                var mask = walking ? DigActorSprites.MinerWalk : DigActorSprites.MinerStand;
                int left = (int)MathF.Round(pos.X + bounds.X + bounds.Width / 2f) - 4;
                int top = (int)MathF.Round(pos.Y + bounds.Y + bounds.Height) - mask.Length;
                bool flash = IsFlashing(world, e);
                DrawMask(batch, mask, left, top, player.Facing < 0,
                    ch => flash ? Color.White : ch switch
                    {
                        'H' => p.Helmet,
                        'L' => p.Lamp,
                        'V' => p.Visor,
                        'S' => p.Suit,
                        's' => p.SuitShade,
                        'P' => p.Pack,
                        'B' => p.Boots,
                        _ => p.Suit
                    }, p.Outline);
            }
        }

        private static bool IsFlashing(World world, Entity e)
        {
            return world.TryGetComponent<DamageFlashComponent>(e, out var flash) && flash.FlashOn;
        }

        private void DrawBar(SpriteBatch batch, DigResourceBarComponent bar, Vector2 pos, Vector2 size, DigActorPalette p, float time)
        {
            bool gold = bar.Type == DigResourceBarType.Gold;
            Color main = gold ? p.Gold : p.Iron;
            Color light = gold ? p.GoldLight : p.IronLight;
            Color dark = gold ? p.GoldDark : p.IronDark;
            if (bar.HitFlashTimer > 0f)
                main = light = dark = Color.White;

            int x0 = (int)pos.X, y0 = (int)pos.Y;
            int w = Math.Max(1, (int)size.X), h = Math.Max(1, (int)size.Y);
            Fill(batch, x0 - 1, y0 - 1, w + 2, h + 2, dark);
            Fill(batch, x0, y0, w, h, main);
            Fill(batch, x0, y0, w, 1, light);
            Fill(batch, x0, y0 + h - 1, w, 1, dark);
            // A travelling glint so ore catches the eye.
            int glint = (int)((time * 6f + pos.X) % (w + 6));
            if (glint < w)
                Fill(batch, x0 + glint, y0, 1, Math.Min(2, h), Color.White);
        }

        private void DrawMask(SpriteBatch batch, string[] mask, int left, int top, bool flip, Func<char, Color> color, Color outline)
        {
            int width = mask[0].Length;
            if (outline.A > 0)
            {
                for (int y = 0; y < mask.Length; y++)
                    for (int x = 0; x < width; x++)
                    {
                        if (mask[y][flip ? width - 1 - x : x] == '.') continue;
                        Fill(batch, left + x - 1, top + y, 1, 1, outline);
                        Fill(batch, left + x + 1, top + y, 1, 1, outline);
                        Fill(batch, left + x, top + y - 1, 1, 1, outline);
                        Fill(batch, left + x, top + y + 1, 1, 1, outline);
                    }
            }

            for (int y = 0; y < mask.Length; y++)
            {
                string row = mask[y];
                for (int x = 0; x < width; x++)
                {
                    char ch = row[flip ? width - 1 - x : x];
                    if (ch == '.') continue;
                    Fill(batch, left + x, top + y, 1, 1, color(ch));
                }
            }
        }

        private void Fill(SpriteBatch batch, int x, int y, int w, int h, Color color)
        {
            batch.Draw(_pixel, new Rectangle(x, y, w, h), color);
        }
    }
}
