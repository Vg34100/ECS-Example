using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PixelTerrain.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>The reasons-to-dig enemies, their globs and slime (DigCritterSprites, family Mob).</summary>
    public sealed partial class DigActorPainter
    {
        private void Mob(IDigArtStyle style, string key, string[] mask, Color main, int x, int y, bool flip, bool flash) =>
            Sprite(style, key, mask, DigSpriteFamily.Mob, (int)(main.PackedValue & 0xffffff), x, y, flip, flash ? Color.White : (Color?)null);

        private void DrawCritter(World world, Entity e, DigEnemyComponent enemy, Vector2 pos, IDigArtStyle style, float time, bool flash)
        {
            int x = (int)pos.X, y = (int)pos.Y;
            var main = enemy.BaseColor;
            switch (enemy.Kind)
            {
                case DigEnemyKind.Grub:
                {
                    var grub = world.TryGetComponent<DigGrubComponent>(e, out var g) ? g : default;
                    bool left = grub.Velocity.X < -0.5f;
                    if (!grub.Awake) Mob(style, "grub-s", DigCritterSprites.GrubSleep, main, x, y, false, flash);
                    else Mob(style, "grub-" + ((int)(time * 8f) & 1), ((int)(time * 8f) & 1) == 0 ? DigCritterSprites.Grub0 : DigCritterSprites.Grub1, main, x - 1, y, left, flash);
                    if (!grub.Awake && ((int)(time * 1.3f + e.Id) % 3) == 0) Fill(x + 4, y - 2 - ((int)(time * 3f) % 3), 1, 1, new Color(200, 200, 230, 160)); // zzz
                    break;
                }
                case DigEnemyKind.Thief:
                {
                    var thief = world.TryGetComponent<DigThiefComponent>(e, out var t) ? t : default;
                    bool left = thief.Walk.Direction < 0;
                    int f = ((int)(pos.X * 0.6f)) & 1;
                    if (thief.Stolen > 0) Mob(style, "sack", DigCritterSprites.Sack, new Color(150, 110, 70), left ? x + 4 : x - 2, y + 1, left, flash);
                    Mob(style, "thief-" + f, f == 0 ? DigCritterSprites.Thief0 : DigCritterSprites.Thief1, main, x, y, left, flash);
                    break;
                }
                case DigEnemyKind.Tick:
                {
                    bool dropped = world.TryGetComponent<DigTickComponent>(e, out var t) && t.Dropped;
                    Mob(style, dropped ? "tick-w" : "tick-h", dropped ? DigCritterSprites.TickWalk : DigCritterSprites.TickHang, main, x, y, false, flash);
                    break;
                }
                case DigEnemyKind.Mimic:
                {
                    bool awake = world.TryGetComponent<DigMimicComponent>(e, out var m) && m.Awake;
                    var rock = new Color(96, 98, 108);
                    Mob(style, awake ? "mimic-a" : "mimic-s", awake ? DigCritterSprites.MimicAwake : DigCritterSprites.MimicSleep, rock, x, y, false, flash);
                    break;
                }
                case DigEnemyKind.Spitter:
                {
                    var s = world.TryGetComponent<DigSpitterComponent>(e, out var sp) ? sp : default;
                    bool rear = s.Windup > 0f;
                    Mob(style, rear ? "spit-r" : "spit", rear ? DigCritterSprites.SpitterRear : DigCritterSprites.Spitter0, main, x, y, s.Walk.Direction < 0, flash);
                    break;
                }
                case DigEnemyKind.Mole:
                {
                    int f = ((int)(time * 9f)) & 1;
                    Mob(style, "mole-" + f, f == 0 ? DigCritterSprites.Mole0 : DigCritterSprites.Mole1, main, x, y, false, flash);
                    break;
                }
                case DigEnemyKind.FireBat:
                {
                    var bat = world.TryGetComponent<DigFireBatComponent>(e, out var b) ? b : default;
                    if (bat.State == DigFireBatState.Dive) Mob(style, "fbat-d", DigCritterSprites.FireBatDive, main, x - 1, y - 1, false, flash);
                    else
                    {
                        int f = ((int)(time * (bat.State == DigFireBatState.Windup ? 22f : 12f) + e.Id)) & 1;
                        Mob(style, "fbat-" + f, f == 0 ? DigCritterSprites.FireBat0 : DigCritterSprites.FireBat1, bat.State == DigFireBatState.Windup ? new Color(255, 200, 90) : main, x - 1, y - 1, false, flash);
                    }
                    break;
                }
                case DigEnemyKind.Worm:
                {
                    if (world.TryGetComponent<DigWormComponent>(e, out var worm) && worm.Trail != null)
                    {
                        // Body: shrinking rings along the head's recent path (newest first), drawn only in air (it is in rock most of the time: the tunnel shows it).
                        int n = worm.Trail.Length;
                        for (int i = n - 1; i >= 1; i--)
                        {
                            var p = worm.Trail[(worm.TrailHead - i + n) % n];
                            int r = Math.Max(1, 3 - i / 4);
                            var c = (i & 1) == 0 ? main : DigArtMath.Mix(main, Color.Black, 0.35f);
                            FillAir((int)p.X - r, (int)p.Y - r, r * 2 + 1, r * 2 + 1, flash ? Color.White : c);
                        }
                    }
                    Mob(style, "worm", DigCritterSprites.WormHead, main, x, y, false, flash);
                    break;
                }
                case DigEnemyKind.Slug:
                {
                    var slug = world.TryGetComponent<DigSlugComponent>(e, out var s) ? s : default;
                    int f = ((int)(time * 3f)) & 1;
                    Mob(style, "slug-" + f, f == 0 ? DigCritterSprites.Slug0 : DigCritterSprites.Slug1, main, x - 1, y, slug.Walk.Direction < 0, flash);
                    break;
                }
            }
        }

        private void DrawCritterExtras(World world, float time)
        {
            foreach (var e in world.Query<DigHazardSpotComponent, PositionComponent>())
            {
                var spot = world.GetComponent<DigHazardSpotComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                float life = 1f - spot.Age / Math.Max(0.01f, spot.Lifetime);
                var hot = Color.Lerp(new Color(120, 30, 10), new Color(255, 150, 50), life) * (0.5f + 0.5f * life);
                int x = (int)pos.X, y = (int)pos.Y;
                FillAir(x, y + 1, 6, 1, hot);
                if (((int)(time * 6f + x) & 3) == 0 && life > 0.3f) FillAir(x + (int)(time * 7f + x) % 6, y, 1, 1, new Color(255, 220, 140));
            }
            foreach (var e in world.Query<PixelProjectileComponent, DigGlobComponent>())
            {
                var p = world.GetComponent<PixelProjectileComponent>(e).Position;
                Fill((int)p.X - 1, (int)p.Y - 1, 3, 3, new Color(120, 220, 70));
                Fill((int)p.X, (int)p.Y - 1, 1, 1, new Color(230, 255, 190));
            }
        }
    }
}
