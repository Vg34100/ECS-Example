using System;
using ECS_Base.Mechanics.GardenCrew.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// The three round-4 helpers from the user's concept sheet (docs/references/garden-crew/helper-lineup-concept.webp), built
    /// in code with the same atlas and low-poly style as the OBJ characters: RED HELPER (pointed red hood, dark face with
    /// amber eyes, red cloak, brown hands and boots), COTTON HELPER (a puff of cotton lumps, black dot eyes, a white flower
    /// with two leaves on top, little brown feet), LEAF SCOUT (pointed leaf hood, leaf cloak, a staff with a sprout).
    /// Also the fairy loot (pollen, glow spore). Meters, standing on y = 0, facing -Z. Parts carry roles for
    /// <see cref="GardenCreatureModels.PartMatrix"/>: Limb (legs swing), Hand (arms swing; raised to carry, swung to act),
    /// Head (hood bob), Tool (the scout's staff), Puff (cotton breathing), Antenna (the flower sways).
    /// </summary>
    public static class GardenHelperModels
    {
        public const string Red = "red_helper", Cotton = "cotton_helper", Scout = "leaf_scout";
        public const string Pollen = "pollen", Spore = "spore", Nozzle = "nozzle";

        public static readonly string[] Helpers = { Red, Cotton, Scout };

        /// <summary>Code-built model group of a helper type, or null for the four OBJ characters.</summary>
        public static string GroupOf(HelperKind kind) => kind switch
        {
            HelperKind.Ranger => Red,
            HelperKind.Cotton => Cotton,
            HelperKind.Scout => Scout,
            _ => null,
        };

        internal static void AddAll(Action<string, Action<GardenCreatureModels.Model>> add)
        {
            add(Red, BuildRed);
            add(Cotton, BuildCotton);
            add(Scout, BuildScout);
            add(Pollen, BuildPollen);
            add(Spore, BuildSpore);
            add(Nozzle, BuildNozzle);
        }

        private static void Legs(GardenCreatureModels.Model m, float spread, float hipY, float bootLen, Microsoft.Xna.Framework.Vector3? offset = null)
        {
            var o = offset ?? Vector3.Zero;
            for (int s = -1; s <= 1; s += 2)
            {
                var hip = o + new Vector3(s * spread, hipY, 0f);
                var leg = m.Part(s < 0 ? "leg_l" : "leg_r", GardenPartRole.Limb, s, 0, hip);
                leg.Prism(hip, o + new Vector3(s * spread, .06f, 0f), .035f, .032f, 5, GardenAtlas.HoodDark, Color.White);
                leg.Ellipsoid(o + new Vector3(s * (spread + .005f), .04f, -.02f), new Vector3(.05f, .04f, bootLen), 6, 3, GardenAtlas.Boot, Color.White, null, 0f, 0f, -.6f);
            }
        }

        private static void Hands(GardenCreatureModels.Model m, float shoulderX, float shoulderY, AtlasSleeve sleeve, float reach = .13f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var shoulder = new Vector3(s * shoulderX, shoulderY, 0f);
                var hand = m.Part(s < 0 ? "hand_l" : "hand_r", GardenPartRole.Hand, s, 0, shoulder);
                var wrist = shoulder + new Vector3(s * .06f, -reach, -.03f);
                hand.Prism(shoulder, wrist, .036f, .03f, 5, sleeve.Tile, Color.White);
                hand.Ellipsoid(wrist + new Vector3(s * .01f, -.025f, -.01f), new Vector3(.038f, .036f, .036f), 5, 3, GardenAtlas.Boot, Color.White);
            }
        }

        private readonly struct AtlasSleeve
        {
            public readonly Rendering3D.Utilities.AtlasRect Tile;
            public AtlasSleeve(Rendering3D.Utilities.AtlasRect tile) { Tile = tile; }
        }

        /// <summary>Amber eyes peeking out of a dark hood (glow parts are not shaded darker at the bottom).</summary>
        private static void HoodEyes(GardenCreatureModels.Model m, Vector3 center, float spread, Vector3 pivot)
        {
            var eyes = m.Part("eyes", GardenPartRole.Head, pivot: pivot, glow: true);
            for (int s = -1; s <= 1; s += 2)
                eyes.Ellipsoid(center + new Vector3(s * spread, 0f, 0f), new Vector3(.024f, .034f, .014f), 6, 3, GardenAtlas.Gold, Color.White);
        }

        private static void BuildRed(GardenCreatureModels.Model m)
        {
            Legs(m, .062f, .16f, .07f);
            var cloak = m.Part("cloak");
            cloak.Prism(new Vector3(0f, .08f, 0f), new Vector3(0f, .4f, 0f), .19f, .1f, 8, GardenAtlas.RedCloth, Color.White, true, GardenAtlas.RedDark);
            // Shawl collar with two points hanging at the front (the sheet's V collar).
            cloak.Prism(new Vector3(0f, .31f, 0f), new Vector3(0f, .39f, 0f), .23f, .17f, 8, GardenAtlas.RedCloth, Color.White, false);
            for (int s = -1; s <= 1; s += 2)
                cloak.Leaf(new Vector3(s * .06f, .36f, -.15f), MathHelper.Pi + s * .25f, .15f, .1f, GardenAtlas.RedCloth, Color.White, -1.2f, .2f, 2, .1f);
            // Pebble pouch on the back (it throws pebbles).
            cloak.Ellipsoid(new Vector3(.05f, .24f, .17f), new Vector3(.07f, .08f, .05f), 6, 3, GardenAtlas.RedDark, Color.White);
            Hands(m, .14f, .34f, new AtlasSleeve(GardenAtlas.RedCloth));
            var pivot = new Vector3(0f, .38f, 0f);
            var hood = m.Part("hood", GardenPartRole.Head, pivot: pivot);
            hood.Prism(new Vector3(0f, .35f, .01f), new Vector3(0f, .82f, .03f), .25f, 0f, 4, GardenAtlas.RedCloth, Color.White, true, GardenAtlas.RedDark);
            hood.Ellipsoid(new Vector3(0f, .47f, -.12f), new Vector3(.125f, .105f, .07f), 8, 4, GardenAtlas.HoodDark, Color.White);
            HoodEyes(m, new Vector3(0f, .48f, -.185f), .047f, pivot);
        }

        private static void BuildCotton(GardenCreatureModels.Model m)
        {
            Legs(m, .075f, .1f, .06f);
            var puff = m.Part("puff", GardenPartRole.Puff, pivot: new Vector3(0f, .1f, 0f));
            var core = new Vector3(0f, .3f, 0f);
            puff.Ellipsoid(core, new Vector3(.21f, .2f, .19f), 9, 5, GardenAtlas.Cotton, Color.White);
            // Lumps all round (a cloud of cotton balls), deterministic.
            var rng = new Random(41);
            for (int i = 0; i < 16; i++)
            {
                float phi = MathF.Acos(1f - 2f * (i + .5f) / 16f), th = i * 2.39996f;
                var dir = new Vector3(MathF.Sin(phi) * MathF.Cos(th), MathF.Cos(phi) * .95f, MathF.Sin(phi) * MathF.Sin(th));
                if (dir.Y < -.75f) continue; // keep the feet clear
                if (dir.Z < -.6f && MathF.Abs(dir.Y) < .35f) continue; // and the face
                float r = .085f + (float)rng.NextDouble() * .03f;
                puff.Ellipsoid(core + dir * new Vector3(.2f, .19f, .18f), new Vector3(r), 6, 4, GardenAtlas.Cotton, Color.White);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                puff.Ellipsoid(new Vector3(s * .062f, .31f, -.2f), new Vector3(.032f, .046f, .016f), 6, 3, GardenAtlas.Black, Color.White);
                puff.Ellipsoid(new Vector3(s * .062f + .01f, .326f, -.214f), new Vector3(.009f, .011f, .005f), 4, 2, GardenAtlas.White, Color.White);
            }
            // The flower on top: white petals round a yellow heart, two leaves.
            var root = new Vector3(0f, .6f, -.02f);
            var flower = m.Part("flower", GardenPartRole.Antenna, 1, 0, root);
            for (int k = 0; k < 5; k++)
                flower.Leaf(root + new Vector3(0f, .06f, 0f), k * MathHelper.TwoPi / 5f, .13f, .09f, GardenAtlas.White, Color.White, .35f, .5f, 2, .2f);
            flower.Ellipsoid(root + new Vector3(0f, .08f, 0f), new Vector3(.045f, .03f, .045f), 6, 3, GardenAtlas.FlowerCenter, Color.White);
            for (int s = -1; s <= 1; s += 2)
                flower.Leaf(root + new Vector3(0f, .02f, 0f), MathHelper.PiOver2 * s + .3f, .2f, .1f, GardenAtlas.Leaf, Color.White, .3f, .9f, 3, .25f);
        }

        private static void BuildScout(GardenCreatureModels.Model m)
        {
            Legs(m, .065f, .17f, .075f);
            var cloak = m.Part("cloak");
            cloak.Prism(new Vector3(0f, .1f, 0f), new Vector3(0f, .42f, 0f), .18f, .1f, 7, GardenAtlas.LeafCloak, Color.White, true, GardenAtlas.LeafDark);
            // Layered leaves round the hem and the shoulders (the sheet's leaf cape).
            for (int k = 0; k < 9; k++)
            {
                float a = k * MathHelper.TwoPi / 9f + .2f;
                cloak.Leaf(new Vector3(MathF.Sin(a) * .15f, .2f, MathF.Cos(a) * .15f), a, .12f, .09f, k % 2 == 0 ? GardenAtlas.Leaf : GardenAtlas.LeafDark, Color.White, -1f, .3f, 2, .2f);
                cloak.Leaf(new Vector3(MathF.Sin(a) * .13f, .38f, MathF.Cos(a) * .13f), a + .3f, .13f, .1f, k % 2 == 0 ? GardenAtlas.LeafDark : GardenAtlas.Leaf, Color.White, -.9f, .25f, 2, .2f);
            }
            Hands(m, .14f, .35f, new AtlasSleeve(GardenAtlas.LeafCloak));
            // The staff in the right hand, a sprout at the top.
            var grip = new Vector3(.21f, .2f, -.06f);
            var staff = m.Part("staff", GardenPartRole.Tool, 1, 0, new Vector3(.14f, .35f, 0f));
            staff.Prism(grip + new Vector3(0f, -.2f, .01f), grip + new Vector3(-.02f, .52f, -.02f), .026f, .022f, 5, GardenAtlas.Staff, Color.White);
            var tip = grip + new Vector3(-.02f, .52f, -.02f);
            staff.Leaf(tip, -.6f, .16f, .09f, GardenAtlas.Leaf, Color.White, .7f, .9f, 3, .3f);
            staff.Leaf(tip + new Vector3(0f, -.04f, 0f), 2.4f, .09f, .06f, GardenAtlas.Leaf, Color.White, .6f, .8f, 2, .3f);
            var pivot = new Vector3(0f, .39f, 0f);
            var hood = m.Part("hood", GardenPartRole.Head, pivot: pivot);
            // A leaf-shaped hood: a tall point that leans back, with a central vein.
            hood.Prism(new Vector3(0f, .36f, .01f), new Vector3(0f, .9f, .08f), .24f, 0f, 5, GardenAtlas.LeafCloak, Color.White, true, GardenAtlas.LeafDark);
            hood.Ellipsoid(new Vector3(0f, .48f, -.12f), new Vector3(.12f, .105f, .07f), 8, 4, GardenAtlas.HoodDark, Color.White);
            HoodEyes(m, new Vector3(0f, .49f, -.185f), .046f, pivot);
        }

        private static void BuildPollen(GardenCreatureModels.Model m)
        {
            var b = m.Part("pollen", glow: true);
            b.Ellipsoid(Vector3.Zero, new Vector3(.22f), 7, 5, GardenAtlas.Pollen, Color.White);
            var rng = new Random(7);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.39996f, y = (i / 9f - .5f) * .3f;
                var at = new Vector3(MathF.Cos(a) * .17f, y, MathF.Sin(a) * .17f);
                b.Ellipsoid(at, new Vector3(.07f + (float)rng.NextDouble() * .03f), 5, 3, GardenAtlas.Pollen, Color.White);
            }
        }

        /// <summary>The hose nozzle: a brass spray gun with a stub of green hose (carried to the hook by the pond).</summary>
        private static void BuildNozzle(GardenCreatureModels.Model m)
        {
            var b = m.Part("nozzle");
            b.Prism(new Vector3(0f, 0f, -.55f), new Vector3(0f, 0f, .1f), .12f, .2f, 8, GardenAtlas.Gold, Color.White, true, GardenAtlas.Gold);
            b.Prism(new Vector3(0f, 0f, .1f), new Vector3(0f, 0f, .35f), .24f, .24f, 8, GardenAtlas.Gold, Color.White, true, GardenAtlas.Gold);
            b.Prism(new Vector3(0f, 0f, .35f), new Vector3(.15f, 0f, .9f), .16f, .16f, 8, GardenAtlas.Hose, Color.White, true, GardenAtlas.Hose);
            b.Prism(new Vector3(.15f, 0f, .9f), new Vector3(-.2f, 0f, 1.3f), .16f, .16f, 8, GardenAtlas.Hose, Color.White, true, GardenAtlas.Hose);
            b.Prism(new Vector3(0f, -.05f, .15f), new Vector3(0f, -.35f, .25f), .06f, .05f, 5, GardenAtlas.RedCloth, Color.White);
        }

        private static void BuildSpore(GardenCreatureModels.Model m)
        {
            var b = m.Part("spore", glow: true);
            b.Ellipsoid(Vector3.Zero, new Vector3(.26f, .3f, .26f), 8, 5, GardenAtlas.Spore, Color.White);
            b.Prism(new Vector3(0f, -.3f, 0f), new Vector3(0f, -.42f, 0f), .06f, .1f, 6, GardenAtlas.Spore, Color.White);
        }
    }
}
