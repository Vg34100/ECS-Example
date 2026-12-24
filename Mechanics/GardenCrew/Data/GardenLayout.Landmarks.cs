using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.Hazard3D.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// Round 4 landmarks (2026-12-24): the flower bed (stem rows, pollen, a glade behind a fallen stem), under the deck
    /// (a dark lattice crawlspace with DIAL PIECE V and a cracked panel back to the flower bed), the compost heap, the old
    /// tree (its roots bridge the ditch once golems break the knot: a shortcut from the flower bed to the hill), and the
    /// sprinkler + hose (golems hold the valve so carriers can take the nozzle through, the hose becomes a bridge to the
    /// pond island with DIAL PIECE VI).
    /// </summary>
    public static partial class GardenLayout
    {
        public static readonly Color StemColor = new Color(92, 150, 70);
        public static readonly Color LatticeColor = new Color(168, 136, 100);

        private static void BuildLandmarks(World world, GardenProgress p, Built b)
        {
            BuildFlowerBed(world, p, b);
            BuildUnderDeck(world, p, b);
            BuildCompost(world, p, b);
            BuildOldTree(world, p, b);
            BuildSprinklerAndHose(world, p, b);
            foreach (var t in GardenTreasures.All)
                if (t.Area == GardenArea.FlowerBed || t.Area == GardenArea.UnderDeck || t.Area == GardenArea.Compost || t.Area == GardenArea.OldTree)
                    Treasure(world, b, p, t);
        }

        // ------------------------------------------------------------------ flower bed

        /// <summary>Stem rows (blockers drawn as rows of tall flowers) and the glade they close.</summary>
        public static readonly (Vector2 Center, Vector2 Half)[] StemRows =
        {
            // The glade round the marble: north, south, west walls; the east side is the fallen stem.
            (new Vector2(-50f, 11f), new Vector2(5f, .5f)),
            (new Vector2(-50f, 21f), new Vector2(5f, .5f)),
            (new Vector2(-55f, 16f), new Vector2(.5f, 5.5f)),
            (new Vector2(-45f, 12.6f), new Vector2(.5f, 2.1f)),
            (new Vector2(-45f, 19.4f), new Vector2(.5f, 2.1f)),
            // Beds to weave between.
            (new Vector2(-62f, 2f), new Vector2(.5f, 4f)),
            (new Vector2(-62f, 16f), new Vector2(.5f, 5f)),
            (new Vector2(-40f, 4f), new Vector2(3f, .5f)),
            (new Vector2(-58f, -1f), new Vector2(3f, .5f)),
            (new Vector2(-40f, 18f), new Vector2(.5f, 3.5f)),
        };

        public static readonly (float X, float Z)[] FlowerBedPollen = { (-60f, 8f), (-64f, 10f), (-38.5f, 12f), (-48f, 1f), (-58f, 21f), (-66f, -1f) };

        private static void BuildFlowerBed(World world, GardenProgress p, Built b)
        {
            foreach (var (c, h) in StemRows) Wall(world, c, h, 5f, SceneryLook.Stem, StemColor);
            // The fallen stem across the glade's east gap.
            BreakWall(world, p, GardenFlag.FallenStemBroken, new Vector2(-45f, 16f), new Vector2(.7f, 1.4f), 14f);
            foreach (var (x, z) in FlowerBedPollen) AiryLoot(world, b, On(x, z), LootShape.Pollen, 2, 1f);
            Loot(world, b, On(-49f, 13f), LootShape.Berry, 4, 2f);
            Creature(world, p, CreatureKind.SnapBulb, new Vector3(-64f, 0f, 20f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-42f, 0f, 8f));
        }

        // ------------------------------------------------------------------ under the deck

        private static void BuildUnderDeck(World world, GardenProgress p, Built b)
        {
            var min = GardenMap.UnderDeckMin; var max = GardenMap.UnderDeckMax;
            float t = .4f;
            // Lattice skirt: north, west, the east side with a doorway (z -27..-23), the south side with a cracked panel.
            Wall(world, new Vector2((min.X + max.X) / 2f, min.Y + t), new Vector2((max.X - min.X) / 2f, t), 2.6f, SceneryLook.Lattice, LatticeColor);
            Wall(world, new Vector2(min.X + t, (min.Y + max.Y) / 2f), new Vector2(t, (max.Y - min.Y) / 2f), 2.6f, SceneryLook.Lattice, LatticeColor);
            Wall(world, new Vector2(max.X - t, (min.Y + -27f) / 2f), new Vector2(t, (-27f - min.Y) / 2f), 2.6f, SceneryLook.Lattice, LatticeColor);
            Wall(world, new Vector2(max.X - t, (-23f + max.Y) / 2f), new Vector2(t, (max.Y - -23f) / 2f), 2.6f, SceneryLook.Lattice, LatticeColor);
            Wall(world, new Vector2((min.X + -58f) / 2f, max.Y - t), new Vector2((-58f - min.X) / 2f, t), 2.6f, SceneryLook.Lattice, LatticeColor);
            Wall(world, new Vector2((-52f + max.X) / 2f, max.Y - t), new Vector2((max.X - -52f) / 2f, t), 2.6f, SceneryLook.Lattice, LatticeColor);
            BreakWall(world, p, GardenFlag.LatticeBroken, new Vector2(-55f, max.Y - t), new Vector2(3f, .6f), 18f);
            // Deck posts (blockers) give the dark a shape to steer round.
            foreach (var (x, z) in new[] { (-60f, -28f), (-52f, -28f), (-60f, -21f), (-52f, -21f) })
                Wall(world, new Vector2(x, z), new Vector2(.35f, .35f), 2.6f, SceneryLook.Post, LatticeColor);

            var dark = world.CreateEntity();
            world.AddComponent(dark, new DarkZoneComponent { Min = min + new Vector2(.9f, .9f), Max = max - new Vector2(.9f, .9f) });
            Lantern(world, p, GardenFlag.Lantern5, On(-46f, -25f));
            Lantern(world, p, GardenFlag.Lantern6, On(-56f, -24.5f));
            Lantern(world, p, GardenFlag.Lantern7, On(-63f, -26f));
            foreach (var (x, z) in new[] { (-48f, -31f), (-58f, -18.5f), (-65f, -19f) })
                AiryLoot(world, b, On(x, z), LootShape.Spore, 2, 1f);
            Loot(world, b, On(-50f, -19f), LootShape.Berry, 4, 2f);
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-54f, 0f, -31f));
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-63f, 0f, -21f));
        }

        // ------------------------------------------------------------------ compost heap

        private static void BuildCompost(World world, GardenProgress p, Built b)
        {
            foreach (var (x, z) in new[] { (-61f, -45f), (-50f, -55f), (-62f, -56f) })
                Loot(world, b, On(x, z), LootShape.Berry, 4, 2f);
            Loot(world, b, On(-52f, -44f), LootShape.Seed, 2, 1f);
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(-60f, 0f, -52f));
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(-51f, 0f, -47f));
        }

        // ------------------------------------------------------------------ old tree

        private static void BuildOldTree(World world, GardenProgress p, Built b)
        {
            Wall(world, GardenMap.TreeTrunk, new Vector2(2.6f, 2.6f), 10f, SceneryLook.Trunk, new Color(112, 84, 62));
            // The knot: golems break it, then the roots carry you over the ditch.
            BreakWall(world, p, GardenFlag.RootKnotBroken, GardenMap.RootKnot, new Vector2(2.4f, .8f), 16f);
            Entity knot = null;
            foreach (var e in world.Query<BreakWallComponent>())
                if (world.GetComponent<BreakWallComponent>(e).Flag == GardenFlag.RootKnotBroken) knot = e;
            if (knot != null)
                world.AddComponent(knot, new DeckOpenerComponent
                {
                    Deck = GardenMap.RootsDeck,
                    Flag = GardenFlag.RootKnotBroken,
                    Banner = "THE ROOTS",
                    Body = "A way over the ditch to the hill.",
                });
            foreach (var (x, z) in new[] { (-64f, 47f), (-57f, 54f) })
                Loot(world, b, On(x, z), LootShape.Seed, 2, 1f);
            Loot(world, b, On(-66f, 52f), LootShape.Acorn, 10, 4f);
        }

        // ------------------------------------------------------------------ sprinkler + hose

        private static void BuildSprinklerAndHose(World world, GardenProgress p, Built b)
        {
            var valve = world.CreateEntity();
            world.AddComponent(valve, new Transform3DComponent(On(GardenMap.SprinklerValve.X, GardenMap.SprinklerValve.Z)));
            world.AddComponent(valve, WorkSiteComponent.Create(WorkSiteType.Press, SquadAbility.Press, 1.5f, GardenRules.ValveWeight, maxWorkers: 12));
            world.AddComponent(valve, new ValveComponent());

            var spr = world.CreateEntity();
            world.AddComponent(spr, new Transform3DComponent(On(GardenMap.Sprinkler.X, GardenMap.Sprinkler.Y)));
            world.AddComponent(spr, new SprinklerComponent { Radius = GardenMap.SprinklerRadius, ValveId = valve.Id });
            world.AddComponent(spr, new TimedCycleComponent(GardenRules.SprinklerOn, GardenRules.SprinklerOff, .9f));
            world.AddComponent(spr, new GroundBlockerComponent(GardenMap.Sprinkler, new Vector2(.4f, .4f)));

            // The hose hook (a build site taking one nozzle) and the nozzle by the sprinkler.
            var hook = world.CreateEntity();
            world.AddComponent(hook, new Transform3DComponent(On(GardenMap.HoseHook.X, GardenMap.HoseHook.Z)));
            var work = WorkSiteComponent.Create(WorkSiteType.Build, SquadAbility.Carry, 1.6f, 1f);
            bool built = p.Has(GardenFlag.HoseBuilt);
            if (built) { work.Work = 1f; work.Done = true; }
            world.AddComponent(hook, work);
            world.AddComponent(hook, new SquadDestinationComponent(1.6f));
            world.AddComponent(hook, new DeckOpenerComponent { Deck = GardenMap.HoseDeck, Flag = GardenFlag.HoseBuilt, Banner = "THE HOSE", Body = "A bridge over the pond to the island." });
            if (!built)
            {
                var nozzle = world.CreateEntity();
                world.AddComponent(nozzle, new Transform3DComponent(On(GardenMap.HoseNozzle.X, GardenMap.HoseNozzle.Z, .3f)));
                world.AddComponent(nozzle, new CarryableComponent(weight: 4f, maxCarriers: 8, destinationId: hook.Id, radius: .7f, baseSpeed: 1.6f) { RestHeight = .3f, CarryHeight = .55f });
                world.AddComponent(nozzle, new LootComponent(0, LootShape.Nozzle));
            }
        }
    }

    /// <summary>The sprinkler's valve (a Press site): held down, the water stops.</summary>
    public struct ValveComponent { public float Turn; }
}
