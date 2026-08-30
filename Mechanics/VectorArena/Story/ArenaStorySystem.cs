using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    public struct ArenaStoryComponent
    {
        public bool Active, AwaitingBriefing, RouteChoice;
        public int Mission, Spawned, KillsAtStart;
        public float SpawnTimer, Remaining;
    }
    public struct ArenaStoryMenuComponent { }
    public struct ArenaStoryDialogueTextComponent { }
    public struct ArenaStoryObjectiveTextComponent { }
    public struct ArenaStoryRelayComponent { public float Integrity; public ArenaStoryRelayComponent(float integrity = 100f) { Integrity = integrity; } }

    /// <summary>VECTOR content layer over reusable campaign state: five short authored pilot missions.</summary>
    public class ArenaStorySystem
    {
        private static readonly string[] Names = { "SIGNAL WAKE", "DEBRIS RUN", "RELAY SIEGE", "THE FORK", "THE WATCHER" };
        private static readonly string[] Briefings =
        {
            "A dead relay is calling from inside the quiet grid. Clear the first responders and bring its signal online.",
            "The route collapses behind you. Keep moving through the debris corridor until the drive stabilizes.",
            "A relay core is exposed. Hold the field while hostile formations test its defenses.",
            "Two vectors open ahead: a dangerous assault lane or a longer rescue lane. Choose your approach.",
            "The source has found you. The Watcher is closing on the relay—break its lock and finish the run."
        };

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                if (!story.Active || story.AwaitingBriefing) continue;
                story.Remaining -= deltaTime;
                if (story.Mission == 2 && !UpdateRelay(world, deltaTime)) { EndStoryAsFailed(world); continue; }
                story.SpawnTimer -= deltaTime;
                if (story.SpawnTimer <= 0f && story.Mission < 4)
                {
                    SpawnForMission(world, story.Mission, story.Spawned++);
                    story.SpawnTimer = story.Mission == 1 ? .52f : .8f;
                }
                UpdateObjective(world, entity, story);
                if (MissionComplete(world, story))
                {
                    if (world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) { objective.Complete = true; world.AddComponent(entity, objective); }
                    CompleteMission(world, entity, ref story);
                }
                world.AddComponent(entity, story);
            }
            UpdateStoryText(world);
        }

        public static bool IsActive(World world) => world.Query<ArenaStoryComponent>().Any(e => world.GetComponent<ArenaStoryComponent>(e).Active);

        public static void BeginCurrentMission(World world, int routeChoice = 0)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.Active = true; story.AwaitingBriefing = false; story.Spawned = 0; story.SpawnTimer = .7f;
                if (story.Mission == 3) story.RouteChoice = routeChoice == 1;
                story.KillsAtStart = GetRun(world).Kills;
                story.Remaining = story.Mission == 1 ? 28f : story.Mission == 2 ? 34f : 999f;
                world.AddComponent(entity, CreateObjective(story));
                if (story.Mission == 2) SpawnRelay(world);
                if (story.Mission == 4) SpawnWatcher(world);
                foreach (var campaignEntity in world.Query<CampaignRunComponent>())
                {
                    var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                    campaign.Active = true; campaign.BriefingOpen = false; campaign.MissionIndex = story.Mission; campaign.RouteChoice = story.RouteChoice ? 1 : 0;
                    world.AddComponent(campaignEntity, campaign);
                }
                StartDialogue(world, story.Mission);
                world.AddComponent(entity, story);
            }
        }

        private static bool MissionComplete(World world, ArenaStoryComponent story)
        {
            var run = GetRun(world);
            if (story.Mission == 0) return run.Kills - story.KillsAtStart >= 8;
            if (story.Mission == 1 || story.Mission == 2) return story.Remaining <= 0f;
            if (story.Mission == 3) return run.Kills - story.KillsAtStart >= (story.RouteChoice ? 16 : 10);
            return story.Mission == 4 && !world.Query<ArenaBossComponent, StatsComponent>().Any(e => !world.GetComponent<StatsComponent>(e).IsDead);
        }

        private static CampaignObjectiveComponent CreateObjective(ArenaStoryComponent story) => story.Mission switch
        {
            0 => new CampaignObjectiveComponent(CampaignObjectiveType.Eliminate, 8),
            1 => new CampaignObjectiveComponent(CampaignObjectiveType.Survive, 28, 28f),
            2 => new CampaignObjectiveComponent(CampaignObjectiveType.Defend, 34, 34f),
            3 => new CampaignObjectiveComponent(CampaignObjectiveType.Eliminate, story.RouteChoice ? 16 : 10),
            _ => new CampaignObjectiveComponent(CampaignObjectiveType.Boss, 1)
        };

        private static void UpdateObjective(World world, Entity entity, ArenaStoryComponent story)
        {
            if (!world.TryGetComponent<CampaignObjectiveComponent>(entity, out var objective)) return;
            if (objective.Type == CampaignObjectiveType.Eliminate) objective.Current = GetRun(world).Kills - story.KillsAtStart;
            else if (objective.Type is CampaignObjectiveType.Survive or CampaignObjectiveType.Defend)
            { objective.Current = Math.Max(0, objective.Required - (int)MathF.Ceiling(story.Remaining)); objective.RemainingSeconds = Math.Max(0f, story.Remaining); }
            else if (objective.Type == CampaignObjectiveType.Boss) objective.Current = MissionComplete(world, story) ? 1 : 0;
            world.AddComponent(entity, objective);
        }

        private static void CompleteMission(World world, Entity entity, ref ArenaStoryComponent story)
        {
            ClearHostiles(world);
            foreach (var relay in world.Query<ArenaStoryRelayComponent>().ToList()) world.RemoveEntity(relay);
            story.Mission++;
            foreach (var campaignEntity in world.Query<CampaignRunComponent>())
            {
                var campaign = world.GetComponent<CampaignRunComponent>(campaignEntity);
                campaign.MissionIndex = story.Mission; campaign.BriefingOpen = true;
                if (story.Mission >= Names.Length) campaign.Active = false;
                world.AddComponent(campaignEntity, campaign);
            }
            if (story.Mission >= Names.Length)
            {
                story.Active = false; story.AwaitingBriefing = false;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true; meta.FrontEndScreen = 12; meta.MenuSelection = 0;
                    world.AddComponent(metaEntity, meta);
                }
                return;
            }
            story.AwaitingBriefing = true;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                meta.HomeOpen = true; meta.FrontEndScreen = 11; meta.MenuSelection = 0;
                world.AddComponent(metaEntity, meta);
            }
        }

        private static void SpawnForMission(World world, int mission, int ordinal)
        {
            int cap = mission == 0 ? 8 : mission == 1 ? 30 : mission == 2 ? 36 : 12;
            if (ordinal >= cap) return;
            ArenaEnemyRole role = mission switch
            {
                0 => ordinal % 3 == 0 ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Chaser,
                1 => ordinal % 4 == 0 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker,
                2 => ordinal % 5 == 0 ? ArenaEnemyRole.Turret : ordinal % 3 == 0 ? ArenaEnemyRole.Shielder : ArenaEnemyRole.Chaser,
                _ => storyRoute(world) ? ordinal % 3 == 0 ? ArenaEnemyRole.Warder : ArenaEnemyRole.Shielder : ordinal % 3 == 0 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Sprayer
            };
            ArenaRunSystem.SpawnEnemy(world, new Rectangle(0, 0, 960, 540), role, FindPlayerCenter(world));
        }

        private static void SpawnWatcher(World world)
        {
            // The fork remains meaningful through the finale: assault reaches a more exposed,
            // faster Watcher, while rescue stabilizes the relay at the cost of a tougher lock.
            bool rescueRoute = storyRoute(world);
            var boss = world.CreateEntity();
            world.AddComponent(boss, new PositionComponent(428, 36));
            world.AddComponent(boss, new VelocityComponent());
            world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, 104, 104), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(boss, new StatsComponent(rescueRoute ? 610f : 470f, 1f, 0f, 1f));
            world.AddComponent(boss, new EnemyComponent());
            world.AddComponent(boss, new FactionComponent(Faction.Enemy));
            world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
            world.AddComponent(boss, new DeathDespawnComponent(1f));
            world.AddComponent(boss, new ArenaBossComponent(ArenaBossKind.Eye));
            world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 58f));
            world.AddComponent(boss, new BossPhaseComponent(0, 1.4f));
            world.AddComponent(boss, new BossPresentationComponent(rescueRoute ? "THE WATCHER // RESCUE LOCK" : "THE WATCHER // ASSAULT LOCK"));
            world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(boss, new ArenaVisualComponent(new Vector2(104), new Color(220, 72, 92), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
            world.AddComponent(boss, new BossPhaseSequenceComponent(
                new[] { "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-recover" },
                rescueRoute ? new[] { .46f, .42f, .34f, .42f, 1.2f } : new[] { .24f, .46f, .18f, .46f, .82f }));
        }

        private static void SpawnRelay(World world)
        {
            var relay = world.CreateEntity();
            world.AddComponent(relay, new PositionComponent(468, 258));
            // Struct default construction bypasses the optional-parameter constructor;
            // initialise explicitly so Relay Siege begins at full integrity.
            world.AddComponent(relay, new ArenaStoryRelayComponent(100f));
            world.AddComponent(relay, new ArenaVisualComponent(new Vector2(24), new Color(117, 225, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(relay, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.7f));
        }

        private static bool UpdateRelay(World world, float deltaTime)
        {
            bool alive = true;
            foreach (var relayEntity in world.Query<ArenaStoryRelayComponent, PositionComponent>())
            {
                var relay = world.GetComponent<ArenaStoryRelayComponent>(relayEntity);
                Vector2 center = world.GetComponent<PositionComponent>(relayEntity).Value + new Vector2(12);
                int nearby = 0;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
                    if (!world.GetComponent<StatsComponent>(enemy).IsDead && Vector2.DistanceSquared(center, world.GetComponent<PositionComponent>(enemy).Value) < 94f * 94f) nearby++;
                relay.Integrity -= nearby * deltaTime * 3.2f;
                if (relay.Integrity <= 0f) alive = false;
                world.AddComponent(relayEntity, relay);
            }
            return alive;
        }

        private static void EndStoryAsFailed(World world)
        {
            foreach (var runEntity in world.Query<ArenaRunComponent>()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); run.IsGameOver = true; world.AddComponent(runEntity, run); }
        }

        private static void StartDialogue(World world, int mission)
        {
            string[] lines = mission switch
            {
                0 => new[] { "VECTOR, wake up. The relay is still alive.", "Clear the interference. I will hold the channel." },
                1 => new[] { "The corridor is collapsing—do not stop moving.", "Drive stability is rising. Keep the pressure off." },
                2 => new[] { "Relay core exposed. Protect it long enough to lock the signal.", "They know what the core can do. Hold the line." },
                3 => new[] { "Two routes. Assault is fast; rescue keeps the signal intact.", "Your vector decides what survives." },
                _ => storyRoute(world)
                    ? new[] { "The rescue vector held. The Watcher has a stronger lock—but the relay is with us.", "Break the lock before it reaches the restored signal." }
                    : new[] { "The assault vector exposed it. The Watcher is moving faster than the signal can track.", "Read the dash tell. Break its lock before it breaks ours." }
            };
            var dialogue = world.CreateEntity();
            world.AddComponent(dialogue, new CampaignDialogueSequenceComponent("NOVA // RELAY CONTROL", lines, new[] { 3.6f, 3.6f }));
        }

        private static void UpdateStoryText(World world)
        {
            string line = string.Empty, speaker = string.Empty;
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
            { var d = world.GetComponent<CampaignDialogueSequenceComponent>(entity); if (d.Active) { speaker = d.Speaker; line = d.Lines[d.LineIndex]; break; } }
            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryDialogueTextComponent>())
            { var text = world.GetComponent<UITextComponent>(textEntity); text.Text = string.IsNullOrEmpty(line) ? string.Empty : $"{speaker}\n{line}"; world.AddComponent(textEntity, text); }
            foreach (var textEntity in world.Query<UITextComponent, ArenaStoryObjectiveTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(textEntity);
                text.Text = string.Empty;
                foreach (var e in world.Query<ArenaStoryComponent>())
                {
                    var story = world.GetComponent<ArenaStoryComponent>(e);
                    if (!story.Active || story.AwaitingBriefing) continue;
                    text.Text = $"OBJECTIVE // {Names[story.Mission]}";
                    if (world.TryGetComponent<CampaignObjectiveComponent>(e, out var objective))
                    {
                        string progress = objective.Type switch
                        {
                            CampaignObjectiveType.Eliminate => $"{Math.Min(objective.Current, objective.Required)}/{objective.Required}",
                            CampaignObjectiveType.Survive => $"SURVIVE {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.Defend => $"HOLD {MathF.Ceiling(objective.RemainingSeconds):0}s",
                            CampaignObjectiveType.Boss => objective.Current > 0 ? "LOCK BROKEN" : "ENGAGE",
                            _ => string.Empty
                        };
                        if (!string.IsNullOrEmpty(progress)) text.Text += $"  //  {progress}";
                    }
                }
                foreach (var relay in world.Query<ArenaStoryRelayComponent>())
                    text.Text += $"  //  RELAY {world.GetComponent<ArenaStoryRelayComponent>(relay).Integrity:0}%";
                world.AddComponent(textEntity, text);
            }
        }

        private static void ClearHostiles(World world)
        { foreach (var entity in world.Query<ArenaEnemyComponent>().ToList()) if (!world.HasComponent<PlayerComponent>(entity)) world.RemoveEntity(entity); }
        private static ArenaRunComponent GetRun(World world) { foreach (var e in world.Query<ArenaRunComponent>()) return world.GetComponent<ArenaRunComponent>(e); return default; }
        private static Vector2 FindPlayerCenter(World world) { foreach (var e in world.Query<PlayerComponent, PositionComponent>()) return world.GetComponent<PositionComponent>(e).Value + new Vector2(14); return new Vector2(480, 270); }
        private static bool storyRoute(World world) { foreach (var e in world.Query<ArenaStoryComponent>()) return world.GetComponent<ArenaStoryComponent>(e).RouteChoice; return false; }
    }
}
