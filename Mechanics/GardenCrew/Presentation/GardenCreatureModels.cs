using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Rendering3D.Data;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>How a code-built model part moves (on top of <see cref="GardenPartRole"/>).</summary>
    public sealed class GardenPartInfo
    {
        public GardenPartRole Role;
        public int Side, Index;
        public Vector3 Pivot;
        public bool Glow;
    }

    /// <summary>
    /// IRONHORN, the five creatures, cocoons, food and treasures as low-poly models built in code with
    /// <see cref="LowPolyBuilder"/> from the same N64 atlas as the four OBJ characters (new tiles 56+ from
    /// tools/garden-atlas-tiles.py). Original designs. Creatures stand on y = 0 facing -Z (the moth is centered on its body,
    /// it flies); loot is centered on its middle. Parts carry an animation role and pivot (<see cref="GardenPartInfo"/>)
    /// and <see cref="PartMatrix"/> animates them like <see cref="GardenModels"/>. CPU only (tests read it without a GPU).
    /// </summary>
    public static class GardenCreatureModels
    {
        public const string Mite = "mite", SnapBulb = "snap_bulb", ShellBeetle = "shell_beetle", SpitGrub = "spit_grub", GloomMoth = "gloom_moth", Ironhorn = "ironhorn";
        public const string Seed = "seed", Berry = "berry", Acorn = "acorn", Twig = "twig";
        public const string Dial = "dial", Thimble = "thimble", Marble = "marble", Button = "button", Spool = "spool", Coin = "coin";
        public const string CocoonPrefix = "cocoon_";

        public static readonly string[] Creatures = { Mite, SnapBulb, ShellBeetle, SpitGrub, GloomMoth, Ironhorn };
        public static readonly string[] Loot = { Seed, Berry, Acorn, Twig, Dial, Thimble, Marble, Button, Spool, Coin };

        public static string GroupOf(CreatureKind kind) => kind switch
        {
            CreatureKind.Mite => Mite,
            CreatureKind.SnapBulb => SnapBulb,
            CreatureKind.ShellBeetle => ShellBeetle,
            CreatureKind.SpitGrub => SpitGrub,
            CreatureKind.GloomMoth => GloomMoth,
            _ => Ironhorn,
        };

        public static string GroupOf(LootShape shape) => shape switch
        {
            LootShape.Seed => Seed,
            LootShape.Berry => Berry,
            LootShape.Acorn => Acorn,
            LootShape.Twig => Twig,
            LootShape.Pollen => GardenHelperModels.Pollen,
            LootShape.Spore => GardenHelperModels.Spore,
            LootShape.Nozzle => GardenHelperModels.Nozzle,
            _ => null, // carcass: the creature's own model, upside down
        };

        public static string GroupOf(TreasureShape shape) => shape switch
        {
            TreasureShape.Dial => Dial,
            TreasureShape.Thimble => Thimble,
            TreasureShape.Marble => Marble,
            TreasureShape.Button => Button,
            TreasureShape.Spool => Spool,
            _ => Coin,
        };

        public static string CocoonOf(HelperKind kind) => CocoonPrefix + kind.ToString().ToLowerInvariant();

        /// <summary>
        /// Every model, with part roles. <paramref name="baseLight"/> bakes a dark-to-light gradient from the bottom of each
        /// model to its top (1 = none).
        /// </summary>
        public static (ObjModelData Data, Dictionary<ObjModelPart, GardenPartInfo> Info) Build(float baseLight = 1f)
        {
            var data = new ObjModelData();
            var info = new Dictionary<ObjModelPart, GardenPartInfo>();
            void Add(string name, Action<Model> build)
            {
                var m = new Model();
                build(m);
                m.Bake(baseLight);
                var group = ObjModelData.GroupFromParts(name, m.Parts.ConvertAll(p => (p.Name, p.Builder.ToArray())));
                group.Pivot = Vector3.Zero;
                data.Groups.Add(group);
                foreach (var part in group.Parts)
                {
                    var src = m.Parts.Find(p => p.Name == part.Name);
                    info[part] = new GardenPartInfo { Role = src.Role, Side = src.Side, Index = src.Index, Pivot = src.Pivot ?? part.Center, Glow = src.Glow };
                }
            }
            Add(Mite, BuildMite);
            Add(SnapBulb, BuildSnapBulb);
            Add(ShellBeetle, BuildBeetle);
            Add(SpitGrub, BuildGrub);
            Add(GloomMoth, BuildMoth);
            Add(Ironhorn, BuildIronhorn);
            Add(Seed, m => m.Part("seed").Ellipsoid(Vector3.Zero, new Vector3(.25f, .18f, .35f), 7, 4, GardenAtlas.Seed, Color.White));
            Add(Berry, BuildBerry);
            Add(Acorn, BuildAcorn);
            Add(Twig, BuildTwig);
            foreach (HelperKind kind in Enum.GetValues(typeof(HelperKind))) Add(CocoonOf(kind), m => BuildCocoon(m, kind));
            Add(Dial, BuildDial);
            Add(Thimble, BuildThimble);
            Add(Marble, m =>
            {
                m.Part("glass").Ellipsoid(Vector3.Zero, new Vector3(.45f), 10, 6, GardenAtlas.Glass, Color.White);
                m.Part("swirl").Leaf(new Vector3(0f, -.1f, .1f), .8f, .5f, .22f, GardenAtlas.Thread, Color.White, .9f, 1.6f, 3, .1f);
            });
            Add(Button, BuildButton);
            Add(Spool, BuildSpool);
            GardenHelperModels.AddAll(Add);
            Add(Coin, m =>
            {
                m.Part("coin").Prism(new Vector3(0f, -.06f, 0f), new Vector3(0f, .06f, 0f), .5f, .5f, 16, GardenAtlas.Coin, Color.White, true, GardenAtlas.Coin);
                m.Part("rim").Prism(new Vector3(0f, .06f, 0f), new Vector3(0f, .08f, 0f), .5f, .44f, 16, GardenAtlas.Gold, Color.White, false);
            });
            return (data, info);
        }

        // ------------------------------------------------------------------ builders

        /// <summary>A model under construction: named parts, each its own builder.</summary>
        public sealed class Model
        {
            public sealed class P
            {
                public string Name;
                public LowPolyBuilder Builder = new LowPolyBuilder();
                public GardenPartRole Role;
                public int Side, Index;
                public Vector3? Pivot;
                public bool Glow;
            }

            public readonly List<P> Parts = new List<P>();

            public LowPolyBuilder Part(string name, GardenPartRole role = GardenPartRole.Body, int side = 0, int index = 0, Vector3? pivot = null, bool glow = false)
            {
                var p = Parts.Find(x => x.Name == name);
                if (p == null) Parts.Add(p = new P { Name = name, Role = role, Side = side, Index = index, Pivot = pivot, Glow = glow });
                return p.Builder;
            }

            /// <summary>Dark-to-light gradient over the whole model's height (baked into vertex colors).</summary>
            public void Bake(float baseLight)
            {
                if (baseLight >= .999f) return;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in Parts) foreach (var v in p.Builder.Vertices) { lo = MathF.Min(lo, v.Position.Y); hi = MathF.Max(hi, v.Position.Y); }
                float span = MathF.Max(.01f, hi - lo);
                foreach (var p in Parts)
                {
                    if (p.Glow) continue;
                    p.Builder.Shade((pos, n, c) =>
                    {
                        float t = Math.Clamp((pos.Y - lo) / span, 0f, 1f);
                        float k = MathHelper.Lerp(baseLight, 1f, MathF.Sqrt(t)) * (n.Y < -.5f ? .8f : 1f);
                        return new Color(c.ToVector3() * k);
                    });
                }
            }
        }

        private static void Leg(LowPolyBuilder b, Vector3 hip, Vector3 knee, Vector3 foot, float r, AtlasRect tile)
        {
            b.Prism(hip, knee, r, r * .85f, 5, tile, Color.White);
            b.Prism(knee, foot, r * .85f, r * .45f, 5, tile, Color.White);
        }

        private static void Eyes(LowPolyBuilder b, Vector3 center, float spread, float size, AtlasRect white, AtlasRect pupil)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var e = center + new Vector3(s * spread, 0f, 0f);
                b.Ellipsoid(e, new Vector3(size), 6, 4, white, Color.White);
                b.Ellipsoid(e + new Vector3(0f, 0f, -size * .6f), new Vector3(size * .55f), 5, 3, pupil, Color.White);
            }
        }

        private static void BuildMite(Model m)
        {
            var body = m.Part("body");
            body.Ellipsoid(new Vector3(0f, .4f, .08f), new Vector3(.36f, .28f, .44f), 8, 5, GardenAtlas.Mite, Color.White);
            body.Ellipsoid(new Vector3(0f, .62f, .16f), new Vector3(.18f, .08f, .2f), 6, 3, GardenAtlas.Mite, Color.White); // hump
            var head = m.Part("head", GardenPartRole.Head, pivot: new Vector3(0f, .42f, -.24f));
            head.Ellipsoid(new Vector3(0f, .43f, -.42f), new Vector3(.24f, .22f, .22f), 7, 4, GardenAtlas.Mite, Color.White);
            Eyes(head, new Vector3(0f, .52f, -.56f), .1f, .07f, GardenAtlas.White, GardenAtlas.Black);
            for (int s = -1; s <= 1; s += 2)
            {
                var jaw = m.Part(s < 0 ? "jaw_l" : "jaw_r", GardenPartRole.Mandible, s, pivot: new Vector3(s * .08f, .36f, -.58f));
                jaw.Prism(new Vector3(s * .08f, .36f, -.58f), new Vector3(s * .06f, .32f, -.76f), .05f, .015f, 4, GardenAtlas.MiteDark, Color.White);
            }
            for (int i = 0; i < 4; i++)
            {
                float z = -.22f + i * .2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var hip = new Vector3(s * .28f, .36f, z);
                    Leg(m.Part($"leg_{(s < 0 ? 'l' : 'r')}{i}", GardenPartRole.Leg, s, i, hip), hip, new Vector3(s * .55f, .48f, z), new Vector3(s * .72f, 0f, z + (i - 1.5f) * .1f), .045f, GardenAtlas.MiteDark);
                }
            }
        }

        private static void BuildSnapBulb(Model m)
        {
            var leaves = m.Part("leaves");
            for (int k = 0; k < 4; k++) leaves.Leaf(new Vector3(0f, .02f, 0f), k * MathHelper.PiOver2 + .4f, 1f, .55f, GardenAtlas.Leaf, Color.White, .3f, .55f, 4, .3f);
            var stem = m.Part("stem", GardenPartRole.Stem, pivot: Vector3.Zero);
            stem.Prism(Vector3.Zero, new Vector3(0f, 1.15f, 0f), .1f, .08f, 6, GardenAtlas.Stem, Color.White, false);
            stem.Leaf(new Vector3(0f, .55f, 0f), 2.2f, .45f, .25f, GardenAtlas.Leaf, Color.White, .8f, .9f, 3, .3f);
            for (int k = 0; k < 5; k++) stem.Leaf(new Vector3(0f, 1.12f, 0f), k * MathHelper.TwoPi / 5f, .3f, .2f, GardenAtlas.Calyx, Color.White, .2f, .5f, 2, .2f);
            var hinge = new Vector3(0f, 1.32f, .42f);
            var top = m.Part("jaw_top", GardenPartRole.Jaw, 1, pivot: hinge);
            top.Ellipsoid(new Vector3(0f, 1.32f, 0f), new Vector3(.55f, .42f, .55f), 9, 5, GardenAtlas.BulbPetal, Color.White, null, 0f, 0f, 0f);
            top.Disc(new Vector3(0f, 1.31f, 0f), .5f, 9, GardenAtlas.BulbMouth, Color.White);
            for (int k = 0; k < 6; k++)
            {
                float a = MathHelper.Pi + (k - 2.5f) * .42f;
                var at = new Vector3(MathF.Sin(a) * .46f, 1.32f, MathF.Cos(a) * .46f);
                top.Prism(at, at - new Vector3(0f, .14f, 0f), .045f, 0f, 3, GardenAtlas.White, Color.White, false);
            }
            var low = m.Part("jaw_low", GardenPartRole.Jaw, -1, pivot: hinge);
            int from = low.Vertices.Count;
            low.Ellipsoid(new Vector3(0f, 1.32f, 0f), new Vector3(.5f, .3f, .5f), 9, 4, GardenAtlas.BulbPetal, Color.White, null, 0f, 0f, 0f);
            low.Transform(Matrix.CreateTranslation(0f, -1.32f, 0f) * Matrix.CreateScale(1f, -1f, 1f) * Matrix.CreateTranslation(0f, 1.32f, 0f), from);
            low.Disc(new Vector3(0f, 1.33f, 0f), .46f, 9, GardenAtlas.BulbMouth, Color.White);
            for (int k = 0; k < 5; k++)
            {
                float a = MathHelper.Pi + (k - 2f) * .45f;
                var at = new Vector3(MathF.Sin(a) * .42f, 1.32f, MathF.Cos(a) * .42f);
                low.Prism(at, at + new Vector3(0f, .12f, 0f), .04f, 0f, 3, GardenAtlas.White, Color.White, false);
            }
        }

        private static void BuildBeetle(Model m)
        {
            var body = m.Part("shell");
            body.Ellipsoid(new Vector3(0f, .42f, .1f), new Vector3(.62f, .42f, .8f), 10, 6, GardenAtlas.Beetle, Color.White, null, 0f, 0f, -.25f);
            body.Ellipsoid(new Vector3(0f, .3f, .08f), new Vector3(.54f, .17f, .72f), 8, 3, GardenAtlas.BeetleDark, Color.White);
            body.Ellipsoid(new Vector3(0f, .48f, -.62f), new Vector3(.38f, .2f, .2f), 8, 3, GardenAtlas.BeetleDark, Color.White); // collar
            var head = m.Part("head", GardenPartRole.Head, pivot: new Vector3(0f, .36f, -.66f));
            head.Ellipsoid(new Vector3(0f, .36f, -.82f), new Vector3(.3f, .24f, .26f), 8, 4, GardenAtlas.BeetleDark, Color.White);
            Eyes(head, new Vector3(0f, .44f, -.98f), .15f, .07f, GardenAtlas.White, GardenAtlas.Black);
            for (int s = -1; s <= 1; s += 2)
            {
                var root = new Vector3(s * .13f, .3f, -1f);
                var jaw = m.Part(s < 0 ? "jaw_l" : "jaw_r", GardenPartRole.Mandible, s, pivot: root);
                var mid = new Vector3(s * .24f, .34f, -1.24f);
                jaw.Prism(root, mid, .07f, .05f, 5, GardenAtlas.BeetleDark, Color.White);
                jaw.Prism(mid, new Vector3(s * .06f, .36f, -1.4f), .05f, .01f, 4, GardenAtlas.BeetleDark, Color.White);
            }
            for (int i = 0; i < 3; i++)
            {
                float z = -.35f + i * .4f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var hip = new Vector3(s * .46f, .3f, z);
                    Leg(m.Part($"leg_{(s < 0 ? 'l' : 'r')}{i}", GardenPartRole.Leg, s, i, hip), hip, new Vector3(s * .8f, .44f, z), new Vector3(s * .98f, 0f, z + (i - 1) * .12f), .06f, GardenAtlas.BeetleDark);
                }
            }
        }

        private static void BuildGrub(Model m)
        {
            for (int i = 0; i < 4; i++)
            {
                float s = .36f - i * .05f;
                float z = -.32f + i * .36f;
                var seg = m.Part("seg" + i, GardenPartRole.Segment, 0, i, new Vector3(0f, 0f, z));
                seg.Ellipsoid(new Vector3(0f, s * .95f, z), new Vector3(s, s * .9f, s * .8f), 8, 5, GardenAtlas.Grub, Color.White);
                for (int k = -1; k <= 1; k += 2)
                    seg.Ellipsoid(new Vector3(k * s * .7f, .06f, z), new Vector3(.07f, .06f, .08f), 5, 3, GardenAtlas.GrubDark, Color.White);
                if (i == 0) Eyes(seg, new Vector3(0f, .56f, -.58f), .13f, .075f, GardenAtlas.White, GardenAtlas.Black);
            }
            var mouth = m.Part("mouth", GardenPartRole.Mouth, pivot: new Vector3(0f, .3f, -.62f));
            mouth.Prism(new Vector3(0f, .3f, -.56f), new Vector3(0f, .3f, -.7f), .14f, .12f, 8, GardenAtlas.GrubDark, Color.White, true, GardenAtlas.Berry);
        }

        private static void BuildMoth(Model m)
        {
            var body = m.Part("body");
            body.Ellipsoid(new Vector3(0f, 0f, .1f), new Vector3(.2f, .2f, .42f), 8, 5, GardenAtlas.MothFur, Color.White);
            body.Ellipsoid(new Vector3(0f, .05f, -.2f), new Vector3(.24f, .22f, .18f), 7, 4, GardenAtlas.MothFur, Color.White); // fur collar
            var head = m.Part("head", GardenPartRole.Head, pivot: new Vector3(0f, .03f, -.3f));
            head.Ellipsoid(new Vector3(0f, .04f, -.38f), new Vector3(.16f), 7, 4, GardenAtlas.MothFur, Color.White);
            var eyes = m.Part("eyes", GardenPartRole.Head, pivot: new Vector3(0f, .03f, -.3f), glow: true);
            for (int s = -1; s <= 1; s += 2) eyes.Ellipsoid(new Vector3(s * .1f, .08f, -.48f), new Vector3(.065f), 6, 4, GardenAtlas.Gold, Color.White);
            for (int s = -1; s <= 1; s += 2)
            {
                var root = new Vector3(s * .05f, .16f, -.46f);
                m.Part(s < 0 ? "antenna_l" : "antenna_r", GardenPartRole.Antenna, s, pivot: root)
                    .Leaf(root, MathHelper.Pi - s * .45f, .42f, .16f, GardenAtlas.MothFur, Color.White, 1.1f, 1.2f, 3, .1f);
                var up = new Vector3(s * .12f, .06f, -.02f);
                m.Part(s < 0 ? "wing_up_l" : "wing_up_r", GardenPartRole.Wing, s, 0, up)
                    .Leaf(up, s * MathHelper.PiOver2 + s * .25f, .9f, .75f, GardenAtlas.MothWing, Color.White, .05f, .1f, 3, .05f);
                var lo = new Vector3(s * .12f, .02f, .2f);
                m.Part(s < 0 ? "wing_lo_l" : "wing_lo_r", GardenPartRole.Wing, s, 1, lo)
                    .Leaf(lo, s * MathHelper.PiOver2 - s * .55f, .62f, .55f, GardenAtlas.MothWing, Color.White, .02f, .1f, 3, .05f);
            }
        }

        private static void BuildIronhorn(Model m)
        {
            var body = m.Part("body");
            body.Ellipsoid(new Vector3(0f, 1.1f, .15f), new Vector3(1.3f, .9f, 1.65f), 10, 6, GardenAtlas.Iron, Color.White);
            body.Ellipsoid(new Vector3(0f, .78f, .2f), new Vector3(1.05f, .45f, 1.4f), 9, 4, GardenAtlas.IronDark, Color.White);
            for (int k = 0; k < 4; k++)
            {
                float z = -.9f + k * .62f;
                float y = 1.85f + MathF.Cos((k - 1.5f) * .45f) * .12f;
                int from = body.Vertices.Count;
                body.Box(new Vector3(0f, y, z), new Vector3(1.1f - MathF.Abs(k - 1.5f) * .18f, .22f, .5f), 0f, GardenAtlas.IronDark, GardenAtlas.Iron, Color.White);
                body.Transform(Matrix.CreateTranslation(0f, -y, -z) * Matrix.CreateRotationX(-.22f) * Matrix.CreateTranslation(0f, y, z), from);
            }
            body.Prism(new Vector3(0f, 1.2f, 1.7f), new Vector3(0f, .95f, 2.4f), .16f, .04f, 5, GardenAtlas.IronDark, Color.White); // tail
            var neck = new Vector3(0f, .95f, -1.3f);
            var head = m.Part("head", GardenPartRole.Head, pivot: neck);
            head.Ellipsoid(new Vector3(0f, .88f, -1.8f), new Vector3(.62f, .52f, .58f), 9, 5, GardenAtlas.IronDark, Color.White);
            head.Ellipsoid(new Vector3(0f, .72f, -2.22f), new Vector3(.36f, .28f, .26f), 7, 4, GardenAtlas.Iron, Color.White); // snout
            head.Prism(new Vector3(0f, 1.02f, -2.1f), new Vector3(0f, 1.95f, -3.02f), .26f, .02f, 7, GardenAtlas.Horn, Color.White);
            for (int s = -1; s <= 1; s += 2)
                head.Prism(new Vector3(s * .42f, 1.1f, -1.85f), new Vector3(s * .8f, 1.55f, -2.25f), .1f, .01f, 5, GardenAtlas.Horn, Color.White);
            var eyes = m.Part("eyes", GardenPartRole.Head, pivot: neck, glow: true);
            for (int s = -1; s <= 1; s += 2) eyes.Ellipsoid(new Vector3(s * .3f, 1.02f, -2.18f), new Vector3(.1f, .08f, .06f), 6, 3, GardenAtlas.White, Color.White);
            for (int i = 0; i < 3; i++)
            {
                float z = -.85f + i * .95f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var hip = new Vector3(s * .95f, .95f, z);
                    var leg = m.Part($"leg_{(s < 0 ? 'l' : 'r')}{i}", GardenPartRole.Leg, s, i, hip);
                    Leg(leg, hip, new Vector3(s * 1.32f, .62f, z), new Vector3(s * 1.4f, .1f, z), .22f, GardenAtlas.IronDark);
                    leg.Ellipsoid(new Vector3(s * 1.4f, .08f, z - .05f), new Vector3(.22f, .1f, .28f), 6, 3, GardenAtlas.Iron, Color.White);
                }
            }
        }

        private static void BuildBerry(Model m)
        {
            var b = m.Part("berry");
            b.Ellipsoid(Vector3.Zero, new Vector3(.45f), 8, 5, GardenAtlas.Berry, Color.White);
            for (int k = 0; k < 5; k++) b.Leaf(new Vector3(0f, .4f, 0f), k * MathHelper.TwoPi / 5f, .22f, .14f, GardenAtlas.Calyx, Color.White, .2f, .6f, 2, .2f);
            b.Prism(new Vector3(0f, .4f, 0f), new Vector3(.04f, .6f, 0f), .03f, .02f, 4, GardenAtlas.Stem, Color.White);
        }

        private static void BuildAcorn(Model m)
        {
            var b = m.Part("acorn");
            b.Ellipsoid(new Vector3(0f, -.1f, 0f), new Vector3(.5f, .58f, .5f), 9, 5, GardenAtlas.Acorn, Color.White);
            b.Ellipsoid(new Vector3(0f, .3f, 0f), new Vector3(.56f, .28f, .56f), 9, 4, GardenAtlas.AcornCap, Color.White, null, 0f, 0f, -.2f);
            b.Prism(new Vector3(0f, .54f, 0f), new Vector3(.06f, .74f, 0f), .05f, .035f, 5, GardenAtlas.Bark, Color.White);
        }

        private static void BuildTwig(Model m)
        {
            var b = m.Part("twig");
            b.Prism(new Vector3(0f, 0f, -.9f), new Vector3(.04f, .02f, .9f), .13f, .09f, 6, GardenAtlas.Bark, Color.White);
            b.Prism(new Vector3(0f, 0f, .2f), new Vector3(.45f, .1f, .5f), .07f, .04f, 5, GardenAtlas.Bark, Color.White);
            b.Leaf(new Vector3(.45f, .1f, .5f), .6f, .35f, .2f, GardenAtlas.Leaf, Color.White, .3f, .5f, 2, .3f);
            b.Leaf(new Vector3(0f, .1f, -.7f), 3.6f, .3f, .18f, GardenAtlas.Leafy, Color.White, .4f, .5f, 2, .3f);
        }

        private static void BuildCocoon(Model m, HelperKind kind)
        {
            var tint = Color.Lerp(Color.White, GardenKinds.ColorOf((int)kind), .45f);
            var b = m.Part("cocoon", GardenPartRole.Body);
            b.Ellipsoid(new Vector3(0f, .02f, 0f), new Vector3(.42f, .1f, .42f), 8, 3, GardenAtlas.Soil, Color.White, null, 0f, 0f, 0f);
            var pod = m.Part("pod", GardenPartRole.Segment, 0, 0, new Vector3(0f, .05f, 0f));
            pod.Ellipsoid(new Vector3(0f, .3f, 0f), new Vector3(.2f, .28f, .2f), 7, 5, GardenAtlas.Cocoon, tint);
            switch (kind)
            {
                case HelperKind.Golem:
                    pod.Box(new Vector3(.05f, .58f, 0f), new Vector3(.16f, .12f, .16f), .4f, GardenAtlas.Stone, GardenAtlas.Moss, Color.White);
                    break;
                case HelperKind.Fairy:
                    pod.Leaf(new Vector3(0f, .55f, 0f), .3f, .3f, .2f, GardenAtlas.Leaf, Color.White, 1.1f, .8f, 3, .3f);
                    pod.Leaf(new Vector3(0f, .55f, 0f), 3.4f, .26f, .18f, GardenAtlas.Leaf, Color.White, 1.1f, .8f, 3, .3f);
                    break;
                case HelperKind.Ranger:
                    pod.Prism(new Vector3(0f, .52f, 0f), new Vector3(0f, .74f, 0f), .1f, 0f, 4, GardenAtlas.RedCloth, Color.White);
                    break;
                case HelperKind.Cotton:
                    pod.Ellipsoid(new Vector3(0f, .58f, 0f), new Vector3(.12f, .08f, .12f), 6, 3, GardenAtlas.Cotton, Color.White);
                    break;
                case HelperKind.Scout:
                    pod.Leaf(new Vector3(0f, .55f, 0f), .1f, .32f, .16f, GardenAtlas.LeafCloak, Color.White, 1.3f, .4f, 3, .3f);
                    break;
                default:
                    for (int s = -1; s <= 1; s += 2) pod.Prism(new Vector3(s * .05f, .54f, 0f), new Vector3(s * .12f, .74f, -.05f), .025f, .015f, 4, GardenAtlas.BugLeg, Color.White);
                    break;
            }
        }

        private static void BuildDial(Model m)
        {
            // A quarter of the old sundial face: a wedge with the hour ticks on top and a broken gnomon stub.
            var b = m.Part("dial");
            const float r = .95f, h = .11f;
            int seg = 6;
            var face = GardenAtlas.DialFace;
            var c0 = new Vector3(-r * .35f, h, r * .35f);
            Vector3 Arc(float t, float y) { float a = -MathHelper.PiOver2 + t * MathHelper.PiOver2; return c0 + new Vector3(MathF.Cos(a) * r, y - h, MathF.Sin(a) * r); }
            for (int s = 0; s < seg; s++)
            {
                float t0 = s / (float)seg, t1 = (s + 1f) / seg;
                Vector2 uv(float t) { float a = -MathHelper.PiOver2 + t * MathHelper.PiOver2; return face.At(.5f + .48f * MathF.Cos(a), .5f + .48f * MathF.Sin(a)); }
                b.Triangle(c0, Arc(t1, h), Arc(t0, h), face.At(.5f, .5f), uv(t1), uv(t0), Color.White);
                var lo = c0 - new Vector3(0f, 2f * h, 0f);
                b.Triangle(lo, Arc(t0, -h), Arc(t1, -h), GardenAtlas.Gold.At(.5f, .5f), GardenAtlas.Gold.At(0f, 1f), GardenAtlas.Gold.At(1f, 1f), Color.White);
                b.Quad(Arc(t0, -h), Arc(t1, -h), Arc(t1, h), Arc(t0, h), GardenAtlas.Gold, Color.White);
            }
            var lo0 = c0 - new Vector3(0f, 2f * h, 0f);
            b.Quad(lo0, Arc(0f, -h), Arc(0f, h), c0, GardenAtlas.Gold, Color.White);
            b.Quad(Arc(1f, -h), lo0, c0, Arc(1f, h), GardenAtlas.Gold, Color.White);
            b.Box(c0 + new Vector3(.22f, .16f, -.22f), new Vector3(.08f, .3f, .4f), MathHelper.PiOver4, GardenAtlas.Gold, GardenAtlas.Gold, Color.White);
        }

        private static void BuildThimble(Model m)
        {
            var b = m.Part("thimble");
            b.Prism(new Vector3(0f, -.36f, 0f), new Vector3(0f, .22f, 0f), .4f, .34f, 10, GardenAtlas.Silver, Color.White, false);
            b.Ellipsoid(new Vector3(0f, .22f, 0f), new Vector3(.34f, .2f, .34f), 10, 4, GardenAtlas.Silver, Color.White, null, 0f, 0f, 0f);
            b.Prism(new Vector3(0f, -.38f, 0f), new Vector3(0f, -.3f, 0f), .45f, .45f, 10, GardenAtlas.Silver, Color.White);
        }

        private static void BuildButton(Model m)
        {
            var b = m.Part("button");
            b.Prism(new Vector3(0f, -.1f, 0f), new Vector3(0f, .08f, 0f), .6f, .6f, 14, GardenAtlas.Brass, Color.White, true, GardenAtlas.Brass);
            b.Prism(new Vector3(0f, .08f, 0f), new Vector3(0f, .13f, 0f), .6f, .5f, 14, GardenAtlas.Gold, Color.White, false);
            for (int i = 0; i < 4; i++)
                b.Disc(new Vector3((i % 2 - .5f) * .3f, .095f, (i / 2 - .5f) * .3f), .07f, 6, GardenAtlas.IronDark, Color.White);
        }

        private static void BuildSpool(Model m)
        {
            var b = m.Part("spool");
            b.Prism(new Vector3(0f, -.3f, 0f), new Vector3(0f, .3f, 0f), .36f, .36f, 12, GardenAtlas.Thread, Color.White, false);
            b.Prism(new Vector3(0f, -.4f, 0f), new Vector3(0f, -.3f, 0f), .55f, .55f, 12, GardenAtlas.Plank, Color.White, true, GardenAtlas.Plank);
            b.Prism(new Vector3(0f, .3f, 0f), new Vector3(0f, .4f, 0f), .55f, .55f, 12, GardenAtlas.Plank, Color.White, true, GardenAtlas.Plank);
            b.Prism(new Vector3(0f, .39f, 0f), new Vector3(0f, .41f, 0f), .12f, .12f, 8, GardenAtlas.Soil, Color.White);
        }

        // ------------------------------------------------------------------ animation

        /// <summary>Local transform of one creature / loot part for a pose (model space).</summary>
        public static Matrix PartMatrix(GardenPartInfo p, in GardenPose pose, string group)
        {
            Matrix About(Matrix r) => Matrix.CreateTranslation(-p.Pivot) * r * Matrix.CreateTranslation(p.Pivot);
            float w = pose.Windup;
            switch (p.Role)
            {
                case GardenPartRole.Leg:
                {
                    // Alternating gait round the hip: swing forward/back and lift.
                    float phase = pose.Walk + (p.Index % 2 == 0 ? 0f : MathF.PI) + (p.Side < 0 ? 0f : MathF.PI);
                    float amount = group == Ironhorn ? .3f : .45f;
                    float swing = MathF.Sin(phase) * amount * pose.Stride;
                    float lift = MathF.Max(0f, MathF.Cos(phase)) * .3f * pose.Stride;
                    return About(Matrix.CreateRotationZ(lift * p.Side) * Matrix.CreateRotationY(swing));
                }
                case GardenPartRole.Head:
                {
                    if (group == Ironhorn) return About(Matrix.CreateRotationX(-.35f * w + MathF.Sin(pose.Time * 2f) * .03f));
                    float nod = MathF.Sin(pose.Time * 3f) * .05f;
                    return About(Matrix.CreateRotationX(nod - .25f * w)) * Matrix.CreateTranslation(0f, 0f, -.12f * w);
                }
                case GardenPartRole.Mandible:
                {
                    float open = .15f + .5f * w + MathF.Sin(pose.Time * 9f) * .05f;
                    return About(Matrix.CreateRotationY(-open * p.Side));
                }
                case GardenPartRole.Jaw:
                {
                    // Snap bulb: the whole head leans with the stem; the jaws gape on the wind-up.
                    float open = .12f + .55f * w + MathF.Sin(pose.Time * 2.5f) * .04f;
                    var jaw = About(Matrix.CreateRotationX(open * p.Side));
                    return jaw * Lean(pose);
                }
                case GardenPartRole.Stem:
                    return Lean(pose);
                case GardenPartRole.Segment:
                {
                    float bob = MathF.Abs(MathF.Sin(pose.Time * 4f + p.Index * .9f)) * .05f;
                    float sway = MathF.Sin(pose.Time * 3f + p.Index * 1.1f) * .06f;
                    return About(Matrix.CreateRotationY(sway)) * Matrix.CreateTranslation(0f, bob, 0f);
                }
                case GardenPartRole.Mouth:
                {
                    float s = 1f + w * .7f;
                    return About(Matrix.CreateScale(s));
                }
                case GardenPartRole.Wing:
                {
                    float beat = MathF.Sin(pose.Flap + p.Index * .5f) * pose.FlapAmount;
                    return About(Matrix.CreateRotationZ(beat * -p.Side));
                }
                case GardenPartRole.Antenna:
                    return About(Matrix.CreateRotationX(MathF.Sin(pose.Time * 5f + p.Side) * .2f));
                case GardenPartRole.Limb:
                {
                    // Biped legs: swing forward / back round the hip, opposite sides.
                    float swing = MathF.Sin(pose.Walk) * .7f * pose.Stride * p.Side;
                    return About(Matrix.CreateRotationX(swing));
                }
                case GardenPartRole.Hand:
                {
                    // Arms swing against the legs; raised over the head to carry; the right arm throws / digs on the act.
                    float swing = -MathF.Sin(pose.Walk) * .55f * pose.Stride * p.Side;
                    float up = MathHelper.Lerp(swing, 2.6f, pose.Carry);
                    if (p.Side > 0) up += MathF.Sin(MathHelper.Clamp(pose.Act, 0f, 1f) * MathF.PI) * 2.2f;
                    return About(Matrix.CreateRotationX(up) * Matrix.CreateRotationZ(-.1f * p.Side * (1f - pose.Carry)));
                }
                case GardenPartRole.Tool:
                {
                    // The scout's staff swings with the right hand; on the act it chops down (digging).
                    float swing = -MathF.Sin(pose.Walk) * .4f * pose.Stride;
                    float act = MathF.Sin(MathHelper.Clamp(pose.Act, 0f, 1f) * MathF.PI) * 1.4f;
                    return About(Matrix.CreateRotationX(swing - act));
                }
                case GardenPartRole.Puff:
                {
                    // Cotton breathes, squashes on each step, swells while soaking.
                    float breathe = 1f + MathF.Sin(pose.Time * 2.2f) * .03f + pose.Act * .12f;
                    float step = MathF.Abs(MathF.Sin(pose.Walk)) * .05f * pose.Stride;
                    return About(Matrix.CreateScale(breathe + step * .5f, breathe - step, breathe + step * .5f));
                }
                default:
                    return Matrix.Identity;
            }
        }

        /// <summary>Snap bulb lean: forward (toward -Z) on the wind-up, back while recovering, about the stem base.</summary>
        private static Matrix Lean(in GardenPose pose) => Matrix.CreateRotationX(-pose.Lean);
    }
}
