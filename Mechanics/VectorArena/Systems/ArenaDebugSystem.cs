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
    public class ArenaDebugSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;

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
            if (live)
            {
                bool menuToggle = (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M)) ||
                    (gamePad.IsConnected && gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
                if (menuToggle) { sandboxState.MenuOpen = !sandboxState.MenuOpen; sandboxState.Selection = 0; world.AddComponent(state, sandboxState); }
                if (sandboxState.MenuOpen)
                {
                    int roleCount = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
                    int count = sandboxState.Page == 0 ? 3 : sandboxState.Page == 1 ? roleCount + ArenaBossSystem.BossCount : sandboxState.Page == 2 ? Enum.GetValues(typeof(ArenaUpgradeKind)).Length : sandboxState.Page == 3 ? 3 : sandboxState.Page == 4 || sandboxState.Page == 5 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : Enum.GetValues(typeof(ArenaLoadoutAbility)).Length;
                    int step = sandboxState.Page == 1 ? UIMenuGeometry.SandboxSpawnColumns : sandboxState.Page >= 4 ? 3 : 1;
                    int mouseSelection = FindDebugPointerSelection(sandboxState, count, UIScaling.MenuPointer(new Point(mouse.X, mouse.Y)));
                    // Hover selects only when the pointer moves (the upgrade table scrolls under a resting cursor); a click always picks what is under it.
                    bool clickedRow = mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && mouseSelection >= 0;
                    if (mouseSelection >= 0 && (mouse.Position != _previousMouse.Position || clickedRow)) sandboxState.Selection = mouseSelection;
                    if ((keyboard.IsKeyDown(Keys.Down) && _previousKeyboard.IsKeyUp(Keys.Down)) || (gamePad.DPad.Down == ButtonState.Pressed && _previousGamePad.DPad.Down == ButtonState.Released)) sandboxState.Selection = (sandboxState.Selection + step) % count;
                    if ((keyboard.IsKeyDown(Keys.Up) && _previousKeyboard.IsKeyUp(Keys.Up)) || (gamePad.DPad.Up == ButtonState.Pressed && _previousGamePad.DPad.Up == ButtonState.Released)) sandboxState.Selection = (sandboxState.Selection + count - step) % count;
                    bool right = (keyboard.IsKeyDown(Keys.Right) && _previousKeyboard.IsKeyUp(Keys.Right)) || (gamePad.DPad.Right == ButtonState.Pressed && _previousGamePad.DPad.Right == ButtonState.Released);
                    bool left = (keyboard.IsKeyDown(Keys.Left) && _previousKeyboard.IsKeyUp(Keys.Left)) || (gamePad.DPad.Left == ButtonState.Pressed && _previousGamePad.DPad.Left == ButtonState.Released);
                    if (sandboxState.Page == 1 && right) sandboxState.Selection = (sandboxState.Selection + 1) % count;
                    if (sandboxState.Page == 1 && left) sandboxState.Selection = (sandboxState.Selection + count - 1) % count;
                    bool accept = (keyboard.IsKeyDown(Keys.Enter) && _previousKeyboard.IsKeyUp(Keys.Enter)) || (gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released) ||
                                  (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && mouseSelection >= 0);
                    bool back = (keyboard.IsKeyDown(Keys.Back) && _previousKeyboard.IsKeyUp(Keys.Back)) || (keyboard.IsKeyDown(Keys.Delete) && _previousKeyboard.IsKeyUp(Keys.Delete)) || (gamePad.Buttons.B == ButtonState.Pressed && _previousGamePad.Buttons.B == ButtonState.Released);
                    if (back) { sandboxState.Page = sandboxState.Page >= 4 ? 3 : 0; sandboxState.Selection = 0; }
                    else if (accept && sandboxState.Page == 0) { sandboxState.Page = sandboxState.Selection + 1; sandboxState.Selection = 0; }
                    else if (accept && sandboxState.Page == 1)
                    {
                        int index = sandboxState.Selection;
                        if (index < Enum.GetValues(typeof(ArenaEnemyRole)).Length)
                        {
                            Vector2 playerPosition = new Vector2(480, 270);
                            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = world.GetComponent<PositionComponent>(player).Value; break; }
                            ArenaRunSystem.SpawnEnemy(world, new Rectangle(0, 0, 960, 540), (ArenaEnemyRole)index, playerPosition);
                        }
                        else if (index < roleCount + ArenaBossSystem.BossCount)
                        {
                            ArenaBossSystem.Summon(world, new Rectangle(0, 0, 960, 540), (ArenaBossKind)(index - roleCount), ArenaHardMode.IsActive(world));
                        }
                    }
                    else if (sandboxState.Page == 2 && (left || right))
                    {
                        foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>())
                            ArenaProgressionSystem.ChangeUpgradeRank(world, player, (ArenaUpgradeKind)sandboxState.Selection, right ? 1 : -1);
                    }
                    else if (accept && sandboxState.Page == 3) { sandboxState.Page = sandboxState.Selection + 4; sandboxState.Selection = 0; }
                    else if (accept && (sandboxState.Page == 4 || sandboxState.Page == 5 || sandboxState.Page == 6))
                    {
                        foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>())
                        {
                            var loadout = world.GetComponent<ArenaLoadoutComponent>(player);
                            if (sandboxState.Page == 4) loadout.Primary = (ArenaLoadoutWeapon)sandboxState.Selection;
                            else if (sandboxState.Page == 5) loadout.Secondary = (ArenaLoadoutWeapon)sandboxState.Selection;
                            else loadout.Ability = (ArenaLoadoutAbility)sandboxState.Selection;
                            world.AddComponent(player, loadout);
                        }
                    }
                    world.AddComponent(state, sandboxState);
                }
            }
            foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaDebugMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity);
                menu.Visible = live && sandboxState.MenuOpen;
                menu.SelectedIndex = sandboxState.Selection;
                menu.ShowControls = false; // hints come from menu.Hints (the generic F/ESC row did not match the sandbox keys)
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseUpgradeTableLayout = false;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                menu.EntryPreviewIcons = Array.Empty<UIPreviewIcon>();
                menu.EntryCurrentRanks = Array.Empty<int>();
                menu.EntryMaxRanks = Array.Empty<int>();
                menu.EntryOfferedRanks = Array.Empty<int>();
                menu.EntryRare = Array.Empty<bool>();
                if (sandboxState.Page == 0)
                {
                    menu.Kicker = "SANDBOX"; menu.Title = "TOOLS"; menu.Hints = new[] { UIKeyHints.Confirm("OPEN"), UIKeyHints.Key("M", "Y", "CLOSE") };
                    menu.Entries = new[] { "ENEMIES + BOSSES", "RUN UPGRADES", "WEAPONS + ABILITIES" };
                    menu.Details = new[] { "Choose a hostile design or any boss to spawn in the arena.", "Inspect and change every in-run upgrade rank.", "Swap equipped weapons and abilities while testing." };
                }
                else if (sandboxState.Page == 1)
                {
                    menu.Kicker = "SANDBOX"; menu.Title = "ENEMIES AND BOSSES"; menu.Hints = new[] { UIKeyHints.Confirm("SPAWN"), SandboxBack() };
                    string[] all = Enum.GetNames(typeof(ArenaEnemyRole)).Select(name => name.ToUpperInvariant()).ToArray();
                    int bossCount = ArenaBossSystem.BossCount;
                    menu.Entries = all.Concat(Enumerable.Range(0, bossCount).Select(i => ArenaBossArchetypes.Boss((ArenaBossKind)i).Name)).ToArray();
                    menu.EntryPreviewShapes = new UIPreviewShape[all.Length + bossCount];
                    menu.EntryPreviewColors = new Color[all.Length + bossCount];
                    for (int i = 0; i < all.Length; i++) { var definition = ArenaArchetypes.Enemy((ArenaEnemyRole)i); menu.EntryPreviewShapes[i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[i] = definition.Color; }
                    for (int i = 0; i < bossCount; i++) { var definition = ArenaBossArchetypes.Boss((ArenaBossKind)i); menu.EntryPreviewShapes[all.Length + i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[all.Length + i] = definition.Color; }
                    menu.Details = Array.Empty<string>();
                    menu.GridColumns = UIMenuGeometry.SandboxSpawnColumns;
                }
                else if (sandboxState.Page == 2)
                {
                    menu.Kicker = "SANDBOX"; menu.Title = "RUN UPGRADES"; menu.Hints = new[] { SandboxBack() };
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
                    menu.ShowControls = false;
                }
                else if (sandboxState.Page == 3)
                {
                    menu.Kicker = "SANDBOX"; menu.Title = "LOADOUT TEST"; menu.Hints = new[] { UIKeyHints.Confirm("OPEN"), SandboxBack() };
                    menu.Entries = new[] { "PRIMARY WEAPON", "SECONDARY WEAPON", "ABILITY" };
                    menu.Details = new[] { "Swap the right-trigger weapon.", "Swap the left-trigger weapon.", "Swap the right-bumper ability." };
                }
                else if (sandboxState.Page == 4 || sandboxState.Page == 5)
                {
                    bool primary = sandboxState.Page == 4;
                    var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                    menu.Kicker = "SANDBOX"; menu.Title = primary ? "PRIMARY WEAPON" : "SECONDARY WEAPON"; menu.Hints = new[] { UIKeyHints.Confirm("EQUIP"), SandboxBack() };
                    menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                    menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                    menu.GridColumns = 3;
                }
                else
                {
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    menu.Kicker = "SANDBOX"; menu.Title = "ABILITY"; menu.Hints = new[] { UIKeyHints.Confirm("EQUIP"), SandboxBack() };
                    menu.Entries = abilities.Select(a => ArenaLoadouts.Ability(a).Name).ToArray();
                    menu.Details = abilities.Select(a => ArenaLoadouts.Ability(a).Description).ToArray();
                    menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                    menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                    menu.GridColumns = 3;
                }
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
                text.Text = debug.Enabled
                    ? $"DEBUG SANDBOX {(sandbox ? "ACTIVE" : "OVERLAY")}  |  M OPEN PANEL\nENTITIES {world.GetEntities().Count}  ENEMIES {enemies}  PROJECTILES {projectiles}  BEAMS {beams}\nEFFECTS  FREEZE {freezeFields}  BLACK HOLE {blackHoles}\nPAD {(gamePad.IsConnected ? "CONNECTED" : "NONE")}  AIM {gamePad.ThumbSticks.Right.X:0.00}, {-gamePad.ThumbSticks.Right.Y:0.00}\nTRIGGERS L {gamePad.Triggers.Left:0.00}  R {gamePad.Triggers.Right:0.00}"
                    : string.Empty;
                world.AddComponent(entity, text);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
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
            world.AddComponent(state, sandbox);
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
                0 or 3 => UIMenuGeometry.FindListRow(bounds, count, point),
                1 => UIMenuGeometry.FindGridCard(bounds, count, UIMenuGeometry.SandboxSpawnColumns, point),
                2 => UIMenuGeometry.FindUpgradeTableRow(bounds, sandbox.Selection, count, point),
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
