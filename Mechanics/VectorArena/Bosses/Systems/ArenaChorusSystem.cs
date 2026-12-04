using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// THE CHORUS pieces its BossPatternRecipe cannot express: the turning fragment ring, each fragment's errand
    /// (Watcher-style dash chain, release-and-chase, split on death), the blink + ghost cores, the shockwave rings, and
    /// the core's look while its shield (shared LinkedShieldSystem) is up. The recipe decides when (ArenaBossRecipes.Chorus).
    /// </summary>
    public class ArenaChorusSystem
    {
        public const float RingRadius = 150f, SplitRingRadius = 178f;
        public const float FragmentDashSpeed = 540f, FragmentDashSeconds = .4f, FirstTellSeconds = .45f, ChainTellSeconds = .26f;
        public const float ReturnSpeed = 380f, ChaseSpeed = 118f, SmallChaseSpeed = 152f, ReleaseTellSeconds = .6f;
        public const float ShockwaveSpeed = 230f, ShockwaveThickness = 18f, ShockwaveGap = .95f, ShockwaveSpacing = .55f;

        public void Update(World world, float deltaTime)
        {
            bool suspended = GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world);
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : Vector2.Zero;
            var cores = new Dictionary<int, (Entity entity, Vector2 center, ArenaChorusStateComponent state)>();
            foreach (var core in world.Query<ArenaChorusStateComponent, PositionComponent, StatsComponent>().ToList())
            {
                var state = world.GetComponent<ArenaChorusStateComponent>(core);
                var stats = world.GetComponent<StatsComponent>(core);
                if (!suspended) state.RingAngle += state.RingSpeed * deltaTime;
                world.AddComponent(core, state);
                if (stats.IsDead) continue;
                cores[core.Id] = (core, ArenaWorld.GetCenter(world, core, world.GetComponent<PositionComponent>(core).Value), state);
                UpdateCoreLook(world, core);
            }

            var remove = new List<Entity>();
            foreach (var fragmentEntity in world.Query<ArenaChorusFragmentComponent, PositionComponent>().ToList())
            {
                var fragment = world.GetComponent<ArenaChorusFragmentComponent>(fragmentEntity);
                if (!cores.TryGetValue(fragment.CoreId, out var core)) { remove.Add(fragmentEntity); continue; }
                if (world.TryGetComponent<StatsComponent>(fragmentEntity, out var fragmentStats) && fragmentStats.IsDead) continue;
                if (suspended) continue;
                var position = world.GetComponent<PositionComponent>(fragmentEntity);
                Vector2 half = HalfSize(world, fragmentEntity);
                Vector2 center = position.Value + half;
                Rectangle area = ArenaBossPatternActions.AreaOf(world, core.entity);
                switch (fragment.Mode)
                {
                    case ArenaChorusFragmentMode.Orbit:
                        center = SlotPoint(core.center, core.state, fragment);
                        break;
                    case ArenaChorusFragmentMode.Tell:
                        fragment.Timer -= deltaTime;
                        if (fragment.Timer <= 0f)
                        {
                            if (fragment.DashesLeft < 0) { fragment.Mode = ArenaChorusFragmentMode.Chase; fragment.Speed = ChaseSpeed; }
                            else { fragment.Mode = ArenaChorusFragmentMode.Dash; fragment.Timer = FragmentDashSeconds; }
                        }
                        break;
                    case ArenaChorusFragmentMode.Dash:
                    {
                        fragment.Timer -= deltaTime;
                        Vector2 next = center + fragment.Direction * FragmentDashSpeed * deltaTime;
                        bool inside = area.Contains(next);
                        if (inside) center = next;
                        if (fragment.Timer <= 0f || !inside)
                        {
                            fragment.DashesLeft--;
                            if (fragment.DashesLeft > 0) BeginTell(world, ref fragment, center, player, ChainTellSeconds);
                            else fragment.Mode = ArenaChorusFragmentMode.Return;
                        }
                        break;
                    }
                    case ArenaChorusFragmentMode.Return:
                    {
                        Vector2 slot = SlotPoint(core.center, core.state, fragment);
                        Vector2 toSlot = slot - center;
                        float step = ReturnSpeed * deltaTime;
                        if (toSlot.Length() <= step) { center = slot; fragment.Mode = ArenaChorusFragmentMode.Orbit; }
                        else center += Vector2.Normalize(toSlot) * step;
                        break;
                    }
                    case ArenaChorusFragmentMode.Chase:
                    {
                        Vector2 toPlayer = player - center;
                        if (toPlayer.LengthSquared() > 4f) center += Vector2.Normalize(toPlayer) * fragment.Speed * deltaTime;
                        center.X = MathHelper.Clamp(center.X, area.Left + half.X, area.Right - half.X);
                        center.Y = MathHelper.Clamp(center.Y, area.Top + half.Y, area.Bottom - half.Y);
                        break;
                    }
                }
                position.Value = center - half;
                world.AddComponent(fragmentEntity, position);
                world.AddComponent(fragmentEntity, fragment);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

        /// <summary>Where a ringed fragment sits now.</summary>
        public static Vector2 SlotPoint(Vector2 coreCenter, ArenaChorusStateComponent state, ArenaChorusFragmentComponent fragment)
        {
            float angle = state.RingAngle + fragment.Slot * MathF.Tau / Math.Max(1, fragment.Slots);
            return coreCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * state.RingRadius;
        }

        /// <summary>Phase entry (RING / SPLIT): a fresh ring of fragments around the core. They hold up its shield.</summary>
        public static void SpawnRing(World world, Entity core, int count, bool splits)
        {
            if (core == null || !world.TryGetComponent<ArenaChorusStateComponent>(core, out var state) || !world.TryGetComponent<PositionComponent>(core, out var position)) return;
            state.RingRadius = splits ? SplitRingRadius : RingRadius;
            state.RingSpeed = splits ? -.38f : .45f;
            world.AddComponent(core, state);
            Vector2 center = ArenaWorld.GetCenter(world, core, position.Value);
            for (int i = 0; i < count; i++)
            {
                var fragment = new ArenaChorusFragmentComponent(core.Id, i, count, splits);
                Vector2 at = SlotPoint(center, state, fragment);
                ArenaBossFactory.SpawnChorusFragment(world, core, at, i, count, splits ? 44f : 30f, FragmentHealth(state, splits), splits, splits ? ArenaGlyphType.Hexagon : ArenaGlyphType.Diamond);
            }
            Rename(world, core, splits ? ArenaBossRecipes.ChorusSplitPhase : ArenaBossRecipes.ChorusRingPhase);
        }

        public static float FragmentHealth(ArenaChorusStateComponent state, bool splits) => (splits ? 46f : 24f) * (state.Hard ? 1.35f : 1f);

        /// <summary>RING: the ringed fragment nearest the player breaks off for a chain of telegraphed dashes.</summary>
        public static void SendDashChain(World world, Entity core, int dashes)
        {
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : Vector2.Zero;
            var fragment = NearestOrbiting(world, core, player, out var entity, out Vector2 center);
            if (entity == null) return;
            fragment.DashesLeft = dashes;
            BeginTell(world, ref fragment, center, player, FirstTellSeconds);
            world.AddComponent(entity, fragment);
        }

        /// <summary>SPLIT: the ringed fragment nearest the player is let go and hunts the player (after a short tell).</summary>
        public static void ReleaseChaser(World world, Entity core)
        {
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : Vector2.Zero;
            var fragment = NearestOrbiting(world, core, player, out var entity, out Vector2 center);
            if (entity == null) return;
            fragment.DashesLeft = -1; // tell, then chase
            fragment.Mode = ArenaChorusFragmentMode.Tell;
            fragment.Timer = ReleaseTellSeconds;
            ArenaBossFactory.SpawnTelegraph(world, center, 34f, ReleaseTellSeconds);
            world.AddComponent(entity, fragment);
        }

        /// <summary>A SPLIT fragment was destroyed: two small chasers take its place (still holding up the shield).</summary>
        public static void SplitFragment(World world, ArenaChorusFragmentComponent parent, Vector2 center)
        {
            if (!parent.Splits) return;
            Entity core = EntityLookup.Find(world, parent.CoreId);
            if (core == null || (world.TryGetComponent<StatsComponent>(core, out var stats) && stats.IsDead)) return;
            bool hard = world.TryGetComponent<ArenaChorusStateComponent>(core, out var state) && state.Hard;
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = center + new Vector2(i == 0 ? -16f : 16f, 0f);
                var child = ArenaBossFactory.SpawnChorusFragment(world, core, at, -1, 0, 22f, hard ? 16f : 12f, false, ArenaGlyphType.Triangle);
                var fragment = world.GetComponent<ArenaChorusFragmentComponent>(child);
                fragment.Mode = ArenaChorusFragmentMode.Chase;
                fragment.Speed = SmallChaseSpeed;
                world.AddComponent(child, fragment);
            }
        }

        /// <summary>CHOIR: blink to the telegraphed spot and split into the core plus three ghost cores.</summary>
        public static void Blink(World world, Entity core)
        {
            if (core == null || !world.TryGetComponent<ArenaChorusStateComponent>(core, out var state)) return;
            Vector2 destination = state.PendingDestination;
            if (destination == Vector2.Zero) return;
            state.PendingDestination = Vector2.Zero;
            world.AddComponent(core, state);
            foreach (var ghost in ArenaBossFactory.SpawnBrainGhosts(world, core, destination, state.Hard ? 6 : 4, ArenaBossPatternActions.AreaOf(world, core)))
            {
                var visual = world.GetComponent<ArenaVisualComponent>(ghost);
                visual.FillColor = new Color(250, 214, 246);
                visual.OutlineColor = ArenaBossFactory.ChorusMagenta;
                world.AddComponent(ghost, visual);
            }
        }

        /// <summary>CHOIR: rings of force from the core, each with a gap (count 0 = 2, or 3 in Hard Mode).</summary>
        public static void EmitShockwaves(World world, Entity core, Vector2 center, int count)
        {
            bool hard = core != null && world.TryGetComponent<ArenaChorusStateComponent>(core, out var state) && state.Hard;
            if (count <= 0) count = hard ? 3 : 2;
            Rectangle area = ArenaBossPatternActions.AreaOf(world, core);
            float reach = Vector2.Distance(Vector2.Zero, new Vector2(area.Width, area.Height));
            float gap = (float)Random.Shared.NextDouble() * MathF.Tau;
            for (int i = 0; i < count; i++)
            {
                var ring = world.CreateEntity();
                world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                // Each ring's gap is turned a little from the last, so standing still in one gap is not enough.
                world.AddComponent(ring, new ShockwaveRingComponent(ShockwaveSpeed, reach, ShockwaveThickness, 1f, Faction.Player,
                    startRadius: 40f, delay: i * ShockwaveSpacing, gapAngle: gap + i * 1.1f, gapWidth: ShockwaveGap));
            }
        }

        private static ArenaChorusFragmentComponent NearestOrbiting(World world, Entity core, Vector2 player, out Entity entity, out Vector2 center)
        {
            entity = null; center = Vector2.Zero;
            ArenaChorusFragmentComponent best = default;
            float bestDistance = float.MaxValue;
            if (core == null) return best;
            foreach (var candidate in world.Query<ArenaChorusFragmentComponent, PositionComponent, StatsComponent>())
            {
                var fragment = world.GetComponent<ArenaChorusFragmentComponent>(candidate);
                if (fragment.CoreId != core.Id || fragment.Mode != ArenaChorusFragmentMode.Orbit || world.GetComponent<StatsComponent>(candidate).IsDead) continue;
                Vector2 c = ArenaWorld.GetCenter(world, candidate, world.GetComponent<PositionComponent>(candidate).Value);
                float d = Vector2.DistanceSquared(c, player);
                if (d < bestDistance) { bestDistance = d; best = fragment; entity = candidate; center = c; }
            }
            return best;
        }

        private static void BeginTell(World world, ref ArenaChorusFragmentComponent fragment, Vector2 center, Vector2 player, float seconds)
        {
            Vector2 direction = player - center;
            fragment.Direction = direction.LengthSquared() > .01f ? Vector2.Normalize(direction) : Vector2.UnitX;
            fragment.Mode = ArenaChorusFragmentMode.Tell;
            fragment.Timer = seconds;
            var warning = world.CreateEntity();
            world.AddComponent(warning, new PositionComponent(center.X, center.Y));
            world.AddComponent(warning, new ArenaDashTelegraphComponent(fragment.Direction, seconds));
        }

        /// <summary>Shielded core: dim and translucent. Exposed: bright white.</summary>
        private static void UpdateCoreLook(World world, Entity core)
        {
            if (!world.TryGetComponent<ArenaVisualComponent>(core, out var visual)) return;
            bool shielded = world.TryGetComponent<LinkedShieldComponent>(core, out var shield) && shield.Shielded;
            Color wanted = shielded ? new Color(246, 244, 255, 120) : new Color(246, 244, 255);
            if (visual.FillColor == wanted) return;
            visual.FillColor = wanted;
            world.AddComponent(core, visual);
        }

        private static void Rename(World world, Entity core, string phase)
        {
            if (!world.TryGetComponent<BossPresentationComponent>(core, out var presentation)) return;
            string root = presentation.Name;
            int cut = root.IndexOf(" //", StringComparison.Ordinal);
            if (cut >= 0) root = root.Substring(0, cut);
            presentation.Name = $"{root} // {phase}";
            world.AddComponent(core, presentation);
        }

        /// <summary>Used by the CHOIR entry action.</summary>
        public static void EnterChoir(World world, Entity core) => Rename(world, core, ArenaBossRecipes.ChorusChoirPhase);

        private static Vector2 HalfSize(World world, Entity entity) =>
            world.TryGetComponent<ECS_Base.Mechanics.Collision.Components.ColliderComponent>(entity, out var collider)
                ? new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f : new Vector2(12f);
    }
}
