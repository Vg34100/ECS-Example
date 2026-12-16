using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
    /// The reasons-to-dig enemies, their globs and slime. Outside CLASSIC each kind is its hand-drawn Aseprite sheet
    /// (<see cref="DigCritterSheet"/>, loaded by <see cref="DigArtAssets"/>, drawn 1:1); CLASSIC, tests and missing files
    /// use the masks (DigCritterSprites, family Mob) at their <see cref="DigClarityRules.Look"/> scale. Either way the
    /// sprite is pinned to the collider's foot, centre or top. No outline (the miner has none): a wind-up glows red over
    /// the creature's own pixels (<see cref="DigClaritySystem.Telegraph"/>, a "!" over it at full), and it flashes white
    /// and jolts when hurt. A buried mole is not drawn: only the dirt it churns up shows where it is digging.
    /// </summary>
    public sealed partial class DigActorPainter
    {
        private readonly Dictionary<string, string[]> _mobMasks = new Dictionary<string, string[]>();
        private DigCritterLook _look;
        private DigCritterTextures _art;
        private DigCritterLook.Pin _pin;
        private float _tell;
        private bool _hurt;
        private Rectangle _mobRect;

        private string[] MobMask(string key, string[] mask, int scale)
        {
            string k = key + "@" + scale;
            if (_mobMasks.TryGetValue(k, out var m)) return m;
            m = DigMask.Scale(mask, scale);
            _mobMasks[k] = m;
            return m;
        }

        /// <summary>The wind-up glow over the sprite's own pixels (0 = none): ramps with the tell, blinking while it builds.</summary>
        private Color TellGlow()
        {
            if (_hurt || _tell <= 0.05f) return Color.Transparent;
            float a = DigClarityRules.TellGlow * _tell;
            if (_tell < 0.95f && ((int)(_clock.Elapsed.TotalSeconds * 12.0) & 1) == 0) a *= 0.5f;
            return DigClarityRules.RimHot * a;
        }

        /// <summary>The sprite rectangle a 1x mask at (x, y) becomes at the current look's scale and pin.</summary>
        internal static Rectangle Scaled(int x, int y, int w, int h, int scale, DigCritterLook.Pin pin) =>
            Pinned(x, y, w, h, w * scale, h * scale, pin);

        /// <summary>A sw x sh sprite pinned to the foot / centre / top of the w x h box at (x, y), centred across.</summary>
        internal static Rectangle Pinned(int x, int y, int w, int h, int sw, int sh, DigCritterLook.Pin pin)
        {
            int sx = x + w / 2 - sw / 2;
            int sy = pin switch
            {
                DigCritterLook.Pin.Top => y,
                DigCritterLook.Pin.Center => y + h / 2 - sh / 2,
                _ => y + h - sh,
            };
            return new Rectangle(sx, sy, sw, sh);
        }

        /// <summary>Draws a creature: frame <paramref name="art"/> of its hand-drawn sheet when one is loaded, else the mask.
        /// The 1x mask's box at (x, y) is the anchor either way, so both stay on the collider.</summary>
        private void Mob(IDigArtStyle style, string key, string[] mask, Color main, int x, int y, bool flip, bool flash, int art = -1, Rectangle? part = null)
        {
            if (art >= 0 && _art != null)
            {
                MobArt(style, mask, art, part, x, y, flip, flash);
                return;
            }
            int scale = Math.Max(1, _look.Scale);
            var r = Scaled(x, y, DigSpriteBank.MaskWidth(mask), mask.Length, scale, _pin);
            if (flash) r.X += ((int)(_clock.Elapsed.TotalSeconds * 40.0) & 1) == 0 ? 1 : -1; // hurt: a jolt
            var scaled = MobMask(key, mask, scale);
            string skey = key + "@" + scale;
            Sprite(style, skey, scaled, DigSpriteFamily.Mob, (int)(main.PackedValue & 0xffffff), r.X, r.Y, flip, flash ? Color.White : (Color?)null);
            var glow = TellGlow();
            if (glow.A > 0) SpriteSilhouette(skey, scaled, r.X, r.Y, flip, glow);
            _mobRect = _mobRect.IsEmpty ? r : Rectangle.Union(_mobRect, r);
        }

        private void MobArt(IDigArtStyle style, string[] mask, int frame, Rectangle? part, int x, int y, bool flip, bool flash)
        {
            var info = _art.Info;
            var cell = info.Frame(frame);
            var inFrame = part ?? new Rectangle(0, 0, info.FrameWidth, info.FrameHeight);
            if (flip) inFrame.X = info.FrameWidth - inFrame.Right; // mirrored: the part's box flips with the frame
            var whole = Pinned(x, y, DigSpriteBank.MaskWidth(mask), mask.Length, info.FrameWidth, info.FrameHeight, _pin);
            var r = new Rectangle(whole.X + inFrame.X, whole.Y + inFrame.Y, inFrame.Width, inFrame.Height);
            if (flash) r.X += ((int)(_clock.Elapsed.TotalSeconds * 40.0) & 1) == 0 ? 1 : -1; // hurt: a jolt
            var source = part.HasValue ? new Rectangle(cell.X + part.Value.X, part.Value.Y, part.Value.Width, part.Value.Height) : cell;
            var fx = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            // SCANNER reads creatures as cyan-tinted scans, like the miner.
            Color tint = flash ? Color.White : style.Kind == DigArtStyleKind.Scanner ? new Color(150, 255, 240) : Color.White;
            _batch.Draw(flash ? _art.Flash : _art.Sheet, new Vector2(r.X, r.Y), source, tint, 0f, Vector2.Zero, 1f, fx, 0f);
            var glow = TellGlow();
            if (glow.A > 0) _batch.Draw(_art.Flash, new Vector2(r.X, r.Y), source, glow, 0f, Vector2.Zero, 1f, fx, 0f);
            _mobRect = _mobRect.IsEmpty ? r : Rectangle.Union(_mobRect, r);
        }

        private void DrawCritter(World world, Entity e, DigEnemyComponent enemy, Vector2 pos, IDigArtStyle style, float time, bool flash)
        {
            _art = style.Kind != DigArtStyleKind.Classic ? DigArtAssets.CritterSheet(enemy.Kind) : null;
            int x = (int)pos.X, y = (int)pos.Y;
            var main = enemy.BaseColor;
            _look = DigClarityRules.Look(enemy.Kind);
            _pin = _look.Anchor;
            _tell = DigClaritySystem.Telegraph(world, e, enemy);
            _hurt = flash;
            _mobRect = Rectangle.Empty;
            switch (enemy.Kind)
            {
                case DigEnemyKind.Grub:
                {
                    var grub = world.TryGetComponent<DigGrubComponent>(e, out var g) ? g : default;
                    bool left = grub.Velocity.X < -0.5f;
                    if (!grub.Awake) Mob(style, "grub-s", DigCritterSprites.GrubSleep, main, x, y, false, flash, DigCritterSheet.GrubSleep);
                    else
                    {
                        int f = (int)(time * 8f) & 1;
                        Mob(style, "grub-" + f, f == 0 ? DigCritterSprites.Grub0 : DigCritterSprites.Grub1, main, x - 1, y, left, flash, f == 0 ? DigCritterSheet.GrubCrawl0 : DigCritterSheet.GrubCrawl1);
                    }
                    if (!grub.Awake && ((int)(time * 1.3f + e.Id) % 3) == 0) Zzz(time);
                    break;
                }
                case DigEnemyKind.Thief:
                {
                    var thief = world.TryGetComponent<DigThiefComponent>(e, out var t) ? t : default;
                    bool left = thief.Walk.Direction < 0;
                    int f = ((int)(pos.X * 0.6f)) & 1;
                    if (thief.Stolen > 0)
                    {
                        // The loot sack rides on its back (the art's sack sits behind the body; the mask's is a separate sprite).
                        if (_art != null) Mob(style, "sack", DigCritterSprites.Thief0, main, left ? x + 6 : x - 6, y - 1, left, flash, DigCritterSheet.ThiefSack, DigCritterSheet.SackInFrame);
                        else Mob(style, "sack", DigCritterSprites.Sack, new Color(150, 110, 70), left ? x + 4 : x - 2, y + 1, left, flash);
                    }
                    Mob(style, "thief-" + f, f == 0 ? DigCritterSprites.Thief0 : DigCritterSprites.Thief1, main, x, y, left, flash, f == 0 ? DigCritterSheet.ThiefWalk0 : DigCritterSheet.ThiefWalk1);
                    break;
                }
                case DigEnemyKind.Tick:
                {
                    bool dropped = world.TryGetComponent<DigTickComponent>(e, out var t) && t.Dropped;
                    if (dropped) _pin = DigCritterLook.Pin.Bottom;
                    // Clinging over you: it twitches before it lets go.
                    int twitch = !dropped && _tell > 0.2f && ((int)(time * 16f) & 1) == 0 ? 1 : 0;
                    // Art: hanging legs flex while it winds up; dropped it scuttles.
                    bool moving = dropped && (!t.Grounded || MathF.Abs(t.Velocity.X) > 2f);
                    int legs = dropped ? (moving ? ((int)(time * 14f) & 1) : 0) : (_tell > 0.2f ? ((int)(time * 16f) & 1) : ((int)(time * 2f + e.Id) % 5 == 0 ? 1 : 0));
                    int frame = dropped ? DigCritterSheet.TickWalk0 + legs : DigCritterSheet.TickHang0 + legs;
                    bool tickLeft = dropped && t.Velocity.X < -0.5f;
                    Mob(style, dropped ? "tick-w" : "tick-h", dropped ? DigCritterSprites.TickWalk : DigCritterSprites.TickHang, main, x + twitch, y, tickLeft, flash, frame);
                    break;
                }
                case DigEnemyKind.Mimic:
                {
                    bool awake = world.TryGetComponent<DigMimicComponent>(e, out var m) && m.Awake;
                    var rock = new Color(96, 98, 108);
                    Mob(style, awake ? "mimic-a" : "mimic-s", awake ? DigCritterSprites.MimicAwake : DigCritterSprites.MimicSleep, rock, x, y, false, flash, awake ? DigCritterSheet.MimicAwake : DigCritterSheet.MimicSleep);
                    break;
                }
                case DigEnemyKind.Spitter:
                {
                    var s = world.TryGetComponent<DigSpitterComponent>(e, out var sp) ? sp : default;
                    bool rear = s.Windup > 0f;
                    int walk = ((int)(pos.X * 0.5f)) & 1;
                    Mob(style, rear ? "spit-r" : "spit", rear ? DigCritterSprites.SpitterRear : DigCritterSprites.Spitter0, main, x, y, s.Walk.Direction < 0, flash,
                        rear ? DigCritterSheet.SpitterRear : DigCritterSheet.SpitterWalk0 + walk);
                    if (rear) Glow(new Vector2(_mobRect.Center.X, _mobRect.Top), 3, new Color(170, 255, 110), time);
                    break;
                }
                case DigEnemyKind.Mole:
                {
                    var mole = world.TryGetComponent<DigMoleComponent>(e, out var mo) ? mo : default;
                    if (mole.IsBuried)
                    {
                        // In the rock: no body, only the dirt it churns at the digging head (and its fresh tunnel).
                        if (mole.Digging) Churn(new Vector2(pos.X + 3, pos.Y + 3), time, e.Id, flash);
                        break;
                    }
                    bool left = mole.Facing < 0;
                    bool walking = mole.State == DigMoleState.Exposed && mole.Grounded && MathF.Abs(mole.Velocity.X) > 1f;
                    int f = mole.State == DigMoleState.Diving ? ((int)(time * 12f)) & 1 : walking ? ((int)(pos.X * 0.5f)) & 1 : 0;
                    Rectangle? part = null;
                    if (mole.State == DigMoleState.Diving && _art != null)
                    {
                        // Sinking: only the part still above the floor shows.
                        var info = _art.Info;
                        var whole = Pinned(x, y, DigSpriteBank.MaskWidth(DigCritterSprites.Mole0), DigCritterSprites.Mole0.Length, info.FrameWidth, info.FrameHeight, _pin);
                        int above = Math.Clamp((int)mole.Target.Y - whole.Y, 0, info.FrameHeight);
                        if (above <= 0) { Churn(new Vector2(pos.X + 3, mole.Target.Y), time, e.Id, flash); break; }
                        part = new Rectangle(0, 0, info.FrameWidth, above);
                    }
                    Mob(style, "mole-" + f, f == 0 ? DigCritterSprites.Mole0 : DigCritterSprites.Mole1, main, x, y, left, flash, DigCritterSheet.MoleDig0 + f, part);
                    if (mole.State == DigMoleState.Diving) Churn(new Vector2(pos.X + 3, mole.Target.Y), time, e.Id, flash);
                    break;
                }
                case DigEnemyKind.FireBat:
                {
                    var bat = world.TryGetComponent<DigFireBatComponent>(e, out var b) ? b : default;
                    if (bat.State == DigFireBatState.Dive) Mob(style, "fbat-d", DigCritterSprites.FireBatDive, main, x - 1, y - 1, false, flash, DigCritterSheet.FireBatDive);
                    else
                    {
                        int f = ((int)(time * (bat.State == DigFireBatState.Windup ? 22f : 12f) + e.Id)) & 1;
                        Mob(style, "fbat-" + f, f == 0 ? DigCritterSprites.FireBat0 : DigCritterSprites.FireBat1, bat.State == DigFireBatState.Windup ? new Color(255, 200, 90) : main, x - 1, y - 1, false, flash, DigCritterSheet.FireBatFlap0 + f);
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
                            FillAir((int)p.X - r, (int)p.Y - r, r * 2 + 1, r * 2 + 1, flash ? Color.White : c);
                        }
                        // It heard you: a pulsing ring where the sound came from (where it is heading).
                        if (worm.Interest > 0f) SoundRing(worm.LastHeard, time);
                    }
                    // Art: the maw gapes while it is homing on a sound, else it chews slowly.
                    bool hunting = world.TryGetComponent<DigWormComponent>(e, out var wh) && wh.Interest > 0f;
                    int maw = hunting ? (((int)(time * 6f)) % 3 == 0 ? DigCritterSheet.WormShut : DigCritterSheet.WormOpen) : (((int)(time * 1.5f)) & 1);
                    Mob(style, "worm", DigCritterSprites.WormHead, main, x, y, false, flash, maw);
                    break;
                }
                case DigEnemyKind.Slug:
                {
                    var slug = world.TryGetComponent<DigSlugComponent>(e, out var s) ? s : default;
                    int f = ((int)(time * 3f)) & 1;
                    Mob(style, "slug-" + f, f == 0 ? DigCritterSprites.Slug0 : DigCritterSprites.Slug1, main, x - 1, y, slug.Walk.Direction < 0, flash, DigCritterSheet.SlugCrawl0 + f);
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

        /// <summary>Dirt kicked up where a mole is digging: a few rock-coloured crumbs jumping around the head.</summary>
        private void Churn(Vector2 at, float time, int seed, bool flash)
        {
            var dark = new Color(70, 52, 40);
            var light = new Color(150, 120, 92);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + time * (5f + (seed % 3));
                float r = 2.5f + 1.5f * MathF.Sin(time * 17f + i * 2.1f + seed);
                int px = (int)MathF.Round(at.X + MathF.Cos(a) * r), py = (int)MathF.Round(at.Y + MathF.Sin(a) * r * 0.8f);
                Fill(px, py, 1, 1, flash ? Color.White : (i & 1) == 0 ? light : dark);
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
