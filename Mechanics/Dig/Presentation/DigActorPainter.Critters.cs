using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PixelTerrain.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// The reasons-to-dig enemies, their globs and slime (DigCritterSprites, family Mob). Clarity pass: each kind is
    /// drawn at its <see cref="DigClarityRules.Look"/> scale (Scale2x-smoothed masks, pinned to the collider's foot,
    /// centre or top), with a dark rim that heats up red as it winds up an attack (<see
    /// cref="DigClaritySystem.Telegraph"/>, a "!" over it at full), and a white flash with a red rim when hurt.
    /// </summary>
    public sealed partial class DigActorPainter
    {
        private readonly Dictionary<string, string[]> _mobMasks = new Dictionary<string, string[]>();
        private DigCritterLook _look;
        private DigCritterLook.Pin _pin;
        private float _tell;
        private bool _hurt, _rim;
        private Rectangle _mobRect;

        private string[] MobMask(string key, string[] mask, int scale, bool rim)
        {
            string k = key + "@" + scale + (rim ? "o" : "");
            if (_mobMasks.TryGetValue(k, out var m)) return m;
            m = DigMask.Scale(mask, scale);
            if (rim) m = DigMask.Dilate(m);
            _mobMasks[k] = m;
            return m;
        }

        /// <summary>The sprite rectangle a 1x mask at (x, y) becomes at the current look's scale and pin.</summary>
        internal static Rectangle Scaled(int x, int y, int w, int h, int scale, DigCritterLook.Pin pin)
        {
            int sw = w * scale, sh = h * scale;
            int sx = x + w / 2 - sw / 2;
            int sy = pin switch
            {
                DigCritterLook.Pin.Top => y,
                DigCritterLook.Pin.Center => y + h / 2 - sh / 2,
                _ => y + h - sh,
            };
            return new Rectangle(sx, sy, sw, sh);
        }

        private void Mob(IDigArtStyle style, string key, string[] mask, Color main, int x, int y, bool flip, bool flash)
        {
            int scale = Math.Max(1, _look.Scale);
            var r = Scaled(x, y, DigSpriteBank.MaskWidth(mask), mask.Length, scale, _pin);
            if (flash) r.X += ((int)(_clock.Elapsed.TotalSeconds * 40.0) & 1) == 0 ? 1 : -1; // hurt: a jolt
            var scaled = MobMask(key, mask, scale, false);
            string skey = key + "@" + scale;
            if (_rim)
            {
                var rimMask = MobMask(key, mask, scale, true);
                Color rim = _hurt ? DigClarityRules.RimHurt : Color.Lerp(DigClarityRules.Rim, DigClarityRules.RimHot, _tell);
                if (!_hurt && _tell > 0.05f && _tell < 0.95f && ((int)(_clock.Elapsed.TotalSeconds * 12.0) & 1) == 0) rim = Color.Lerp(rim, DigClarityRules.Rim, 0.5f);
                SpriteSilhouette(skey + "o", rimMask, r.X - 1, r.Y - 1, flip, rim);
            }
            Sprite(style, skey, scaled, DigSpriteFamily.Mob, (int)(main.PackedValue & 0xffffff), r.X, r.Y, flip, flash ? Color.White : (Color?)null);
            _mobRect = _mobRect.IsEmpty ? r : Rectangle.Union(_mobRect, r);
        }

        private void DrawCritter(World world, Entity e, DigEnemyComponent enemy, Vector2 pos, IDigArtStyle style, float time, bool flash)
        {
            int x = (int)pos.X, y = (int)pos.Y;
            var main = enemy.BaseColor;
            _look = DigClarityRules.Look(enemy.Kind);
            _pin = _look.Anchor;
            _tell = DigClaritySystem.Telegraph(world, e, enemy);
            _hurt = flash;
            _rim = _look.Outline;
            _mobRect = Rectangle.Empty;
            switch (enemy.Kind)
            {
                case DigEnemyKind.Grub:
                {
                    var grub = world.TryGetComponent<DigGrubComponent>(e, out var g) ? g : default;
                    bool left = grub.Velocity.X < -0.5f;
                    if (!grub.Awake) Mob(style, "grub-s", DigCritterSprites.GrubSleep, main, x, y, false, flash);
                    else Mob(style, "grub-" + ((int)(time * 8f) & 1), ((int)(time * 8f) & 1) == 0 ? DigCritterSprites.Grub0 : DigCritterSprites.Grub1, main, x - 1, y, left, flash);
                    if (!grub.Awake && ((int)(time * 1.3f + e.Id) % 3) == 0) Zzz(time);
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
                    if (dropped) _pin = DigCritterLook.Pin.Bottom;
                    // Clinging over you: it twitches before it lets go.
                    int twitch = !dropped && _tell > 0.2f && ((int)(time * 16f) & 1) == 0 ? 1 : 0;
                    Mob(style, dropped ? "tick-w" : "tick-h", dropped ? DigCritterSprites.TickWalk : DigCritterSprites.TickHang, main, x + twitch, y, false, flash);
                    break;
                }
                case DigEnemyKind.Mimic:
                {
                    bool awake = world.TryGetComponent<DigMimicComponent>(e, out var m) && m.Awake;
                    if (!awake) _rim = false; // asleep it is a gold vein: no rim to give it away
                    var rock = new Color(96, 98, 108);
                    Mob(style, awake ? "mimic-a" : "mimic-s", awake ? DigCritterSprites.MimicAwake : DigCritterSprites.MimicSleep, rock, x, y, false, flash);
                    break;
                }
                case DigEnemyKind.Spitter:
                {
                    var s = world.TryGetComponent<DigSpitterComponent>(e, out var sp) ? sp : default;
                    bool rear = s.Windup > 0f;
                    Mob(style, rear ? "spit-r" : "spit", rear ? DigCritterSprites.SpitterRear : DigCritterSprites.Spitter0, main, x, y, s.Walk.Direction < 0, flash);
                    if (rear) Glow(new Vector2(_mobRect.Center.X, _mobRect.Top), 3, new Color(170, 255, 110), time);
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
                    if (bat.State == DigFireBatState.Windup) Glow(_mobRect.Center.ToVector2(), 5, new Color(255, 190, 80), time);
                    break;
                }
                case DigEnemyKind.Worm:
                {
                    if (world.TryGetComponent<DigWormComponent>(e, out var worm) && worm.Trail != null)
                    {
                        // Body: shrinking rings along the head's recent path (newest first), drawn only in air (it is in rock most of the time: the tunnel shows it).
                        int n = worm.Trail.Length;
                        int k = Math.Max(1, _look.Scale);
                        for (int i = n - 1; i >= 1; i--)
                        {
                            var p = worm.Trail[(worm.TrailHead - i + n) % n];
                            int r = Math.Max(1, (3 - i / 4) * k);
                            var c = (i & 1) == 0 ? main : DigArtMath.Mix(main, Color.Black, 0.35f);
                            FillAir((int)p.X - r - 1, (int)p.Y - r - 1, r * 2 + 3, r * 2 + 3, DigClarityRules.Rim);
                            FillAir((int)p.X - r, (int)p.Y - r, r * 2 + 1, r * 2 + 1, flash ? Color.White : c);
                        }
                        // It heard you: a pulsing ring where the sound came from (where it is heading).
                        if (worm.Interest > 0f) SoundRing(worm.LastHeard, time);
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
            // Full tell: a "!" over its head (1 px wide stroke and dot, rimmed).
            if (_tell >= 0.95f && !_mobRect.IsEmpty && !flash)
            {
                int bx = _mobRect.Center.X, by = _mobRect.Top - 7 - (((int)(time * 6f)) & 1);
                Fill(bx - 1, by - 1, 3, 7, DigClarityRules.Rim);
                Fill(bx, by, 1, 3, new Color(255, 230, 120));
                Fill(bx, by + 4, 1, 1, new Color(255, 230, 120));
            }
        }

        private void Zzz(float time)
        {
            int zx = _mobRect.Right - 2, zy = _mobRect.Top - 3 - ((int)(time * 3f) % 3);
            Fill(zx, zy, 2, 1, new Color(200, 200, 230, 180));
            Fill(zx + 1, zy + 1, 1, 1, new Color(200, 200, 230, 180));
            Fill(zx, zy + 2, 2, 1, new Color(200, 200, 230, 180));
        }

        private void Glow(Vector2 at, int radius, Color color, float time)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin(time * 30f);
            for (int r = radius; r >= 1; r--)
                Fill((int)at.X - r, (int)at.Y - r, r * 2 + 1, r * 2 + 1, color * (0.18f * pulse));
        }

        private void SoundRing(Vector2 at, float time)
        {
            float t = (time * 1.6f) % 1f;
            int r = 3 + (int)(t * 12f);
            var c = new Color(255, 150, 170) * (0.8f * (1f - t));
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * MathF.PI * 2f;
                Fill((int)(at.X + MathF.Cos(a) * r), (int)(at.Y + MathF.Sin(a) * r), 1, 1, c);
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
