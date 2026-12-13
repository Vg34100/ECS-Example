using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>Sprite families: each has its own mask legend (see DigSprites).</summary>
    public enum DigSpriteFamily { Miner, Bat, Crawler, Burrower, Bomb, Relic, Relay, Keeper, Crate, Lantern, Ware, Icon, Mob }

    /// <summary>
    /// Mask char to colour per style and sprite family. The miner, bat, bomb and terminal colours come from the
    /// style's <see cref="DigActorPalette"/>; the rest share one set tuned for the dark CARVED look.
    /// </summary>
    public static class DigSpritePalettes
    {
        private static readonly Dictionary<(DigArtStyleKind, DigSpriteFamily, int), Func<char, Color>> Cache =
            new Dictionary<(DigArtStyleKind, DigSpriteFamily, int), Func<char, Color>>();

        /// <summary>Palette key used by the sprite bank cache.</summary>
        public static string Key(DigArtStyleKind style, DigSpriteFamily family, int variant = 0) => $"{style}-{family}-{variant}";

        /// <param name="variant">Ware type (Ware family) or 0.</param>
        public static Func<char, Color> For(IDigArtStyle style, DigSpriteFamily family, int variant = 0)
        {
            var key = (style.Kind, family, variant);
            if (Cache.TryGetValue(key, out var palette)) return palette;
            palette = Build(style.Actors, family, variant);
            lock (Cache) Cache[key] = palette;
            return palette;
        }

        private static Func<char, Color> Build(DigActorPalette p, DigSpriteFamily family, int variant)
        {
            switch (family)
            {
                case DigSpriteFamily.Miner:
                {
                    var helmetShade = DigArtMath.Mix(p.Helmet, p.SuitShade, 0.55f);
                    var visorGlint = DigArtMath.Mix(p.Visor, Color.White, 0.6f);
                    var packShade = DigArtMath.Mix(p.Pack, Color.Black, 0.35f);
                    var band = DigArtMath.Mix(p.Pack, p.Lamp, 0.35f);
                    var glove = DigArtMath.Mix(p.Boots, p.SuitShade, 0.4f);
                    return ch => ch switch
                    {
                        'H' => p.Helmet, 'h' => helmetShade, 'L' => p.Lamp, 'V' => p.Visor, 'v' => visorGlint,
                        'S' => p.Suit, 's' => p.SuitShade, 'O' => band, 'P' => p.Pack, 'p' => packShade,
                        'B' => p.Boots, 'G' => glove, _ => p.Suit,
                    };
                }
                case DigSpriteFamily.Bat:
                {
                    var wingShade = DigArtMath.Mix(p.BatWing, Color.Black, 0.35f);
                    return ch => ch switch { 'W' => p.BatWing, 'w' => wingShade, 'E' => p.BatEye, _ => p.BatBody };
                }
                case DigSpriteFamily.Crawler:
                    return ch => ch switch
                    {
                        'C' => new Color(226, 96, 70), 'c' => new Color(140, 46, 46), 'l' => new Color(110, 52, 60),
                        'E' => new Color(255, 236, 150), 'm' => new Color(255, 190, 120), _ => new Color(226, 96, 70),
                    };
                case DigSpriteFamily.Burrower:
                    return ch => ch switch
                    {
                        'R' => new Color(232, 196, 120), 'r' => new Color(150, 104, 66), 'T' => new Color(255, 246, 220),
                        'E' => new Color(255, 70, 50), _ => new Color(232, 196, 120),
                    };
                case DigSpriteFamily.Bomb:
                {
                    var shine = DigArtMath.Mix(p.BombBody, Color.White, 0.6f);
                    var band = DigArtMath.Mix(p.BombFuse, Color.Black, 0.15f);
                    return ch => ch switch { 'F' => new Color(200, 180, 150), 'b' => shine, 'X' => band, _ => p.BombBody };
                }
                case DigSpriteFamily.Relic:
                    return ch => ch switch
                    {
                        'K' => new Color(150, 255, 226), 'k' => new Color(60, 190, 170), 'W' => Color.White,
                        'g' => new Color(214, 160, 60), _ => new Color(150, 255, 226),
                    };
                case DigSpriteFamily.Relay:
                {
                    var frameShade = DigArtMath.Mix(p.DepositBase, Color.Black, 0.4f);
                    var frame = DigArtMath.Mix(p.DepositBase, new Color(150, 156, 170), 0.45f);
                    var screenLine = DigArtMath.Mix(p.DepositGlow, Color.Black, 0.45f);
                    return ch => ch switch
                    {
                        'F' => frame, 'f' => frameShade, 'D' => p.DepositGlow, 'd' => screenLine, 'A' => new Color(150, 156, 170),
                        'Y' => p.DepositCore, 'B' => frameShade, _ => frame,
                    };
                }
                case DigSpriteFamily.Keeper:
                    return ch => ch switch
                    {
                        'K' => new Color(74, 62, 96), 'k' => new Color(44, 36, 60), 'G' => new Color(140, 255, 170), 'F' => new Color(20, 14, 22),
                        'C' => new Color(120, 92, 70), 'c' => new Color(80, 60, 48), 'H' => new Color(214, 170, 130), _ => new Color(74, 62, 96),
                    };
                case DigSpriteFamily.Crate:
                    return ch => ch switch { 'W' => new Color(150, 98, 56), 'w' => new Color(96, 60, 38), 'M' => new Color(130, 136, 150), _ => new Color(150, 98, 56) };
                case DigSpriteFamily.Lantern:
                    return ch => ch switch { 'Y' => new Color(255, 214, 110), _ => new Color(90, 84, 92) };
                case DigSpriteFamily.Ware:
                {
                    Color main = WareColor((DigShopItemType)variant);
                    var shade = DigArtMath.Mix(main, Color.Black, 0.4f);
                    var light = DigArtMath.Mix(main, Color.White, 0.55f);
                    return ch => ch switch { 'I' => new Color(60, 56, 66), 'a' => shade, 'W' => light, _ => main };
                }
                case DigSpriteFamily.Mob:
                {
                    // Reasons-to-dig enemies (DigCritterSprites): variant = packed main colour.
                    var main = new Color((uint)variant | 0xff000000u);
                    var shade = DigArtMath.Mix(main, Color.Black, 0.4f);
                    var light = DigArtMath.Mix(main, Color.White, 0.55f);
                    return ch => ch switch
                    {
                        'a' => shade, 'W' => light, 'E' => new Color(255, 236, 150), 'K' => new Color(34, 18, 26), 'T' => new Color(255, 246, 220),
                        'R' => new Color(255, 120, 40), 'O' => new Color(255, 214, 96), 'o' => new Color(176, 124, 40), 'G' => new Color(170, 255, 110),
                        'P' => new Color(255, 110, 190), _ => main,
                    };
                }
                default:
                {
                    // Icons: variant = packed main colour.
                    var main = new Color((uint)variant | 0xff000000u);
                    var shade = DigArtMath.Mix(main, Color.Black, 0.42f);
                    var light = DigArtMath.Mix(main, Color.White, 0.6f);
                    return ch => ch switch { 'I' => new Color(150, 120, 90), 'a' => shade, 'W' => light, _ => main };
                }
            }
        }

        public static Color WareColor(DigShopItemType type) => type switch
        {
            DigShopItemType.DrillMod => new Color(110, 190, 255),
            DigShopItemType.BombPack => new Color(255, 140, 80),
            DigShopItemType.ReinforcedSuit => new Color(160, 220, 120),
            DigShopItemType.PatchKit => new Color(255, 96, 110),
            DigShopItemType.LanternOil => new Color(255, 220, 120),
            DigShopItemType.SatchelStrap => new Color(214, 166, 110),
            _ => Color.White,
        };

        public static string[] WareMask(DigShopItemType type) => type switch
        {
            DigShopItemType.DrillMod => DigSprites.WareDrill,
            DigShopItemType.BombPack => DigSprites.WareBombs,
            DigShopItemType.ReinforcedSuit => DigSprites.WareSuit,
            DigShopItemType.PatchKit => DigSprites.WarePatch,
            DigShopItemType.LanternOil => DigSprites.WareOil,
            DigShopItemType.SatchelStrap => DigSprites.WareStrap,
            _ => DigSprites.WarePatch,
        };
    }
}
