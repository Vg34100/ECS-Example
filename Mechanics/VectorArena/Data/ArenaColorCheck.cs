using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Rendering.Data;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// The colorblind check: VECTOR's gameplay colors through protanopia, deuteranopia and tritanopia simulations.
    /// Small round things (shots, pickups) can only be told apart by color, so those pairs must stay apart
    /// (<see cref="MinShotDeltaE"/>); enemies also have a glyph each, so only same-glyph enemy pairs are compared.
    /// </summary>
    public static class ArenaColorCheck
    {
        public static readonly Color EnemyShot = new Color(238, 72, 82), PlayerShot = new Color(240, 244, 238),
            XpPickup = new Color(104, 220, 238), Floor = new Color(34, 24, 42);

        /// <summary>Under this CIE76 difference two small dots read as the same color at speed.</summary>
        public const float MinShotDeltaE = 25f;
        /// <summary>Same-glyph enemies under this are reported as close (they still differ in size and behavior).</summary>
        public const float CloseEnemyDeltaE = 12f;

        public static readonly ColorVision[] Visions = { ColorVision.Normal, ColorVision.Protanopia, ColorVision.Deuteranopia, ColorVision.Tritanopia };

        /// <summary>Pairs told apart by color alone (a hostile dot must never look like a friendly one).</summary>
        public static IEnumerable<(string A, Color ColorA, string B, Color ColorB)> CriticalPairs()
        {
            yield return ("ENEMY SHOT", EnemyShot, "PLAYER SHOT", PlayerShot);
            yield return ("ENEMY SHOT", EnemyShot, "XP PICKUP", XpPickup);
            yield return ("ENEMY SHOT", EnemyShot, "REPAIR CAPSULE", ArenaHealthDropTuning.Color);
            yield return ("ENEMY SHOT", EnemyShot, "ALLY", ArenaRewriteTuning.AllyColor);
            yield return ("ENEMY SHOT", EnemyShot, "PRISM SHOT", Systems.ArenaPrism.ShotTint);
        }

        /// <summary>Enemy roles that share a glyph (only color and size tell them apart).</summary>
        public static IEnumerable<(ArenaEnemyRole A, ArenaEnemyRole B)> SameGlyphEnemies()
        {
            var roles = Enum.GetValues(typeof(ArenaEnemyRole)).Cast<ArenaEnemyRole>().ToArray();
            for (int i = 0; i < roles.Length; i++)
                for (int j = i + 1; j < roles.Length; j++)
                    if (ArenaArchetypes.Enemy(roles[i]).Glyph == ArenaArchetypes.Enemy(roles[j]).Glyph) yield return (roles[i], roles[j]);
        }

        public static float WorstDeltaE(Color a, Color b, out ColorVision worst)
        {
            float min = float.MaxValue;
            worst = ColorVision.Normal;
            foreach (var vision in Visions)
            {
                float d = ColorVisionSimulation.DeltaE(ColorVisionSimulation.Simulate(a, vision), ColorVisionSimulation.Simulate(b, vision));
                if (d < min) { min = d; worst = vision; }
            }
            return min;
        }

        /// <summary>A plain-text report (one line per pair, worst simulation).</summary>
        public static string Report()
        {
            var text = new StringBuilder();
            text.AppendLine("VECTOR colorblind check (Machado 2009, full severity; CIE76 dE, smallest over normal/protan/deutan/tritan)");
            text.AppendLine("Shots and pickups (color only):");
            foreach (var (a, ca, b, cb) in CriticalPairs())
            {
                float d = WorstDeltaE(ca, cb, out var vision);
                text.AppendLine($"  {a} vs {b}: {d:0.0} ({vision}){(d < MinShotDeltaE ? "  TOO CLOSE" : "")}");
            }
            text.AppendLine("Same-glyph enemies (color + size):");
            foreach (var (a, b) in SameGlyphEnemies())
            {
                float d = WorstDeltaE(ArenaArchetypes.Enemy(a).Color, ArenaArchetypes.Enemy(b).Color, out var vision);
                text.AppendLine($"  {a} vs {b}: {d:0.0} ({vision}){(d < CloseEnemyDeltaE ? "  close (sizes " + ArenaArchetypes.Enemy(a).Size.X + " vs " + ArenaArchetypes.Enemy(b).Size.X + ")" : "")}");
            }
            return text.ToString();
        }
    }
}
