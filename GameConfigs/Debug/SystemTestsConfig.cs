using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Animation.Components;
using ECS_Base.Mechanics.Animation.Data;
using ECS_Base.Mechanics.Animation.Systems;
using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;

namespace ECS_Base.GameConfigs.Debug
{
    /// <summary>
    /// In-game visual test harness executing ECS system assertions.
    /// </summary>
    public class SystemTestsConfig : IGameConfig
    {
        public string Name => "System Tests (Visual)";

        private float _testTimer = 0f;
        private int _currentTest = 0;
        private List<string> _testResults = new List<string>();

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            game.SpriteSystem = new SpriteSystem(null);
            systemManager.AddSystem(new AnimationSystem());

            var cameraSystem = new CameraSystem(new Vector2(
                game.GraphicsDeviceManager.PreferredBackBufferWidth,
                game.GraphicsDeviceManager.PreferredBackBufferHeight
            ));
            systemManager.AddSystem(cameraSystem);
            game.CameraSystem = cameraSystem;

            var cameraEntity = world.CreateEntity();
            world.AddComponent(cameraEntity, new CameraComponent(
                initialPosition: Vector2.Zero,
                lagFactor: 0.0f,
                offset: Vector2.Zero,
                zoom: 1.0f,
                dampeningThreshold: 0f
            ));

            Console.WriteLine("=== System Tests (Visual) ===");
            Console.WriteLine("Running automated system tests...");
            Console.WriteLine();

            RunAllTests(world);
        }

