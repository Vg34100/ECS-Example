using System;
using System.Collections.Generic;
using System.Globalization;
using ECS_Base.Mechanics.GardenCrew.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>A banner line shown at the top of the screen for a few seconds.</summary>
    public sealed class GardenBanner
    {
        public string Title = string.Empty;
        public string Body = string.Empty;
        public Color Color = Color.White;
        public float Time = 4f;
        public float Age;
    }

    /// <summary>What happened today (the day summary).</summary>
    public sealed class GardenDayReport
    {
        public int Day;
        public int LootDelivered;
        public int Born;
        public int Eaten;
        public int LostAtDusk;
        public int Saved;
        public readonly List<string> Found = new List<string>();
        public bool KnockedOut;
    }

    /// <summary>
    /// Everything that lives across world rebuilds: the working copy of the save (committed at day end), settings,
    /// the screen to open after the next rebuild, the day report, banners and footage scenario options.
    /// One per game; systems get it in their constructor.
    /// </summary>
    public sealed class GardenSession
    {
        public GardenProgress Progress = GardenSaveStore.NewGame();
        public GardenSettings Settings = new GardenSettings();
        public GardenScreen PendingScreen = GardenScreen.Title;
        public GardenDayReport Report = new GardenDayReport();
        public readonly List<GardenBanner> Banners = new List<GardenBanner>();
        public readonly HashSet<string> SeenThisSession = new HashSet<string>();
        public GardenScenario Scenario = new GardenScenario();
        /// <summary>Set by the config: rebuilds the world (next day, back to title).</summary>
        public Action RequestRebuild;
        /// <summary>Set by the config: quits the game.</summary>
        public Action Quit;
        /// <summary>Set by the config: fullscreen on/off.</summary>
        public Action<bool> SetFullscreen;
        public bool HasSave;
        /// <summary>True once a day is being played (pause/settings draw the play HUD behind them); false on the title.</summary>
        /// <summary>The map screen has been opened this session (tutorial step).</summary>
        public bool MapSeen;
        public bool InRun;
        /// <summary>The menu on screen (title, pause, settings, controls), drawn by the HUD.</summary>
        public ECS_Base.Mechanics.GameShell.Data.ShellMenu ActiveMenu;
        /// <summary>Action waiting for a new key (controls screen), or null.</summary>
        public string CapturingAction;
        /// <summary>Seconds since the session began (title animation).</summary>
        public float Clock;
        /// <summary>TODAY goals (picked at the start of the day by GardenGoalsSystem; not saved).</summary>
        public List<Systems.GardenGoal> TodayGoals;
        public int TodayGoalsDay = -1;
        public bool TodayRewarded;

        public void Banner(string title, string body, Color color, float time = 4f)
        {
            if (QuietBanners != null && !QuietBanners.Contains(title)) return;
            Banners.RemoveAll(b => b.Title == title);
            Banners.Add(new GardenBanner { Title = title, Body = body, Color = color, Time = time });
            if (Banners.Count > 3) Banners.RemoveAt(0);
        }

        /// <summary>Footage (lab): only these banner titles show (null = all).</summary>
        public System.Collections.Generic.HashSet<string> QuietBanners;

        /// <summary>True the first time <paramref name="key"/> is seen this session (one-shot callouts).</summary>
        public bool FirstTime(string key) => SeenThisSession.Add(key);

        /// <summary>The retro look in use: the scenario's (footage) or the setting's.</summary>
        public GardenLookLevel Look => Scenario.LookCycle > 0f
            ? (GardenLookLevel)((int)(Clock / Scenario.LookCycle) % 4)
            : Scenario.Look ?? (GardenLookLevel)Math.Clamp(Settings.RetroLook, 0, 3);
    }

    /// <summary>
    /// Footage / test setup from --scenario (keys joined by "/", values after ":", lists with "+", pairs with "@"):
    /// skip:title, day:N, daylen:S, elapsed:S, squad:C@G@F, stored:C@G@F, unlock:golem+fairy|all, flags:bridge+rockgate+shed+nook+dialroom+lanterns+boss,
    /// treasures:0+1+3, at:X@Z, tutorial:off, fresh, cam:YAW.
    /// </summary>
    public sealed class GardenScenario
    {
        public bool SkipTitle;
        public int Day;
        public float DayLength = -1f;
        public float Elapsed;
        public int[] Squad;
        public int[] Stored;
        public int UnlockMask = -1;
        public List<GardenFlag> Flags = new List<GardenFlag>();
        public List<int> Treasures = new List<int>();
        public Vector3? KeeperAt;
        public bool TutorialOff;
        public bool Fresh;
        public float? CameraYaw;
        /// <summary>Camera zoom stop 0..2 (-1 = default).</summary>
        public int CameraZoom = -1;
        /// <summary>Footage: the last dial piece waits just north of camp (with flags:boss).</summary>
        public bool PieceNear;
        /// <summary>look:off|light|medium|heavy (footage: overrides the setting).</summary>
        public GardenLookLevel? Look;
        /// <summary>lineup: every model in a row at camp (footage of the models).</summary>
        public bool Lineup;
        /// <summary>lookcycle:N - footage: OFF, LIGHT, MEDIUM, HEAVY for N seconds each, round and round (same shot, every look).</summary>
        public float LookCycle;
        /// <summary>lab:helpers - the helper lab: all six types in a row and one job each (round-4 helpers act here).</summary>
        public string Lab;
        public string Raw = string.Empty;
        public bool Applied;
        public int AppliedDay;

        public static GardenScenario Parse(string text)
        {
            var s = new GardenScenario { Raw = text ?? string.Empty };
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(':');
                string key = (colon < 0 ? part : part.Substring(0, colon)).Trim().ToLowerInvariant();
                string value = colon < 0 ? string.Empty : part.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "skip": s.SkipTitle = true; break;
                    case "day": int.TryParse(value, out s.Day); s.SkipTitle = true; break;
                    case "daylen": s.DayLength = F(value, -1f); break;
                    case "elapsed": s.Elapsed = F(value, 0f); break;
                    case "squad": s.Squad = Counts(value); s.SkipTitle = true; break;
                    case "stored": s.Stored = Counts(value); break;
                    case "unlock":
                        s.UnlockMask = 1;
                        foreach (var k in value.ToLowerInvariant().Split('+'))
                        {
                            if (k == "all") s.UnlockMask = 7;
                            else if (k == "golem") s.UnlockMask |= 2;
                            else if (k == "fairy") s.UnlockMask |= 4;
                            else if (k == "ranger" || k == "red") s.UnlockMask |= 8;
                            else if (k == "cotton") s.UnlockMask |= 16;
                            else if (k == "scout") s.UnlockMask |= 32;
                            else if (k == "six") s.UnlockMask = 63;
                        }
                        break;
                    case "flags":
                        foreach (var f in value.ToLowerInvariant().Split('+'))
                            switch (f)
                            {
                                case "bridge": s.Flags.Add(GardenFlag.BridgeBuilt); break;
                                case "rockgate": s.Flags.Add(GardenFlag.RockGateCrackBroken); break;
                                case "shed": s.Flags.Add(GardenFlag.ShedWallBroken); break;
                                case "nook": s.Flags.Add(GardenFlag.NookWallBroken); break;
                                case "dialroom": s.Flags.Add(GardenFlag.DialRoomWallBroken); break;
                                case "boss": s.Flags.Add(GardenFlag.BossDefeated); break;
                                case "stem": s.Flags.Add(GardenFlag.FallenStemBroken); break;
                                case "lattice": s.Flags.Add(GardenFlag.LatticeBroken); break;
                                case "roots": s.Flags.Add(GardenFlag.RootKnotBroken); break;
                                case "hose": s.Flags.Add(GardenFlag.HoseBuilt); break;
                                case "decklanterns": s.Flags.Add(GardenFlag.Lantern5); s.Flags.Add(GardenFlag.Lantern6); s.Flags.Add(GardenFlag.Lantern7); break;
                                case "lanterns":
                                    s.Flags.Add(GardenFlag.Lantern0); s.Flags.Add(GardenFlag.Lantern1); s.Flags.Add(GardenFlag.Lantern2);
                                    s.Flags.Add(GardenFlag.Lantern3); s.Flags.Add(GardenFlag.Lantern4);
                                    break;
                            }
                        break;
                    case "treasures":
                        foreach (var t in value.Split('+')) if (int.TryParse(t, out int id)) s.Treasures.Add(id);
                        break;
                    case "at":
                        var xz = value.Split('@');
                        if (xz.Length == 2) s.KeeperAt = new Vector3(F(xz[0], 0f), 0f, F(xz[1], 0f));
                        s.SkipTitle = true;
                        break;
                    case "tutorial": s.TutorialOff = value == "off"; break;
                    case "fresh": s.Fresh = true; break;
                    case "cam": s.CameraYaw = F(value, 0f); break;
                    case "zoom": s.CameraZoom = (int)F(value, 1f); break;
                    case "piecenear": s.PieceNear = true; break;
                    case "look": if (GardenLook.TryParse(value, out var look)) s.Look = look; break;
                    case "lineup": s.Lineup = true; s.SkipTitle = true; break;
                    case "lookcycle": s.LookCycle = F(value, 3f); break;
                    case "lab":
                        s.Lab = string.IsNullOrEmpty(value) ? "helpers" : value.ToLowerInvariant();
                        s.SkipTitle = true;
                        s.TutorialOff = true;
                        s.Fresh = true;
                        s.Squad ??= new int[GardenKinds.Count];
                        if (!s.KeeperAt.HasValue) s.KeeperAt = new Vector3(-20f, 0f, -4f);
                        if (s.CameraZoom < 0) s.CameraZoom = 0;
                        break;
                }
            }
            return s;
        }

        /// <summary>Applies the setup to a fresh save (footage only: autoplay saves are a sandbox).</summary>
        public void ApplyTo(GardenProgress p)
        {
            if (Day > 0) p.Day = Day;
            if (Squad != null) for (int i = 0; i < Math.Min(Squad.Length, p.Squad.Length); i++) p.Squad[i] = Squad[i];
            if (Stored != null) for (int i = 0; i < Math.Min(Stored.Length, p.Stored.Length); i++) p.Stored[i] = Stored[i];
            if (UnlockMask >= 0) p.Unlocked = UnlockMask;
            else
                for (int i = 0; i < GardenKinds.Count; i++)
                    if ((Squad != null && i < Squad.Length && Squad[i] > 0) || (Stored != null && i < Stored.Length && Stored[i] > 0)) p.Unlock((HelperKind)i);
            foreach (var f in Flags) p.Set(f);
            foreach (var t in Treasures) p.AddTreasure(t);
            p.Started = true;
        }

        private static float F(string s, float fallback) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private static int[] Counts(string s)
        {
            var parts = s.Split('@');
            var a = new int[GardenKinds.Count];
            for (int i = 0; i < Math.Min(parts.Length, a.Length); i++) int.TryParse(parts[i], out a[i]);
            return a;
        }
    }
}
