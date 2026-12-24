using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Data
{
    /// <summary>Something a throw can be aimed at: an entity id and a body sphere (center + radius) in world space.</summary>
    public struct AimCandidate
    {
        public int Id;
        public Vector3 Center;
        public float Radius;
        public AimCandidate(int id, Vector3 center, float radius) { Id = id; Center = center; Radius = radius; }
    }

    /// <summary>
    /// Aim assist for throws. A target standing between the camera and the ground hides the ground point under the pointer,
    /// so a pure ground cursor lands behind close targets. <see cref="Pick"/> tests the pointer ray against target bodies
    /// first (nearest hit along the ray), then takes the target nearest the ground cursor within an assist radius.
    /// <see cref="NextLock"/> gives the lock-on cycle (best, next, ..., none). No game references.
    /// </summary>
    public static class ThrowAim
    {
        /// <summary>
        /// The id of the candidate to aim at, or -1. <paramref name="rayDirection"/> may be zero (no pointer: pad cursor), then
        /// only the assist radius round <paramref name="groundCursor"/> counts. <paramref name="bodyScale"/> grows the body
        /// spheres for the ray test (forgiving clicks).
        /// </summary>
        public static int Pick(IReadOnlyList<AimCandidate> candidates, Vector3 rayOrigin, Vector3 rayDirection, Vector3 groundCursor, float assistRadius, float bodyScale = 1.15f)
        {
            int best = -1;
            if (rayDirection.LengthSquared() > 1e-6f)
            {
                // Of the bodies the ray passes through, the one it passes closest to the middle of (relative to its
                // size): pointing at a seed beyond a wide plate picks the seed, not the plate it grazes.
                var dir = Vector3.Normalize(rayDirection);
                float bestScore = float.MaxValue;
                foreach (var c in candidates)
                {
                    float r = c.Radius * bodyScale;
                    float t = RaySphere(rayOrigin, dir, c.Center, r);
                    if (t < 0f) continue;
                    var oc = c.Center - rayOrigin;
                    float along = Vector3.Dot(oc, dir);
                    float perp = (oc - dir * along).Length();
                    float score = perp / MathF.Max(.05f, r);
                    if (score < bestScore) { bestScore = score; best = c.Id; }
                }
                if (best >= 0) return best;
            }
            float bestD = float.MaxValue;
            foreach (var c in candidates)
            {
                float d = DistanceXZ(c.Center, groundCursor) - c.Radius;
                if (d <= assistRadius && d < bestD) { bestD = d; best = c.Id; }
            }
            return best;
        }

        /// <summary>Distance along the ray to the sphere's surface (0 when the origin is inside), or -1 for a miss.</summary>
        public static float RaySphere(Vector3 origin, Vector3 dirNormalized, Vector3 center, float radius)
        {
            Vector3 oc = origin - center;
            float b = Vector3.Dot(oc, dirNormalized);
            float c = oc.LengthSquared() - radius * radius;
            if (c <= 0f) return 0f;
            float disc = b * b - c;
            if (disc < 0f || b > 0f) return -1f;
            return -b - MathF.Sqrt(disc);
        }

        /// <summary>
        /// Lock-on cycle: with nothing locked, the candidate with the best score (near the keeper, a little toward the cursor);
        /// with something locked, the next one in that order; after the last, -1 (lock off). Candidates farther than
        /// <paramref name="range"/> from <paramref name="from"/> are skipped.
        /// </summary>
        public static int NextLock(IReadOnlyList<AimCandidate> candidates, Vector3 from, Vector3 cursor, int current, float range)
        {
            var order = Order(candidates, from, cursor, range);
            if (order.Count == 0) return -1;
            int index = current < 0 ? -1 : order.IndexOf(current);
            if (current >= 0 && index < 0) return order[0]; // the old lock is gone: start again
            return index + 1 < order.Count ? order[index + 1] : -1;
        }

        /// <summary>Candidate ids in lock-on order (score = distance from the keeper + half the distance from the cursor).</summary>
        public static List<int> Order(IReadOnlyList<AimCandidate> candidates, Vector3 from, Vector3 cursor, float range) =>
            candidates.Where(c => DistanceXZ(c.Center, from) <= range)
                .OrderBy(c => DistanceXZ(c.Center, from) + DistanceXZ(c.Center, cursor) * .5f).ThenBy(c => c.Id)
                .Select(c => c.Id).ToList();

        private static float DistanceXZ(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }
    }
}