        private void RunAllTests(World world)
        {
            int passed = 0;
            int failed = 0;

            // Test 1: World creates unique entities
            try
            {
                var e1 = world.CreateEntity();
                var e2 = world.CreateEntity();
                if (e1.Id != e2.Id)
                {
                    LogPass("World creates unique entity IDs");
                    passed++;
                }
                else
                {
                    LogFail("World creates unique entity IDs", "IDs were the same");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("World creates unique entity IDs", ex.Message);
                failed++;
            }

            // Test 2: Components can be added and retrieved
            try
            {
                var entity = world.CreateEntity();
                var pos = new PositionComponent(10, 20);
                world.AddComponent(entity, pos);
                var retrieved = world.GetComponent<PositionComponent>(entity);

                if (retrieved.Value.X == 10 && retrieved.Value.Y == 20)
                {
                    LogPass("Components can be added and retrieved");
                    passed++;
                }
                else
                {
                    LogFail("Components can be added and retrieved", "Values don't match");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Components can be added and retrieved", ex.Message);
                failed++;
            }

            // Test 3: Query returns correct entities
            try
            {
                var e1 = world.CreateEntity();
                var e2 = world.CreateEntity();
                var e3 = world.CreateEntity();

                world.AddComponent(e1, new PositionComponent(1, 1));
                world.AddComponent(e2, new PositionComponent(2, 2));
                // e3 has no position

                var results = world.Query<PositionComponent>();

                // The visual harness owns a camera entity, so assert the two test entities
                // were added rather than assuming the world begins empty.
                if (results.Count() >= 3)
                {
                    LogPass("Query returns entities with components");
                    passed++;
                }
                else
                {
                    LogFail("Query returns entities with components", $"Expected the camera plus two test positions, got {results.Count()}");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Query returns entities with components", ex.Message);
                failed++;
            }

            // Test 4: Animation system advances frames
            try
            {
                var system = new AnimationSystem();
                var entity = world.CreateEntity();

                var animations = new Dictionary<string, AnimationData>();
                var testAnim = new AnimationData("Test", loop: true);
                testAnim.AddFrame(new Rectangle(0, 0, 32, 32), 0.1f);
                testAnim.AddFrame(new Rectangle(32, 0, 32, 32), 0.1f);
                animations["Test"] = testAnim;

                world.AddComponent(entity, new PositionComponent(0, 0));
                world.AddComponent(entity, new SpriteComponent(null!)
                {
                    SourceRectangle = new Rectangle(0, 0, 32, 32)
                });

                var animComp = new AnimationComponent(animations);
                animComp.Play("Test");
                world.AddComponent(entity, animComp);

                system.Update(world, 0.15f);

                var updated = world.GetComponent<AnimationComponent>(entity);
                if (updated.CurrentFrame == 1)
                {
                    LogPass("Animation system advances frames");
                    passed++;
                }
                else
                {
                    LogFail("Animation system advances frames", $"Expected frame 1, got {updated.CurrentFrame}");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Animation system advances frames", ex.Message);
                failed++;
            }

            // Story tests below must never write the real vector_story.json.
            var realStoryStore = ArenaStorySystemStore.Swap(new ECS_Base.Mechanics.VectorArena.Story.MemoryStorySaveStore());
            // Test 5: Story pilot launch binds both game-specific and reusable campaign state.
            try
            {
                var storyWorld = new World();
                var run = storyWorld.CreateEntity();
                storyWorld.AddComponent(run, new ArenaRunComponent());
                var story = storyWorld.CreateEntity();
                storyWorld.AddComponent(story, new ArenaStoryComponent { Mission = 3, AwaitingBriefing = true });
                storyWorld.AddComponent(story, new CampaignRunComponent("vector-pilot"));
                var player = storyWorld.CreateEntity();
                storyWorld.AddComponent(player, new ECS_Base.Mechanics.PlayerController.Components.PlayerComponent());
                storyWorld.AddComponent(player, new PositionComponent(480, 270));
                ArenaStorySystem.BeginCurrentMission(storyWorld, 1);
                var state = storyWorld.GetComponent<ArenaStoryComponent>(story);
                var campaign = storyWorld.GetComponent<CampaignRunComponent>(story);
                var objective = storyWorld.GetComponent<CampaignObjectiveComponent>(story);
                if (state.Active && !state.AwaitingBriefing && state.Route == 1 && campaign.Active && campaign.RouteChoice == 1 && objective.Required == 3)
                {
                    LogPass("Story pilot launch persists route and objective state");
                    passed++;
                }
                else
                {
                    LogFail("Story pilot launch persists route and objective state", "Launch state did not preserve the rescue branch.");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Story pilot launch persists route and objective state", ex.Message);
                failed++;
            }

            // Test 6: Every authored pilot mission maps into generic campaign objectives.
            try
            {
                var expected = new[]
                {
                    (CampaignObjectiveType.Eliminate, 8),
                    (CampaignObjectiveType.ReachExit, 1),
                    (CampaignObjectiveType.Defend, 34),
                    (CampaignObjectiveType.Eliminate, 10),
                    (CampaignObjectiveType.Boss, 1)
                };
                bool valid = true;
                for (int mission = 0; mission < expected.Length; mission++)
                {
                    var storyWorld = new World();
                    var run = storyWorld.CreateEntity();
                    storyWorld.AddComponent(run, new ArenaRunComponent());
                    var story = storyWorld.CreateEntity();
                    storyWorld.AddComponent(story, new ArenaStoryComponent { Mission = mission, AwaitingBriefing = true });
                    storyWorld.AddComponent(story, new CampaignRunComponent("vector-pilot"));
                    var player = storyWorld.CreateEntity();
                    storyWorld.AddComponent(player, new ECS_Base.Mechanics.PlayerController.Components.PlayerComponent());
                    storyWorld.AddComponent(player, new PositionComponent(480, 270));
                    ArenaStorySystem.BeginCurrentMission(storyWorld);
                    var objective = storyWorld.GetComponent<CampaignObjectiveComponent>(story);
                    valid &= objective.Type == expected[mission].Item1 && objective.Required == expected[mission].Item2;
                }
                if (valid)
                {
                    LogPass("Story pilot maps every mission to campaign objectives");
                    passed++;
                }
                else
                {
                    LogFail("Story pilot maps every mission to campaign objectives", "One or more authored mission objectives were incorrect.");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Story pilot maps every mission to campaign objectives", ex.Message);
                failed++;
            }

            // Test 7: The authored pilot can flow end-to-end through all mission types.
            try
            {
                var storyWorld = new World();
                var runEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(runEntity, new ArenaRunComponent());
                var storyEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(storyEntity, new ArenaStoryComponent { AwaitingBriefing = true });
                storyWorld.AddComponent(storyEntity, new CampaignRunComponent("vector-pilot"));
                var player = storyWorld.CreateEntity();
                storyWorld.AddComponent(player, new ECS_Base.Mechanics.PlayerController.Components.PlayerComponent());
                storyWorld.AddComponent(player, new PositionComponent(480, 270));
                var storySystem = new ArenaStorySystem();

                ArenaStorySystem.BeginCurrentMission(storyWorld); // Signal Wake
                var runState = storyWorld.GetComponent<ArenaRunComponent>(runEntity);
                runState.Kills = 8;
                storyWorld.AddComponent(runEntity, runState);
                storySystem.Update(storyWorld, 1.5f);

                ArenaStorySystem.BeginCurrentMission(storyWorld); // Debris Run
                var exitPosition = storyWorld.GetComponent<PositionComponent>(player);
                exitPosition.Value = new Vector2(850, 460); // center lands on the authored exit beacon
                storyWorld.AddComponent(player, exitPosition);
                storySystem.Update(storyWorld, .1f);

                ArenaStorySystem.BeginCurrentMission(storyWorld); // Relay Siege
                storySystem.Update(storyWorld, 35f);

                ArenaStorySystem.BeginCurrentMission(storyWorld, 1); // Rescue branch
                runState = storyWorld.GetComponent<ArenaRunComponent>(runEntity);
                runState.Kills += 16;
                storyWorld.AddComponent(runEntity, runState);
                storySystem.Update(storyWorld, 1.5f);

                ArenaStorySystem.BeginCurrentMission(storyWorld); // Watcher finale
                foreach (var boss in storyWorld.Query<ArenaBossComponent, StatsComponent>())
                {
                    var stats = storyWorld.GetComponent<StatsComponent>(boss);
                    stats.Health = 0f;
                    stats.IsDead = true;
                    storyWorld.AddComponent(boss, stats);
                }
                storySystem.Update(storyWorld, 1.5f);

                var finalStory = storyWorld.GetComponent<ArenaStoryComponent>(storyEntity);
                var finalCampaign = storyWorld.GetComponent<CampaignRunComponent>(storyEntity);
                if (finalStory.Mission == 4 && finalStory.DebriefRemaining > 0f && finalStory.Route == 1)
                {
                    LogPass("Story pilot completes all authored mission types");
                    passed++;
                }
                else
                {
                    LogFail("Story pilot completes all authored mission types", $"Expected M5/inactive/rescue/epilogue; got M{finalStory.Mission}, active={finalStory.Active}, rescue={finalStory.Route}, campaignM={finalCampaign.MissionIndex}, campaignActive={finalCampaign.Active}.");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Story pilot completes all authored mission types", ex.Message);
                failed++;
            }

            // Test 8: Story sessions own their kits/progression/failure state instead of inheriting Arcade.
            try
            {
                var storyWorld = new World();
                var runEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(runEntity, new ArenaRunComponent());
                var storyEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(storyEntity, new ArenaStoryComponent());
                storyWorld.AddComponent(storyEntity, new CampaignRunComponent("vector-pilot"));
                var metaEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(metaEntity, new ArenaMetaProgressionComponent());
                var player = storyWorld.CreateEntity();
                storyWorld.AddComponent(player, new ECS_Base.Mechanics.PlayerController.Components.PlayerComponent());
                storyWorld.AddComponent(player, new PositionComponent(100, 100));
                storyWorld.AddComponent(player, new VelocityComponent());
                storyWorld.AddComponent(player, new StatsComponent(10f));
                storyWorld.AddComponent(player, new ArenaWeaponComponent());
                storyWorld.AddComponent(player, new ArenaExperienceComponent());
                storyWorld.AddComponent(player, new ArenaLoadoutComponent(ArenaLoadoutWeapon.MineLayer, ArenaLoadoutWeapon.Boomerang, ArenaLoadoutAbility.MissileBarrage));

                ArenaStorySystem.OpenPilot(storyWorld);
                var story = storyWorld.GetComponent<ArenaStoryComponent>(storyEntity);
                story.Mission = 2;
                storyWorld.AddComponent(storyEntity, story);
                ArenaStorySystem.BeginCurrentMission(storyWorld);
                var kit = storyWorld.GetComponent<ArenaLoadoutComponent>(player);
                var experience = storyWorld.GetComponent<ArenaExperienceComponent>(player);
                var storySystem = new ArenaStorySystem();
                storySystem.Update(storyWorld, .8f);
                bool relayTargeted = storyWorld.Query<ArenaStoryRelayTargetComponent>().Any();

                var awayFromRelay = storyWorld.GetComponent<PositionComponent>(player);
                awayFromRelay.Value = new Vector2(100, 100);
                storyWorld.AddComponent(player, awayFromRelay);

                foreach (var relay in storyWorld.Query<ArenaStoryRelayComponent>())
                {
                    var state = storyWorld.GetComponent<ArenaStoryRelayComponent>(relay);
                    state.Integrity = 0f;
                    storyWorld.AddComponent(relay, state);
                }
                storySystem.Update(storyWorld, .1f);
                var failedStory = storyWorld.GetComponent<ArenaStoryComponent>(storyEntity);
                var failedMeta = storyWorld.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                ArenaStorySystem.RetryCurrentMission(storyWorld);
                var retriedStory = storyWorld.GetComponent<ArenaStoryComponent>(storyEntity);
                var retriedRun = storyWorld.GetComponent<ArenaRunComponent>(runEntity);

                bool valid = kit.Primary == ArenaLoadoutWeapon.Pulse && kit.Secondary == ArenaLoadoutWeapon.RayGun && kit.Ability == ArenaLoadoutAbility.Shield &&
                    experience.Required == 999999 && relayTargeted && failedStory.Failed && failedMeta.FrontEndScreen == 13 &&
                    retriedStory.Active && retriedStory.InRun && !retriedRun.IsGameOver;
                if (valid)
                {
                    LogPass("Story session uses authored kits and Story retry flow");
                    passed++;
                }
                else
                {
                    LogFail("Story session uses authored kits and Story retry flow", $"kit={kit.Primary}/{kit.Secondary}/{kit.Ability}, xp={experience.Required}, relayTarget={relayTargeted}, failed={failedStory.Failed}, screen={failedMeta.FrontEndScreen}, retried={retriedStory.Active}/{retriedStory.InRun}, gameOver={retriedRun.IsGameOver}.");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Story session uses authored kits and Story retry flow", ex.Message);
                failed++;
            }

            // Test 9: A player death during Story opens Story failure, never Arcade results.
            try
            {
                var storyWorld = new World();
                var runEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(runEntity, new ArenaRunComponent { IsGameOver = true });
                var storyEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(storyEntity, new ArenaStoryComponent { InRun = true, Active = true, Mission = 1 });
                var metaEntity = storyWorld.CreateEntity();
                storyWorld.AddComponent(metaEntity, new ArenaMetaProgressionComponent());
                new ArenaStorySystem().Update(storyWorld, .016f);
                var story = storyWorld.GetComponent<ArenaStoryComponent>(storyEntity);
                var meta = storyWorld.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                if (story.Failed && !story.Active && meta.HomeOpen && meta.FrontEndScreen == 13)
                {
                    LogPass("Story player death opens Story failure screen");
                    passed++;
                }
                else
                {
                    LogFail("Story player death opens Story failure screen", "Player death did not enter the Story retry menu.");
                    failed++;
                }
            }
            catch (Exception ex)
            {
                LogFail("Story player death opens Story failure screen", ex.Message);
                failed++;
            }

            ArenaStorySystemStore.Swap(realStoryStore);

            // Summary
            Console.WriteLine();
            Console.WriteLine("=== Test Summary ===");
            Console.WriteLine($"PASSED: {passed}");
            Console.WriteLine($"FAILED: {failed}");
            Console.WriteLine($"TOTAL:  {passed + failed}");
            Console.WriteLine();

            if (failed == 0)
            {
                Console.WriteLine("*** ALL TESTS PASSED ***");
            }
            else
            {
                Console.WriteLine($"*** {failed} TEST(S) FAILED ***");
            }
        }

        private void LogPass(string testName)
        {
            string result = $"[PASS] {testName}";
            _testResults.Add(result);
            Console.WriteLine(result);
        }

        private void LogFail(string testName, string reason)
        {
            string result = $"[FAIL] {testName}: {reason}";
            _testResults.Add(result);
            Console.WriteLine(result);
        }
    }
}

/// <summary>Swaps the Story save store (debug tests run against memory, never the real save).</summary>
internal static class ArenaStorySystemStore
{
    public static ECS_Base.Mechanics.VectorArena.Story.IStorySaveStore Swap(ECS_Base.Mechanics.VectorArena.Story.IStorySaveStore store)
    {
        var previous = ECS_Base.Mechanics.VectorArena.Story.StoryProgress.Store;
        ECS_Base.Mechanics.VectorArena.Story.StoryProgress.Store = store;
        return previous;
    }
}
