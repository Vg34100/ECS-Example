using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using ECS_Base.Mechanics.Terrain3D.Data;
using ECS_Base.Mechanics.Terrain3D.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// The garden's static look, built once per world: the textured terrain (one atlas tile per cell), the water sheet,
    /// low-poly props (rocks, pots, fences, the garden fence, grass clumps, flowers, mushrooms, clover, fallen leaves,
    /// trees beyond the fence) and the sky dome with clouds. All from the N64 atlas the characters use.
    /// Deterministic (seeded), so every day looks the same.
    /// </summary>
    public static class GardenScenery
    {
        public static VertexPositionNormalColorTexture[] Terrain(TerrainHeightField field) =>
            TerrainMeshBuilder.Build(field, (i, j, s) => Look(field, i, j, (GardenSurface)s));

        /// <summary>
        /// The terrain with the look's baked shading: occlusion from the height field (<paramref name="occlusion"/> is
        /// returned for the props), big grass color patches and a soft tint per region. Without baking = the round-2 mesh.
        /// </summary>
        public static VertexPositionNormalColorTexture[] Terrain(TerrainHeightField field, GardenLookProfile look, out float[] occlusion)
        {
            occlusion = null;
            if (look == null || !look.Bake) return Terrain(field);
            var ao = occlusion = TerrainShading.Occlusion(field, look.Shading);
            int cols = field.Columns + 1;
            return TerrainMeshBuilder.Build(field, (i, j, s) => Look(field, i, j, (GardenSurface)s), (i, j) =>
            {
                int ci = Math.Clamp(i, 0, field.Columns), cj = Math.Clamp(j, 0, field.Rows);
                var p = field.SamplePosition(ci, cj);
                return ao[cj * cols + ci] * Tint(p.X, p.Y, look);
            }, look.TerrainTileSpan);
        }

        /// <summary>Region tint + big patches at a ground point (1 = unchanged).</summary>
        public static Vector3 Tint(float x, float z, GardenLookProfile look)
        {
            // Soft region tint: average of a few nearby points so region edges blend over a few meters.
            var t = Vector3.Zero;
            for (int k = 0; k < 5; k++)
            {
                float ox = k == 1 ? 4f : k == 2 ? -4f : 0f, oz = k == 3 ? 4f : k == 4 ? -4f : 0f;
                t += RegionTint(GardenMap.RegionAt(new Vector3(x + ox, 0f, z + oz)).Area);
            }
            t /= 5f;
            t = Vector3.Lerp(Vector3.One, t, look.RegionTint);
            // Big low-frequency patches: sunny yellow-green against deep cool green (the lawn never reads as one color).
            float n = TerrainBuilder.ValueNoise(x / 16f, z / 16f, 31) * .7f + TerrainBuilder.ValueNoise(x / 6f, z / 6f, 32) * .3f;
            var patch = Vector3.Lerp(new Vector3(.8f, .92f, .86f), new Vector3(1.1f, 1.05f, .8f), Math.Clamp(n * .5f + .5f, 0f, 1f));
            return t * Vector3.Lerp(Vector3.One, patch, look.Patches);
        }

        private static Vector3 RegionTint(GardenArea area) => area switch
        {
            GardenArea.Camp => new Vector3(1.05f, 1f, .9f),
            GardenArea.Rockery => new Vector3(1.04f, .97f, .9f),
            GardenArea.Pond => new Vector3(.9f, 1f, 1.02f),
            GardenArea.Shed => new Vector3(.93f, .9f, .88f),
            GardenArea.Hill => new Vector3(1.03f, 1.03f, .9f),
            GardenArea.Ditch => new Vector3(.88f, .96f, .95f),
            _ => Vector3.One,
        };

        /// <summary>
        /// Props baked with the look: dark at the base rising to full light over <see cref="GardenLookProfile.PropGradientHeight"/>
        /// meters above the ground under them, times the terrain occlusion where they stand.
        /// </summary>
        public static LowPolyBuilder Props(World world, TerrainHeightField field, GardenLookProfile look, float[] occlusion)
        {
            var b = Props(world, field);
            if (look == null || !look.Bake || field == null) return b;
            float baseLight = look.PropBase, height = MathF.Max(.1f, look.PropGradientHeight);
            b.Shade((pos, n, c) =>
            {
                if (!field.Contains(pos.X, pos.Z)) return c; // trees and hills beyond the fence: fog does the work
                float above = pos.Y - field.HeightAt(pos.X, pos.Z);
                float t = Math.Clamp(above / height, 0f, 1f);
                float k = MathHelper.Lerp(baseLight, 1f, t * (2f - t));
                float ao = TerrainShading.At(field, occlusion, pos.X, pos.Z);
                k *= MathHelper.Lerp(ao, 1f, t * .5f);
                if (n.Y < -.4f) k *= .75f; // undersides
                return new Color(c.ToVector3() * k * Tint(pos.X, pos.Z, look));
            });
            return b;
        }

        private static TerrainCellLook Look(TerrainHeightField f, int i, int j, GardenSurface s)
        {
            uint h = Hash(i, j);
            int rot = (int)(h >> 8) & 3;
            // Smooth patches (not a per-cell checkerboard): low-frequency noise drives shade and grass variant.
            float patch = TerrainBuilder.ValueNoise(i / 7f, j / 7f, 11) * .65f + TerrainBuilder.ValueNoise(i / 2.5f, j / 2.5f, 12) * .35f;
            float shade = .9f + patch * .14f;
            // Low ground reads a touch darker and cooler (depth in the ditch / pond banks).
            float height = f.Sample(i, j);
            if (height < 0f) shade *= MathHelper.Clamp(1f + height * .12f, .7f, 1f);
            Color C(float r, float g, float b) => new Color(r * shade, g * shade, b * shade);
            switch (s)
            {
                case GardenSurface.Path: return new TerrainCellLook(GardenAtlas.Dirt, C(1f, 1f, 1f), rot);
                case GardenSurface.PathEdge: return new TerrainCellLook(GardenAtlas.Edge, C(1f, 1f, 1f), rot);
                case GardenSurface.Soil: return new TerrainCellLook(GardenAtlas.Soil, C(.9f, .9f, .95f), rot);
                case GardenSurface.Rock: return new TerrainCellLook(patch > .25f ? GardenAtlas.RockWarm : GardenAtlas.Rock, C(.95f, .93f, .9f), rot);
                case GardenSurface.Gravel: return new TerrainCellLook(GardenAtlas.Grass, C(1.02f + patch * .04f, .96f, .74f), rot);
                case GardenSurface.Concrete: return new TerrainCellLook(GardenAtlas.Rock, C(1.08f, 1.06f, 1.02f), rot);
                case GardenSurface.Planks: return new TerrainCellLook(GardenAtlas.Plank, C(.85f, .82f, .8f), 0);
                case GardenSurface.Moss: return new TerrainCellLook(GardenAtlas.Grass, C(.86f, 1f, .7f), rot);
                case GardenSurface.Clover: return new TerrainCellLook(GardenAtlas.Clover, C(1f, 1f, 1f), rot);
                default:
                {
                    return new TerrainCellLook(GardenAtlas.Grass, C(.97f + patch * .05f, 1f, .95f), rot);
                }
            }
        }

        public static VertexPositionNormalColorTexture[] Water(TerrainHeightField field) =>
            TerrainMeshBuilder.BuildWater(field, GardenAtlas.Sky, new Color(90, 150, 210), 4f);

        /// <summary>Props baked into one buffer: scenery entities that never change plus seeded decoration.</summary>
        public static LowPolyBuilder Props(World world, TerrainHeightField field)
        {
            var b = new LowPolyBuilder();
            var rng = new Random(9001);
            foreach (var e in world.Query<SceneryComponent>())
            {
                var s = world.GetComponent<SceneryComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                switch (s.Look)
                {
                    case SceneryLook.Rock:
                        RockWall(b, p, s.Size, field, rng);
                        break;
                    case SceneryLook.Pot:
                        Pot(b, p, s.Size, rng);
                        break;
                    case SceneryLook.Fence:
                        Fence(b, p, s.Size, field, 2.6f);
                        break;
                    case SceneryLook.Boundary:
                        Fence(b, p, s.Size, field, 3.6f);
                        break;
                    case SceneryLook.Stem:
                        StemRow(b, p, s.Size, field, rng);
                        break;
                    case SceneryLook.Trunk:
                        Tree(b, p, s.Size, rng);
                        break;
                }
            }
            Roots(b, field);
            Decorate(b, field, rng);
            return b;
        }

        /// <summary>One boulder, or a dry-stone wall of boulders when the footprint is long.</summary>
        private static void RockWall(LowPolyBuilder b, Vector3 p, Vector3 size, TerrainHeightField field, Random rng)
        {
            float major = MathF.Max(size.X, size.Z), minor = MathF.Min(size.X, size.Z);
            if (major < minor * 1.8f)
            {
                b.Ellipsoid(p + new Vector3(0f, size.Y * .3f, 0f), new Vector3(size.X * .62f, size.Y * .62f, size.Z * .62f), 8, 5,
                    rng.Next(2) == 0 ? GardenAtlas.Rock : GardenAtlas.RockWarm, Color.White, rng, .16f, (float)rng.NextDouble() * 6f, -.45f);
                return;
            }
            bool alongX = size.X > size.Z;
            int n = Math.Max(2, (int)MathF.Ceiling(major / (minor * 1.6f)));
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < n - row; i++)
                {
                    float t = -major / 2f + (i + .5f + row * .5f) * major / n;
                    float x = alongX ? p.X + t : p.X, z = alongX ? p.Z : p.Z + t;
                    float g = field?.HeightAt(x, z) ?? p.Y;
                    float r = minor * (.85f + (float)rng.NextDouble() * .25f) * (row == 0 ? 1f : .8f);
                    float y = g + (row == 0 ? r * .35f : size.Y * .55f + r * .2f);
                    b.Ellipsoid(new Vector3(x, y, z), new Vector3(r * 1.05f, r * (row == 0 ? .8f : .7f), r), 7, 4,
                        rng.Next(2) == 0 ? GardenAtlas.Rock : GardenAtlas.RockWarm, Color.White, rng, .18f, (float)rng.NextDouble() * 6f, -.4f);
                }
        }

        /// <summary>A row of giant flower stems along the long axis of the footprint (flower bed walls).</summary>
        private static void StemRow(LowPolyBuilder b, Vector3 p, Vector3 size, TerrainHeightField field, Random rng)
        {
            bool alongX = size.X > size.Z;
            float len = alongX ? size.X : size.Z;
            int n = Math.Max(1, (int)MathF.Round(len / 1.1f));
            AtlasRect[] petals = { GardenAtlas.PetalPink, GardenAtlas.Petal, GardenAtlas.PetalPink, GardenAtlas.White };
            for (int i = 0; i < n; i++)
            {
                float t = -len / 2f + (i + .5f) * len / n;
                float x = alongX ? p.X + t : p.X + ((float)rng.NextDouble() - .5f) * .3f;
                float z = alongX ? p.Z + ((float)rng.NextDouble() - .5f) * .3f : p.Z + t;
                float g = field?.HeightAt(x, z) ?? p.Y;
                float h = size.Y * (.7f + (float)rng.NextDouble() * .5f);
                var foot = new Vector3(x, g - .2f, z);
                var lean = new Vector3(((float)rng.NextDouble() - .5f) * .8f, h, ((float)rng.NextDouble() - .5f) * .8f);
                b.Prism(foot, foot + lean, .16f, .1f, 6, GardenAtlas.Stem, Color.White);
                for (int k = 0; k < 3; k++)
                    b.Leaf(foot + lean * (.15f + k * .22f), (float)rng.NextDouble() * 6.3f, 1.1f, .45f, GardenAtlas.Leaf, Color.White, .5f, 1.2f, 3, .3f);
                var head = foot + lean;
                var tile = petals[rng.Next(petals.Length)];
                int count = 6 + rng.Next(3);
                for (int k = 0; k < count; k++) b.Leaf(head, k * MathHelper.TwoPi / count, .75f, .45f, tile, Color.White, .15f, .35f, 2, .2f);
                b.Ellipsoid(head + new Vector3(0f, .06f, 0f), new Vector3(.26f, .14f, .26f), 7, 3, GardenAtlas.FlowerCenter, Color.White);
            }
        }

        /// <summary>The old tree: a fat bark trunk with buttress roots and a wide crown.</summary>
        private static void Tree(LowPolyBuilder b, Vector3 p, Vector3 size, Random rng)
        {
            float r = size.X * .5f;
            b.Prism(p - new Vector3(0f, .5f, 0f), p + new Vector3(0f, size.Y, 0f), r, r * .7f, 10, GardenAtlas.Bark, Color.White, false);
            for (int k = 0; k < 6; k++)
            {
                float a = k * MathHelper.TwoPi / 6f + .3f;
                var dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
                b.Prism(p + dir * r * .6f + new Vector3(0f, 1.6f, 0f), p + dir * (r + 2.2f) - new Vector3(0f, .3f, 0f), .7f, .25f, 6, GardenAtlas.Bark, Color.White);
            }
            var top = p + new Vector3(0f, size.Y, 0f);
            for (int k = 0; k < 7; k++)
            {
                float a = k * 2.39996f;
                var c = top + new Vector3(MathF.Cos(a) * 3.2f * (k % 2 + .5f), 1.5f + (k % 3) * .9f, MathF.Sin(a) * 3.2f * (k % 2 + .5f));
                b.Ellipsoid(c, new Vector3(4f, 2.6f, 4f), 8, 5, GardenAtlas.TreeCrown, Color.White, rng, .15f, a, -.3f);
            }
        }

        /// <summary>Roots from the old tree down to the ditch, arching over it beside the root deck.</summary>
        private static void Roots(LowPolyBuilder b, TerrainHeightField field)
        {
            if (field == null) return;
            var deck = field.Deck(GardenMap.RootsDeck);
            if (deck == null) return;
            for (int k = -1; k <= 1; k += 2)
            {
                float x = (deck.Min.X + deck.Max.X) / 2f + k * 1.6f;
                Vector3 prev = default;
                for (int i = 0; i <= 8; i++)
                {
                    float z = MathHelper.Lerp(deck.Min.Y - 1.5f, deck.Max.Y + 1.5f, i / 8f);
                    float y = MathF.Max(field.HeightAt(x, z), deck.Height - .15f + MathF.Sin(i / 8f * MathF.PI) * .25f);
                    var pt = new Vector3(x + MathF.Sin(i * 1.3f) * .2f, y, z);
                    if (i > 0) b.Prism(prev, pt, .36f, .3f, 6, GardenAtlas.Plank, Color.White); // plank brown: bark read as black bars at distance
                    prev = pt;
                }
            }
        }

        private static void Pot(LowPolyBuilder b, Vector3 p, Vector3 size, Random rng)
        {
            float r = size.X * .6f, h = size.Y;
            b.Prism(p - new Vector3(0f, .3f, 0f), p + new Vector3(0f, h * .82f, 0f), r * .8f, r, 10, GardenAtlas.Pot, Color.White, false);
            b.Prism(p + new Vector3(0f, h * .78f, 0f), p + new Vector3(0f, h, 0f), r * 1.12f, r * 1.12f, 10, GardenAtlas.PotRim, Color.White, true, GardenAtlas.Soil);
            var top = p + new Vector3(0f, h, 0f);
            b.Prism(top, top + new Vector3(.3f, 2.6f, .2f), .08f, .06f, 5, GardenAtlas.Stem, Color.White);
            for (int i = 0; i < 6; i++)
                b.Leaf(top + new Vector3(0f, .2f + i * .35f, 0f), i * 2.1f + (float)rng.NextDouble(), 1.4f, .6f, GardenAtlas.Leaf, Color.White, .7f, 1.4f, 4, .3f);
            var head = top + new Vector3(.3f, 2.7f, .2f);
            for (int i = 0; i < 8; i++) b.Leaf(head, i * MathHelper.TwoPi / 8f, .8f, .5f, GardenAtlas.Petal, Color.White, .3f, .4f, 3, .2f);
            b.Ellipsoid(head + new Vector3(0f, .05f, 0f), new Vector3(.3f, .15f, .3f), 8, 4, GardenAtlas.FlowerCenter, Color.White);
        }

        /// <summary>A plank fence along the long axis of a box (each plank on the ground under it, pointed tops, two rails).</summary>
        private static void Fence(LowPolyBuilder b, Vector3 p, Vector3 size, TerrainHeightField field, float height)
        {
            bool alongX = size.X > size.Z;
            float len = alongX ? size.X : size.Z;
            int planks = Math.Max(1, (int)(len / .9f));
            float step = len / planks;
            for (int i = 0; i < planks; i++)
            {
                float t = -len / 2f + (i + .5f) * step;
                float x = alongX ? p.X + t : p.X, z = alongX ? p.Z : p.Z + t;
                float g = field?.HeightAt(x, z) ?? 0f;
                float h = height + MathF.Sin(i * 1.7f) * .08f;
                var center = new Vector3(x, g + h / 2f - .3f, z);
                b.Box(center, alongX ? new Vector3(step * .86f, h + .6f, .14f) : new Vector3(.14f, h + .6f, step * .86f), 0f, GardenAtlas.Fence, GardenAtlas.Plank, Color.White);
                var tip = new Vector3(x, g + h + .25f, z);
                var w = alongX ? new Vector3(step * .43f, 0f, 0f) : new Vector3(0f, 0f, step * .43f);
                b.Triangle(center + new Vector3(0f, h / 2f + .3f, 0f) - w, center + new Vector3(0f, h / 2f + .3f, 0f) + w, tip, GardenAtlas.Fence.At(0, 1), GardenAtlas.Fence.At(1, 1), GardenAtlas.Fence.At(.5f, 0), Color.White);
            }
            for (int rail = 0; rail < 2; rail++)
            {
                float y = rail == 0 ? .7f : height - .5f;
                for (int i = 0; i < planks; i++)
                {
                    float t = -len / 2f + (i + .5f) * step;
                    float x = alongX ? p.X + t : p.X, z = alongX ? p.Z : p.Z + t;
                    float g = field?.HeightAt(x, z) ?? 0f;
                    var off = alongX ? new Vector3(0f, 0f, .12f) : new Vector3(.12f, 0f, 0f);
                    b.Box(new Vector3(x, g + y, z) + off, alongX ? new Vector3(step, .18f, .08f) : new Vector3(.08f, .18f, step), 0f, GardenAtlas.Bark, GardenAtlas.Bark, Color.White);
                }
            }
        }

        /// <summary>Seeded decoration on open grass: clumps, flowers, mushrooms, clover, pebbles, leaves; trees beyond the fence.</summary>
        private static void Decorate(LowPolyBuilder b, TerrainHeightField f, Random rng)
        {
            var min = GardenMap.Min; var max = GardenMap.Max;
            Vector3 On(float x, float z) => new Vector3(x, f.HeightAt(x, z), z);
            bool Open(float x, float z, float clear)
            {
                if (!f.IsWalkable(x, z)) return false;
                var s = (GardenSurface)f.SurfaceAt(x, z);
                if (s != GardenSurface.Grass && s != GardenSurface.Moss && s != GardenSurface.Clover && s != GardenSurface.Gravel) return false;
                if (MathF.Abs(x) < 11f && MathF.Abs(z) < 11f) return false; // camp stays clear
                if (x > GardenMap.ShedMin.X - 1f && x < GardenMap.ShedMax.X + 1f && z > GardenMap.ShedMin.Y - 1f && z < GardenMap.ShedMax.Y + 1f) return false;
                for (int k = 0; k < 4; k++)
                {
                    float a = k * MathHelper.PiOver2;
                    if (!f.IsWalkable(x + MathF.Cos(a) * clear, z + MathF.Sin(a) * clear)) return false;
                }
                return true;
            }

            // Grass clumps (most of the life of the lawn).
            for (int n = 0, placed = 0; n < 4000 && placed < 520; n++)
            {
                float x = MathHelper.Lerp(min.X + 2f, max.X - 2f, (float)rng.NextDouble());
                float z = MathHelper.Lerp(min.Y + 2f, max.Y - 2f, (float)rng.NextDouble());
                if (!Open(x, z, .8f)) continue;
                bool gravel = (GardenSurface)f.SurfaceAt(x, z) == GardenSurface.Gravel;
                if (gravel && rng.NextDouble() < .6f) continue;
                var root = On(x, z) - new Vector3(0f, .05f, 0f);
                int blades = 5 + rng.Next(4);
                float hgt = .55f + (float)rng.NextDouble() * .7f;
                for (int i = 0; i < blades; i++)
                    b.Leaf(root + new Vector3(((float)rng.NextDouble() - .5f) * .2f, 0f, ((float)rng.NextDouble() - .5f) * .2f),
                        i / (float)blades * MathHelper.TwoPi + (float)rng.NextDouble() * .7f, hgt * (.6f + (float)rng.NextDouble() * .6f), hgt * .16f,
                        GardenAtlas.Blade, Color.White, 1.15f + (float)rng.NextDouble() * .35f, .6f + (float)rng.NextDouble() * .7f, 2, .25f);
                placed++;
            }
            // Pebbles.
            for (int n = 0, placed = 0; n < 1500 && placed < 90; n++)
            {
                float x = MathHelper.Lerp(min.X + 2f, max.X - 2f, (float)rng.NextDouble());
                float z = MathHelper.Lerp(min.Y + 2f, max.Y - 2f, (float)rng.NextDouble());
                if (!Open(x, z, .5f)) continue;
                float r = .12f + (float)rng.NextDouble() * .3f;
                b.Ellipsoid(On(x, z) + new Vector3(0f, r * .25f, 0f), new Vector3(r * (1f + (float)rng.NextDouble() * .5f), r * .6f, r), 6, 4,
                    rng.Next(3) == 0 ? GardenAtlas.RockWarm : GardenAtlas.Rock, Color.White, rng, .18f, (float)rng.NextDouble() * 6f);
                placed++;
            }
            // Mushroom rings and flowers.
            foreach (var (cx, cz) in new[] { (-54f, -10f), (-20f, 70f), (60f, 60f), (44f, -66f), (-48f, -62f), (14f, -20f) })
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7f + (float)rng.NextDouble();
                    float x = cx + MathF.Cos(a) * (1f + i * .5f), z = cz + MathF.Sin(a) * (1f + i * .5f);
                    if (!Open(x, z, .3f)) continue;
                    float s = .35f + (float)rng.NextDouble() * .45f;
                    var p = On(x, z);
                    b.Prism(p - new Vector3(0f, .05f, 0f), p + new Vector3(0f, s * 1.3f, 0f), s * .32f, s * .27f, 7, GardenAtlas.MushStem, Color.White);
                    b.Ellipsoid(p + new Vector3(0f, s * 1.3f, 0f), new Vector3(s, s * .6f, s), 8, 4, GardenAtlas.MushCap, Color.White, null, 0f, 0f, .05f);
                }
            for (int n = 0, placed = 0; n < 1500 && placed < 60; n++)
            {
                float x = MathHelper.Lerp(min.X + 2f, max.X - 2f, (float)rng.NextDouble());
                float z = MathHelper.Lerp(min.Y + 2f, max.Y - 2f, (float)rng.NextDouble());
                if (!Open(x, z, .6f)) continue;
                var p = On(x, z);
                float h = .9f + (float)rng.NextDouble() * 1.1f;
                bool clover = rng.Next(3) == 0;
                b.Prism(p, p + new Vector3(.05f, h, -.05f), .045f, .035f, 4, GardenAtlas.Stem, Color.White);
                var head = p + new Vector3(.05f, h, -.05f);
                if (clover)
                    for (int k = 0; k < 3; k++) b.Leaf(head, k * 2.094f + n, .45f, .45f, GardenAtlas.Clover, Color.White, .15f, .35f, 3, .3f);
                else
                {
                    for (int k = 0; k < 7; k++) b.Leaf(head, k * MathHelper.TwoPi / 7f, .32f, .22f, GardenAtlas.Petal, Color.White, .3f, .3f, 2, .2f);
                    b.Ellipsoid(head + new Vector3(0f, .03f, 0f), new Vector3(.12f, .07f, .12f), 6, 3, GardenAtlas.FlowerCenter, Color.White);
                }
                placed++;
            }
            // Fallen leaves and a big hosta by the shed.
            foreach (var (x, z, yaw) in new[] { (-18f, -4f, .8f), (30f, 58f, 2.4f), (-60f, 30f, 4f), (50f, -20f, 1.1f), (-8f, 74f, 5.2f) })
                if (f.IsWalkable(x, z)) b.Leaf(On(x, z) + new Vector3(0f, .04f, 0f), yaw, 3.6f, 2.2f, rng.Next(2) == 0 ? GardenAtlas.Autumn : GardenAtlas.Leafy, Color.White, .05f, -.08f, 4, .2f);
            foreach (var (cx, cz) in new[] { (-46f, -28f), (28f, -70f), (-64f, 50f) })
            {
                var p = On(cx, cz);
                for (int i = 0; i < 7; i++) b.Leaf(p, i / 7f * MathHelper.TwoPi + .3f, 3.4f + (float)rng.NextDouble(), 1.5f, GardenAtlas.Leaf, Color.White, 1f, 1.5f, 5, .3f);
            }
            // Trees beyond the fence, and distant hills.
            for (int k = 0; k < 34; k++)
            {
                float a = k / 34f * MathHelper.TwoPi;
                var c = (min + max) / 2f;
                float rx = (max.X - min.X) / 2f + 14f + (float)rng.NextDouble() * 16f, rz = (max.Y - min.Y) / 2f + 14f + (float)rng.NextDouble() * 16f;
                var p = new Vector3(c.X + MathF.Cos(a) * rx, -1f, c.Y + MathF.Sin(a) * rz);
                float h = 14f + (float)rng.NextDouble() * 10f;
                b.Prism(p, p + new Vector3(0f, h * .7f, 0f), 1.2f, .9f, 6, GardenAtlas.Bark, Color.White, false);
                b.Ellipsoid(p + new Vector3(0f, h, 0f), new Vector3(7f + (float)rng.NextDouble() * 3f, 6f + (float)rng.NextDouble() * 3f, 6.5f), 7, 5, GardenAtlas.TreeCrown, Color.White, rng, .12f, (float)rng.NextDouble() * 6f);
            }
        }

        /// <summary>An unlit sky dome (gradient tile) with a few clouds.</summary>
        public static LowPolyBuilder Sky()
        {
            var b = new LowPolyBuilder();
            const float R = 600f;
            const int seg = 16, rings = 6;
            var c = new Vector3(5f, 0f, 2f);
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < seg; s++)
                {
                    float p0 = MathHelper.PiOver2 * i / rings, p1 = MathHelper.PiOver2 * (i + 1) / rings + (i == rings - 1 ? .3f : 0f);
                    float t0 = MathHelper.TwoPi * s / seg, t1 = MathHelper.TwoPi * (s + 1) / seg;
                    Vector3 P(float phi, float th) => c + new Vector3(MathF.Sin(phi) * MathF.Cos(th) * R, MathF.Cos(phi) * R * .5f - 40f, MathF.Sin(phi) * MathF.Sin(th) * R);
                    float v0 = i / (float)rings, v1 = (i + 1f) / rings;
                    b.Quad(P(p1, t0), P(p1, t1), P(p0, t1), P(p0, t0), new AtlasRect(GardenAtlas.Sky.U0 + (GardenAtlas.Sky.U1 - GardenAtlas.Sky.U0) * .5f, GardenAtlas.Sky.V0 + (GardenAtlas.Sky.V1 - GardenAtlas.Sky.V0) * v0,
                        GardenAtlas.Sky.U0 + (GardenAtlas.Sky.U1 - GardenAtlas.Sky.U0) * .5f, GardenAtlas.Sky.V0 + (GardenAtlas.Sky.V1 - GardenAtlas.Sky.V0) * v1), Color.White);
                }
            var rng = new Random(4);
            for (int k = 0; k < 9; k++)
            {
                float a = k / 9f * MathHelper.TwoPi + (float)rng.NextDouble() * .4f;
                var p = c + new Vector3(MathF.Cos(a) * 420f, 120f + (float)rng.NextDouble() * 80f, MathF.Sin(a) * 420f);
                float s = 1f + (float)rng.NextDouble() * .6f;
                b.Ellipsoid(p, new Vector3(60f * s, 18f * s, 26f), 7, 3, GardenAtlas.Cloud, Color.White, null, 0f, a, -.3f);
                b.Ellipsoid(p + new Vector3(30f * s, 10f * s, 4f), new Vector3(36f * s, 22f * s, 22f), 7, 3, GardenAtlas.Cloud, Color.White, null, 0f, a, -.3f);
            }
            return b;
        }

        private static uint Hash(int i, int j)
        {
            unchecked
            {
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }
    }
}
