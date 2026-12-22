using System;
using ECS_Base.GameConfigs.Prototypes;
using ECS_Base.GameConfigs.Showcases;
using ECS_Base.GameConfigs.Debug;
using ECS_Base.GameConfigs.Archive;

namespace ECS_Base.GameConfigs
{
    /// <summary>
    /// Factory for creating game configurations based on command line arguments
    /// </summary>
    public static class GameConfigFactory
    {
        /// <summary>
        /// Get a game configuration based on the config name
        /// </summary>
        /// <param name="configName">Name of the configuration</param>
        /// <returns>The game configuration instance</returns>
        public static IGameConfig GetConfig(string configName)
        {
            return configName?.ToLower() switch
            {
                // Active Game Prototypes
                "vector" => new VectorArenaConfig(),
                "pikmin" => new GardenCrewConfig(),
                "pikmin3d" => new GardenCrewConfig(),
                "garden" => new GardenCrewConfig(),
                "garden-crew" => new GardenCrewConfig(),
                "dig" => new DigDemoConfig(),
                "dig-dive" => new DigDemoConfig(ECS_Base.Mechanics.Dig.Data.DigMode.Dive),
                "dig-contract" => new DigDemoConfig(ECS_Base.Mechanics.Dig.Data.DigMode.Contract),
                "platform" => new PlatformerPrototypeConfig(),
                "topdown" => new ThornvaleConfig(),
                "thornvale" => new ThornvaleConfig(),
                "hike" => new HikeConfig(),
                "short-hike" => new HikeConfig(),

                // Tech Showcases
                "showcase-ldtk" => new LDtkPlatformerConfig(),
                "ldtk" => new LDtkPlatformerConfig(),
                "platformer" => new LDtkPlatformerConfig(),

                "showcase-swept" => new SweptCollisionConfig(),
                "swept" => new SweptCollisionConfig(),

                "showcase-3d" => new Programmatic3DConfig(),
                "3d-prog" => new Programmatic3DConfig(),

                // Subsystem Debug Demos
                "debug-blank" => new BlankScreenConfig(),
                "blank" => new BlankScreenConfig(),

                "debug-simple" => new SimplePhysicsConfig(),
                "simple" => new SimplePhysicsConfig(),

                "debug-animation" => new AnimationDemoConfig(),
                "animation" => new AnimationDemoConfig(),

                "debug-audio" => new AudioDemoConfig(),
                "audio" => new AudioDemoConfig(),

                "debug-sprite" => new SpriteRenderingConfig(),
                "sprite" => new SpriteRenderingConfig(),

                "debug-tests" => new SystemTestsConfig(),
                "tests" => new SystemTestsConfig(),

                // Legacy & Archived Demos
                "legacy-topdown" => new LegacyTopDownDemo(),
                "topdown-old" => new LegacyTopDownDemo(),
                "legacy-topdown-shooter" => new LegacyTopDownShooterConfig(),

                "legacy-platformer-prog" => new LegacyPlatformerProgConfig(),
                "platformer-prog" => new LegacyPlatformerProgConfig(),

                null => new VectorArenaConfig(), // Default to Vector prototype
                _ => new VectorArenaConfig() // Default to Vector prototype for unknown arguments
            };
        }

        /// <summary>
        /// Parse command line arguments to get the config name
        /// </summary>
        /// <param name="args">Command line arguments</param>
        /// <returns>The configuration name, or null for default</returns>
        public static string ParseConfigFromArgs(string[] args)
        {
            if (args.Length > 0)
            {
                return args[0].StartsWith("--") ? null : args[0];
            }
            return null;
        }
    }
}
