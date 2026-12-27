
using ECS_Base.GameConfigs;
using System;
using System.IO;

// Headless tools (--simulate, --balance-export) exit before the window, the debug log or anything else starts.
if (ECS_Base.GameConfigs.HeadlessTools.TryRun(args, out int headlessExit)) return headlessExit;

// Write debug info to a file we can actually see
var debugPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.txt");
// Keep the last session's log (display trail of a glitchy session survives one relaunch).
try { if (File.Exists(debugPath)) File.Copy(debugPath, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug-previous.txt"), true); } catch (IOException) { }
File.WriteAllText(debugPath, $"Args count: {args.Length}\n");
for (int i = 0; i < args.Length; i++)
{
    File.AppendAllText(debugPath, $"Arg[{i}]: {args[i]}\n");
}

// Parse command line arguments to determine which configuration to use
var configName = GameConfigFactory.ParseConfigFromArgs(args);
ECS_Base.Mechanics.Core.DevMode.ApplyArgs(args);
ECS_Base.Mechanics.Release.Data.DemoMode.ApplyArgs(args, AppDomain.CurrentDomain.BaseDirectory); // --demo or demo.txt beside the exe
if (ECS_Base.Mechanics.Release.Data.DemoMode.Enabled) File.AppendAllText(debugPath, "Demo mode: on\n");
ECS_Base.Mechanics.Rendering.RenderResolution.ForceOff = System.Array.IndexOf(args, "--classic-render") >= 0;
ECS_Base.Game1.FullscreenStyle = ECS_Base.Mechanics.Rendering.WindowDisplay.StyleFromArgs(args, out int borderlessOverscan);
ECS_Base.Mechanics.Rendering.WindowDisplay.BorderlessOverscan = borderlessOverscan;
ECS_Base.Mechanics.Rendering.PostProcess.PixelUiLayer.Enabled = System.Array.IndexOf(args, "--hd-ui") < 0;
ECS_Base.Game1.NoVsync = System.Array.IndexOf(args, "--no-vsync") >= 0;
ECS_Base.Game1.ProbeFrames = System.Array.IndexOf(args, "--probe-frames") >= 0;
ECS_Base.Mechanics.Rendering.PostProcess.PostProcessStack.ForceCpuColor = System.Array.IndexOf(args, "--cpu-color") >= 0;
var config = GameConfigFactory.GetConfig(configName);
// A prototype that is its own game gets its own save folder (before autoplay copies the saves into its sandbox).
if (config is IGameIdentity identity) ECS_Base.Mechanics.SaveLoad.SaveLocation.UseAppFolder(identity.SaveFolder, identity.LegacySaveFiles);

File.AppendAllText(debugPath, $"Config name parsed: {configName}\n");
File.AppendAllText(debugPath, $"Config created: {config.Name}\n");

System.Console.WriteLine($"Starting with configuration: {config.Name}");

// --render-music <dir>: write the prototype's music to WAV files and exit (no window, no audio device).
int renderMusicArg = System.Array.IndexOf(args, "--render-music");
if (renderMusicArg >= 0)
{
    var showcase = ECS_Base.GameConfigs.MusicShowcases.For(config.Name) ?? config as ECS_Base.Mechanics.Audio.Music.IMusicShowcase;
    if (showcase == null)
    {
        System.Console.Error.WriteLine($"{config.Name} has no music to render.");
        return 1;
    }
    string outDir = renderMusicArg + 1 < args.Length ? args[renderMusicArg + 1] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "music-showcase");
    // --render-filter <text>: only the showcase files whose name contains <text> (e.g. "reactive").
    int filterArg = System.Array.IndexOf(args, "--render-filter");
    string filter = filterArg >= 0 && filterArg + 1 < args.Length ? args[filterArg + 1] : null;
    ECS_Base.Mechanics.Audio.Music.MusicShowcase.RenderAll(showcase, Path.GetFullPath(outDir), filter);
    (config as ECS_Base.Mechanics.Audio.Music.IAudioExtrasShowcase)?.RenderAudioExtras(Path.GetFullPath(outDir), filter);
    return 0;
}

// --export-map <dir>: draw the prototype's whole map to PNG files and exit (no window).
int exportMapArg = System.Array.IndexOf(args, "--export-map");
if (exportMapArg >= 0)
{
    if (config is not ECS_Base.Mechanics.MapExport.Data.IMapExportable exportable)
    {
        System.Console.Error.WriteLine($"{config.Name} has no map to export.");
        return 1;
    }
    string mapDir = exportMapArg + 1 < args.Length ? args[exportMapArg + 1] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "map-export");
    foreach (var file in exportable.ExportMap(Path.GetFullPath(mapDir))) System.Console.WriteLine($"[export-map] {file}");
    return 0;
}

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
return 0;
