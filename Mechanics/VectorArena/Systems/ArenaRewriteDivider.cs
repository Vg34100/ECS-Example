using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// REWRITE on the Divider (Story M10, approved revision): its split pieces can be rewritten whole and turned on the
    /// rest of it. A piece is a head (a segment with no leader) and every segment following it. Only split-off pieces of
    /// at most <see cref="ArenaRewriteTuning.DividerPieceMaxSegments"/> (half of it) can be: never the unbroken worm.
    /// A rewritten piece takes one ally slot (its head; the segments ride free), leaves the boss's health pool (the bar
    /// is the sum of the pieces still hostile, and when none is left the Divider is down) and gives no kill credit.
    /// </summary>
    public static class ArenaRewriteDivider
    {
        private static bool IsHostileSegment(World world, Entity e) =>
            world.HasComponent<ArenaWormSegmentComponent>(e) && world.HasComponent<HealthPoolMemberComponent>(e) &&
            world.TryGetComponent<ArenaEnemyComponent>(e, out var enemy) && !enemy.IsResolved &&
            world.TryGetComponent<StatsComponent>(e, out var stats) && !stats.IsDead && stats.Health > 0f;

        /// <summary>The head of <paramref name="segment"/>'s piece (follows leaders up; null if the chain is broken).</summary>
        public static Entity Head(World world, Entity segment)
        {
            var current = segment;
            for (int guard = 0; guard < 64 && current != null; guard++)
            {
                if (!world.TryGetComponent<FollowEntityComponent>(current, out var follow)) return current;
                var leader = EntityLookup.Find(world, follow.LeaderId);
                if (leader == null || !world.HasComponent<ArenaWormSegmentComponent>(leader)) return current;
                current = leader;
            }
            return current;
        }

        /// <summary>The living hostile segments of <paramref name="segment"/>'s piece, head first.</summary>
        public static List<Entity> Piece(World world, Entity segment)
        {
            var head = Head(world, segment);
            if (head == null) return new List<Entity>();
            var piece = new List<Entity> { head };
            var all = world.Query<ArenaWormSegmentComponent, FollowEntityComponent>().ToList();
            for (int i = 0; i < piece.Count && piece.Count < 64; i++)
                foreach (var follower in all)
                    if (!piece.Contains(follower) && world.GetComponent<FollowEntityComponent>(follower).LeaderId == piece[i].Id) piece.Add(follower);
            return piece.Where(e => IsHostileSegment(world, e)).ToList();
        }

        /// <summary>
        /// A hostile segment of a split-off piece no longer than <see cref="ArenaRewriteTuning.DividerPieceMaxSegments"/>
        /// (half the Divider). The unbroken Divider never: it has to be split first.
        /// </summary>
        public static bool CanRewrite(World world, Entity segment)
        {
            if (!IsHostileSegment(world, segment)) return false;
            int count = Piece(world, segment).Count;
            return count > 0 && count <= ArenaRewriteTuning.DividerPieceMaxSegments && HostilePieces(world) >= 2;
        }

        /// <summary>Hostile pieces in play (heads: hostile segments without a hostile segment leading them).</summary>
        public static int HostilePieces(World world)
        {
            int heads = 0;
            foreach (var e in world.Query<ArenaWormSegmentComponent>().ToList())
            {
                if (!IsHostileSegment(world, e)) continue;
                var leader = world.TryGetComponent<FollowEntityComponent>(e, out var follow) ? EntityLookup.Find(world, follow.LeaderId) : null;
                if (leader == null || !IsHostileSegment(world, leader)) heads++;
            }
            return heads;
        }

        /// <summary>The channel: the head's health rule plus a little per extra segment.</summary>
        public static float ChannelSeconds(World world, Entity segment)
        {
            var piece = Piece(world, segment);
            float fraction = piece.Count == 0 ? 1f : piece.Average(e => world.GetComponent<StatsComponent>(e).HealthPercentage);
            return ArenaRewriteTuning.ChannelSeconds(fraction) + ArenaRewriteTuning.DividerSecondsPerSegment * System.Math.Max(0, piece.Count - 1);
        }

        /// <summary>After a piece switched: the pool is summed again over what is left (the Divider's bar drops at once).</summary>
        internal static void OnPieceRewritten(World world, List<Entity> piece)
        {
            System.Console.WriteLine($"[rewrite] Divider piece rewritten ({piece.Count} segment(s), one slot)");
            HealthPoolSystem.Aggregate(world);
        }
    }
}
