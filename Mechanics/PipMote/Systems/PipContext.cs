using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    public enum PipScreen : byte { Title, Map, Level, Ending }

    /// <summary>What the next world should be (the config rebuilds the world for every screen).</summary>
    public sealed class PipRequest
    {
        public PipScreen Screen;
        public string LevelId;
        /// <summary>Footage / tests: start at this checkpoint flag (0 = level start).</summary>
        public int StartFlag;
        public PipRequest(PipScreen screen, string levelId = null, int startFlag = 0) { Screen = screen; LevelId = levelId; StartFlag = startFlag; }
    }

    /// <summary>What the game asks of its host (the config / Game1).</summary>
    public interface IPipHost
    {
        void Go(PipRequest request);
        void SetFullscreen(bool fullscreen);
        void Quit();
    }

    /// <summary>A host that only records requests (tests).</summary>
    public sealed class PipNullHost : IPipHost
    {
        public PipRequest Last;
        public void Go(PipRequest request) => Last = request;
        public void SetFullscreen(bool fullscreen) { }
        public void Quit() { }
    }

    /// <summary>Overlays that own input and stop gameplay.</summary>
    public enum PipOverlay : byte { None, Pause, Settings, Controls, Results, Shop, Confirm, Credits, Inn }

    public enum PipLevelPhase : byte { Intro, Playing, Clearing, Done }

    /// <summary>One level in progress.</summary>
    public sealed class PipLevelState
    {
        public PipLevelDef Def;
        public PipLayout Layout;
        public TileCollisionMap Map;
        public bool RedSolid = true;
        public PipLevelPhase Phase = PipLevelPhase.Intro;
        public float PhaseTime;
        public float Time;
        public int Seeds;
        public int SunstonesThisRun;
        /// <summary>Sunstones found before this run (bit mask, from the save).</summary>
        public int SunstonesBefore;
        public int Deaths;
        public int Flag;
        public int SeedsTotal;
        public bool BossDefeated;
        /// <summary>Left through the secret exit gate this run.</summary>
        public bool SecretExit;
        public float SwitchFlash;
        /// <summary>The FIREFLY is on: glowcaps are solid.</summary>
        public bool Glow;
        /// <summary>Power-up moments this run (pedestals taken, pods opened), for logs and tests.</summary>
        public int PowerUps;
        /// <summary>Bonus room: seconds left (0 = no timer).</summary>
        public float TimeLimit;
        /// <summary>Badge index a trial paid on this clear, or -1.</summary>
        public int BadgeEarned = -1;

        public int SunstonesNow => SunstonesThisRun | SunstonesBefore;
    }

    /// <summary>
    /// Per-world game state shared by PIP &amp; MOTE's systems: the save, input, current screen, the level in progress,
    /// open overlay and dialogue queue. Created by the config for every world; tests build one with a <see cref="PipNullHost"/>.
    /// </summary>
    public sealed class PipContext
    {
        public PipSaveData Save;
        /// <summary>Player 1's input. Couch co-op later: one <see cref="PipInput"/> per <see cref="InputFor"/> slot.</summary>
        public PipInput Input = new PipInput();
        private readonly List<PipInput> _extraInputs = new List<PipInput>();
        /// <summary>Mote's (and the NPCs') speech bubble.</summary>
        public PipBarker Barks;
        /// <summary>The world map system (set by it; null before the map screen exists).</summary>
        public PipMapSystem Map;
        public IPipHost Host;
        public PipScreen Screen;
        public PipLevelState Level;
        public PipOverlay Overlay;
        /// <summary>Overlay to go back to when a sub-menu closes (settings from pause...).</summary>
        public PipOverlay OverlayReturn;
        public int MenuIndex;
        public int SubIndex;
        public bool Rebinding;
        public int RebindSlot;
        public float ScreenTime;
        public float Clock;
        public readonly List<PipLine> Dialogue = new List<PipLine>();
        public int DialogueIndex;
        public float DialogueChars;
        public Action OnDialogueDone;
        public string Toast;
        public float ToastTime;
        public PipAudio Audio = new PipAudio();
        public bool Autoplay;
        // Counters for the tutorial and logs (this world only).
        public int StatJumps, StatHighJumps, StatStomps, StatThrows, StatDives, StatPounds, StatSlideHops, StatCatches, StatPowers;
        public float StatDistance;
        public ECS_Base.Mechanics.Companion.Components.CompanionState MoteBefore;
        /// <summary>Footage scenario flags (from --scenario).</summary>
        public PipScenario Scenario = new PipScenario();
        /// <summary>Called after every pound landing (the boss shakes ceiling stones loose).</summary>
        public Action<World, ECS_Base.Mechanics.SideScroller.Components.SideScrollerBodyComponent> OnPound;
        /// <summary>Autoplay only (route bot): when set and it returns true, it replaces the player's input for Pip and Mote this frame.</summary>
        public PipDriveHook Drive;

        public PipContext(PipSaveData save, IPipHost host, PipScreen screen)
        {
            Save = save ?? new PipSaveData();
            Host = host ?? new PipNullHost();
            Screen = screen;
            Input.Map.LoadSaveData(Save.Bindings);
            Barks = new PipBarker(this);
        }

        /// <summary>
        /// Input for player slot <paramref name="slot"/> (0 = player 1, the keyboard / first pad). Slots past 0 exist so a
        /// second player can be added later without shared statics; today nothing reads them.
        /// </summary>
        public PipInput InputFor(int slot)
        {
            if (slot <= 0) return Input;
            while (_extraInputs.Count < slot) _extraInputs.Add(new PipInput { PadIndex = _extraInputs.Count + 1 });
            return _extraInputs[slot - 1];
        }

        public bool DialogueOpen => DialogueIndex < Dialogue.Count;

        /// <summary>True while gameplay must not advance (menus, dialogue, intro card, results).</summary>
        public bool Suspended(World world) =>
            Overlay != PipOverlay.None || DialogueOpen || Screen != PipScreen.Level || Level == null || Level.Phase != PipLevelPhase.Playing;

        public void Say(IEnumerable<PipLine> lines, Action onDone = null)
        {
            Dialogue.Clear();
            Dialogue.AddRange(lines);
            DialogueIndex = 0;
            DialogueChars = 0f;
            OnDialogueDone = onDone;
        }

        /// <summary>Shows dialogue <paramref name="id"/> once per save.</summary>
        public bool SayOnce(string id, IEnumerable<PipLine> lines, Action onDone = null)
        {
            if (Save.SeenDialogue.Contains(id)) { onDone?.Invoke(); return false; }
            Save.SeenDialogue.Add(id);
            Say(lines, onDone);
            return true;
        }

        public void ShowToast(string text, float seconds = 2.2f) { Toast = text; ToastTime = seconds; }

        public void Persist()
        {
            Save.Bindings = Input.Map.ToSaveData();
            PipSaveStore.Save(Save);
        }
    }

    /// <summary>Route bot hook: fills Pip's intent, move presses and Mote's intent for one live frame.</summary>
    public delegate bool PipDriveHook(World world, Entity hero, ref ECS_Base.Mechanics.SideScroller.Components.SideScrollerIntentComponent intent,
        ref ECS_Base.Mechanics.SideScroller.Components.SideMoveIntentComponent moves, ref ECS_Base.Mechanics.Companion.Components.CompanionIntentComponent mote);

    /// <summary>Footage-only setup parsed from --scenario (keys joined by '/').</summary>
    public sealed class PipScenario
    {
        public string Level;
        public int Flag;
        public bool SkipTitle;
        public bool SkipIntro;
        public bool AllOpen;
        public int Seeds = -1;
        public bool Invincible;
        public string Screen;
        public int Badges = -1;
        public bool Fresh;
        /// <summary>Footage: open the badge shop as soon as the map is up.</summary>
        public bool OpenShop;
        /// <summary>Route bot: leave by the secret exit (exit:secret).</summary>
        public bool SecretExit;
        /// <summary>Route bot: -1 = every sunstone first, 0 = none (stones:off), 1..3 = only that one.</summary>
        public int Stones = -1;
        /// <summary>Footage: no proximity hints from Mote (quiet).</summary>
        public bool Quiet;
        /// <summary>Footage / tests: start the level wearing this power-up (power:cape|burr|helm|firefly).</summary>
        public PipPower Power;
        /// <summary>Map footage: start on this map spot (at:home).</summary>
        public string MapAt;
        /// <summary>Footage: the map spot the bot walks to (<c>goto:id</c>).</summary>
        public string MapTarget;
        /// <summary>Footage: seeds bridge bought, decorations owned (<c>bridge</c>, <c>decor:N</c> mask).</summary>
        public bool Bridge;
        public int Decor;
        /// <summary>Levels marked cleared (cleared:1-1+1-2) and levels whose secret exit was used (secrets:1-2+1-4).</summary>
        public List<string> Cleared = new List<string>(), Secrets = new List<string>();

        public static PipScenario Parse(string text)
        {
            var s = new PipScenario();
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var raw in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Split(':', 2);
                string key = parts[0].Trim().ToLowerInvariant();
                string value = parts.Length > 1 ? parts[1].Trim() : "";
                switch (key)
                {
                    case "level": s.Level = value; s.SkipTitle = true; break;
                    case "flag": int.TryParse(value, out s.Flag); break;
                    case "skip": if (value == "title") s.SkipTitle = true; if (value == "intro") s.SkipIntro = true; break;
                    case "open": s.AllOpen = true; break;
                    case "seeds": int.TryParse(value, out s.Seeds); break;
                    case "god": s.Invincible = true; break;
                    case "screen": s.Screen = value; s.SkipTitle = value != "title"; break;
                    case "badges": int.TryParse(value, out s.Badges); break;
                    case "fresh": s.Fresh = true; break;
                    case "cleared": s.Cleared.AddRange(value.Split('+', StringSplitOptions.RemoveEmptyEntries)); break;
                    case "secrets": s.Secrets.AddRange(value.Split('+', StringSplitOptions.RemoveEmptyEntries)); break;
                    case "exit": s.SecretExit = value == "secret"; break;
                    case "stones": s.Stones = value == "off" ? 0 : int.TryParse(value, out int n) ? n : -1; break;
                    case "shop": s.OpenShop = true; s.Screen ??= "map"; s.SkipTitle = true; break;
                    case "quiet": s.Quiet = true; break;
                    case "power": s.Power = value switch { "cape" => PipPower.Cape, "burr" => PipPower.Burr, "helm" => PipPower.Helm, "firefly" => PipPower.Firefly, _ => PipPower.None }; break;
                    case "mapat": s.MapAt = value; s.Screen ??= "map"; s.SkipTitle = true; break;
                    case "goto": s.MapTarget = value; break;
                    case "bridge": s.Bridge = true; break;
                    case "decor": int.TryParse(value, out s.Decor); break;
                }
            }
            return s;
        }
    }
}
