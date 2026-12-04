
using ECS_Base.GameConfigs;
using System;
using System.IO;

// Write debug info to a file we can actually see
var debugPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.txt");
File.WriteAllText(debugPath, $"Args count: {args.Length}\n");
for (int i = 0; i < args.Length; i++)
{
    File.AppendAllText(debugPath, $"Arg[{i}]: {args[i]}\n");
}

// Parse command line arguments to determine which configuration to use
var configName = GameConfigFactory.ParseConfigFromArgs(args);
ECS_Base.Mechanics.Core.DevMode.ApplyArgs(args);
ECS_Base.Mechanics.Rendering.RenderResolution.ForceOff = System.Array.IndexOf(args, "--classic-render") >= 0;
var config = GameConfigFactory.GetConfig(configName);
// A prototype that is its own game gets its own save folder (before autoplay copies the saves into its sandbox).
if (config is IGameIdentity identity) ECS_Base.Mechanics.SaveLoad.SaveLocation.UseAppFolder(identity.SaveFolder, identity.LegacySaveFiles);

File.AppendAllText(debugPath, $"Config name parsed: {configName}\n");
File.AppendAllText(debugPath, $"Config created: {config.Name}\n");

System.Console.WriteLine($"Starting with configuration: {config.Name}");

var playtestOptions = ECS_Base.Mechanics.Playtest.PlaytestOptions.Parse(args);
ECS_Base.Mechanics.Playtest.PlaytestSession playtest = null;
if (playtestOptions.Autoplay)
{
    ECS_Base.Mechanics.Playtest.PlaytestSession.PrepareProcess(playtestOptions);
    var bot = (config as ECS_Base.Mechanics.Playtest.IPlaytestable)?.CreatePlaytestBot(playtestOptions.Bot, playtestOptions.Scenario);
    if (bot == null) System.Console.WriteLine($"[autoplay] {config.Name} has no bot; input stays idle.");
    playtest = new ECS_Base.Mechanics.Playtest.PlaytestSession(playtestOptions, bot);
    System.Console.WriteLine($"[autoplay] output: {playtestOptions.OutputDirectory}");
}

try
{
    using var game = new ECS_Base.Game1(config, playtest);
    File.AppendAllText(debugPath, "Game instance created successfully\n");
    game.Run();
    File.AppendAllText(debugPath, "Game.Run() finished normally\n");
}
catch (Exception ex)
{
    File.AppendAllText(debugPath, $"CRASH EXCEPTION: {ex}\n");
    System.Console.Error.WriteLine($"FATAL CRASH: {ex}");
    throw;
}
