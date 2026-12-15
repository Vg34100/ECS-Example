using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>One creature's hand-drawn sheet: file name and frame size (one row of frames).</summary>
    public readonly struct DigCritterSheetInfo
    {
        public readonly string File;
        public readonly int FrameWidth, FrameHeight, Frames;

        public DigCritterSheetInfo(string file, int frameWidth, int frameHeight, int frames)
        {
            File = file;
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
            Frames = frames;
        }

        public bool IsValid => File != null;
        public Rectangle Frame(int index) => new Rectangle(index * FrameWidth, 0, FrameWidth, FrameHeight);
    }

    /// <summary>
    /// Layout of the hand-drawn creature sheets (Content/Dig/Art/critter-*.aseprite, drawn in the miner's style: 2-3 tone
    /// ramps lit from the top left, a dark hue-tinted outline, no anti-aliasing). One row of frames per file, feet on the
    /// bottom row (the hanging tick's legs on the top row), side views facing right; the fire bat and the worm's maw face
    /// the camera. Drawn 1:1 (no scaling): the sizes are already the on-screen sizes, guards (grub, mimic) the biggest.
    /// The masks in <see cref="DigCritterSprites"/> stay as the fallback (CLASSIC style, tests, missing files).
    /// </summary>
    public static class DigCritterSheet
    {
        public const int TickHang0 = 0, TickHang1 = 1, TickWalk0 = 2, TickWalk1 = 3;
        public const int GrubSleep = 0, GrubCrawl0 = 1, GrubCrawl1 = 2;
        public const int ThiefWalk0 = 0, ThiefWalk1 = 1, ThiefSack = 2;
        public const int MimicSleep = 0, MimicAwake = 1;
        public const int SpitterWalk0 = 0, SpitterWalk1 = 1, SpitterRear = 2;
        public const int MoleDig0 = 0, MoleDig1 = 1;
        public const int FireBatFlap0 = 0, FireBatFlap1 = 1, FireBatDive = 2;
        public const int WormOpen = 0, WormShut = 1;
        public const int SlugCrawl0 = 0, SlugCrawl1 = 1;

        /// <summary>The loot sack sits in the bottom-left 8x8 of the pilferer's third frame.</summary>
        public static readonly Rectangle SackInFrame = new Rectangle(0, 6, 8, 8);

        public static readonly DigEnemyKind[] Kinds =
        {
            DigEnemyKind.Grub, DigEnemyKind.Thief, DigEnemyKind.Tick, DigEnemyKind.Mimic, DigEnemyKind.Spitter,
            DigEnemyKind.Mole, DigEnemyKind.FireBat, DigEnemyKind.Worm, DigEnemyKind.Slug,
        };

        public static DigCritterSheetInfo For(DigEnemyKind kind) => kind switch
        {
            DigEnemyKind.Tick => new DigCritterSheetInfo("critter-tick.png", 16, 14, 4),
            DigEnemyKind.Grub => new DigCritterSheetInfo("critter-grub.png", 19, 13, 3),
            DigEnemyKind.Thief => new DigCritterSheetInfo("critter-thief.png", 12, 14, 3),
            DigEnemyKind.Mimic => new DigCritterSheetInfo("critter-mimic.png", 18, 13, 2),
            DigEnemyKind.Spitter => new DigCritterSheetInfo("critter-spitter.png", 14, 14, 3),
            DigEnemyKind.Mole => new DigCritterSheetInfo("critter-mole.png", 16, 13, 2),
            DigEnemyKind.FireBat => new DigCritterSheetInfo("critter-firebat.png", 20, 12, 3),
            DigEnemyKind.Worm => new DigCritterSheetInfo("critter-worm.png", 14, 14, 2),
            DigEnemyKind.Slug => new DigCritterSheetInfo("critter-slug.png", 20, 10, 2),
            _ => default,
        };
    }
}
