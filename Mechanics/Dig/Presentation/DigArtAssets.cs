using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Dig's hand-drawn Aseprite art (sources and PNGs in Content/Dig/Art, copied next to the exe by the csproj):
    /// the miner sheet (miner.png, the orange-jumpsuit prisoner, 23 frames of 24x20, see <see cref="DigMinerSheet"/>), ground tiles (ground.png,
    /// 3x3 tiles of 32x32: column = biome, row = soil / rock / strata), ore tiles (ores.png, 16x16 per
    /// <see cref="DigOre.Atlas"/>; transparent = host rock), the glint twinkle (glint.png, 5 frames of 7x7) and the
    /// iron/gold deposit ingots (deposits.png, 2 frames of 12x5) and the back-wall tiles (backwalls.png, 3x3 tiles of 32x32,
    /// see <see cref="DigBackWallSheet"/>), and the 9 creature sheets (critter-*.png, see <see cref="DigCritterSheet"/>; each
    /// loads on its own, so a missing creature file only puts that creature back on its mask).
    /// Loaded once by the first <see cref="DigStyledTerrainRenderer"/> (needs a GraphicsDevice). Terrain shading reads
    /// the pixel arrays; when nothing is loaded (unit tests, missing files) every caller falls back to the old procedural
    /// look, so logic never depends on it.
    /// </summary>
    public static class DigArtAssets
    {
        public const int GroundTile = 32, OreTile = 16, GlintSize = 7, GlintFrames = 5, DepositW = 12, DepositH = 5;

        private static readonly object Gate = new object();
        private static bool _tried;

        public static bool Loaded { get; private set; }

        // Pixel data (read by the terrain raster, any thread that shades).
        public static Color[] Ground { get; private set; }
        public static int GroundWidth { get; private set; }
        public static Color[] Ores { get; private set; }
        public static int OresWidth { get; private set; }
        public static Color[] Glint { get; private set; }
        public static Color[] Deposits { get; private set; }
        /// <summary>Back-wall tiles (backwalls.png, see <see cref="DigBackWallSheet"/>); null = the procedural back walls.</summary>
        public static DigBackWallSheet BackWalls { get; private set; }

        // Textures (drawn by the actor painter).
        private static Texture2D _miner, _minerFlash;
        private static readonly Dictionary<DigEnemyKind, DigCritterTextures> Critters = new Dictionary<DigEnemyKind, DigCritterTextures>();

        public static string Folder => Path.Combine(AppContext.BaseDirectory, "Content", "Dig", "Art");

        public static void EnsureLoaded(GraphicsDevice device)
        {
            lock (Gate)
            {
                if (_tried || device == null) return;
                _tried = true;
                try
                {
                    (Ground, GroundWidth) = Pixels(device, "ground.png");
                    (Ores, OresWidth) = Pixels(device, "ores.png");
                    (Glint, _) = Pixels(device, "glint.png");
                    (Deposits, _) = Pixels(device, "deposits.png");
                    var (walls, wallsWidth) = Pixels(device, "backwalls.png");
                    BackWalls = new DigBackWallSheet(walls, wallsWidth);
                    _miner = Load(device, "miner.png");
                    _minerFlash = Silhouette(device, _miner);
                    Loaded = true;
                    Console.WriteLine("[dig-art] hand-drawn art loaded from " + Folder);
                    LoadCritters(device);
                }
                catch (Exception ex)
                {
                    Ground = Ores = Glint = Deposits = null;
                    BackWalls = null;
                    Loaded = false;
                    Console.WriteLine("[dig-art] hand-drawn art not loaded (" + ex.Message + "): procedural fallback");
                }
            }
        }

        private static Texture2D _title, _mugshot;
        private static bool _frontTried;

        /// <summary>Front-screen art (title painting 320x180, inmate mugshot 24x24), loaded on first use; null when
        /// the files are missing (the screens then draw without them).</summary>
        public static Texture2D TitlePainting(GraphicsDevice device) { EnsureFront(device); return _title; }

        public static Texture2D Mugshot(GraphicsDevice device) { EnsureFront(device); return _mugshot; }

        private static void EnsureFront(GraphicsDevice device)
        {
            lock (Gate)
            {
                if (_frontTried || device == null) return;
                _frontTried = true;
                try { _title = Load(device, "title.png"); } catch (Exception ex) { Console.WriteLine("[dig-art] title.png not loaded (" + ex.Message + ")"); }
                try { _mugshot = Load(device, "mugshot.png"); } catch (Exception ex) { Console.WriteLine("[dig-art] mugshot.png not loaded (" + ex.Message + ")"); }
            }
        }

        public static Texture2D MinerSheet(bool flash) => Loaded ? (flash ? _minerFlash : _miner) : null;

        /// <summary>The hand-drawn sheet of a creature, or null (not loaded / no sheet: draw its mask).</summary>
        public static DigCritterTextures CritterSheet(DigEnemyKind kind)
        {
            if (!Loaded) return null;
            lock (Gate) return Critters.TryGetValue(kind, out var t) ? t : null;
        }

        private static void LoadCritters(GraphicsDevice device)
        {
            int loaded = 0;
            foreach (var kind in DigCritterSheet.Kinds)
            {
                var info = DigCritterSheet.For(kind);
                try
                {
                    var sheet = Load(device, info.File);
                    if (sheet.Width < info.FrameWidth * info.Frames || sheet.Height < info.FrameHeight)
                        throw new InvalidDataException(info.File + " is " + sheet.Width + "x" + sheet.Height);
                    Critters[kind] = new DigCritterTextures(info, sheet, Silhouette(device, sheet), Rim(device, sheet, info));
                    loaded++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[dig-art] " + info.File + " not loaded (" + ex.Message + "): mask fallback");
                }
            }
            Console.WriteLine("[dig-art] creature sheets loaded: " + loaded + "/" + DigCritterSheet.Kinds.Length);
        }

        /// <summary>White silhouette of each frame grown by 1 px (8 neighbours), in cells of (w+2)x(h+2): the clarity rim.</summary>
        private static Texture2D Rim(GraphicsDevice device, Texture2D sheet, DigCritterSheetInfo info)
        {
            var src = new Color[sheet.Width * sheet.Height];
            sheet.GetData(src);
            var mask = new bool[src.Length];
            for (int i = 0; i < src.Length; i++) mask[i] = src[i].A > 0;
            var rim = DilateFrames(mask, sheet.Width, info.FrameWidth, info.FrameHeight, info.Frames);
            int cw = info.FrameWidth + 2, ch = info.FrameHeight + 2;
            var data = new Color[rim.Length];
            for (int i = 0; i < rim.Length; i++) data[i] = rim[i] ? Color.White : Color.Transparent;
            var texture = new Texture2D(device, cw * info.Frames, ch);
            texture.SetData(data);
            return texture;
        }

        /// <summary>Per-frame 1 px dilation of an opaque mask (sheet row of <paramref name="frames"/> frames of fw x fh),
        /// returned as cells of (fw+2)x(fh+2) side by side. Frames never bleed into each other.</summary>
        internal static bool[] DilateFrames(bool[] opaque, int sheetWidth, int fw, int fh, int frames)
        {
            int cw = fw + 2, ch = fh + 2, ow = cw * frames;
            var outMask = new bool[ow * ch];
            for (int f = 0; f < frames; f++)
                for (int y = 0; y < fh; y++)
                    for (int x = 0; x < fw; x++)
                    {
                        if (!opaque[y * sheetWidth + f * fw + x]) continue;
                        for (int dy = 0; dy <= 2; dy++)
                            for (int dx = 0; dx <= 2; dx++)
                                outMask[(y + dy) * ow + f * cw + x + dx] = true;
                    }
            return outMask;
        }

        /// <summary>Ground tile pixel for biome column 0..2 and row (0 soil, 1 rock, 2 strata) at world cell (x, y).</summary>
        public static Color GroundAt(int biome, int row, int x, int y)
        {
            int lx = x & (GroundTile - 1), ly = y & (GroundTile - 1);
            return Ground[(row * GroundTile + ly) * GroundWidth + biome * GroundTile + lx];
        }

        /// <summary>Ore tile pixel (transparent = host rock) for atlas frame <paramref name="atlas"/> at world cell (x, y).
        /// Tiles are mirrored per 16x16 block by <paramref name="flip"/> bits so veins don't repeat visibly.</summary>
        public static Color OreAt(int atlas, int x, int y, int flip)
        {
            int lx = x & (OreTile - 1), ly = y & (OreTile - 1);
            if ((flip & 1) != 0) lx = OreTile - 1 - lx;
            if ((flip & 2) != 0) ly = OreTile - 1 - ly;
            return Ores[ly * OresWidth + atlas * OreTile + lx];
        }

        public static Color GlintAt(int frame, int lx, int ly) => Glint[ly * GlintSize * GlintFrames + frame * GlintSize + lx];

        public static Color DepositAt(bool iron, int lx, int ly) => Deposits[ly * DepositW * 2 + (iron ? DepositW : 0) + lx];

        private static Texture2D Load(GraphicsDevice device, string file)
        {
            using var stream = File.OpenRead(Path.Combine(Folder, file));
            var texture = Texture2D.FromStream(device, stream);
            // FromStream gives straight alpha; SpriteBatch expects premultiplied.
            var data = new Color[texture.Width * texture.Height];
            texture.GetData(data);
            for (int i = 0; i < data.Length; i++)
                if (data[i].A < 255) data[i] = data[i].A == 0 ? Color.Transparent : Color.FromNonPremultiplied(data[i].R, data[i].G, data[i].B, data[i].A);
            texture.SetData(data);
            return texture;
        }

        private static (Color[] pixels, int width) Pixels(GraphicsDevice device, string file)
        {
            using var stream = File.OpenRead(Path.Combine(Folder, file));
            using var texture = Texture2D.FromStream(device, stream);
            var data = new Color[texture.Width * texture.Height];
            texture.GetData(data);
            return (data, texture.Width);
        }

        private static Texture2D Silhouette(GraphicsDevice device, Texture2D source)
        {
            var data = new Color[source.Width * source.Height];
            source.GetData(data);
            for (int i = 0; i < data.Length; i++) data[i] = data[i].A > 0 ? Color.White : Color.Transparent;
            var texture = new Texture2D(device, source.Width, source.Height);
            texture.SetData(data);
            return texture;
        }
    }

    /// <summary>A loaded creature sheet: the art, its white flash silhouette and its 1 px rim (cells (w+2)x(h+2)).</summary>
    public sealed class DigCritterTextures
    {
        public readonly DigCritterSheetInfo Info;
        public readonly Texture2D Sheet, Flash, Rim;

        public DigCritterTextures(DigCritterSheetInfo info, Texture2D sheet, Texture2D flash, Texture2D rim)
        {
            Info = info;
            Sheet = sheet;
            Flash = flash;
            Rim = rim;
        }
    }
}
