using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Elites.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// vr2 wave extras on the spawn and kill side: which role really spawns (unlock pacing, SWARM), elites (random from
    /// wave 12, ELITE HUNT, the BOUNTY) and their traits, NEW CONTACT cards, and the rewards when they die. Called by
    /// ArenaRunSystem (Arcade wave spawns only) and ArenaDeathSystem.
    /// </summary>
    public static class ArenaWaveExtras
    {
        /// <summary>The role an Arcade wave spawn becomes: pacing first (a role that has not joined is swapped), then SWARM.</summary>
        public static ArenaEnemyRole PickRole(World world, ArenaEnemyRole rolled, double roll)
        {
            if (ArenaStorySystemShim.InStory(world) || ArenaSandboxTools.IsActive(world)) return rolled;
            if (ArenaRunEventSystem.IsActive(world, ArenaRunEventKind.Swarm))
                rolled = ArenaRunEvents.SwarmRoles[(int)(roll * 997) % ArenaRunEvents.SwarmRoles.Length];
            return ArenaPacingProgress.Pick(rolled);
        }

        /// <summary>Spawn interval scale this wave (SWARM is quicker).</summary>
        public static float SpawnIntervalScale(World world) => ArenaRunEventSystem.IsActive(world, ArenaRunEventKind.Swarm) ? ArenaRunEvents.SwarmInterval : 1f;

        /// <summary>A wave enemy just arrived: elites, the bounty, the NEW CONTACT card.</summary>
        public static void OnWaveSpawn(World world, Entity enemy, ArenaEnemyRole role)
        {
            if (enemy == null || !ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            IntroduceContact(world, role);
            if (!ArenaSectorSystem.SectorsOn(world))
            {
                if (world.HasComponent<ArenaEliteComponent>(enemy)) GiveTrait(world, enemy, run.Wave, EliteRandom(world).NextDouble());
                return;
            }
            bool canBeElite = role != ArenaEnemyRole.Sweeper && role != ArenaEnemyRole.Spikes;
            world.TryGetComponent<ArenaRunEventStateComponent>(runEntity, out var events);
            bool hasEvents = world.HasComponent<ArenaRunEventStateComponent>(runEntity);
            if (hasEvents && canBeElite && events.BountyPending)
            {
                events.BountyPending = false;
                world.AddComponent(runEntity, events);
                MakeBounty(world, enemy, run.Wave);
                return;
            }
            if (hasEvents && canBeElite && events.ForcedElites > 0)
            {
                events.ForcedElites--;
                world.AddComponent(runEntity, events);
                MakeElite(world, enemy, ArenaElites.Table.PickTrait(EliteRandom(world).NextDouble(), run.Wave), run.Wave);
                world.AddComponent(enemy, new ArenaEliteHuntComponent());
                return;
            }
            if (world.HasComponent<ArenaEliteComponent>(enemy)) { GiveTrait(world, enemy, run.Wave, EliteRandom(world).NextDouble()); return; } // VOLTAGE 6 elite
            if (canBeElite && ArenaElites.Table.TryRoll(EliteRandom(world), run.Wave, out var trait)) MakeElite(world, enemy, trait, run.Wave);
        }

        private static Random EliteRandom(World world) => ArenaRunEventSystem.EventRandom(world);

        private static void GiveTrait(World world, Entity enemy, int wave, double roll)
        {
            if (world.HasComponent<EliteTraitComponent>(enemy)) return;
            ApplyTrait(world, enemy, (ArenaEliteTrait)ArenaElites.Table.PickTrait(roll, wave).Id);
        }

        /// <summary>Makes <paramref name="enemy"/> an elite with <paramref name="trait"/> (double health, the ring, the trait).</summary>
        public static void MakeElite(World world, Entity enemy, ECS_Base.Mechanics.Elites.Data.EliteTraitDefinition trait, int wave)
        {
            if (!world.HasComponent<ArenaEliteComponent>(enemy)) ArenaVoltageRun.MakeElite(world, enemy);
            ApplyTrait(world, enemy, (ArenaEliteTrait)trait.Id);
        }

        internal static void ApplyTrait(World world, Entity enemy, ArenaEliteTrait trait)
        {
            world.AddComponent(enemy, new EliteTraitComponent((int)trait, 1f));
            switch (trait)
            {
                case ArenaEliteTrait.Swift:
                    if (world.TryGetComponent<ArenaEnemyComponent>(enemy, out var fast)) { fast.Speed *= ArenaElites.SwiftSpeed; world.AddComponent(enemy, fast); }
                    break;
                case ArenaEliteTrait.Armored:
                    if (world.TryGetComponent<StatsComponent>(enemy, out var armor)) { armor.Defense = ArenaElites.ArmoredDefense; world.AddComponent(enemy, armor); }
                    break;
                case ArenaEliteTrait.Regen:
                    world.AddComponent(enemy, new HealthRegenComponent(ArenaElites.RegenPerSecond, ArenaElites.RegenDelay));
                    break;
                case ArenaEliteTrait.Giant:
                    Grow(world, enemy, ArenaElites.GiantSize);
                    if (world.TryGetComponent<StatsComponent>(enemy, out var big)) { big.MaxHealth *= ArenaElites.GiantHealth; big.Health = big.MaxHealth; world.AddComponent(enemy, big); }
                    if (world.TryGetComponent<ArenaEnemyComponent>(enemy, out var slow)) { slow.Speed *= ArenaElites.GiantSpeed; world.AddComponent(enemy, slow); }
                    break;
            }
        }

        private static void Grow(World world, Entity enemy, float scale)
        {
            if (!world.TryGetComponent<ColliderComponent>(enemy, out var collider) || !world.TryGetComponent<PositionComponent>(enemy, out var position)) return;
            Vector2 oldSize = new(collider.Bounds.Width, collider.Bounds.Height);
            Vector2 newSize = oldSize * scale;
            collider.Bounds = new Rectangle(0, 0, (int)newSize.X, (int)newSize.Y);
            position.Value -= (newSize - oldSize) / 2f;
            world.AddComponent(enemy, collider);
            world.AddComponent(enemy, position);
            if (world.TryGetComponent<ArenaVisualComponent>(enemy, out var visual))
            {
                visual.BaseSize *= scale; visual.DisplaySize *= scale;
                world.AddComponent(enemy, visual);
            }
        }

        private static void MakeBounty(World world, Entity enemy, int wave)
        {
            MakeElite(world, enemy, ArenaElites.Table.PickTrait(EliteRandom(world).NextDouble(), wave), wave);
            if (world.TryGetComponent<StatsComponent>(enemy, out var stats))
            {
                stats.MaxHealth *= ArenaRunEvents.BountyHealth / ArenaVoltage.EliteHealthMultiplier;
                stats.Health = stats.MaxHealth;
                world.AddComponent(enemy, stats);
            }
            world.AddComponent(enemy, new ArenaBountyComponent());
        }

        /// <summary>The bounty's role (always one that has joined).</summary>
        public static ArenaEnemyRole BountyRole(World world) =>
            ArenaPacingProgress.Pick(ArenaRunEvents.BountyRoles[EliteRandom(world).Next(ArenaRunEvents.BountyRoles.Length)]);

        /// <summary>The next wave spawn is the bounty (ArenaRunSystem asks before it picks a role).</summary>
        public static bool BountyNext(World world)
        {
            foreach (var e in world.Query<ArenaRunComponent, ArenaRunEventStateComponent>())
                return world.GetComponent<ArenaRunEventStateComponent>(e).BountyPending;
            return false;
        }

        /// <summary>NEW CONTACT: the first time a role that joined through pacing shows up on a fresh save.</summary>
        private static void IntroduceContact(World world, ArenaEnemyRole role)
        {
            if (!ArenaPacingProgress.Enforced || ArenaPacing.InFreshPool(role) || ArenaPacingProgress.Data.WasIntroduced(role)) return;
            if (ArenaStorySystemShim.InStory(world) || ArenaSandboxTools.IsActive(world)) return;
            if (ArenaPacing.Ladder.Get(ArenaPacing.ContactId(role)) == null) return;
            ArenaPacingProgress.MarkIntroduced(role);
            ShowContact(world, role);
        }

        internal static void ShowContact(World world, ArenaEnemyRole role)
        {
            var (_, tip) = ECS_Base.Mechanics.VectorArena.Codex.VectorCodexContent.EnemyLines(role);
            ArenaAnnouncerSystem.Show(world, "NEW CONTACT", role.ToString().ToUpperInvariant(), tip, Readable(ArenaArchetypes.Enemy(role).Color), 3.2f);
        }

        /// <summary>A body color bright enough for banner text (the Sweeper's body is nearly black: its beam is what shows).</summary>
        internal static Color Readable(Color c)
        {
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            if (max >= 170) return c;
            return max < 60 ? new Color(236, 226, 255) : new Color((byte)Math.Min(255, c.R * 200 / max), (byte)Math.Min(255, c.G * 200 / max), (byte)Math.Min(255, c.B * 200 / max));
        }

        /// <summary>ArenaDeathSystem: a player kill. Elite / bounty / ELITE HUNT / OVERCHARGE rewards.</summary>
        public static void OnEnemyKilled(World world, Entity enemy, Vector2 center)
        {
            if (ArenaStorySystemShim.InStory(world)) return;
            bool elite = world.HasComponent<ArenaEliteComponent>(enemy);
            if (ArenaRunEventSystem.IsActive(world, ArenaRunEventKind.Overcharge) && !world.HasComponent<ArenaBossComponent>(enemy))
                AddScore(world, 100f * (ArenaRunEvents.OverchargeScore - 1f));
            if (elite)
            {
                AddScore(world, ArenaElites.KillScore);
                ArenaChallengeSystem.Report(world, ArenaChallenges.Counters.Elites);
            }
            if (world.HasComponent<ArenaEliteHuntComponent>(enemy)) Bump(world, s => s.EliteHuntKilled++);
            if (world.HasComponent<ArenaBountyComponent>(enemy))
            {
                var bounty = ArenaRunEvents.Get(ArenaRunEventKind.Bounty);
                Bump(world, s => s.BountyClaimed = true);
                AddScore(world, bounty.Reward);
                if (ArenaHealthDrops.IsOn(world)) ArenaHealthDrops.Spawn(world, center, "bounty");
                ArenaAnnouncerSystem.Show(world, "BOUNTY CLAIMED", $"+{bounty.Reward} SCORE", ArenaHealthDrops.IsOn(world) ? "It dropped a repair cell." : "Target destroyed.", bounty.Accent, 2f);
                VectorAudioService.PlayUpgrade();
            }
        }

        /// <summary>XP shards a kill drops (elites drop more).</summary>
        public static int Shards(World world, Entity enemy) => world.HasComponent<ArenaEliteComponent>(enemy) && !ArenaStorySystemShim.InStory(world) ? ArenaElites.KillShards : 1;

        private static void Bump(World world, Action<Box> edit)
        {
            foreach (var e in world.Query<ArenaRunComponent, ArenaRunEventStateComponent>().ToList())
            {
                var box = new Box { State = world.GetComponent<ArenaRunEventStateComponent>(e) };
                edit(box);
                world.AddComponent(e, box.State);
            }
        }
        private sealed class Box { public ArenaRunEventStateComponent State; public int EliteHuntKilled { get => State.EliteHuntKilled; set => State.EliteHuntKilled = value; } public bool BountyClaimed { get => State.BountyClaimed; set => State.BountyClaimed = value; } }

        /// <summary>Adds score to the run (events, bounty, elites).</summary>
        public static void AddScore(World world, float amount)
        {
            foreach (var e in world.Query<ArenaRunComponent>().ToList())
            {
                var extras = world.TryGetComponent<ArenaRunExtrasComponent>(e, out var x) ? x : new ArenaRunExtrasComponent();
                extras.BonusScore += amount;
                world.AddComponent(e, extras);
                return;
            }
        }

        public static float BonusScore(World world, Entity runEntity) => world.TryGetComponent<ArenaRunExtrasComponent>(runEntity, out var x) ? x.BonusScore : 0f;
    }

    /// <summary>An elite that belongs to this wave's ELITE HUNT.</summary>
    public struct ArenaEliteHuntComponent { }

    internal static class ArenaStorySystemShim
    {
        public static bool InStory(World world) => ECS_Base.Mechanics.VectorArena.Story.ArenaStorySystem.IsInStoryRun(world);
    }
}
