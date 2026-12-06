using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The sandbox tools menu (M / Y over live sandbox play). Pages: a hub (SPAWN, PLAYER, RUN UPGRADES, LOADOUT,
    /// ARENA); SPAWN, PLAYER and ARENA are settings-style tool lists (toggles, choices, one-shot actions); SPAWN opens the
    /// enemy/boss grid; RUN UPGRADES the rank table; LOADOUT the weapon/ability grids. What the tools do is in
    /// <see cref="ArenaSandboxTools"/>. Drawn by UIOverlayPanelSystem, hit-tested with the same UIMenuGeometry.
    /// </summary>
    public class ArenaDebugSystem
    {
        internal const int HubPage = 0, SpawnGridPage = 1, UpgradesPage = 2, LoadoutPage = 3, PrimaryPage = 4, SecondaryPage = 5, AbilityPage = 6,
            SpawnPage = 7, PlayerPage = 8, ArenaPage = 9, HooksPage = 10;
        /// <summary>Hub rows, in order, and the page each opens.</summary>
        internal static readonly string[] HubEntries = { "SPAWN", "PLAYER", "RUN UPGRADES", "LOADOUT", "ARENA", "HOOKS" };
        internal static readonly int[] HubTargets = { SpawnPage, PlayerPage, UpgradesPage, LoadoutPage, ArenaPage, HooksPage };

        /// <summary>A row of the SPAWN / PLAYER / ARENA tool pages.</summary>
        internal enum Tool { SpawnCount, SpawnAt, HardMode, ChooseSpawn, Invincible, NoCooldowns, RefillHealth, Recharge, FreezeEnemies, ClearHostiles, NextPhase, Wave, HookShape, HookEchoes, EchoEvery, EchoMode, HookRewrite, Graze, Wreckage }

        internal static Tool[] ToolRows(int page) => page switch
        {
            SpawnPage => new[] { Tool.SpawnCount, Tool.SpawnAt, Tool.HardMode, Tool.ChooseSpawn },
            PlayerPage => new[] { Tool.Invincible, Tool.NoCooldowns, Tool.RefillHealth, Tool.Recharge },
            ArenaPage => new[] { Tool.FreezeEnemies, Tool.ClearHostiles, Tool.NextPhase, Tool.Wave },
            HooksPage => new[] { Tool.HookShape, Tool.HookEchoes, Tool.EchoMode, Tool.EchoEvery, Tool.HookRewrite, Tool.Graze, Tool.Wreckage },
            _ => Array.Empty<Tool>()
        };

        internal static string[] ToolSections(int page) => page switch
        {
            SpawnPage => new[] { "OPTIONS", null, null, "SPAWN" },
            PlayerPage => new[] { "TOGGLES", null, "RIGHT NOW", null },
            ArenaPage => new[] { "ENEMIES", null, "BOSS", "RUN" },
            HooksPage => new[] { "PROTOTYPE", null, null, null, null, "FEATURES", null },
            _ => Array.Empty<string>()
        };

        internal static bool IsToolPage(int page) => page == SpawnPage || page == PlayerPage || page == ArenaPage || page == HooksPage;

        /// <summary>Where BACK goes from <paramref name="page"/>, and which row is selected there.</summary>
        internal static (int Page, int Selection) Parent(int page) => page switch
        {
            SpawnGridPage => (SpawnPage, Array.IndexOf(ToolRows(SpawnPage), Tool.ChooseSpawn)),
            PrimaryPage or SecondaryPage or AbilityPage => (LoadoutPage, page - PrimaryPage),
            HubPage => (HubPage, 0),
            _ => (HubPage, Math.Max(0, Array.IndexOf(HubTargets, page)))
        };

        internal static int EntryCount(int page) => page switch
        {
            HubPage => HubEntries.Length,
            SpawnGridPage => Enum.GetValues(typeof(ArenaEnemyRole)).Length + ArenaBossSystem.BossCount,
            UpgradesPage => Enum.GetValues(typeof(ArenaUpgradeKind)).Length,
            LoadoutPage => 3,
            PrimaryPage or SecondaryPage => Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length,
            AbilityPage => Enum.GetValues(typeof(ArenaLoadoutAbility)).Length,
            _ => ToolRows(page).Length
        };

        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;
        private const float FrameSeconds = 1f / 60f;

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            bool toggle = DevMode.Enabled && keyboard.IsKeyDown(Keys.F3) && _previousKeyboard.IsKeyUp(Keys.F3);
            var gamePad = InputDevices.GamePad();
            ArenaDebugComponent debug = default;
            Entity state = null;
            foreach (var entity in world.Query<ArenaDebugComponent>()) { state = entity; debug = world.GetComponent<ArenaDebugComponent>(entity); break; }
            if (state != null && toggle) { debug.Enabled = !debug.Enabled; world.AddComponent(state, debug); }
            ArenaDebugSandboxComponent sandboxState = default;
            bool sandbox = state != null && world.TryGetComponent<ArenaDebugSandboxComponent>(state, out sandboxState) && sandboxState.Active;
            // Leaving the sandbox for the home screen (pause > MAIN MENU, ...) ends it: otherwise its menu stayed on screen
            // over the front end and came back with the next run. Settings opened from pause is a visit, not a leave.
            if (sandbox && LeaveIfHome(world, state, ref sandboxState)) sandbox = false;
            bool live = sandbox && IsSandboxMenuAllowed(world);
            if (state != null && world.TryGetComponent<UIScreenComponent>(state, out var sandboxScreen))
            {
                sandboxScreen.Visible = live && sandboxState.MenuOpen;
                world.AddComponent(state, sandboxScreen);
            }
            bool Pressed(Keys key) => keyboard.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
            bool PadPressed(ButtonState now, ButtonState before) => gamePad.IsConnected && now == ButtonState.Pressed && before == ButtonState.Released;
            bool clicked = mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed;
            if (live)
            {
                if (sandboxState.StatusTime > 0f) sandboxState.StatusTime = Math.Max(0f, sandboxState.StatusTime - FrameSeconds);
                bool menuToggle = Pressed(Keys.M) || PadPressed(gamePad.Buttons.Y, _previousGamePad.Buttons.Y);
                if (menuToggle)
                {
                    sandboxState.MenuOpen = !sandboxState.MenuOpen;
                    sandboxState.Selection = 0;
                    if (sandboxState.MenuOpen) sandboxState.Placing = false; // the menu takes over: placing ends
                }
                if (sandboxState.MenuOpen) HandleMenu(world, ref sandboxState, keyboard, mouse, gamePad, Pressed, PadPressed, clicked);
                else if (sandboxState.Placing)
                {
                    // SPAWN AT CURSOR: click / ENTER / A drops a batch where the marker is; DEL / B stops.
                    // (Not Backspace: with no menu open, the dev build restarts the world on it.)
                    Vector2 point = ArenaSandboxTools.PlacementPoint(world, mouse.Position, InputDeviceTracker.IsGamepad);
                    if (clicked || Pressed(Keys.Enter) || PadPressed(gamePad.Buttons.A, _previousGamePad.Buttons.A))
                        ArenaSandboxTools.SetStatus(ref sandboxState, ArenaSandboxTools.Spawn(world, sandboxState, sandboxState.PlacingIndex, point));
                    else if (Pressed(Keys.Delete) || PadPressed(gamePad.Buttons.B, _previousGamePad.Buttons.B))
                        sandboxState.Placing = false;
                }
                world.AddComponent(state, sandboxState);
            }
            if (state != null) ArenaSandboxTools.Apply(world, sandboxState);
            UpdateCursor(world, sandboxState, live, mouse);
            UpdateTags(world, sandboxState, live);
            foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaDebugMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity);
                menu.Visible = live && sandboxState.MenuOpen;
                FillMenu(world, ref menu, sandboxState);
                world.AddComponent(menuEntity, menu);
            }
            int enemies = 0, projectiles = 0, beams = 0, freezeFields = 0, blackHoles = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>()) if (!world.GetComponent<StatsComponent>(entity).IsDead) enemies++;
            foreach (var entity in world.Query<ArenaProjectileComponent>()) projectiles++;
            foreach (var entity in world.Query<TelegraphedLineHazardComponent>()) beams++;
            foreach (var entity in world.Query<ArenaFreezeFieldComponent>()) freezeFields++;
            foreach (var entity in world.Query<ArenaBlackHoleComponent>()) blackHoles++;
            foreach (var entity in world.Query<UITextComponent, ArenaDebugTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = debug.Enabled && !(live && sandboxState.MenuOpen) // the open tools panel would sit on top of it
                    ? $"DEBUG SANDBOX {(sandbox ? "ACTIVE" : "OVERLAY")}  |  M OPEN PANEL\nENTITIES {world.GetEntities().Count}  ENEMIES {enemies}  PROJECTILES {projectiles}  BEAMS {beams}\nEFFECTS  FREEZE {freezeFields}  BLACK HOLE {blackHoles}\nPAD {(gamePad.IsConnected ? "CONNECTED" : "NONE")}  AIM {gamePad.ThumbSticks.Right.X:0.00}, {-gamePad.ThumbSticks.Right.Y:0.00}\nTRIGGERS L {gamePad.Triggers.Left:0.00}  R {gamePad.Triggers.Right:0.00}"
                    : string.Empty;
                world.AddComponent(entity, text);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
        }

        /// <summary>One frame of menu input: pointer, arrows, confirm, back, for whichever page is open.</summary>
        private void HandleMenu(World world, ref ArenaDebugSandboxComponent sandbox, KeyboardState keyboard, MouseState mouse, GamePadState gamePad,
            Func<Keys, bool> pressed, Func<ButtonState, ButtonState, bool> padPressed, bool clicked)
        {
            int page = sandbox.Page;
            int count = EntryCount(page);
            bool grid = page == SpawnGridPage || page >= PrimaryPage && page <= AbilityPage;
            int columns = page == SpawnGridPage ? UIMenuGeometry.SandboxSpawnColumns : 3;
            int step = grid ? columns : 1;
            Point pointer = UIScaling.MenuPointer(new Point(mouse.X, mouse.Y));
            int mouseSelection = FindDebugPointerSelection(sandbox, count, pointer);
            // Hover selects only when the pointer moves (the upgrade table scrolls under a resting cursor); a click always picks what is under it.
            bool clickedRow = clicked && mouseSelection >= 0;
            if (mouseSelection >= 0 && (mouse.Position != _previousMouse.Position || clickedRow)) sandbox.Selection = mouseSelection;
            if (pressed(Keys.Down) || padPressed(gamePad.DPad.Down, _previousGamePad.DPad.Down)) sandbox.Selection = (sandbox.Selection + step) % count;
            if (pressed(Keys.Up) || padPressed(gamePad.DPad.Up, _previousGamePad.DPad.Up)) sandbox.Selection = (sandbox.Selection + count - step) % count;
            bool right = pressed(Keys.Right) || padPressed(gamePad.DPad.Right, _previousGamePad.DPad.Right);
            bool left = pressed(Keys.Left) || padPressed(gamePad.DPad.Left, _previousGamePad.DPad.Left);
            if (grid && right) sandbox.Selection = (sandbox.Selection + 1) % count;
            if (grid && left) sandbox.Selection = (sandbox.Selection + count - 1) % count;
            bool accept = pressed(Keys.Enter) || padPressed(gamePad.Buttons.A, _previousGamePad.Buttons.A) || clickedRow;
            bool back = pressed(Keys.Back) || pressed(Keys.Delete) || padPressed(gamePad.Buttons.B, _previousGamePad.Buttons.B);
            if (back)
            {
                (sandbox.Page, sandbox.Selection) = Parent(page);
                return;
            }
            sandbox.Selection = Math.Clamp(sandbox.Selection, 0, Math.Max(0, count - 1));
            if (page == HubPage)
            {
                if (accept) { sandbox.Page = HubTargets[sandbox.Selection]; sandbox.Selection = 0; }
            }
            else if (IsToolPage(page))
            {
                var tool = ToolRows(page)[sandbox.Selection];
                int direction = left ? -1 : right ? 1 : 0;
                if (clickedRow)
                {
                    // A click on a choice row's arrow steps that way; anywhere else on the row uses it like ENTER.
                    var row = UIMenuGeometry.SettingsRow(UIMenuGeometry.SandboxPanel, ToolSections(page), sandbox.Selection);
                    if (UIMenuGeometry.SettingsArrow(row, -1).Contains(pointer)) direction = -1;
                    else if (UIMenuGeometry.SettingsArrow(row, 1).Contains(pointer)) direction = 1;
                }
                if (accept || direction != 0) UseTool(world, ref sandbox, tool, accept && direction == 0 ? 0 : direction);
            }
            else if (page == SpawnGridPage)
            {
                if (!accept) return;
                int roleCount = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
                bool enemy = sandbox.Selection < roleCount;
                if (enemy && sandbox.SpawnAtCursor && (ArenaEnemyRole)sandbox.Selection != ArenaEnemyRole.Sweeper)
                {
                    // Place it in the arena: the menu closes and each click / ENTER / A drops a batch at the marker.
                    sandbox.Placing = true;
                    sandbox.PlacingIndex = sandbox.Selection;
                    sandbox.MenuOpen = false;
                    ArenaSandboxTools.SetStatus(ref sandbox, null);
                }
                else ArenaSandboxTools.SetStatus(ref sandbox, ArenaSandboxTools.Spawn(world, sandbox, sandbox.Selection, null));
            }
            else if (page == UpgradesPage && (left || right))
            {
                foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>().ToList())
                    ArenaProgressionSystem.ChangeUpgradeRank(world, player, (ArenaUpgradeKind)sandbox.Selection, right ? 1 : -1);
            }
            else if (page == LoadoutPage && accept) { sandbox.Page = PrimaryPage + sandbox.Selection; sandbox.Selection = 0; }
            else if (accept && page >= PrimaryPage && page <= AbilityPage)
            {
                foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>().ToList())
                {
                    var loadout = world.GetComponent<ArenaLoadoutComponent>(player);
                    if (page == PrimaryPage) loadout.Primary = (ArenaLoadoutWeapon)sandbox.Selection;
                    else if (page == SecondaryPage) loadout.Secondary = (ArenaLoadoutWeapon)sandbox.Selection;
                    else loadout.Ability = (ArenaLoadoutAbility)sandbox.Selection;
                    world.AddComponent(player, loadout);
                }
            }
        }

        /// <summary>
        /// Uses a tool row. <paramref name="direction"/> -1 / +1 is LEFT / RIGHT (choices step, toggles flip, actions ignore
        /// it); 0 is ENTER / A / click (choices step forward, toggles flip, actions run).
        /// </summary>
        internal static void UseTool(World world, ref ArenaDebugSandboxComponent sandbox, Tool tool, int direction)
        {
            int forward = direction < 0 ? -1 : 1;
            switch (tool)
            {
                case Tool.SpawnCount:
                    int n = ArenaSandboxTools.SpawnCounts.Length;
                    sandbox.SpawnCountIndex = ((sandbox.SpawnCountIndex + forward) % n + n) % n;
                    break;
                case Tool.SpawnAt: sandbox.SpawnAtCursor = !sandbox.SpawnAtCursor; break;
                case Tool.HardMode: sandbox.HardMode = !sandbox.HardMode; break;
                case Tool.ChooseSpawn:
                    if (direction == 0) { sandbox.Page = SpawnGridPage; sandbox.Selection = 0; }
                    break;
                case Tool.Invincible: sandbox.Invincible = !sandbox.Invincible; break;
                case Tool.NoCooldowns: sandbox.NoCooldowns = !sandbox.NoCooldowns; break;
                case Tool.FreezeEnemies: sandbox.FreezeEnemies = !sandbox.FreezeEnemies; break;
                case Tool.RefillHealth:
                    if (direction != 0) break;
                    ArenaSandboxTools.RefillHealth(world);
                    ArenaSandboxTools.SetStatus(ref sandbox, "HEALTH REFILLED");
                    break;
                case Tool.Recharge:
                    if (direction != 0) break;
                    ArenaSandboxTools.RechargeAll(world);
                    ArenaSandboxTools.SetStatus(ref sandbox, "SECONDARY, ABILITY AND DASH READY");
                    break;
                case Tool.ClearHostiles:
                    if (direction != 0) break;
                    int cleared = ArenaSandboxTools.ClearHostiles(world);
                    ArenaSandboxTools.SetStatus(ref sandbox, cleared == 1 ? "CLEARED 1 HOSTILE" : $"CLEARED {cleared} HOSTILES");
                    break;
                case Tool.NextPhase:
                    if (direction != 0) break;
                    ArenaSandboxTools.SetStatus(ref sandbox, ArenaSandboxTools.NextBossPhase(world));
                    break;
                case Tool.HookShape: ArenaHooks.Set(world, h => { h.SandboxShape = !h.SandboxShape; return h; }); break;
                case Tool.HookEchoes: ArenaHooks.Set(world, h => { h.SandboxEchoes = !h.SandboxEchoes; return h; }); break;
                case Tool.HookRewrite: ArenaHooks.Set(world, h => { h.SandboxRewrite = !h.SandboxRewrite; return h; }); break;
                case Tool.EchoMode:
                    int modes = ArenaHookTuning.EchoModeNames.Length;
                    ArenaHooks.Set(world, h => { h.EchoMode = (ArenaEchoMode)((((int)h.EchoMode + forward) % modes + modes) % modes); return h; });
                    break;
                case Tool.EchoEvery:
                    int choices = ArenaHookTuning.EchoIntervals.Length;
                    ArenaHooks.Set(world, h => { h.SandboxEchoIntervalIndex = ((h.SandboxEchoIntervalIndex + forward) % choices + choices) % choices; return h; });
                    break;
                case Tool.Graze:
                    int grazeModes = ArenaGrazeTuning.ModeNames.Length;
                    ArenaFeatures.Set(world, f => { f.SandboxGraze = (ArenaGrazeMode)((((int)f.SandboxGraze + forward) % grazeModes + grazeModes) % grazeModes); return f; });
                    break;
                case Tool.Wreckage: ArenaFeatures.Set(world, f => { f.SandboxWreckage = !f.SandboxWreckage; return f; }); break;
                case Tool.Wave:
                    int wave = ArenaSandboxTools.SetWave(world, ArenaSandboxTools.CurrentWave(world) + forward);
                    ArenaSandboxTools.SetStatus(ref sandbox, $"WAVE {wave}");
                    break;
            }
        }

        internal static string ToolLabel(Tool tool) => tool switch
        {
            Tool.SpawnCount => "SPAWN COUNT",
            Tool.SpawnAt => "SPAWN AT",
            Tool.HardMode => "HARD MODE BOSSES",
            Tool.ChooseSpawn => "CHOOSE ENEMY OR BOSS",
            Tool.Invincible => "INVINCIBLE",
            Tool.NoCooldowns => "NO COOLDOWNS",
            Tool.RefillHealth => "REFILL HEALTH",
            Tool.Recharge => "RECHARGE NOW",
            Tool.FreezeEnemies => "FREEZE ENEMIES",
            Tool.ClearHostiles => "CLEAR ENEMIES AND SHOTS",
            Tool.NextPhase => "NEXT BOSS PHASE",
            Tool.HookShape => "CLOSE THE SHAPE",
            Tool.HookEchoes => "ECHOES",
            Tool.EchoEvery => "CLASSIC ECHO EVERY",
            Tool.EchoMode => "ECHO MODE",
            Tool.HookRewrite => "REWRITE",
            Tool.Graze => "GRAZE",
            Tool.Wreckage => "WRECKAGE",
            _ => "WAVE"
        };

        internal static string ToolDetail(Tool tool) => tool switch
        {
            Tool.SpawnCount => "How many of an enemy one pick spawns. Bosses always come one at a time.",
            Tool.SpawnAt => "AWAY FROM YOU: random spots clear of your ship, like a wave. CURSOR: pick an enemy, then place each batch in the arena (a controller places ahead of the ship). Sweepers always take edge lanes.",
            Tool.HardMode => "Bosses spawned from now on use their HARD MODE version (what Arcade uses from its second boss loop). Starts OFF.",
            Tool.ChooseSpawn => "Every enemy design and every boss.",
            Tool.Invincible => "You take no damage. Hits still land.",
            Tool.NoCooldowns => "Ability and dash recharge instantly; the secondary fires up to 10 times a second. The primary keeps its fire rate.",
            Tool.RefillHealth => "Back to full health.",
            Tool.Recharge => "Secondary, ability and dash ready right now.",
            Tool.FreezeEnemies => "Enemies and bosses stop moving and attacking. Shots already in the air keep flying.",
            Tool.ClearHostiles => "Removes every enemy, boss, queued spawn, hostile shot and boss telegraph. No score or experience.",
            Tool.NextPhase => "Moves the boss on to its next phase now. A phase that ends at a health mark drops the boss to that mark.",
            Tool.HookShape => "Prototype. Your trail is a line: cross it to close a shape. Enemies inside are destroyed, bosses take heavy damage, enemy shots inside vanish. Getting hit breaks the trail.",
            Tool.HookEchoes => "Prototype. Your recent flying comes back as a ghost echo of your ship. What it does depends on ECHO MODE.",
            Tool.EchoMode => "EARNED (default): 10 kills without a hit earn one ghost that loops your last 10 s, shooting at half damage, until you are hit. WAKE: every 8 s a ghost flies your last 7 s again without shooting; it hurts enemies it passes through and erases enemy shots. CLASSIC: the original (timed, shooting, up to 3).",
            Tool.EchoEvery => "CLASSIC mode only: how often an echo spawns, and how long a stretch it replays.",
            Tool.HookRewrite => "Prototype. Hold REWRITE next to an enemy to switch it to your side; healthier enemies take longer. It keeps fighting the way it did, for you. Up to 3 at once, and they wear out.",
            Tool.Graze => "Prototype. Enemy shots that pass close without hitting fill the pips under your ship; dashing through a shot fills 2. A full row fires on its own. PULSE (default): clears every enemy shot and hurts enemies near you. OVERDRIVE: faster weapons for 6 s.",
            Tool.Wreckage => "Prototype. A destroyed enemy leaves its hollow outline for 8 s. Enemy shots stop on it (it shatters after 4), your shots and your ship pass through, enemies steer round it.",
            _ => "The wave counter (HUD and music). Waves do not run in the sandbox."
        };

        private static void ToolValue(World world, ArenaDebugSandboxComponent sandbox, Tool tool, out UISettingKind kind, out float value, out string text, out bool disabled)
        {
            value = 0f; text = string.Empty; disabled = false;
            switch (tool)
            {
                case Tool.SpawnCount: kind = UISettingKind.Choice; text = $"x{ArenaSandboxTools.SpawnCount(sandbox)}"; break;
                case Tool.SpawnAt: kind = UISettingKind.Choice; text = sandbox.SpawnAtCursor ? "CURSOR" : "AWAY FROM YOU"; break;
                case Tool.HardMode: kind = UISettingKind.Toggle; value = sandbox.HardMode ? 1f : 0f; text = sandbox.HardMode ? "ON" : "OFF"; break;
                case Tool.Invincible: kind = UISettingKind.Toggle; value = sandbox.Invincible ? 1f : 0f; text = sandbox.Invincible ? "ON" : "OFF"; break;
                case Tool.NoCooldowns: kind = UISettingKind.Toggle; value = sandbox.NoCooldowns ? 1f : 0f; text = sandbox.NoCooldowns ? "ON" : "OFF"; break;
                case Tool.FreezeEnemies: kind = UISettingKind.Toggle; value = sandbox.FreezeEnemies ? 1f : 0f; text = sandbox.FreezeEnemies ? "ON" : "OFF"; break;
                case Tool.Wave: kind = UISettingKind.Choice; text = $"WAVE {ArenaSandboxTools.CurrentWave(world)}"; break;
                case Tool.HookShape:
                    bool shapeOn = ArenaHooks.TryGet(world, out _, out var shapeHooks) && shapeHooks.SandboxShape;
                    kind = UISettingKind.Toggle; value = shapeOn ? 1f : 0f; text = shapeOn ? "ON" : "OFF"; break;
                case Tool.HookEchoes:
                    bool echoesOn = ArenaHooks.TryGet(world, out _, out var echoHooks) && echoHooks.SandboxEchoes;
                    kind = UISettingKind.Toggle; value = echoesOn ? 1f : 0f; text = echoesOn ? "ON" : "OFF"; break;
                case Tool.HookRewrite:
                    bool rewriteOn = ArenaHooks.TryGet(world, out _, out var rewriteHooks) && rewriteHooks.SandboxRewrite;
                    kind = UISettingKind.Toggle; value = rewriteOn ? 1f : 0f; text = rewriteOn ? "ON" : "OFF"; break;
                case Tool.EchoMode:
                    kind = UISettingKind.Choice;
                    text = ArenaHookTuning.EchoModeNames[Math.Clamp((int)ArenaHooks.EchoMode(world), 0, ArenaHookTuning.EchoModeNames.Length - 1)]; break;
                case Tool.EchoEvery:
                    ArenaHooks.TryGet(world, out _, out var everyHooks);
                    kind = UISettingKind.Choice;
                    disabled = everyHooks.EchoMode != ArenaEchoMode.Classic;
                    text = $"{ArenaHookTuning.EchoIntervals[Math.Clamp(everyHooks.SandboxEchoIntervalIndex, 0, ArenaHookTuning.EchoIntervals.Length - 1)]:0} S"; break;
                case Tool.Graze:
                    kind = UISettingKind.Choice;
                    ArenaFeatures.TryGet(world, out _, out var grazeFeatures);
                    text = ArenaGrazeTuning.ModeNames[Math.Clamp((int)grazeFeatures.SandboxGraze, 0, ArenaGrazeTuning.ModeNames.Length - 1)]; break;
                case Tool.Wreckage:
                    bool wreckOn = ArenaFeatures.TryGet(world, out _, out var wreckFeatures) && wreckFeatures.SandboxWreckage;
                    kind = UISettingKind.Toggle; value = wreckOn ? 1f : 0f; text = wreckOn ? "ON" : "OFF"; break;
                case Tool.ChooseSpawn: kind = UISettingKind.Link; text = "OPEN  >"; break;
                case Tool.RefillHealth: kind = UISettingKind.Link; text = "REFILL"; break;
                case Tool.Recharge: kind = UISettingKind.Link; text = "RECHARGE"; break;
                case Tool.ClearHostiles: kind = UISettingKind.Link; text = "CLEAR"; break;
                default:
                    kind = UISettingKind.Link; text = "SKIP";
                    disabled = !world.Query<ArenaBossComponent>().Any(e => !(world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead));
                    break;
            }
        }

        /// <summary>Fills the menu component for the open page (every frame, so toggles always show their real state).</summary>
        private static void FillMenu(World world, ref UISelectionMenuComponent menu, ArenaDebugSandboxComponent sandbox)
        {
            menu.SelectedIndex = sandbox.Selection;
            menu.ShowControls = false; // hints come from menu.Hints (the generic F/ESC row did not match the sandbox keys)
            menu.HorizontalLayout = false;
            menu.GridColumns = 0;
            menu.UseLoadoutLayout = false;
            menu.UseUpgradeTableLayout = false;
            menu.UseSettingsLayout = false;
            menu.SettingKinds = Array.Empty<UISettingKind>();
            menu.SettingValues = Array.Empty<float>();
            menu.SettingValueLabels = Array.Empty<string>();
            menu.SettingDisabled = Array.Empty<bool>();
            menu.SettingSections = Array.Empty<string>();
            menu.StatusText = null;
            menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
            menu.EntryPreviewColors = Array.Empty<Color>();
            menu.EntryPreviewIcons = Array.Empty<UIPreviewIcon>();
            menu.EntryCurrentRanks = Array.Empty<int>();
            menu.EntryMaxRanks = Array.Empty<int>();
            menu.EntryOfferedRanks = Array.Empty<int>();
            menu.EntryRare = Array.Empty<bool>();
            menu.Kicker = "SANDBOX";
            if (sandbox.Page == HubPage)
            {
                menu.Title = "TOOLS"; menu.Hints = new[] { UIKeyHints.Confirm("OPEN"), UIKeyHints.Key("M", "Y", "CLOSE") };
                menu.Entries = HubEntries;
                menu.Details = new[]
                {
                    "Enemies and bosses: how many, where, Hard Mode.",
                    "Invincible, no cooldowns, refill health, recharge now.",
                    "Inspect and change every in-run upgrade rank.",
                    "Swap equipped weapons and abilities while testing.",
                    "Freeze enemies, clear the arena, next boss phase, wave number.",
                    "Prototype gameplay hooks: CLOSE THE SHAPE and ECHOES."
                };
            }
            else if (IsToolPage(sandbox.Page))
            {
                var tools = ToolRows(sandbox.Page);
                menu.Title = sandbox.Page == SpawnPage ? "SPAWN" : sandbox.Page == PlayerPage ? "PLAYER" : sandbox.Page == HooksPage ? "HOOKS" : "ARENA";
                menu.UseSettingsLayout = true;
                menu.Entries = tools.Select(ToolLabel).ToArray();
                menu.Details = tools.Select(ToolDetail).ToArray();
                menu.SettingSections = ToolSections(sandbox.Page);
                menu.SettingKinds = new UISettingKind[tools.Length];
                menu.SettingValues = new float[tools.Length];
                menu.SettingValueLabels = new string[tools.Length];
                menu.SettingDisabled = new bool[tools.Length];
                for (int i = 0; i < tools.Length; i++)
                {
                    ToolValue(world, sandbox, tools[i], out var kind, out var value, out var text, out var disabled);
                    menu.SettingKinds[i] = kind; menu.SettingValues[i] = value; menu.SettingValueLabels[i] = text; menu.SettingDisabled[i] = disabled;
                }
                menu.StatusText = sandbox.StatusTime > 0f ? sandbox.Status : null;
                menu.Hints = new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("ADJUST"), UIKeyHints.Confirm("USE"), SandboxBack() };
            }
            else if (sandbox.Page == SpawnGridPage)
            {
                menu.Title = "ENEMIES AND BOSSES";
                bool placing = sandbox.SpawnAtCursor;
                menu.Hints = new[] { UIKeyHints.Confirm(placing ? "PLACE" : "SPAWN"), SandboxBack() };
                string[] all = Enum.GetNames(typeof(ArenaEnemyRole)).Select(name => name.ToUpperInvariant()).ToArray();
                int bossCount = ArenaBossSystem.BossCount;
                menu.Entries = all.Concat(Enumerable.Range(0, bossCount).Select(i => ArenaBossArchetypes.Boss((ArenaBossKind)i).Name)).ToArray();
                menu.EntryPreviewShapes = new UIPreviewShape[all.Length + bossCount];
                menu.EntryPreviewColors = new Color[all.Length + bossCount];
                for (int i = 0; i < all.Length; i++) { var definition = ArenaArchetypes.Enemy((ArenaEnemyRole)i); menu.EntryPreviewShapes[i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[i] = definition.Color; }
                for (int i = 0; i < bossCount; i++) { var definition = ArenaBossArchetypes.Boss((ArenaBossKind)i); menu.EntryPreviewShapes[all.Length + i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[all.Length + i] = definition.Color; }
                menu.Details = Array.Empty<string>();
                menu.GridColumns = UIMenuGeometry.SandboxSpawnColumns;
                // The options in force, beside the title (set on the SPAWN page).
                menu.Kicker = $"SANDBOX  x{ArenaSandboxTools.SpawnCount(sandbox)} {(placing ? "AT CURSOR" : "AWAY FROM YOU")}{(sandbox.HardMode ? "  HARD BOSSES" : "")}";
            }
            else if (sandbox.Page == UpgradesPage)
            {
                menu.Title = "RUN UPGRADES"; menu.Hints = new[] { UIKeyHints.Horizontal("RANK"), SandboxBack() };
                var upgrades = Enum.GetValues(typeof(ArenaUpgradeKind)).Cast<ArenaUpgradeKind>().ToArray();
                Entity player = null;
                foreach (var candidate in world.Query<PlayerComponent, ArenaWeaponComponent>()) { player = candidate; break; }
                menu.Entries = upgrades.Select(ArenaProgressionSystem.UpgradeName).ToArray();
                menu.Details = upgrades.Select(ArenaProgressionSystem.UpgradeDescription).ToArray();
                menu.EntryPreviewShapes = upgrades.Select(ArenaProgressionSystem.UpgradePreview).ToArray();
                menu.EntryPreviewColors = upgrades.Select(ArenaProgressionSystem.UpgradeColor).ToArray();
                menu.EntryCurrentRanks = upgrades.Select(upgrade => UpgradeRank(world, player, upgrade)).ToArray();
                menu.EntryPreviewIcons = upgrades.Select(upgrade => ArenaUpgradeIcons.Icon(upgrade, UpgradeRank(world, player, upgrade))).ToArray();
                menu.EntryMaxRanks = upgrades.Select(ArenaProgressionSystem.UpgradeMaxRank).ToArray();
                menu.EntryRare = upgrades.Select(ArenaProgressionSystem.IsRareUpgrade).ToArray();
                menu.UseUpgradeTableLayout = true;
            }
            else if (sandbox.Page == LoadoutPage)
            {
                menu.Title = "LOADOUT"; menu.Hints = new[] { UIKeyHints.Confirm("OPEN"), SandboxBack() };
                menu.Entries = new[] { "PRIMARY WEAPON", "SECONDARY WEAPON", "ABILITY" };
                menu.Details = new[] { "Swap the right-trigger weapon.", "Swap the left-trigger weapon.", "Swap the right-bumper ability." };
            }
            else if (sandbox.Page == PrimaryPage || sandbox.Page == SecondaryPage)
            {
                bool primary = sandbox.Page == PrimaryPage;
                var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                menu.Title = primary ? "PRIMARY WEAPON" : "SECONDARY WEAPON"; menu.Hints = new[] { UIKeyHints.Confirm("EQUIP"), SandboxBack() };
                menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                menu.GridColumns = 3;
            }
            else
            {
                var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                menu.Title = "ABILITY"; menu.Hints = new[] { UIKeyHints.Confirm("EQUIP"), SandboxBack() };
                menu.Entries = abilities.Select(a => ArenaLoadouts.Ability(a).Name).ToArray();
                menu.Details = abilities.Select(a => ArenaLoadouts.Ability(a).Description).ToArray();
                menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                menu.GridColumns = 3;
            }
        }

        /// <summary>The SPAWN AT CURSOR marker: shown while placing, in the placed enemy's colour and size.</summary>
        private static void UpdateCursor(World world, ArenaDebugSandboxComponent sandbox, bool live, MouseState mouse)
        {
            bool visible = live && sandbox.Placing && !sandbox.MenuOpen;
            foreach (var entity in world.Query<ArenaSandboxCursorComponent, PositionComponent>().ToList())
            {
                var cursor = world.GetComponent<ArenaSandboxCursorComponent>(entity);
                cursor.Visible = visible;
                if (visible)
                {
                    var definition = ArenaArchetypes.Enemy((ArenaEnemyRole)Math.Clamp(sandbox.PlacingIndex, 0, Enum.GetValues(typeof(ArenaEnemyRole)).Length - 1));
                    cursor.Radius = Math.Max(14f, definition.Size.Length() * .55f);
                    cursor.Color = definition.Color;
                    var position = world.GetComponent<PositionComponent>(entity);
                    position.Value = ArenaSandboxTools.PlacementPoint(world, mouse.Position, InputDeviceTracker.IsGamepad);
                    world.AddComponent(entity, position);
                }
                world.AddComponent(entity, cursor);
            }
        }

        /// <summary>HUD chips for what is on right now, the last tool result, and the keys while placing.</summary>
        private static void UpdateTags(World world, ArenaDebugSandboxComponent sandbox, bool live)
        {
            foreach (var entity in world.Query<UIStatusTagRowComponent, ArenaSandboxTagsComponent>().ToList())
            {
                var row = world.GetComponent<UIStatusTagRowComponent>(entity);
                row.Position = VectorHudLayout.SandboxTagsAt(ArenaWorld.PlayerMaxHealth(world)); // under the health readout, however tall
                // Over live play only: with the menu open, its rows show the same state (and the panel would cover the chips).
                row.Visible = live && !sandbox.MenuOpen;
                var tags = new List<string>(); var colors = new List<Color>();
                if (live)
                {
                    tags.Add("SANDBOX"); colors.Add(new Color(170, 186, 206));
                    if (sandbox.Invincible) { tags.Add("INVINCIBLE"); colors.Add(new Color(255, 214, 114)); }
                    if (sandbox.NoCooldowns) { tags.Add("NO COOLDOWNS"); colors.Add(new Color(126, 229, 246)); }
                    if (sandbox.FreezeEnemies) { tags.Add("ENEMIES FROZEN"); colors.Add(new Color(135, 218, 255)); }
                    if (ArenaHooks.IsShapeOn(world)) { tags.Add("CLOSE THE SHAPE"); colors.Add(ArenaHookTuning.ShapeColor); }
                    if (ArenaHooks.IsEchoesOn(world)) { tags.Add("ECHOES " + ArenaHookTuning.EchoModeNames[(int)ArenaHooks.EchoMode(world)]); colors.Add(ArenaHookTuning.EchoColor); }
                    if (ArenaRewrite.IsOn(world)) { tags.Add("REWRITE"); colors.Add(ArenaRewriteTuning.AllyColor); }
                    if (ArenaFeatures.GrazeMode(world) != ArenaGrazeMode.Off) { tags.Add("GRAZE " + ArenaGrazeTuning.ModeNames[(int)ArenaFeatures.GrazeMode(world)]); colors.Add(ArenaGrazeTuning.GrazeColor); }
                    if (ArenaFeatures.IsWreckageOn(world)) { tags.Add("WRECKAGE"); colors.Add(new Color(196, 170, 210)); }
                    // The Arcade HUD's HARD MODE tag is for the second boss loop only, so the sandbox toggle gets its own chip.
                    if (sandbox.HardMode) { tags.Add("HARD BOSSES"); colors.Add(new Color(255, 96, 92)); }
                    if (sandbox.Placing && !sandbox.MenuOpen)
                    {
                        string name = ((ArenaEnemyRole)sandbox.PlacingIndex).ToString().ToUpperInvariant();
                        tags.Add($"PLACING {name} x{ArenaSandboxTools.SpawnCount(sandbox)}"); colors.Add(ArenaArchetypes.Enemy((ArenaEnemyRole)sandbox.PlacingIndex).Color);
                    }
                }
                row.Tags = tags.ToArray();
                row.Colors = colors.ToArray();
                row.Note = live && sandbox.StatusTime > 0f && !sandbox.MenuOpen ? sandbox.Status : null;
                row.Hints = !live || sandbox.MenuOpen ? Array.Empty<UIKeyHint>()
                    : sandbox.Placing ? new[] { UIKeyHints.Key("CLICK", "A", "PLACE"), UIKeyHints.Key("DEL", "B", "STOP"), UIKeyHints.Key("M", "Y", "TOOLS") }
                    : new[] { UIKeyHints.Key("M", "Y", "TOOLS") };
                world.AddComponent(entity, row);
            }
        }

        /// <summary>The sandbox menu only shows (and takes input) over live sandbox gameplay: not over the home screen,
        /// the pause menu, a game over or level-up cards.</summary>
        internal static bool IsSandboxMenuAllowed(World world) =>
            !ArenaMetaSystem.IsHomeOpen(world) && !ArenaPauseSystem.IsPaused(world) && !ArenaRunSystem.IsGameOver(world) && !ArenaProgressionSystem.IsUpgradeOpen(world);

        /// <summary>Ends the sandbox (and closes its menu) once the home screen is open for real. True if it ended.</summary>
        internal static bool LeaveIfHome(World world, Entity state, ref ArenaDebugSandboxComponent sandbox)
        {
            if (!sandbox.Active || !ArenaMetaSystem.IsHomeOpen(world) || ArenaMetaSystem.OpenedSettingsFromPause) return false;
            sandbox.Active = false; sandbox.MenuOpen = false; sandbox.Page = 0; sandbox.Selection = 0;
            ArenaSandboxTools.ResetTools(ref sandbox);
            world.AddComponent(state, sandbox);
            ArenaSandboxTools.Apply(world, sandbox); // undo the toggles now (invulnerability, cooldowns, frozen enemies)
            if (world.TryGetComponent<ArenaDebugComponent>(state, out var debug)) { debug.Enabled = false; world.AddComponent(state, debug); }
            return true;
        }

        private static UIKeyHint SandboxBack() => UIKeyHints.Key("DEL", "B", "BACK");

        /// <summary>Pointer hit-test on the sandbox menu: the same UIMenuGeometry rectangles the overlay draws.</summary>
        internal static int FindDebugPointerSelection(ArenaDebugSandboxComponent sandbox, int count, Point point)
        {
            var bounds = UIMenuGeometry.SandboxPanel;
            if (!bounds.Contains(point)) return -1;
            return sandbox.Page switch
            {
                HubPage or LoadoutPage => UIMenuGeometry.FindListRow(bounds, count, point),
                SpawnGridPage => UIMenuGeometry.FindGridCard(bounds, count, UIMenuGeometry.SandboxSpawnColumns, point),
                UpgradesPage => UIMenuGeometry.FindUpgradeTableRow(bounds, sandbox.Selection, count, point),
                SpawnPage or PlayerPage or ArenaPage or HooksPage => UIMenuGeometry.FindSettingsRow(bounds, ToolSections(sandbox.Page), count, point),
                _ => UIMenuGeometry.FindGridCard(bounds, count, 3, point),
            };
        }

        private static UIPreviewShape ToPreviewShape(ArenaGlyphType glyph) => glyph switch
        {
            ArenaGlyphType.Triangle => UIPreviewShape.Triangle,
            ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => UIPreviewShape.Diamond,
            ArenaGlyphType.Octagon => UIPreviewShape.Octagon,
            ArenaGlyphType.Circle => UIPreviewShape.Circle,
            ArenaGlyphType.Pentagon => UIPreviewShape.Pentagon,
            ArenaGlyphType.Hexagon => UIPreviewShape.Hexagon,
            ArenaGlyphType.Plus => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        private static int UpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            return player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length
                ? ranks.Ranks[(int)upgrade] : 0;
        }

        private static UIPreviewShape WeaponPreview(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.BurstShot => UIPreviewShape.TripleDot,
            ArenaLoadoutWeapon.Splitter => UIPreviewShape.Bullseye,
            _ => UIPreviewShape.Octagon
        };

        private static UIPreviewShape AbilityPreview(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield or ArenaLoadoutAbility.TimeSlow => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle,
            ArenaLoadoutAbility.Blink or ArenaLoadoutAbility.PhaseDash => UIPreviewShape.Diamond,
            ArenaLoadoutAbility.Drone => UIPreviewShape.Pentagon,
            ArenaLoadoutAbility.Decoy => UIPreviewShape.RoundedSquare,
            ArenaLoadoutAbility.Repulse => UIPreviewShape.Circle,
            _ => UIPreviewShape.Triangle
        };

        private static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new Color(255, 142, 97),
            ArenaLoadoutAbility.Freeze => new Color(135, 218, 255),
            ArenaLoadoutAbility.Shield => new Color(113, 169, 255),
            ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235),
            ArenaLoadoutAbility.DashBurst => new Color(255, 173, 83),
            ArenaLoadoutAbility.PhaseDash => new Color(126, 229, 246),
            ArenaLoadoutAbility.Blink => new Color(213, 169, 255),
            ArenaLoadoutAbility.Overdrive => new Color(255, 211, 112),
            ArenaLoadoutAbility.Repulse => new Color(255, 150, 118),
            ArenaLoadoutAbility.Decoy => new Color(194, 142, 239),
            ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246),
            ArenaLoadoutAbility.Drone => new Color(135, 218, 255),
            ArenaLoadoutAbility.MissileBarrage => new Color(255, 150, 105),
            _ => new Color(247, 230, 183)
        };
    }
}
