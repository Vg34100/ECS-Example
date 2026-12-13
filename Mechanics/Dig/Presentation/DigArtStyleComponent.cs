using System;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>The art styles Dig can draw in. Order = F6 cycle order.</summary>
    public enum DigArtStyleKind
    {
        Classic = 0,
        Carved = 1,
        Strata = 2,
        Scanner = 3
    }

    /// <summary>Per-world art style choice (one entity holds it; no statics).</summary>
    public struct DigArtStyleComponent
    {
        public DigArtStyleKind Kind;

        public DigArtStyleComponent(DigArtStyleKind kind)
        {
            Kind = kind;
        }
    }

    /// <summary>Style registry and per-world helpers. The style objects are stateless, so sharing them is safe.</summary>
    public static class DigArtStyles
    {
        /// <summary>CARVED is the default look (the user's pick); F6 still cycles CLASSIC / STRATA / SCANNER.</summary>
        public const DigArtStyleKind Default = DigArtStyleKind.Carved;

        private static readonly IDigArtStyle[] All =
        {
            new ClassicDigArtStyle(),
            new CarvedDigArtStyle(),
            new StrataDigArtStyle(),
            new ScannerDigArtStyle()
        };

        public static int Count => All.Length;

        public static IDigArtStyle Get(DigArtStyleKind kind)
        {
            int index = (int)kind;
            return index >= 0 && index < All.Length ? All[index] : All[0];
        }

        public static DigArtStyleKind Next(DigArtStyleKind kind) => (DigArtStyleKind)(((int)kind + 1) % All.Length);

        /// <summary>Parses a style name ("carved", "CARVED", "neon" alias...). Unknown names return false.</summary>
        public static bool TryParse(string name, out DigArtStyleKind kind)
        {
            kind = Default;
            if (string.IsNullOrWhiteSpace(name))
                return false;

            switch (name.Trim().ToLowerInvariant())
            {
                case "classic": case "old": kind = DigArtStyleKind.Classic; return true;
                case "carved": case "carve": kind = DigArtStyleKind.Carved; return true;
                case "strata": case "earth": kind = DigArtStyleKind.Strata; return true;
                case "scanner": case "neon": case "line": case "vector": kind = DigArtStyleKind.Scanner; return true;
                default: return false;
            }
        }

        public static DigArtStyleKind GetKind(World world)
        {
            foreach (var entity in world.Query<DigArtStyleComponent>())
                return world.GetComponent<DigArtStyleComponent>(entity).Kind;
            return Default;
        }

        public static IDigArtStyle GetActive(World world) => Get(GetKind(world));

        public static void Set(World world, DigArtStyleKind kind)
        {
            foreach (var entity in world.Query<DigArtStyleComponent>())
            {
                world.AddComponent(entity, new DigArtStyleComponent(kind));
                return;
            }

            var holder = world.CreateEntity();
            world.AddComponent(holder, new DigArtStyleComponent(kind));
        }

        public static DigArtStyleKind Cycle(World world)
        {
            var next = Next(GetKind(world));
            Set(world, next);
            return next;
        }
    }
}
