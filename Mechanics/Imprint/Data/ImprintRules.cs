using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Imprint.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Imprint.Data
{
    /// <summary>Copying a trait from the nearest source in reach (one trait at a time) and spending it.</summary>
    public static class ImprintRules
    {
        /// <summary>Index of the nearest source within <paramref name="reach"/> whose trait differs from the carried one; -1 if none.</summary>
        public static int Nearest(IReadOnlyList<(Vector2 at, string trait)> sources, Vector2 from, float reach, string carried = null)
        {
            int best = -1;
            float bestD = reach * reach;
            for (int i = 0; i < sources.Count; i++)
            {
                if (string.IsNullOrEmpty(sources[i].trait) || sources[i].trait == carried) continue;
                float d = Vector2.DistanceSquared(sources[i].at, from);
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Takes a trait (replacing the carried one).</summary>
        public static void Take(ref ImprintCarrierComponent carrier, string trait, int uses = -1)
        {
            carrier.Trait = trait;
            carrier.UsesLeft = uses;
            carrier.Cooldown = 0f;
        }

        /// <summary>Spends one use (if off cooldown). The trait is dropped when its last use is spent.</summary>
        public static bool TryUse(ref ImprintCarrierComponent carrier, float cooldown)
        {
            if (!carrier.Has || carrier.Cooldown > 0f || carrier.UsesLeft == 0) return false;
            carrier.Cooldown = cooldown;
            if (carrier.UsesLeft > 0 && --carrier.UsesLeft == 0) carrier.Trait = null;
            return true;
        }

        public static void Tick(ref ImprintCarrierComponent carrier, float dt) => carrier.Cooldown = Math.Max(0f, carrier.Cooldown - dt);
    }
}
