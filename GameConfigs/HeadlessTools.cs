namespace ECS_Base.GameConfigs
{
    /// <summary>
    /// Command-line tools that run without a window, before anything else starts (no debug.txt, so many can run at once):
    /// <c>--simulate</c> (VECTOR headless runs) and <c>--balance-export &lt;file&gt;</c> (VECTOR balance tables as JSON).
    /// </summary>
    public static class HeadlessTools
    {
        public static bool TryRun(string[] args, out int exitCode)
        {
            exitCode = 0;
            if (System.Array.IndexOf(args, "--simulate") >= 0) { exitCode = ECS_Base.Mechanics.VectorArena.Balance.ArenaSimulator.Run(args); return true; }
            int export = System.Array.IndexOf(args, "--balance-export");
            if (export >= 0)
            {
                string path = export + 1 < args.Length ? args[export + 1] : "vector-balance.json";
                exitCode = ECS_Base.Mechanics.VectorArena.Balance.ArenaBalanceExport.Write(path);
                return true;
            }
            int sfx = System.Array.IndexOf(args, "--render-sfx-scene");
            if (sfx >= 0 && sfx + 2 < args.Length)
            {
                exitCode = ECS_Base.Mechanics.Audio.VectorSfxScene.Render(args[sfx + 1], args[sfx + 2]);
                return true;
            }
            return false;
        }
    }
}
