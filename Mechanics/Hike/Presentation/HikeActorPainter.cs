using System;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Programmer-art actors and props, drawn from flat shapes at their feet position (world pixels).</summary>
    public static partial class HikeActorPainter
    {
        public static readonly Color Fur = new Color(156, 108, 64), FurDark = new Color(112, 76, 46), Belly = new Color(230, 200, 152);
        public static readonly Color Scarf = new Color(214, 58, 48), Cape = new Color(92, 172, 86), Ink = new Color(36, 28, 30);

        // ------------------------------------------------------------------ hero

        public static void Hero(HikeShapes s, SideScrollerBodyComponent body, SideMoveStateComponent motor, HikePlayerComponent hero, HikeGear gear, float time)
        {
            if (hero.Invulnerable > 0f && (int)(time * 12f) % 2 == 0) return;
            var f = body.Feet();
            int face = body.Facing == 0 ? 1 : body.Facing;
            float squash = hero.Squash;
            var state = motor.Move;
            if (state == SideMove.Glide) squash = -.05f;
            float sx = 1f + squash * .7f, sy = 1f - squash;
            bool climbing = state == SideMove.Climb || state == SideMove.Vault;
            bool running = body.Grounded && Math.Abs(body.Velocity.X) > 20f;
            float bob = running ? MathF.Abs(MathF.Sin(time * 16f)) * 1.2f : 0f;
            var origin = new Vector2(f.X + (climbing ? face * 1.5f : 0f), f.Y - bob);

            // Dash afterimages.
            if (state == SideMove.Dash)
                for (int i = 1; i <= 3; i++)
                    s.Ellipse(origin + new Vector2(-face * i * 7f, -9f), 7f, 8f, Color.White * (.25f / i));

            // Cape on the back (folded) or spread over the head (gliding).
            bool hasCape = (gear & HikeGear.Glide) != 0;
            if (hasCape && state == SideMove.Glide)
            {
                float flap = MathF.Sin(time * 10f) * 1.2f;
                var leaf = origin + new Vector2(0f, -29f * sy + flap);
                s.Line(origin + new Vector2(-4f, -14f), leaf + new Vector2(-10f, 2f), 1f, new Color(60, 110, 60));
                s.Line(origin + new Vector2(4f, -14f), leaf + new Vector2(10f, 2f), 1f, new Color(60, 110, 60));
                s.Ellipse(leaf, 17f, 5.5f, Cape);
                s.Ellipse(leaf + new Vector2(0f, -1.5f), 15f, 2.5f, HikeShapes.Lighten(Cape, .25f));
                s.Line(leaf + new Vector2(-15f, 0f), leaf + new Vector2(15f, 0f), 1f, HikeShapes.Darken(Cape, .35f));
            }
            else if (hasCape)
                s.Tri(origin + new Vector2(-face * 4f, -4f * sy), 9f, 11f * sy, Cape, -face * .35f);

            // Feet / boots.
            var boot = (gear & HikeGear.Pound) != 0 ? new Color(110, 110, 120) : FurDark;
            float step = running ? MathF.Sin(time * 16f) * 2.5f : 0f;
            s.Ellipse(origin + new Vector2(-3f + step, -1.5f), 3f, 2f, boot);
            s.Ellipse(origin + new Vector2(3f - step, -1.5f), 3f, 2f, boot);

            // Body, belly, head.
            s.Ellipse(origin + new Vector2(0f, -8f * sy), 6.5f * sx, 7.5f * sy, Fur);
            s.Ellipse(origin + new Vector2(face * 1.8f, -7f * sy), 3.6f * sx, 5f * sy, Belly);
            var head = origin + new Vector2(face * 1f, -17f * sy);
            s.Circ(head + new Vector2(-3.5f, -5f), 2.3f, FurDark);
            s.Circ(head + new Vector2(3.5f, -5f), 2.3f, FurDark);
            s.Circ(head, 6f, Fur);
            s.Ellipse(head + new Vector2(face * 3.2f, 1.6f), 3.2f, 2.4f, Belly);
            s.Circ(head + new Vector2(face * 6f, .8f), 1.3f, Ink);
            s.Circ(head + new Vector2(face * 2.2f, -1.4f), 1.2f, Ink);
            if ((gear & HikeGear.Swim) != 0)
            {
                s.Circ(head + new Vector2(-2f, -4.4f), 1.6f, new Color(120, 200, 240));
                s.Circ(head + new Vector2(2f, -4.4f), 1.6f, new Color(120, 200, 240));
            }

            // Scarf with a fluttering tail.
            var neck = origin + new Vector2(0f, -12.5f * sy);
            s.Ellipse(neck, 6.2f * sx, 2f, Scarf);
            float speed = Math.Clamp(Math.Abs(body.Velocity.X) / 120f + (body.Grounded ? 0f : .5f), .2f, 1.2f);
            for (int i = 1; i <= 3; i++)
            {
                float wave = MathF.Sin(time * 11f + i * 1.3f) * 1.4f * speed;
                s.Ellipse(neck + new Vector2(-face * (3f + i * 3.2f * speed + 1f), wave + i * (1.2f - speed)), 2f, 1.4f, HikeShapes.Darken(Scarf, i * .06f));
            }
            if ((gear & HikeGear.Dash) != 0) s.Circ(origin + new Vector2(face * 2.5f, -9f * sy), 1.3f, new Color(140, 240, 255));

            // Climbing paws (claws) up on the wall.
            if (climbing)
            {
                var claw = (gear & HikeGear.Climb) != 0 ? new Color(245, 245, 235) : FurDark;
                float reach = MathF.Sin(time * 10f) * (Math.Abs(body.Velocity.Y) > 1f ? 2f : 0f);
                s.Circ(origin + new Vector2(face * 6f, -15f + reach), 1.8f, claw);
                s.Circ(origin + new Vector2(face * 6f, -9f - reach), 1.8f, claw);
            }

            // Bonk swipe.
            if (hero.BonkTimer > 0f)
            {
                float k = 1f - hero.BonkTimer / HikeTuning.BonkTime;
                for (int i = 0; i < 5; i++)
                {
                    float a = -1.1f + k * 1.6f + i * .32f;
                    var p = origin + new Vector2(hero.BonkDirection * (9f + MathF.Cos(a) * 9f), -10f + MathF.Sin(a) * 9f);
                    s.Circ(p, 2.2f - i * .25f, Color.White * (1f - k * .7f));
                }
            }
        }

        // ------------------------------------------------------------------ NPCs

        public static void Npc(HikeShapes s, HikeNpc npc, Vector2 f, int facing, float time)
        {
            int face = facing == 0 ? -1 : facing;
            float breathe = MathF.Sin(time * 2.2f + npc.Id) * .5f;
            var b = npc.Body; var a = npc.Accent;
            switch (npc.Shape)
            {
                case HikeNpcShape.Beaver:
                    s.Ellipse(f + new Vector2(-face * 8f, -3f), 6f, 3f, HikeShapes.Darken(b, .4f));
                    s.Ellipse(f + new Vector2(0, -9f - breathe), 8f, 9f, b);
                    s.Ellipse(f + new Vector2(face * 2f, -8f), 4.5f, 6f, new Color(214, 180, 140));
                    s.Circ(f + new Vector2(face * 1.5f, -21f - breathe), 6.5f, b);
                    s.Rect(f.X + face * 5f - 1f, f.Y - 18f - breathe, 2.5f, 3f, Color.White);
                    Eye(s, f + new Vector2(face * 3.5f, -23f - breathe));
                    s.Rect(f.X - 9f, f.Y - 28f - breathe, 18f, 2.5f, new Color(70, 100, 60));
                    s.Tri(new Vector2(f.X, f.Y - 28f - breathe), 12f, 7f, new Color(84, 120, 70));
                    break;
                case HikeNpcShape.Mole:
                    s.Ellipse(f + new Vector2(0, -7f - breathe), 8f, 7.5f, b);
                    s.Rect(f.X - 5f, f.Y - 9f - breathe, 10f, 7f, new Color(220, 200, 160));
                    s.Circ(f + new Vector2(face * 7f, -10f - breathe), 2.4f, a);
                    s.Circ(f + new Vector2(face * 3f, -12f - breathe), 1f, Ink);
                    break;
                case HikeNpcShape.Hedgehog:
                    for (int i = 0; i < 7; i++)
                    {
                        float ang = -1.9f + i * .42f;
                        s.Tri(f + new Vector2(-face * 2f, -7f), 5f, 9f, a, ang * -face + (face > 0 ? 0f : 0f));
                    }
                    s.Ellipse(f + new Vector2(0, -7f - breathe), 7.5f, 7f, HikeShapes.Darken(a, .1f));
                    s.Ellipse(f + new Vector2(face * 3f, -7f - breathe), 4.5f, 5f, b);
                    s.Circ(f + new Vector2(face * 7.5f, -7f - breathe), 1.4f, Ink);
                    Eye(s, f + new Vector2(face * 4f, -9f - breathe));
                    s.Circ(f + new Vector2(0, -16f), 3.5f, Color.White);
                    s.Circ(f + new Vector2(-2.5f, -18f), 3f, Color.White);
                    s.Circ(f + new Vector2(2.5f, -18f), 3f, Color.White);
                    break;
                case HikeNpcShape.Heron:
                    s.Line(f + new Vector2(-2f, 0), f + new Vector2(-2f, -12f), 1f, a);
                    s.Line(f + new Vector2(2f, 0), f + new Vector2(2f, -12f), 1f, a);
                    s.Ellipse(f + new Vector2(0, -15f - breathe), 6f, 5f, b);
                    s.Line(f + new Vector2(face * 2f, -18f - breathe), f + new Vector2(face * 3f, -26f - breathe), 2f, b);
                    s.Circ(f + new Vector2(face * 3f, -28f - breathe), 3.2f, b);
                    s.Tri(f + new Vector2(face * 5f, -28f - breathe), 2.5f, 8f, a, face * MathF.PI / 2f);
                    Eye(s, f + new Vector2(face * 3.5f, -29f - breathe));
                    s.Line(f + new Vector2(face * 6f, -16f), f + new Vector2(face * 22f, -30f), 1f, new Color(120, 90, 60));
                    s.Line(f + new Vector2(face * 22f, -30f), f + new Vector2(face * 24f, 10f + MathF.Sin(time * 2f) * 2f), 1f, new Color(230, 230, 230, 160));
                    break;
                case HikeNpcShape.Owl:
                    s.Ellipse(f + new Vector2(0, -10f - breathe), 8.5f, 10f, b);
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 5f, 6f, a);
                    s.Tri(f + new Vector2(-5f, -18f - breathe), 4f, 5f, b, -.3f);
                    s.Tri(f + new Vector2(5f, -18f - breathe), 4f, 5f, b, .3f);
                    s.Circ(f + new Vector2(-3f, -14f - breathe), 3f, Color.White);
                    s.Circ(f + new Vector2(3f, -14f - breathe), 3f, Color.White);
                    s.Circ(f + new Vector2(-3f + face, -14f - breathe), 1.4f, Ink);
                    s.Circ(f + new Vector2(3f + face, -14f - breathe), 1.4f, Ink);
                    s.Tri(f + new Vector2(0, -10f - breathe), 2.5f, 3f, new Color(240, 170, 60), MathF.PI);
                    break;
                case HikeNpcShape.Badger:
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 9f, 8f, b);
                    s.Circ(f + new Vector2(face * 3f, -17f - breathe), 6f, b);
                    s.Ellipse(f + new Vector2(face * 3f, -18f - breathe), 1.8f, 6f, a);
                    Eye(s, f + new Vector2(face * 6f, -17f - breathe));
                    s.Ellipse(f + new Vector2(face * 3f, -23f - breathe), 7f, 3.5f, new Color(220, 170, 40));
                    s.Circ(f + new Vector2(face * 7f, -24f - breathe), 4f + MathF.Sin(time * 6f) * .4f, new Color(255, 230, 140, 90));
                    s.Circ(f + new Vector2(face * 7f, -24f - breathe), 1.6f, new Color(255, 240, 180));
                    break;
                case HikeNpcShape.Swallow:
                    s.Ellipse(f + new Vector2(0, -7f - breathe), 5.5f, 6.5f, b);
                    s.Ellipse(f + new Vector2(face * 1.5f, -6f - breathe), 3.5f, 4.5f, new Color(240, 232, 220));
                    s.Tri(f + new Vector2(-face * 6f, -5f), 3f, 9f, b, face * 1.9f);
                    s.Circ(f + new Vector2(face * 1.5f, -14f - breathe), 4.2f, b);
                    s.Circ(f + new Vector2(face * 3.5f, -12.5f - breathe), 2f, a);
                    s.Tri(f + new Vector2(face * 6f, -14f - breathe), 2f, 3.5f, new Color(60, 50, 40), face * MathF.PI / 2f);
                    Eye(s, f + new Vector2(face * 2.5f, -15f - breathe));
                    s.Rect(f.X - face * 5f - 3f, f.Y - 9f - breathe, 6f, 6f, new Color(170, 130, 80));
                    s.Rect(f.X - face * 5f - 3f, f.Y - 9f - breathe, 6f, 1.5f, new Color(120, 90, 56));
                    break;
                case HikeNpcShape.Goat:
                    s.Ellipse(f + new Vector2(0, -9f - breathe), 8f, 7f, b);
                    s.Rect(f.X - 6f, f.Y - 4f, 2f, 4f, a); s.Rect(f.X + 4f, f.Y - 4f, 2f, 4f, a);
                    s.Ellipse(f + new Vector2(face * 6f, -17f - breathe), 4.5f, 5.5f, b);
                    s.Ellipse(f + new Vector2(face * 9f, -14f - breathe), 2.5f, 2.2f, HikeShapes.Darken(b, .12f));
                    s.Line(f + new Vector2(face * 4f, -21f - breathe), f + new Vector2(-face * 2f, -25f - breathe), 2f, a);
                    s.Line(f + new Vector2(face * 6f, -21f - breathe), f + new Vector2(face * 1f, -26f - breathe), 2f, a);
                    s.Tri(f + new Vector2(face * 7f, -10f - breathe), 2f, 4f, HikeShapes.Darken(b, .2f), MathF.PI);
                    Eye(s, f + new Vector2(face * 7.5f, -18f - breathe));
                    s.Rect(f.X - 7f, f.Y - 13f - breathe, 14f, 2f, new Color(200, 70, 60));
                    break;
                case HikeNpcShape.Bear:
                    s.Ellipse(f + new Vector2(0, -10f - breathe), 10f, 10f, b);
                    s.Ellipse(f + new Vector2(face * 1f, -9f - breathe), 6f, 6.5f, a);
                    s.Circ(f + new Vector2(face * 2f, -22f - breathe), 6.5f, b);
                    s.Circ(f + new Vector2(-face * 2f, -28f - breathe), 2.2f, b);
                    s.Circ(f + new Vector2(face * 5f, -28f - breathe), 2.2f, b);
                    s.Ellipse(f + new Vector2(face * 6f, -20f - breathe), 2.6f, 2.2f, a);
                    s.Circ(f + new Vector2(face * 8f, -20.5f - breathe), 1f, Ink);
                    Eye(s, f + new Vector2(face * 4.5f, -23f - breathe));
                    // Beekeeper's veil brim.
                    s.Rect(f.X - 9f + face * 2f, f.Y - 30f - breathe, 18f, 2f, new Color(236, 230, 210));
                    s.Rect(f.X - 9f + face * 2f, f.Y - 30f - breathe, 1f, 9f, new Color(236, 230, 210, 140));
                    s.Rect(f.X + 8f + face * 2f, f.Y - 30f - breathe, 1f, 9f, new Color(236, 230, 210, 140));
                    break;
                case HikeNpcShape.Hare:
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 5.5f, 8f, b);
                    s.Ellipse(f + new Vector2(-1.5f, -28f - breathe), 1.8f, 6f, b, -.15f);
                    s.Ellipse(f + new Vector2(2f, -28f - breathe), 1.8f, 6f, b, .2f);
                    s.Circ(f + new Vector2(face * 1.5f, -18f - breathe), 4.5f, b);
                    s.Rect(f.X - 4.5f, f.Y - 21f - breathe, 9f, 1.8f, new Color(220, 60, 60));
                    Eye(s, f + new Vector2(face * 3f, -18.5f - breathe));
                    s.Circ(f + new Vector2(face * 5.5f, -17f - breathe), 1f, a);
                    break;
                case HikeNpcShape.Otter:
                    s.Ellipse(f + new Vector2(-face * 7f, -2f), 5f, 1.8f, b, -face * .3f);
                    s.Ellipse(f + new Vector2(0, -6f - breathe), 5.5f, 6.5f, b);
                    s.Circ(f + new Vector2(face * 1f, -13f - breathe), 4.5f, b);
                    s.Ellipse(f + new Vector2(face * 2.5f, -12f - breathe), 2.6f, 2f, a);
                    Eye(s, f + new Vector2(face * 2f, -14.5f - breathe));
                    break;
                case HikeNpcShape.Stoat: // long body, trail builder's stone under one arm
                    s.Ellipse(f + new Vector2(-face * 6f, -4f), 4f, 1.6f, HikeShapes.Darken(b, .3f), -face * .4f);
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 4f, 8f, b);
                    s.Ellipse(f + new Vector2(face * 1f, -7f - breathe), 2.4f, 5.5f, a);
                    s.Circ(f + new Vector2(face * 1.5f, -17f - breathe), 3.8f, b);
                    s.Circ(f + new Vector2(-face * 1f, -20.5f - breathe), 1.4f, b);
                    s.Circ(f + new Vector2(face * 3.5f, -20f - breathe), 1.4f, b);
                    Eye(s, f + new Vector2(face * 3f, -17.5f - breathe));
                    s.Ellipse(f + new Vector2(face * 6f, -8f - breathe), 3.5f, 2.6f, new Color(150, 150, 156));
                    break;
                case HikeNpcShape.Raccoon: // masked face, ringed tail, a brush
                    for (int i = 0; i < 3; i++) s.Ellipse(f + new Vector2(-face * (6f + i * 2.5f), -4f - i * 2f), 2.6f, 2f, i % 2 == 0 ? b : a);
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 7f, 7.5f, b);
                    s.Circ(f + new Vector2(face * 2f, -17f - breathe), 5.5f, b);
                    s.Rect(f.X + face * 2f - 5f, f.Y - 19f - breathe, 10f, 3f, a);
                    s.Tri(f + new Vector2(-2f + face * 2f, -21f - breathe), 3f, 4f, b);
                    s.Tri(f + new Vector2(4f + face * 2f, -21f - breathe), 3f, 4f, b);
                    s.Circ(f + new Vector2(face * 4f, -17.8f - breathe), 1f, Color.White);
                    s.Line(f + new Vector2(face * 6f, -8f), f + new Vector2(face * 11f, -16f), 1.2f, new Color(150, 110, 70));
                    s.Circ(f + new Vector2(face * 11.5f, -17f), 1.6f, new Color(220, 90, 90));
                    break;
                case HikeNpcShape.Gull: // keeper's cap
                    s.Line(f + new Vector2(-2f, 0), f + new Vector2(-2f, -5f), 1f, new Color(230, 170, 60));
                    s.Line(f + new Vector2(2f, 0), f + new Vector2(2f, -5f), 1f, new Color(230, 170, 60));
                    s.Ellipse(f + new Vector2(0, -10f - breathe), 7f, 6f, b);
                    s.Ellipse(f + new Vector2(-face * 2f, -11f - breathe), 5f, 3f, a, -face * .2f);
                    s.Circ(f + new Vector2(face * 2f, -18f - breathe), 4.2f, b);
                    s.Tri(f + new Vector2(face * 6f, -18f - breathe), 2.2f, 5f, new Color(236, 190, 60), face * MathF.PI / 2f);
                    Eye(s, f + new Vector2(face * 3f, -19f - breathe));
                    s.Rect(f.X + face * 2f - 4.5f, f.Y - 23f - breathe, 9f, 2.5f, new Color(40, 50, 80));
                    s.Rect(f.X + face * 2f - 3.5f, f.Y - 25f - breathe, 7f, 2f, new Color(40, 50, 80));
                    break;
                case HikeNpcShape.Crow: // a little hammer
                    s.Line(f + new Vector2(-2f, 0), f + new Vector2(-2f, -5f), 1f, new Color(60, 60, 60));
                    s.Line(f + new Vector2(2f, 0), f + new Vector2(2f, -5f), 1f, new Color(60, 60, 60));
                    s.Ellipse(f + new Vector2(0, -10f - breathe), 6.5f, 6.5f, b);
                    s.Tri(f + new Vector2(-face * 6f, -8f), 3f, 7f, b, face * 1.8f);
                    s.Circ(f + new Vector2(face * 2f, -18f - breathe), 4.5f, b);
                    s.Tri(f + new Vector2(face * 6.5f, -18f - breathe), 2.6f, 5f, new Color(90, 90, 96), face * MathF.PI / 2f);
                    Eye(s, f + new Vector2(face * 3f, -19f - breathe));
                    s.Line(f + new Vector2(face * 5f, -10f), f + new Vector2(face * 9f, -4f), 1.2f, new Color(140, 100, 60));
                    s.Rect(f.X + face * 9f - 2.5f, f.Y - 6f, 5f, 2.5f, a);
                    break;
                case HikeNpcShape.Bat: // folded wings, a lantern on a pole
                    s.Ellipse(f + new Vector2(0, -8f - breathe), 5.5f, 7.5f, b);
                    s.Tri(f + new Vector2(-5f, -6f), 4f, 10f, HikeShapes.Darken(b, .25f), .3f);
                    s.Tri(f + new Vector2(5f, -6f), 4f, 10f, HikeShapes.Darken(b, .25f), -.3f);
                    s.Circ(f + new Vector2(face * 1f, -16f - breathe), 4.2f, b);
                    s.Tri(f + new Vector2(-2.5f + face, -19f - breathe), 3f, 5f, b);
                    s.Tri(f + new Vector2(2.5f + face, -19f - breathe), 3f, 5f, b);
                    Eye(s, f + new Vector2(face * 2.5f, -16.5f - breathe));
                    s.Line(f + new Vector2(face * 7f, 0f), f + new Vector2(face * 7f, -22f), 1f, new Color(120, 90, 60));
                    s.Circ(f + new Vector2(face * 7f, -22f), 5f + MathF.Sin(time * 4f) * .5f, a * .35f);
                    s.Circ(f + new Vector2(face * 7f, -22f), 2f, a);
                    break;
            }
        }

        private static void Eye(HikeShapes s, Vector2 at)
        {
            s.Circ(at, 1.2f, Ink);
            s.Circ(at + new Vector2(.4f, -.4f), .45f, Color.White);
        }

        // ------------------------------------------------------------------ critters

        public static void Critter(HikeShapes s, HikeCritterComponent c, SideScrollerBodyComponent body, int direction, float time)
        {
            var f = body.Feet();
            var flash = c.Flash > 0f ? Color.White : (Color?)null;
            switch (c.Kind)
            {
                case HikeCritterKind.Beetle:
                {
                    float leg = MathF.Sin(c.Anim * 18f) * 1.5f;
                    for (int i = -1; i <= 1; i++) s.Line(f + new Vector2(i * 4f, -3f), f + new Vector2(i * 4f + leg * (i == 0 ? -1 : 1), 0f), 1f, Ink);
                    s.Ellipse(f + new Vector2(0, -5f), 7.5f, 4.8f, flash ?? new Color(70, 70, 150));
                    s.Ellipse(f + new Vector2(-1f, -7f), 4f, 1.6f, new Color(150, 150, 230));
                    s.Circ(f + new Vector2(direction * 7f, -4f), 2.6f, flash ?? new Color(40, 40, 70));
                    s.Circ(f + new Vector2(direction * 8f, -4.6f), .8f, Color.White);
                    break;
                }
                case HikeCritterKind.Hopper:
                {
                    float stretch = body.Grounded ? 1f : 1.25f;
                    s.Ellipse(f + new Vector2(0, -4.5f * stretch), 6.5f / stretch, 4.5f * stretch, flash ?? new Color(90, 170, 80));
                    s.Ellipse(f + new Vector2(0, -3f * stretch), 4f / stretch, 2.5f, new Color(200, 220, 150));
                    s.Circ(f + new Vector2(-3f, -9f * stretch), 2.2f, flash ?? new Color(90, 170, 80));
                    s.Circ(f + new Vector2(3f, -9f * stretch), 2.2f, flash ?? new Color(90, 170, 80));
                    s.Circ(f + new Vector2(-3f + direction * .6f, -9.4f * stretch), 1f, Ink);
                    s.Circ(f + new Vector2(3f + direction * .6f, -9.4f * stretch), 1f, Ink);
                    break;
                }
                case HikeCritterKind.Moth:
                {
                    var c0 = body.Center;
                    float flap = MathF.Abs(MathF.Sin(time * 14f + c.Anim));
                    s.Ellipse(c0 + new Vector2(-5f, -1f), 5f, 1.5f + flap * 4f, flash ?? new Color(236, 226, 196), -.3f);
                    s.Ellipse(c0 + new Vector2(5f, -1f), 5f, 1.5f + flap * 4f, flash ?? new Color(236, 226, 196), .3f);
                    s.Ellipse(c0, 2.2f, 4.2f, flash ?? new Color(150, 130, 100));
                    s.Line(c0 + new Vector2(-1f, -4f), c0 + new Vector2(-3f, -8f), 1f, Ink);
                    s.Line(c0 + new Vector2(1f, -4f), c0 + new Vector2(3f, -8f), 1f, Ink);
                    break;
                }
                case HikeCritterKind.Crab:
                {
                    float scuttle = MathF.Sin(c.Anim * 14f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Line(f + new Vector2(i * 5f, -2f), f + new Vector2(i * 8f + scuttle, 0f), 1f, new Color(180, 70, 40));
                        s.Circ(f + new Vector2(i * 9f, -5f), 2.6f, flash ?? new Color(230, 110, 60));
                    }
                    s.Ellipse(f + new Vector2(0, -4f), 7f, 3.5f, flash ?? new Color(220, 100, 56));
                    s.Ellipse(f + new Vector2(0, -7.5f), 6.5f, 4.5f, flash ?? new Color(130, 120, 130));
                    for (int i = -1; i <= 1; i++) s.Tri(f + new Vector2(i * 3.5f, -10f), 3f, 4f, new Color(180, 170, 180));
                    s.Circ(f + new Vector2(-2f, -4.5f), .9f, Ink);
                    s.Circ(f + new Vector2(2f, -4.5f), .9f, Ink);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ pickups and props

        public static void Pickup(HikeShapes s, HikePickupComponent p, float time)
        {
            var c = p.Center + new Vector2(0f, MathF.Sin(time * 3f + p.Bob) * 2f);
            switch (p.Kind)
            {
                case HikeMarker.Coin:
                {
                    float spin = MathF.Abs(MathF.Cos(time * 3f + p.Bob)) * 4f + .7f;
                    s.Ellipse(c, spin, 4.2f, new Color(196, 140, 30));
                    s.Ellipse(c, spin * .75f, 3.2f, new Color(252, 210, 80));
                    break;
                }
                case HikeMarker.Seed:
                    s.Circ(c, 9f + MathF.Sin(time * 4f) * 1f, new Color(255, 200, 80, 50));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * MathF.PI / 3f + time;
                        s.Circ(c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 5f, 2.6f, new Color(255, 214, 70));
                    }
                    s.Circ(c, 3.4f, new Color(190, 110, 40));
                    break;
                case HikeMarker.Spool:
                    s.Ellipse(c, 5f, 6f, new Color(150, 90, 190));
                    s.Rect(c.X - 5f, c.Y - 1f, 10f, 2f, Color.White);
                    s.Rect(c.X - 6f, c.Y - 7f, 12f, 2f, new Color(170, 130, 90));
                    s.Rect(c.X - 6f, c.Y + 5f, 12f, 2f, new Color(170, 130, 90));
                    break;
                case HikeMarker.Kite:
                    s.Tri(c, 12f, 8f, new Color(230, 70, 70));
                    s.Tri(c, 12f, 10f, new Color(250, 210, 80), MathF.PI);
                    for (int i = 1; i <= 4; i++) s.Circ(c + new Vector2(-i * 3f, 10f + i * 3f + MathF.Sin(time * 4f + i)), 1.2f, new Color(230, 70, 70));
                    break;
                case HikeMarker.Bell:
                    s.Circ(c, 10f, new Color(255, 220, 120, 50));
                    s.Ellipse(c + new Vector2(0, -1f), 5.5f, 6f, new Color(214, 170, 60));
                    s.Rect(c.X - 7f, c.Y + 3f, 14f, 2.5f, new Color(190, 140, 50));
                    s.Circ(c + new Vector2(0, 6f), 1.8f, new Color(120, 90, 40));
                    s.Rect(c.X - 1f, c.Y - 9f, 2f, 3f, new Color(120, 90, 40));
                    break;
                case HikeMarker.Bee:
                {
                    var b = c + new Vector2(MathF.Sin(time * 3f + p.Bob) * 6f, MathF.Sin(time * 7f + p.Bob) * 3f);
                    s.Ellipse(b + new Vector2(-2f, -4f), 3f, 2f, new Color(230, 240, 255, 200));
                    s.Ellipse(b + new Vector2(2f, -4f), 3f, 2f, new Color(230, 240, 255, 200));
                    s.Ellipse(b, 4.5f, 3.5f, new Color(246, 196, 50));
                    s.Rect(b.X - 1f, b.Y - 3.5f, 1.8f, 7f, new Color(50, 40, 30));
                    s.Rect(b.X + 2f, b.Y - 3f, 1.4f, 6f, new Color(50, 40, 30));
                    break;
                }
                case HikeMarker.Cache: // a small wooden box with a coin on top
                    s.Rect(c.X - 6f, c.Y - 3f, 12f, 8f, new Color(140, 96, 56));
                    s.Rect(c.X - 6f, c.Y - 4f, 12f, 2f, new Color(170, 120, 70));
                    s.Rect(c.X - 1f, c.Y - 2f, 2f, 3f, new Color(250, 210, 80));
                    s.Circ(c + new Vector2(0, -8f), 2.5f, new Color(252, 210, 80));
                    break;
                case HikeMarker.Fossil: // a curled shell
                    s.Circ(c, 9f, new Color(255, 240, 210, 40));
                    s.Circ(c, 5.5f, new Color(220, 206, 176));
                    s.Circ(c + new Vector2(1f, -.5f), 3.5f, new Color(190, 172, 140));
                    s.Circ(c + new Vector2(1.5f, -1f), 1.6f, new Color(220, 206, 176));
                    break;
                case HikeMarker.Lens: // a glass disc
                    s.Circ(c, 10f + MathF.Sin(time * 4f) * 1f, new Color(200, 240, 255, 50));
                    s.Circ(c, 5.5f, new Color(150, 200, 230));
                    s.Circ(c, 4f, new Color(210, 240, 255));
                    s.Circ(c + new Vector2(-1.5f, -1.5f), 1.4f, Color.White);
                    break;
                case HikeMarker.Charm:
                    s.Circ(c, 10f + MathF.Sin(time * 5f) * 2f, new Color(140, 230, 255, 60));
                    s.Circ(c, 5f, new Color(120, 220, 250));
                    s.Circ(c + new Vector2(-1.5f, -1.5f), 2f, Color.White);
                    break;
            }
        }

        public static void Campfire(HikeShapes s, Vector2 f, bool lit, float time)
        {
            if (lit) s.Circ(f + new Vector2(0, -8f), 20f + MathF.Sin(time * 7f) * 1.5f, new Color(255, 150, 60, 40));
            for (int i = -2; i <= 2; i++) s.Ellipse(f + new Vector2(i * 4f, -1.5f), 2.6f, 2f, new Color(120, 120, 126));
            s.Line(f + new Vector2(-7f, -1f), f + new Vector2(6f, -5f), 2.5f, new Color(110, 72, 44));
            s.Line(f + new Vector2(7f, -1f), f + new Vector2(-6f, -5f), 2.5f, new Color(130, 86, 52));
            float h = lit ? 11f : 6f;
            float flick = MathF.Sin(time * 13f) * 1.2f;
            s.Tri(f + new Vector2(0, -3f), 9f, h + flick, new Color(240, 110, 40));
            s.Tri(f + new Vector2(0, -3f), 5f, h * .65f - flick * .5f, new Color(255, 210, 90));
        }

        /// <summary>A trail cairn: stacked stones; topped = a white stone and a little flag.</summary>
        public static void Cairn(HikeShapes s, Vector2 f, bool topped, float time)
        {
            var stone = new Color(150, 146, 140);
            s.Ellipse(f + new Vector2(0, -3f), 8f, 3.5f, HikeShapes.Darken(stone, .15f));
            s.Ellipse(f + new Vector2(0, -8.5f), 6.5f, 3f, stone);
            s.Ellipse(f + new Vector2(.5f, -13f), 5f, 2.5f, HikeShapes.Lighten(stone, .1f));
            if (topped)
            {
                s.Ellipse(f + new Vector2(0, -17f), 3.5f, 2.2f, new Color(240, 238, 230));
                Flag(s, f + new Vector2(3f, -14f), new Color(240, 200, 80), time, 14f);
            }
            else s.Ellipse(f + new Vector2(6f, -2f), 3f, 2f, new Color(240, 238, 230));
        }

        /// <summary>A deep lantern on a post; lit = a soft green glow.</summary>
        public static void Lantern(HikeShapes s, Vector2 f, bool lit, float time)
        {
            s.Rect(f.X - 1f, f.Y - 22f, 2f, 22f, new Color(90, 70, 50));
            s.Rect(f.X - 1f, f.Y - 22f, 7f, 1.5f, new Color(90, 70, 50));
            var at = f + new Vector2(6f, -16f);
            if (lit) s.Circ(at, 14f + MathF.Sin(time * 3f) * 1.5f, new Color(150, 255, 200, 45));
            s.Rect(at.X - 3.5f, at.Y - 4f, 7f, 8f, new Color(60, 56, 52));
            s.Rect(at.X - 2.5f, at.Y - 3f, 5f, 6f, lit ? new Color(180, 255, 210) : new Color(40, 50, 50));
        }

        /// <summary>A lookout bench facing the view.</summary>
        public static void LookoutBench(HikeShapes s, Vector2 f, bool visited)
        {
            var wood = new Color(150, 104, 64);
            s.Rect(f.X - 11f, f.Y - 7f, 22f, 2.5f, wood);
            s.Rect(f.X - 11f, f.Y - 13f, 22f, 2f, HikeShapes.Darken(wood, .15f));
            s.Rect(f.X - 9f, f.Y - 13f, 2f, 13f, HikeShapes.Darken(wood, .3f));
            s.Rect(f.X + 7f, f.Y - 13f, 2f, 13f, HikeShapes.Darken(wood, .3f));
            if (visited) s.Circ(f + new Vector2(0, -17f), 1.8f, new Color(240, 200, 80));
        }

        public static void Sign(HikeShapes s, Vector2 f)
        {
            s.Rect(f.X - 1f, f.Y - 16f, 2f, 16f, new Color(110, 76, 46));
            s.Rect(f.X - 9f, f.Y - 20f, 18f, 9f, new Color(180, 130, 80));
            s.Rect(f.X - 6f, f.Y - 17f, 12f, 1f, new Color(110, 76, 46));
            s.Rect(f.X - 6f, f.Y - 14f, 9f, 1f, new Color(110, 76, 46));
        }

        public static void Flag(HikeShapes s, Vector2 f, Color color, float time, float height = 26f)
        {
            s.Rect(f.X - 1f, f.Y - height, 2f, height, new Color(220, 220, 220));
            float wave = MathF.Sin(time * 5f) * 1.5f;
            s.Tri(new Vector2(f.X + 1f, f.Y - height + 5f), 10f, 14f + wave, color, MathF.PI / 2f);
        }

        public static void Summit(HikeShapes s, Vector2 f, bool lit, float time)
        {
            for (int i = 0; i < 3; i++) s.Ellipse(f + new Vector2((i - 1) * 6f, -3f), 5f, 3.5f, new Color(150, 150, 160));
            s.Ellipse(f + new Vector2(0, -8f), 5f, 3.5f, new Color(170, 170, 180));
            if (lit)
            {
                s.Circ(f + new Vector2(0, -16f), 28f + MathF.Sin(time * 3f) * 3f, new Color(255, 220, 120, 50));
                s.Circ(f + new Vector2(0, -16f), 6f, new Color(255, 230, 150));
            }
            Flag(s, f + new Vector2(0, -10f), new Color(214, 58, 48), time, 34f);
        }

        /// <summary>A little building behind an NPC (programmer-art set dressing).</summary>
        public static void Hut(HikeShapes s, Vector2 f, int width, int height, Color wall, Color roof)
        {
            s.Rect(f.X - width / 2f, f.Y - height, width, height, wall);
            s.Tri(new Vector2(f.X, f.Y - height), width + 10f, height * .7f, roof);
            s.Rect(f.X - 4f, f.Y - 12f, 8f, 12f, HikeShapes.Darken(wall, .45f));
            s.Rect(f.X + width / 2f - 10f, f.Y - height + 6f, 6f, 6f, new Color(250, 230, 160));
        }

        public static void Tree(HikeShapes s, Vector2 f, int kind, float size, Color leaves, float time)
        {
            float sway = MathF.Sin(time * 1.3f + f.X * .05f) * 1.2f;
            switch (kind)
            {
                case 0: // round tree
                    s.Rect(f.X - 2f, f.Y - 22f * size, 4f, 22f * size, new Color(110, 78, 50));
                    s.Circ(f + new Vector2(sway, -28f * size), 12f * size, HikeShapes.Darken(leaves, .1f));
                    s.Circ(f + new Vector2(-7f * size + sway, -22f * size), 8f * size, leaves);
                    s.Circ(f + new Vector2(7f * size + sway, -24f * size), 9f * size, HikeShapes.Lighten(leaves, .08f));
                    break;
                case 1: // pine
                    s.Rect(f.X - 2f, f.Y - 10f * size, 4f, 10f * size, new Color(100, 70, 46));
                    for (int i = 0; i < 3; i++)
                        s.Tri(new Vector2(f.X + sway * i * .4f, f.Y - (8f + i * 9f) * size), (22f - i * 5f) * size, 16f * size, HikeShapes.Darken(leaves, .05f * i));
                    break;
                default: // snowy pine
                    s.Rect(f.X - 1.5f, f.Y - 8f * size, 3f, 8f * size, new Color(100, 70, 46));
                    for (int i = 0; i < 3; i++)
                    {
                        var at = new Vector2(f.X, f.Y - (6f + i * 7f) * size);
                        s.Tri(at, (16f - i * 4f) * size, 12f * size, new Color(70, 110, 90));
                        s.Tri(at + new Vector2(0, -6f * size), (8f - i * 2f) * size, 6f * size, new Color(240, 246, 255));
                    }
                    break;
            }
        }
    }
}
