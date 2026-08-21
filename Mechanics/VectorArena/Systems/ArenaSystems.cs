using System;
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
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaInputSystem
    {
        private readonly Vector2 _screenCenter;

        public ArenaInputSystem(Vector2 screenSize)
        {
            _screenCenter = screenSize * 0.5f;
        }

        public void Update(World world)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var mouse = Mouse.GetState();
            foreach (var entity in world.Query<InputComponent, ArenaAimComponent>())
            {
                var input = world.GetComponent<InputComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (ArenaRunSystem.IsGameOver(world))
                {
                    input.Movement = Vector2.Zero;
                    world.AddComponent(entity, input);
                    continue;
                }
                Vector2 movement = Vector2.Zero;
                if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) movement.X -= 1f;
                if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) movement.X += 1f;
                if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) movement.Y -= 1f;
                if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) movement.Y += 1f;
                if (gamePad.IsConnected && gamePad.ThumbSticks.Left.LengthSquared() > 0.04f)
                    movement = new Vector2(gamePad.ThumbSticks.Left.X, -gamePad.ThumbSticks.Left.Y);
                input.Movement = movement;

                Vector2 controllerAim = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                // A connected controller owns aim. Do not let an off-screen mouse override its last stick direction.
                Vector2 nextAim = gamePad.IsConnected ? controllerAim : GetMouseAim(world, entity, mouse);
                float aimThreshold = gamePad.IsConnected ? 0.08f : 36f;
                if (nextAim.LengthSquared() > aimThreshold)
                {
                    nextAim.Normalize();
                    aim.Direction = nextAim;
                    aim.HasAim = true;
                }
                world.AddComponent(entity, input);
                world.AddComponent(entity, aim);
            }
        }

        private Vector2 GetMouseAim(World world, Entity player, MouseState mouse)
        {
            Vector2 mouseWorld = new Vector2(mouse.X, mouse.Y);
            foreach (var cameraEntity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(cameraEntity);
                mouseWorld = (mouseWorld / camera.Zoom) + camera.Position;
                break;
            }
            if (!world.TryGetComponent<PositionComponent>(player, out var position))
                return new Vector2(mouse.X, mouse.Y) - _screenCenter;
            Vector2 playerCenter = position.Value;
            if (world.TryGetComponent<ColliderComponent>(player, out var collider))
                playerCenter += new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return mouseWorld - playerCenter;
        }
    }

    public class ArenaMetaSystem
    {
        private static readonly string SavePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ECS-Base", "vector-arena-meta.json");
        private MouseState _previousMouse;

        public void Update(World world)
        {
            var mouse = Mouse.GetState();
            bool mouseClick = mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                if (!meta.Applied)
                {
                    Load(ref meta);
                    EnsureMenuHistory(ref meta);
                    ApplyToPlayer(world, meta);
                    meta.Applied = true;
                }
                if (meta.HomeOpen)
                {
                    var cursor = world.GetComponent<UISelectionCursorComponent>(entity);
                    var command = world.GetComponent<UISelectionCommandComponent>(entity);
                    int itemCount = meta.FrontEndScreen == 0 ? 6 : meta.FrontEndScreen == 1 ? 10 : meta.FrontEndScreen == 2 || meta.FrontEndScreen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : meta.FrontEndScreen == 3 || meta.FrontEndScreen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : meta.FrontEndScreen == 6 || meta.FrontEndScreen == 7 ? 3 : meta.FrontEndScreen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length : 5;
                    cursor.Count = itemCount;
                    int pointerSelection = FindPointerSelection(meta.FrontEndScreen, new Point(mouse.X, mouse.Y));
                    if (pointerSelection >= 0)
                    {
                        meta.MenuSelection = pointerSelection;
                        cursor.Index = pointerSelection;
                    }
                    else
                        meta.MenuSelection = meta.FrontEndScreen == 1 ? NavigateLoadout(meta.MenuSelection, command) : IsGridScreen(meta.FrontEndScreen) ? NavigateGrid(meta.MenuSelection, itemCount, GridColumns(meta.FrontEndScreen), command) : cursor.Index;
                    bool confirm = command.Confirm || (mouseClick && pointerSelection >= 0);
                    bool back = command.Cancel;
                    if (back)
                    {
                        PopMenuScreen(ref meta);
                        confirm = false;
                    }
                    if (meta.FrontEndScreen == 0)
                    {
                        if (confirm && meta.MenuSelection == 0) PushMenuScreen(ref meta, 1);
                        if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 7);
                        if (confirm && meta.MenuSelection == 3) PushMenuScreen(ref meta, 6);
                        if (confirm && meta.MenuSelection == 5)
                        {
                            meta.HomeOpen = false;
                            foreach (var debugEntity in world.Query<ArenaDebugComponent, ArenaDebugSandboxComponent>())
                            {
                                var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(debugEntity);
                                sandbox.Active = true;
                                world.AddComponent(debugEntity, sandbox);
                                var debug = world.GetComponent<ArenaDebugComponent>(debugEntity); debug.Enabled = true; world.AddComponent(debugEntity, debug);
                            }
                        }
                    }
                    else
                    {
                        if (meta.FrontEndScreen == 1)
                        {
                            if (confirm && meta.MenuSelection == 0) { meta.InventorySlot = 0; PushMenuScreen(ref meta, 2); }
                            if (confirm && meta.MenuSelection == 1) { meta.InventorySlot = 1; PushMenuScreen(ref meta, 2); }
                            if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 3);
                            if (confirm && meta.MenuSelection >= 3 && meta.MenuSelection <= 7) PushMenuScreen(ref meta, 4);
                            if (confirm && meta.MenuSelection == 8) PushMenuScreen(ref meta, 5);
                            if (confirm && meta.MenuSelection == 9) meta.HomeOpen = false;
                        }
                        else if (meta.FrontEndScreen == 2)
                        {
                            if (confirm) { if (meta.InventorySlot == 0) meta.PrimaryWeapon = (ArenaLoadoutWeapon)meta.MenuSelection; else meta.SecondaryWeapon = (ArenaLoadoutWeapon)meta.MenuSelection; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
                        }
                        else if (meta.FrontEndScreen == 3)
                        {
                            if (confirm) { meta.Ability = (ArenaLoadoutAbility)meta.MenuSelection; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
                        }
                        else if (meta.FrontEndScreen == 4)
                        {
                            if (confirm && (meta.UnlockedMetaMask & (1 << meta.MenuSelection)) != 0) meta.EquippedMetaMask ^= 1 << meta.MenuSelection;
                            if (confirm) ApplyToPlayer(world, meta);
                        }
                        else if (meta.FrontEndScreen == 5)
                        {
                            int price = 8 + meta.MenuSelection * 4;
                            if (confirm && (meta.UnlockedMetaMask & (1 << meta.MenuSelection)) == 0 && meta.Currency >= price)
                            { meta.Currency -= price; meta.UnlockedMetaMask |= 1 << meta.MenuSelection; Save(meta); }
                        }
                        else if (meta.FrontEndScreen == 6 && confirm)
                        {
                            if (meta.MenuSelection == 0) meta.FiltersEnabled = !meta.FiltersEnabled;
                            if (meta.MenuSelection == 1) meta.ReducedFlashing = !meta.ReducedFlashing;
                            if (meta.MenuSelection == 2) meta.UiScale = meta.UiScale >= 1.25f ? .9f : meta.UiScale + .1f;
                            ApplySettings(world, meta);
                            Save(meta);
                        }
                        else if (meta.FrontEndScreen == 7 && confirm)
                        {
                            PushMenuScreen(ref meta, meta.MenuSelection == 0 ? 8 : meta.MenuSelection == 1 ? 9 : 10);
                        }
                    }
                    cursor.Index = meta.MenuSelection;
                    cursor.Count = meta.FrontEndScreen == 0 ? 6 : meta.FrontEndScreen == 1 ? 10 : meta.FrontEndScreen == 2 || meta.FrontEndScreen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : meta.FrontEndScreen == 3 || meta.FrontEndScreen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : meta.FrontEndScreen == 6 || meta.FrontEndScreen == 7 ? 3 : meta.FrontEndScreen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length : 5;
                    world.AddComponent(entity, cursor);
                }
                if (ArenaRunSystem.IsGameOver(world) && !meta.RunRewarded)
                {
                    int reward = 2;
                    foreach (var run in world.Query<ArenaRunComponent>())
                    {
                        reward += world.GetComponent<ArenaRunComponent>(run).Wave + world.GetComponent<ArenaRunComponent>(run).Kills / 8;
                        if (world.TryGetComponent<ArenaStyleChainComponent>(run, out var chain)) reward += chain.Peak / 10;
                    }
                    meta.Currency += reward;
                    meta.LastRunReward = reward;
                    meta.RunRewarded = true;
                    Save(meta);
                }
                world.AddComponent(entity, meta);
                world.AddComponent(entity, new UnlockStateComponent(meta.UnlockedMetaMask, meta.EquippedMetaMask));
                var screen = world.GetComponent<UIScreenComponent>(entity);
                screen.Visible = meta.HomeOpen;
                world.AddComponent(entity, screen);
            }
            foreach (var entity in world.Query<UIHeartsComponent>())
            {
                var hearts = world.GetComponent<UIHeartsComponent>(entity);
                hearts.Visible = !IsHomeOpen(world);
                world.AddComponent(entity, hearts);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaHomeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaHomeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen == 1;
                menu.Title = $"ARCADE LOADOUT // META CORE {meta.Currency}";
                menu.Entries = new[] { meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString(), MetaLabel(meta, 0, "FIRE CIRCUIT"), MetaLabel(meta, 1, "HULL PLATING"), MetaLabel(meta, 2, "BOMB CELL"), MetaLabel(meta, 3, "RAY CAPACITOR"), MetaLabel(meta, 4, "DASH CORE"), "SHOP", "BEGIN ENDLESS RUN" };
                menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Spend Meta Core on permanent upgrades.", "Launch this endless run." };
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = true;
                menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.None, UIPreviewShape.None };
                menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), Color.White, Color.White };
                world.AddComponent(entity, menu);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaInventoryMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen >= 2 && meta.FrontEndScreen <= 10;
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseShopLayout = false;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                if (meta.FrontEndScreen == 2)
                {
                    menu.Title = meta.InventorySlot == 0 ? "PRIMARY WEAPON INVENTORY" : "SECONDARY WEAPON INVENTORY";
                    var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                    menu.Entries = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Color).ToArray();
                }
                else if (meta.FrontEndScreen == 3)
                {
                    menu.Title = "ABILITY INVENTORY";
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    menu.Entries = abilities.Select(ability => ArenaLoadouts.Ability(ability).Name).ToArray();
                    menu.Details = abilities.Select(ability => ArenaLoadouts.Ability(ability).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                    menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                }
                else if (meta.FrontEndScreen == 4)
                {
                    menu.Title = "META INVENTORY";
                    menu.Entries = new[] { MetaLabel(meta, 0, "FIRE CIRCUIT"), MetaLabel(meta, 1, "HULL PLATING"), MetaLabel(meta, 2, "BOMB CELL"), MetaLabel(meta, 3, "RAY CAPACITOR"), MetaLabel(meta, 4, "DASH CORE") };
                    menu.Details = new[] { "A equips or unequips unlocked upgrades.", "", "", "", "" };
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle };
                    menu.EntryPreviewColors = new[] { new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213) };
                }
                else if (meta.FrontEndScreen == 5)
                {
                    menu.Title = $"META CORE {meta.Currency}";
                    menu.Entries = new[] { "FIRE CIRCUIT", "HULL PLATING", "BOMB CELL", "RAY CAPACITOR", "DASH CORE" };
                    menu.Details = new[] { "Faster primary weapon cadence.", "Increase maximum hull integrity.", "Improve bomb recharge and blast output.", "Shorten secondary ray recovery.", "Shorten dash recovery time." };
                    menu.GridColumns = 0;
                    menu.UseShopLayout = true;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle };
                    menu.EntryPreviewColors = new[] { new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213) };
                    menu.EntryCosts = new[] { 8, 12, 16, 20, 24 };
                    menu.EntryCurrentRanks = new[] { (meta.UnlockedMetaMask & 1) != 0 ? 1 : 0, (meta.UnlockedMetaMask & 2) != 0 ? 1 : 0, (meta.UnlockedMetaMask & 4) != 0 ? 1 : 0, (meta.UnlockedMetaMask & 8) != 0 ? 1 : 0, (meta.UnlockedMetaMask & 16) != 0 ? 1 : 0 };
                    menu.EntryMaxRanks = new[] { 1, 1, 1, 1, 1 };
                    menu.SideTitle = "CURRENT LOADOUT";
                    menu.SideDetails = $"PRIMARY  {meta.PrimaryWeapon}\nSECONDARY  {meta.SecondaryWeapon}\nABILITY  {meta.Ability}\n\nCORE  {meta.Currency}";
                }
                else if (meta.FrontEndScreen == 6)
                {
                    menu.Title = "SETTINGS";
                    menu.Entries = new[] { $"POST PROCESS // {(meta.FiltersEnabled ? "ON" : "OFF")}", $"REDUCED FLASHING // {(meta.ReducedFlashing ? "ON" : "OFF")}", $"UI SCALE // {meta.UiScale:0.0}x" };
                    menu.Details = new[] { "Toggle VECTOR's vignette and chromatic presentation filter.", "Reduce high-intensity flashes and camera feedback.", "Cycle the menu and HUD scale." };
                    menu.GridColumns = 0;
                }
                else if (meta.FrontEndScreen == 7)
                {
                    menu.Title = "CODEX";
                    menu.Entries = new[] { "ENEMIES", "WEAPONS", "ABILITIES" };
                    menu.Details = new[] { "Encountered combat profiles and boss records.", "Unlocked weapon forms and firing behavior.", "Unlocked ability modules and their effects." };
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Hexagon };
                    menu.EntryPreviewColors = new[] { new Color(241, 102, 115), new Color(146, 218, 246), new Color(178, 121, 235) };
                }
                else if (meta.FrontEndScreen == 8)
                {
                    menu.Title = "CODEX // ENEMIES";
                    menu.Entries = Enum.GetValues(typeof(ArenaEnemyRole)).Cast<ArenaEnemyRole>().Select(role => role.ToString().ToUpper()).ToArray();
                    menu.Details = new[] { "Pursues the player.", "Keeps pressure with direct fire.", "Slow, durable close-range threat.", "Fast pursuit unit.", "Fast long-range attacker.", "Breaks into smaller threats.", "Fires broad patterns while moving.", "Stationary accurate gun platform.", "Telegraphs and leaps toward the player.", "Arms before detonating in close range.", "Stationary crossfire hazard.", "Protects another enemy with a field.", "Maintains a dangerous line hazard.", "Circles the player while pursuing.", "Projects a protective enemy field.", "Ricochets when player shots knock it back." };
                    menu.GridColumns = 4;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Octagon, UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Diamond, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Circle, UIPreviewShape.Plus, UIPreviewShape.Pentagon, UIPreviewShape.Hexagon, UIPreviewShape.Pentagon, UIPreviewShape.Pentagon, UIPreviewShape.RoundedSquare };
                    menu.EntryPreviewColors = new[] { new Color(241, 102, 115), new Color(226, 104, 183), new Color(165, 105, 68), new Color(255, 142, 90), new Color(237, 96, 105), new Color(177, 116, 225), new Color(96, 210, 201), new Color(239, 208, 74), new Color(255, 104, 65), new Color(62, 105, 202), new Color(183, 54, 151), new Color(82, 163, 239), new Color(177, 100, 232), new Color(100, 212, 181), new Color(98, 191, 126), new Color(190, 194, 207) };
                }
                else if (meta.FrontEndScreen == 9)
                {
                    menu.Title = "CODEX // WEAPONS";
                    menu.Entries = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Circle, UIPreviewShape.Circle, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.Octagon };
                    menu.EntryPreviewColors = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Color).ToArray();
                }
                else
                {
                    menu.Title = "CODEX // ABILITIES";
                    menu.Entries = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().Select(ability => ArenaLoadouts.Ability(ability).Name).ToArray();
                    menu.Details = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().Select(ability => ArenaLoadouts.Ability(ability).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Hexagon, UIPreviewShape.Circle, UIPreviewShape.Triangle, UIPreviewShape.Triangle, UIPreviewShape.Diamond };
                    menu.EntryPreviewColors = new[] { new Color(255, 142, 97), new Color(135, 218, 255), new Color(113, 169, 255), new Color(178, 121, 235), new Color(247, 230, 183), new Color(255, 173, 83), new Color(126, 229, 246) };
                }
                world.AddComponent(entity, menu);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaMainMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen == 0;
                menu.Title = "VECTOR";
                menu.Entries = new[] { "ARCADE MODE", "STORY MODE // FUTURE", "CODEX", "SETTINGS", "EXIT", "SANDBOX" };
                menu.Details = new[] { "Build a loadout and begin an endless run.", "", "Discover enemies, weapons, abilities, and upgrades.", "", "", "Open the card-grid sandbox to spawn and test every enemy or boss." };
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.UseHomeLayout = true;
                world.AddComponent(entity, menu);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaEndRunTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                ArenaRunComponent run = default;
                foreach (var state in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(state); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaEndRunMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                ArenaRunComponent run = default;
                foreach (var state in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(state); break; }
                menu.Visible = run.IsGameOver;
                menu.Title = $"RUN COMPLETE // SCORE {run.Score}";
                menu.Entries = new[] { $"WAVE {run.Wave}   KILLS {run.Kills}", $"META CORE +{meta.LastRunReward}   TOTAL {meta.Currency}", "R / START  RUN AGAIN" };
                menu.Details = new[] { "", "Persistent currency has been saved.", "" };
                menu.SelectedIndex = 2;
                menu.ShowControls = false;
                world.AddComponent(entity, menu);
            }
            _previousMouse = mouse;
        }

        public static bool IsHomeOpen(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>()) return world.GetComponent<ArenaMetaProgressionComponent>(entity).HomeOpen;
            return false;
        }

        private static int NavigateLoadout(int selected, UISelectionCommandComponent command)
        {
            if (command.Left)
            {
                if (selected == 1) return 0; if (selected == 2) return 1;
                if (selected >= 4 && selected <= 7) return selected - 1;
                if (selected == 3) return 8;
            }
            if (command.Right)
            {
                if (selected == 0) return 1; if (selected == 1) return 2;
                if (selected >= 3 && selected <= 6) return selected + 1;
                if (selected == 8) return 3;
            }
            if (command.Down)
            {
                if (selected <= 2) return selected + 3;
                if (selected >= 3 && selected <= 8) return 9;
            }
            if (command.Up)
            {
                if (selected >= 3 && selected <= 5) return selected - 3;
                if (selected >= 6 && selected <= 7) return 2;
                if (selected == 8) return 0;
                if (selected == 9) return 5;
            }
            return selected;
        }

        private static void EnsureMenuHistory(ref ArenaMetaProgressionComponent meta)
        {
            if (meta.MenuHistory == null || meta.MenuHistory.Length == 0)
                meta.MenuHistory = new int[8];
            meta.MenuHistoryCount = Math.Clamp(meta.MenuHistoryCount, 0, meta.MenuHistory.Length);
        }

        private static void PushMenuScreen(ref ArenaMetaProgressionComponent meta, int nextScreen)
        {
            EnsureMenuHistory(ref meta);
            if (meta.FrontEndScreen == nextScreen) return;
            if (meta.MenuHistoryCount == meta.MenuHistory.Length)
                Array.Resize(ref meta.MenuHistory, meta.MenuHistory.Length * 2);
            meta.MenuHistory[meta.MenuHistoryCount++] = meta.FrontEndScreen;
            meta.FrontEndScreen = nextScreen;
            meta.MenuSelection = 0;
        }

        private static void PopMenuScreen(ref ArenaMetaProgressionComponent meta)
        {
            EnsureMenuHistory(ref meta);
            meta.FrontEndScreen = meta.MenuHistoryCount > 0 ? meta.MenuHistory[--meta.MenuHistoryCount] : 0;
            meta.MenuSelection = 0;
        }

        private static int FindPointerSelection(int screen, Point point)
        {
            if (screen == 0)
            {
                for (int i = 0; i < 5; i++) if (new Rectangle(420, 232 + i * 58, 440, 48).Contains(point)) return i;
                return new Rectangle(1095, 640, 150, 55).Contains(point) ? 5 : -1;
            }
            if (screen == 1)
            {
                for (int i = 0; i < 3; i++) if (new Rectangle(207 + i * 298, 270, 270, 112).Contains(point)) return i;
                if (new Rectangle(70, 418, 110, 78).Contains(point)) return 8;
                for (int i = 0; i < 5; i++) if (new Rectangle(285 + i * 182, 418, 170, 78).Contains(point)) return i + 3;
                return new Rectangle(430, 646, 420, 42).Contains(point) ? 9 : -1;
            }
            if (IsGridScreen(screen))
                return FindGridPointer(point, MenuItemCount(screen), GridColumns(screen));
            return -1;
        }

        private static bool IsGridScreen(int screen) => screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 8 || screen == 9 || screen == 10;
        private static int GridColumns(int screen) => screen == 8 ? 4 : screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 9 || screen == 10 ? 3 : 1;
        private static int MenuItemCount(int screen) => screen == 0 ? 6 : screen == 1 ? 10 : screen == 2 || screen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : screen == 3 || screen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : screen == 6 || screen == 7 ? 3 : screen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length : 5;

        private static int NavigateGrid(int selected, int count, int columns, UISelectionCommandComponent command)
        {
            if (count <= 0) return 0;
            int row = selected / columns, column = selected % columns;
            if (command.Left && column > 0) selected--;
            else if (command.Right && column < columns - 1 && selected + 1 < count) selected++;
            else if (command.Up && row > 0) selected = Math.Max(0, selected - columns);
            else if (command.Down && selected + columns < count) selected += columns;
            return selected;
        }

        private static int FindGridPointer(Point point, int count, int columns)
        {
            const int width = 1280, height = 720, gap = 10;
            int rows = (count + columns - 1) / columns;
            int cardWidth = (width - 28 - gap * (columns - 1)) / columns;
            int cardHeight = Math.Max(72, (height - 70 - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < count; i++)
            {
                int column = i % columns, row = i / columns;
                if (new Rectangle(14 + column * (cardWidth + gap), 42 + row * (cardHeight + gap), cardWidth, cardHeight).Contains(point)) return i;
            }
            return -1;
        }

        private static void ApplySettings(World world, ArenaMetaProgressionComponent meta)
        {
            foreach (var entity in world.Query<PresentationFilterComponent>())
            {
                var filter = world.GetComponent<PresentationFilterComponent>(entity);
                if (!meta.FiltersEnabled) { filter.VignetteStrength = 0f; filter.ChromaticOffset = 0f; filter.Curvature = 0f; }
                else { filter.VignetteStrength = .18f; filter.ChromaticOffset = .75f; filter.Curvature = .012f; }
                world.AddComponent(entity, filter);
            }
        }

        private static void ApplyToPlayer(World world, ArenaMetaProgressionComponent meta)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = (meta.EquippedMetaMask & 1) != 0 ? 1 + meta.FireLevel : meta.FireLevel;
                weapon.SpreadLevel = 0;
                weapon.ProjectileDamage = 2f;
                weapon.AbilityInterval = (meta.EquippedMetaMask & 4) != 0 ? Math.Max(3f, 6f - meta.BombLevel * .55f) : Math.Max(3f, 8f - meta.BombLevel * .55f);
                weapon.SecondaryInterval = (meta.EquippedMetaMask & 8) != 0 ? .85f : 1.2f;
                var stats = world.GetComponent<StatsComponent>(player);
                stats.MaxHealth = 10f + meta.HullLevel * 2f + ((meta.EquippedMetaMask & 2) != 0 ? 2f : 0f);
                stats.Health = stats.MaxHealth;
                world.AddComponent(player, weapon);
                world.AddComponent(player, stats);
                world.AddComponent(player, new ArenaLoadoutComponent(meta.PrimaryWeapon, meta.SecondaryWeapon, meta.Ability));
                world.AddComponent(player, new LoadoutSlotsComponent(meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString()));
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = (meta.EquippedMetaMask & 16) != 0 ? .42f : .65f; world.AddComponent(player, dash); }
            }
        }

        private static string MetaLabel(ArenaMetaProgressionComponent meta, int index, string name)
        {
            bool unlocked = (meta.UnlockedMetaMask & (1 << index)) != 0;
            bool equipped = (meta.EquippedMetaMask & (1 << index)) != 0;
            return unlocked ? (equipped ? "[EQUIPPED] " + name : "[OWNED] " + name) : "[LOCKED] " + name;
        }

        private static UIPreviewShape WeaponPreview(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.MineLayer => UIPreviewShape.Octagon,
            ArenaLoadoutWeapon.Lance => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.OrbitShot => UIPreviewShape.Circle,
            _ => UIPreviewShape.Octagon
        };

        private static UIPreviewShape AbilityPreview(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle,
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
            _ => new Color(247, 230, 183)
        };

        private static void Load(ref ArenaMetaProgressionComponent meta)
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                var saved = JsonSerializer.Deserialize<ArenaMetaProgressionComponent>(File.ReadAllText(SavePath), new JsonSerializerOptions { IncludeFields = true });
                meta.Currency = saved.Currency; meta.FireLevel = saved.FireLevel; meta.HullLevel = saved.HullLevel; meta.BombLevel = saved.BombLevel;
                meta.PrimaryWeapon = saved.PrimaryWeapon; meta.SecondaryWeapon = saved.SecondaryWeapon; meta.Ability = saved.Ability; meta.UnlockedMetaMask = saved.UnlockedMetaMask == 0 ? 1 : saved.UnlockedMetaMask; meta.EquippedMetaMask = saved.EquippedMetaMask; meta.FiltersEnabled = saved.FiltersEnabled; meta.ReducedFlashing = saved.ReducedFlashing; meta.UiScale = saved.UiScale <= 0f ? 1f : saved.UiScale; meta.MenuHistory = saved.MenuHistory; meta.MenuHistoryCount = saved.MenuHistoryCount;
            }
            catch { }
        }

        private static void Save(ArenaMetaProgressionComponent meta)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(SavePath)); File.WriteAllText(SavePath, JsonSerializer.Serialize(meta, new JsonSerializerOptions { IncludeFields = true })); } catch { }
        }
    }

    public class ArenaRunSystem
    {
        private readonly Random _random = new(42042);
        private readonly Rectangle _arena;

        public ArenaRunSystem(Rectangle arena)
        {
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            foreach (var debug in world.Query<ArenaDebugSandboxComponent>()) if (world.GetComponent<ArenaDebugSandboxComponent>(debug).Active) return;
            // Spawning enemies adds entities, so snapshot the run state before mutating the World's live entity list.
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.IsGameOver)
                    continue;
                run.ElapsedTime += deltaTime;
                if (run.SpawnRemaining <= 0 && CountEnemies(world) == 0)
                {
                    run.Intermission -= deltaTime;
                    if (run.Intermission <= 0f)
                    {
                        run.Wave++;
                        run.SpawnRemaining = 4 + run.Wave * 2;
                        run.SpawnTimer = 0f;
                        run.Intermission = 1.25f;
                    }
                }
                else if (run.SpawnRemaining > 0)
                {
                    run.SpawnTimer -= deltaTime;
                    if (run.SpawnTimer <= 0f)
                    {
                        SpawnEnemy(world, _arena, ArenaRules.PickEnemyRole(run.ElapsedTime + run.Wave * 8f, (float)_random.NextDouble()), FindPlayerPosition(world));
                        run.SpawnRemaining--;
                        run.SpawnTimer = MathHelper.Clamp(0.52f - run.Wave * 0.012f, 0.18f, 0.52f);
                    }
                }
                float styleBonus = world.TryGetComponent<ArenaStyleChainComponent>(entity, out var chain) ? chain.BonusScore : 0f;
                run.Score = ArenaRules.CalculateScore(run.Kills, run.ElapsedTime, styleBonus);
                world.AddComponent(entity, run);
            }
        }

        public static bool IsGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
                return world.GetComponent<ArenaRunComponent>(entity).IsGameOver;
            return false;
        }

        private Vector2 FindPlayerPosition(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
                return world.GetComponent<PositionComponent>(entity).Value;
            return new Vector2(_arena.Center.X, _arena.Center.Y);
        }

        private static int CountEnemies(World world)
        {
            int count = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                // Spikes are persistent hazards. They may remain from a prior wave, but never hold
                // the director hostage; every combat enemy and boss continues to gate progression.
                if (enemy.Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(entity).IsDead) count++;
            }
            return count;
        }

        internal static void SpawnEnemy(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            var definition = ArenaArchetypes.Enemy(role);
            const float safeDistance = 160f;
            const int interiorMargin = 62;
            Vector2 spawn = Vector2.Zero;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                spawn = new Vector2(Random.Shared.Next(arena.Left + interiorMargin, arena.Right - interiorMargin), Random.Shared.Next(arena.Top + interiorMargin, arena.Bottom - interiorMargin));
                if (Vector2.DistanceSquared(spawn, playerPosition) >= safeDistance * safeDistance) break;
            }

            var enemy = world.CreateEntity();
            Vector2 size = definition.Size;
            world.AddComponent(enemy, new PositionComponent(spawn.X - size.X / 2f, spawn.Y - size.Y / 2f));
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(enemy, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(enemy, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(enemy, new EnemyComponent());
            world.AddComponent(enemy, new FactionComponent(Faction.Enemy));
            world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            world.AddComponent(enemy, new DeathDespawnComponent(1f));
            world.AddComponent(enemy, new ArenaEnemyComponent(role, definition.Speed, definition.PreferredRange));
            if (role == ArenaEnemyRole.Orbiter)
                world.AddComponent(enemy, new OrbitTargetComponent(definition.Speed, definition.PreferredRange));
            if (role is ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker or ArenaEnemyRole.Splitter or ArenaEnemyRole.Tank)
                world.AddComponent(enemy, new ChaseTargetComponent(definition.Speed));
            if (role is ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker or ArenaEnemyRole.Splitter)
                world.AddComponent(enemy, new ArenaSteeringCadenceComponent(role == ArenaEnemyRole.Chaser ? .16f : .12f, (float)Random.Shared.NextDouble() * .14f));
            if (role == ArenaEnemyRole.Charger)
            {
                world.AddComponent(enemy, new ArenaLeapChargeComponent());
                world.AddComponent(enemy, new ArenaDashComponent());
                world.AddComponent(enemy, new ArenaTrailComponent(20));
            }
            if (role == ArenaEnemyRole.Sprayer)
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.35f, 260f, 1f, 110f, Faction.Player, 2, .20f));
            if (role == ArenaEnemyRole.Shooter)
            {
                world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange));
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.28f, 270f, 1f, 135f, Faction.Player));
            }
            if (role == ArenaEnemyRole.Hunter)
            {
                world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange, 42f));
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.85f, 450f, 2f, 210f, Faction.Player));
            }
            if (role == ArenaEnemyRole.Turret)
                world.AddComponent(enemy, new TimedTargetedFireComponent(.8f, 280f, 1f, 145f, Faction.Player));
            if (role == ArenaEnemyRole.Walls)
                world.AddComponent(enemy, new TimedRadialFireComponent(1.15f, 4, 1f, 105f, Faction.Enemy, size * .5f));
            if (role == ArenaEnemyRole.Bomber)
                world.AddComponent(enemy, new ArenaBomberFuseComponent());
            if (role == ArenaEnemyRole.Shielder)
                world.AddComponent(enemy, new NearbyAllyProtectionComponent(definition.PreferredRange, .28f, 0f, Faction.Enemy));
            if (role == ArenaEnemyRole.Warder)
                world.AddComponent(enemy, new AreaAllyProtectionComponent(definition.PreferredRange, .28f, .68f, Faction.Enemy));
            if (role == ArenaEnemyRole.Splitter)
                world.AddComponent(enemy, new SplitOnDeathComponent(3, new Vector2(12, 12), 2f, 92f));
            world.AddComponent(enemy, new ArenaVisualComponent(size, definition.Color, Color.Black, 2f, definition.Glyph));
            AddVisualMotion(world, enemy, role);
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(spawn.X, spawn.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent());
        }

        private static void AddVisualMotion(World world, Entity enemy, ArenaEnemyRole role)
        {
            var motion = role switch
            {
                ArenaEnemyRole.Chaser => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, .75f),
                ArenaEnemyRole.Shooter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .065f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Sprayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 2.45f),
                ArenaEnemyRole.Tank => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .14f, pulseFrequency: 1.25f),
                ArenaEnemyRole.Turret => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget),
                ArenaEnemyRole.Walls => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .045f, pulseFrequency: 1.2f),
                ArenaEnemyRole.Rayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .085f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Hunter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .26f),
                ArenaEnemyRole.Seeker => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f),
                ArenaEnemyRole.Orbiter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin | ArenaVisualMotionMode.Wave, 1.1f, bankAngle: .12f, pulseFrequency: 3.4f),
                ArenaEnemyRole.Spikes => new ArenaVisualMotionComponent(ArenaVisualMotionMode.KnockbackSpin | ArenaVisualMotionMode.Pulse, spinRate: 5.2f, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Charger => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ChargeAnticipation | ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Bomber => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .07f, pulseFrequency: 2.6f),
                ArenaEnemyRole.Warder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .14f, pulseAmount: .10f, pulseFrequency: 1.5f),
                ArenaEnemyRole.Shielder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .16f, pulseAmount: .09f, pulseFrequency: 1.9f),
                ArenaEnemyRole.Splitter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .11f, pulseFrequency: 2.1f),
                _ => new ArenaVisualMotionComponent(ArenaVisualMotionMode.None)
            };
            if (motion.Mode != ArenaVisualMotionMode.None) world.AddComponent(enemy, motion);
        }
    }

    /// <summary>Maintains a readable kill/style chain for score chasing.</summary>
    public class ArenaStyleChainSystem
    {
        public void Update(World world, float deltaTime)
        {
            bool damaged = false;
            foreach (var player in world.Query<PlayerComponent, ArenaHurtFeedbackComponent>()) { damaged = true; break; }
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                if (damaged) { chain.Count = 0; chain.Remaining = 0f; }
                else if (chain.Remaining > 0f)
                {
                    chain.Remaining = Math.Max(0f, chain.Remaining - deltaTime);
                    if (chain.Remaining <= 0f) chain.Count = 0;
                }
                world.AddComponent(entity, chain);
            }
        }

        public static void RegisterKill(World world)
        {
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                chain.Count++;
                chain.Peak = Math.Max(chain.Peak, chain.Count);
                chain.Remaining = Math.Min(5f, 2.4f + chain.Count * .12f);
                chain.BonusScore += 12f + chain.Count * 4f;
                world.AddComponent(entity, chain);
                return;
            }
        }
    }

    public class ArenaBossSystem
    {
        private readonly Rectangle _arena;
        public ArenaBossSystem(Rectangle arena) { _arena = arena; }
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            UpdateWormControllers(world);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                if (run.Wave < 5 || run.Wave % 5 != 0 || run.SpawnRemaining > 0 || run.BossSpawnedWave == run.Wave || HasBoss(world)) continue;
                ArenaBossKind kind = (run.Wave / 5) % 3 == 1 ? ArenaBossKind.Eye : (run.Wave / 5) % 3 == 2 ? ArenaBossKind.Worm : ArenaBossKind.Brain;
                var definition = ArenaBossArchetypes.Boss(kind);
                var boss = world.CreateEntity();
                Vector2 size = definition.Size;
                world.AddComponent(boss, new PositionComponent(_arena.Center.X - size.X / 2f, _arena.Top + 36));
                world.AddComponent(boss, new VelocityComponent());
                world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(boss, new StatsComponent(definition.Health, 1f, 0f, 1f));
                world.AddComponent(boss, new EnemyComponent());
                world.AddComponent(boss, new FactionComponent(Faction.Enemy));
                world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
                world.AddComponent(boss, new DeathDespawnComponent(1f));
                world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, definition.Speed));
                world.AddComponent(boss, new ArenaBossComponent(kind));
                world.AddComponent(boss, new BossPhaseComponent(0, 1.4f));
                world.AddComponent(boss, new BossPresentationComponent(definition.Name));
                world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
                world.AddComponent(boss, new ArenaVisualComponent(size, definition.Color, Color.Black, 3f, ArenaGlyphType.Octagon));
                if (kind == ArenaBossKind.Eye)
                    world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
                else if (kind == ArenaBossKind.Brain)
                    world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 1.35f));
                Vector2 arenaCenter = new Vector2(_arena.Center.X, _arena.Center.Y);
                if (kind == ArenaBossKind.Worm)
                {
                    world.RemoveComponent<ColliderComponent>(boss);
                    world.RemoveComponent<EnemyComponent>(boss);
                    world.RemoveComponent<FactionComponent>(boss);
                    world.RemoveComponent<SeekTargetComponent>(boss);
                    world.RemoveComponent<DeathDespawnComponent>(boss);
                    world.RemoveComponent<ArenaEnemyComponent>(boss);
                    world.RemoveComponent<ArenaVisualComponent>(boss);
                    world.RemoveComponent<VelocityComponent>(boss);
                    world.AddComponent(boss, new ArenaWormControllerComponent());
                    SpawnWormSegments(world, boss, arenaCenter);
                }
                if (kind == ArenaBossKind.Eye)
                    // Three linked, telegraphed dashes make the Eye an arena-wide dodge check rather than a slow chaser.
                    world.AddComponent(boss, new BossPhaseSequenceComponent(
                        new[] { "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-recover" },
                        new[] { .28f, .42f, .20f, .42f, .20f, .42f, 1.25f }));
                else if (kind == ArenaBossKind.Brain)
                {
                    world.AddComponent(boss, new ArenaBrainStateComponent());
                    SpawnBrainCreepers(world, boss, arenaCenter);
                }
                else if (kind != ArenaBossKind.Worm)
                    world.AddComponent(boss, new ChaseTargetComponent(52f));
                run.BossSpawnedWave = run.Wave;
                world.AddComponent(runEntity, run);
            }

        }
        private static bool HasBoss(World world)
        {
            foreach (var e in world.Query<ArenaBossComponent>())
                if (!world.TryGetComponent<StatsComponent>(e, out var stats) || !stats.IsDead)
                    return true;
            return false;
        }

        private static void UpdateWormControllers(World world)
        {
            foreach (var controller in world.Query<ArenaWormControllerComponent, StatsComponent>())
            {
                float total = 0f, maximum = 0f;
                foreach (var segment in world.Query<ArenaWormSegmentComponent, StatsComponent>())
                {
                    var stats = world.GetComponent<StatsComponent>(segment);
                    if (!stats.IsDead) total += Math.Max(0f, stats.Health);
                    maximum += stats.MaxHealth;
                }
                var controllerStats = world.GetComponent<StatsComponent>(controller);
                controllerStats.MaxHealth = Math.Max(1f, maximum);
                controllerStats.Health = total;
                controllerStats.IsDead = total <= 0f;
                world.AddComponent(controller, controllerStats);
            }
        }

        internal static void SpawnWormSegments(World world, Entity head, Vector2 center)
        {
            int leaderId = head.Id;
            for (int i = 0; i < 30; i++)
            {
                var segment = world.CreateEntity();
                Vector2 size = new Vector2(52, 52);
                float angle = i * MathF.Tau / 30f;
                Vector2 start = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 155f;
                world.AddComponent(segment, new PositionComponent(start.X - size.X * .5f, start.Y - size.Y * .5f));
                world.AddComponent(segment, new VelocityComponent());
                world.AddComponent(segment, new ColliderComponent(new Rectangle(0, 0, 52, 52), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(segment, new StatsComponent(28f, 1f, 0f, 1f));
                world.AddComponent(segment, new EnemyComponent());
                world.AddComponent(segment, new FactionComponent(Faction.Enemy));
                world.AddComponent(segment, new DeathDespawnComponent(1f));
                world.AddComponent(segment, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 138f));
                if (i == 0) { world.AddComponent(segment, new SeekTargetComponent(Faction.Player)); world.AddComponent(segment, new ArenaLeapChargeComponent(.85f)); }
                else world.AddComponent(segment, new FollowEntityComponent(leaderId, 205f, 46f));
                world.AddComponent(segment, new ArenaWormSegmentComponent(138f));
                world.AddComponent(segment, new ArenaVisualComponent(size, new Color(113, 205, 123), Color.Black, 2f, ArenaGlyphType.Hexagon));
                world.AddComponent(segment, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .17f, pulseFrequency: 2.4f, phase: i * .48f));
                leaderId = segment.Id;
            }
        }

        internal static void SpawnBrainGhosts(World world, Entity brain, Vector2 center)
        {
            // The actual brain occupies a random cell in a 2×2 formation.  The other three
            // cells are exact mirrors, so the formation provides genuine ambiguity rather
            // than merely decorating a boss that is always obvious in the centre.
            Vector2[] cells =
            {
                new Vector2(-58f, -58f), new Vector2(58f, -58f),
                new Vector2(-58f, 58f), new Vector2(58f, 58f)
            };
            int realIndex = Random.Shared.Next(cells.Length);
            if (world.TryGetComponent<PositionComponent>(brain, out var brainPosition))
            {
                brainPosition.Value = center + cells[realIndex] - new Vector2(46f, 46f);
                world.AddComponent(brain, brainPosition);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                if (i == realIndex) continue;
                var ghost = world.CreateEntity();
                Vector2 offset = cells[i] - cells[realIndex];
                Vector2 ghostPosition = center + cells[i] - new Vector2(46f, 46f);
                world.AddComponent(ghost, new PositionComponent(ghostPosition.X, ghostPosition.Y));
                world.AddComponent(ghost, new ColliderComponent(new Rectangle(0, 0, 92, 92), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(ghost, new ArenaBrainGhostComponent(brain.Id, offset, 2.5f));
                world.AddComponent(ghost, new ArenaVisualComponent(new Vector2(92, 92), new Color(164, 92, 220), Color.Black, 3f, ArenaGlyphType.Octagon));
            }
        }

        internal static void SpawnBrainCreepers(World world, Entity brain, Vector2 center)
        {
            for (int i = 0; i < 20; i++)
            {
                var creeper = world.CreateEntity();
                float angle = i * MathF.Tau / 20f;
                world.AddComponent(creeper, new PositionComponent(center.X + MathF.Cos(angle) * 118f - 9f, center.Y + MathF.Sin(angle) * 118f - 9f));
                world.AddComponent(creeper, new VelocityComponent());
                world.AddComponent(creeper, new ColliderComponent(new Rectangle(0, 0, 18, 18), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(creeper, new StatsComponent(5f, 1f, 0f, 1f));
                world.AddComponent(creeper, new EnemyComponent());
                world.AddComponent(creeper, new FactionComponent(Faction.Enemy));
                world.AddComponent(creeper, new ArenaBrainCreeperComponent(brain.Id, angle));
                world.AddComponent(creeper, new ArenaVisualComponent(new Vector2(18, 18), new Color(203, 104, 221), Color.Black, 2f, ArenaGlyphType.Circle));
            }
        }

        internal static void SpawnEyeMinions(World world, Vector2 center)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                var minion = world.CreateEntity();
                Vector2 spawn = center + new Vector2(i * 22f, 16f);
                world.AddComponent(minion, new PositionComponent(spawn.X - 6f, spawn.Y - 6f));
                world.AddComponent(minion, new VelocityComponent());
                world.AddComponent(minion, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(minion, new StatsComponent(2f, 1f, 0f, 1f));
                world.AddComponent(minion, new EnemyComponent());
                world.AddComponent(minion, new FactionComponent(Faction.Enemy));
                world.AddComponent(minion, new DeathDespawnComponent(1f));
                world.AddComponent(minion, new ArenaEnemyComponent(ArenaEnemyRole.Hunter, 118f));
                world.AddComponent(minion, new ArenaVisualComponent(new Vector2(12, 12), new Color(238, 103, 119), Color.Black, 2f, ArenaGlyphType.Triangle));
                world.AddComponent(minion, new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, 2.1f));
                SpawnBossTelegraph(world, spawn, 16f);
            }
        }

        internal static void SpawnBossTelegraph(World world, Vector2 center, float radius, float lifetime = .28f)
        {
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(center.X, center.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(lifetime, radius));
        }

    }

    /// <summary>Vector Arena content adapter for reusable boss action events.</summary>
    public class ArenaBossActionRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<BossActionRequestComponent>().ToList())
            {
                var request = world.GetComponent<BossActionRequestComponent>(entity);
                Entity source = EntityLookup.Find(world, request.SourceId);
                // The False Mind's first phase is controlled by ArenaBrainSystem.  Do not let
                // its generic boss sequence teleport or create copies before creepers are gone.
                if (request.ActionId.StartsWith("brain-") &&
                    (source == null || !world.TryGetComponent<ArenaBrainStateComponent>(source, out var brainState) || !brainState.PhaseTwo))
                {
                    remove.Add(entity);
                    continue;
                }
                Vector2 center = request.Position;
                if (source != null && world.TryGetComponent<PositionComponent>(source, out var sourcePosition))
                    center = ArenaEnemySystem.GetCenter(world, source, sourcePosition.Value);
                if (request.ActionId == "eye-tell")
                {
                    ArenaBossSystem.SpawnBossTelegraph(world, center, 48f);
                    var warning = world.CreateEntity();
                    world.AddComponent(warning, new PositionComponent(center.X, center.Y));
                    world.AddComponent(warning, new ArenaDashTelegraphComponent(request.Direction));
                    SetVelocity(world, source, Vector2.Zero);
                }
                else if (request.ActionId == "eye-dash")
                {
                    SetVelocity(world, source, request.Direction * 330f);
                    ArenaBossSystem.SpawnEyeMinions(world, center);
                }
                else if (request.ActionId == "eye-recover") SetVelocity(world, source, request.Direction * 48f);
                else if (request.ActionId == "brain-telegraph") ArenaBossSystem.SpawnBossTelegraph(world, center, 55f);
                else if (request.ActionId == "brain-teleport")
                {
                    Vector2 destination = new Vector2(Random.Shared.Next(110, 850), Random.Shared.Next(90, 450));
                    if (source != null && world.TryGetComponent<PositionComponent>(source, out var teleportPosition))
                    {
                        teleportPosition.Value = destination - new Vector2(46f, 46f);
                        world.AddComponent(source, teleportPosition);
                        SetVelocity(world, source, Vector2.Zero);
                    }
                    ArenaBossSystem.SpawnBossTelegraph(world, destination, 55f);
                }
                else if (request.ActionId == "brain-duplicates")
                {
                    if (source != null && world.TryGetComponent<PositionComponent>(source, out var brainPosition))
                        center = ArenaEnemySystem.GetCenter(world, source, brainPosition.Value);
                    ArenaBossSystem.SpawnBrainGhosts(world, source, center);
                }
                remove.Add(entity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

        private static void SetVelocity(World world, Entity entity, Vector2 value)
        {
            if (entity == null || !world.TryGetComponent<VelocityComponent>(entity, out var velocity)) return;
            velocity.Value = value;
            world.AddComponent(entity, velocity);
        }
    }

    public class ArenaDashSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            // Keep edge state current while a modal owns input. This prevents a held
            // gameplay button from becoming a fresh press as soon as the UI closes.
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world))
            {
                _previousKeyboard = keyboard;
                _previousGamePad = gamePad;
                return;
            }
            bool dashPressed = (keyboard.IsKeyDown(Keys.LeftShift) && _previousKeyboard.IsKeyUp(Keys.LeftShift)) ||
                               (gamePad.IsConnected && gamePad.Buttons.LeftShoulder == ButtonState.Pressed && _previousGamePad.Buttons.LeftShoulder == ButtonState.Released);
            if (!ArenaRunSystem.IsGameOver(world))
            {
                foreach (var entity in world.Query<ArenaDashComponent>())
                {
                    if (!world.HasComponent<InputComponent>(entity) || !world.HasComponent<ArenaAimComponent>(entity) ||
                        !world.HasComponent<VelocityComponent>(entity) || !world.HasComponent<PositionComponent>(entity))
                        continue;
                    var dash = world.GetComponent<ArenaDashComponent>(entity);
                    var input = world.GetComponent<InputComponent>(entity);
                    var aim = world.GetComponent<ArenaAimComponent>(entity);
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    dash.Cooldown = Math.Max(0f, dash.Cooldown - deltaTime);
                    dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                    dash.BufferedTime = Math.Max(0f, dash.BufferedTime - deltaTime);
                    if (dashPressed) dash.BufferedTime = .12f;
                    if (dash.BufferedTime > 0f && dash.Cooldown <= 0f)
                    {
                        dash.Direction = input.Movement.LengthSquared() > 0.01f ? Vector2.Normalize(input.Movement) : aim.Direction;
                        dash.ActiveTime = .17f + dash.DistanceLevel * .02f;
                        dash.Cooldown = dash.CooldownDuration;
                        dash.BufferedTime = 0f;
                        world.AddComponent(entity, new InvulnerabilityComponent(.24f));
                        if (world.TryGetComponent<StatsComponent>(entity, out var stats)) { stats.IsInvulnerable = true; world.AddComponent(entity, stats); }
                    }
                    if (dash.IsDashing && dash.ActiveTime < .10f && input.Movement.LengthSquared() > .01f && Vector2.Dot(Vector2.Normalize(input.Movement), dash.Direction) < -.25f)
                        dash.ActiveTime = 0f;
                    if (dash.IsDashing)
                    {
                        velocity.Value = dash.Direction * (500f + dash.DistanceLevel * 50f);
                    }
                    world.AddComponent(entity, dash);
                    world.AddComponent(entity, velocity);
                }
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

    }

    public class ArenaTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaTrailComponent, PositionComponent, VelocityComponent, ArenaDashComponent>())
            {
                var trail = world.GetComponent<ArenaTrailComponent>(entity);
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                bool isPlayer = world.HasComponent<PlayerComponent>(entity);
                if (!isPlayer && !dash.IsDashing)
                {
                    trail.Count = 0;
                    trail.AfterimageTimer = 0f;
                    world.AddComponent(entity, trail);
                    continue;
                }
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(14f, 14f);
                if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual))
                    center = world.GetComponent<PositionComponent>(entity).Value + visual.DisplaySize * .5f;
                Vector2 velocity = world.GetComponent<VelocityComponent>(entity).Value;
                trail.FlowTime += deltaTime;
                trail.HeadPosition = center;
                trail.HasHeadPosition = true;
                trail.AfterimageTimer = Math.Max(0f, trail.AfterimageTimer - deltaTime);

                for (int i = 0; i < trail.Count; i++)
                {
                    var point = trail.GetOldest(i);
                    point.Age += deltaTime;
                    trail.SetOldest(i, point);
                }

                float speed = velocity.Length();
                float targetStrength = MathHelper.Clamp((speed - 28f) / 360f, 0f, 1f);
                trail.Strength = MathHelper.Lerp(trail.Strength, targetStrength, MathHelper.Clamp(deltaTime * 9f, 0f, 1f));
                float speedFraction = MathHelper.Clamp((speed - 25f) / 405f, 0f, 1f);
                float emissionInterval = MathHelper.Lerp(.20f, .055f, speedFraction);
                // A dash must not inherit a long walk cooldown and leave a blank gap behind it.
                trail.AfterimageTimer = Math.Min(trail.AfterimageTimer, emissionInterval);
                // Ghost frames own their lifetime after emission; slowing down must not pull old frames along or erase them.
                float maxAge = .62f;
                while (trail.Count > 0 && trail.GetOldest(0).Age > maxAge)
                {
                    int oldest = (trail.Head - trail.Count + trail.Points.Length) % trail.Points.Length;
                    trail.Count--;
                }

                if (speed > 12f && trail.AfterimageTimer <= 0f)
                {
                    trail.Add(center);
                    trail.AfterimageTimer = emissionInterval;
                }

                world.AddComponent(entity, trail);
            }
        }
    }

    /// <summary>Turns the charger's high-speed phase into a visible dash state without giving enemies player input.</summary>
    public class ArenaChargerTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent, ArenaDashComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Charger) continue;
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                if (world.GetComponent<VelocityComponent>(entity).Value.LengthSquared() >= 150f * 150f)
                    dash.ActiveTime = .12f;
                world.AddComponent(entity, dash);
            }
        }
    }

    /// <summary>Runs the False Mind's two-phase body/creeper behavior independently of generic boss action scheduling.</summary>
    public class ArenaBrainSystem
    {
        public void Update(World world, float deltaTime)
        {
            Vector2 playerPosition = Vector2.Zero;
            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = ArenaEnemySystem.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value); break; }
            var remove = new List<Entity>();
            foreach (var brain in world.Query<ArenaBrainStateComponent, PositionComponent, StatsComponent>())
            {
                var state = world.GetComponent<ArenaBrainStateComponent>(brain);
                int alive = 0;
                foreach (var creeper in world.Query<ArenaBrainCreeperComponent, StatsComponent>())
                {
                    var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                    if (creep.BrainId != brain.Id) continue;
                    if (world.GetComponent<StatsComponent>(creeper).IsDead) remove.Add(creeper); else alive++;
                }
                if (!state.PhaseTwo && alive == 0)
                {
                    state.PhaseTwo = true;
                    world.RemoveComponent<TimedDamageModifierComponent>(brain);
                    world.RemoveComponent<BossPhaseSequenceComponent>(brain);
                    world.AddComponent(brain, new ChaseTargetComponent(74f));
                    state.TeleportTimer = 2.2f;
                    state.TeleportTellRemaining = 0f;
                }
                if (!state.PhaseTwo)
                {
                    world.AddComponent(brain, new TimedDamageModifierComponent(0f, .22f));
                    if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visual)) { visual.FillColor = new Color(164, 92, 220, 110); world.AddComponent(brain, visual); }
                    // Phase one is an invulnerable controller: it drifts toward the player,
                    // then relocates around them while the creepers make the actual attacks.
                    var position = world.GetComponent<PositionComponent>(brain);
                    Vector2 center = ArenaEnemySystem.GetCenter(world, brain, position.Value);
                    Vector2 toPlayer = playerPosition - center;
                    if (state.TeleportTellRemaining > 0f)
                    {
                        state.TeleportTellRemaining -= deltaTime;
                        if (state.TeleportTellRemaining <= 0f)
                        {
                            position.Value = state.PendingDestination - new Vector2(46f, 46f);
                            state.TeleportTimer = 4.0f + (float)Random.Shared.NextDouble() * .8f;
                        }
                    }
                    else
                    {
                        if (toPlayer.LengthSquared() > 36f) position.Value += Vector2.Normalize(toPlayer) * 18f * deltaTime;
                        state.TeleportTimer -= deltaTime;
                        if (state.TeleportTimer <= 0f) BeginBrainTeleportTell(world, ref state, playerPosition, 210f, 275f);
                    }
                    world.AddComponent(brain, position);
                }
                else
                {
                    if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visible)) { visible.FillColor = new Color(164, 92, 220); world.AddComponent(brain, visible); }
                    if (state.TeleportTellRemaining > 0f)
                    {
                        state.TeleportTellRemaining -= deltaTime;
                        if (world.TryGetComponent<VelocityComponent>(brain, out var frozenVelocity)) { frozenVelocity.Value = Vector2.Zero; world.AddComponent(brain, frozenVelocity); }
                        if (state.TeleportTellRemaining <= 0f)
                        {
                            Vector2 destination = state.PendingDestination;
                            ArenaBossSystem.SpawnBrainGhosts(world, brain, destination);
                            state.TeleportTimer = 3.1f + (float)Random.Shared.NextDouble() * .75f;
                            state.PendingDestination = Vector2.Zero;
                        }
                    }
                    else
                    {
                        state.TeleportTimer -= deltaTime;
                        if (state.TeleportTimer <= 0f) BeginBrainTeleportTell(world, ref state, playerPosition, 185f, 245f);
                    }
                }
                world.AddComponent(brain, state);
            }

            foreach (var creeper in world.Query<ArenaBrainCreeperComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(creeper);
                if (stats.IsDead) { remove.Add(creeper); continue; }
                var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                Entity brain = EntityLookup.Find(world, creep.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) { remove.Add(creeper); continue; }
                Vector2 brainCenter = ArenaEnemySystem.GetCenter(world, brain, brainPosition.Value);
                var position = world.GetComponent<PositionComponent>(creeper);
                creep.AttackTimer -= deltaTime;
                creep.ContactCooldown = Math.Max(0f, creep.ContactCooldown - deltaTime);
                if (creep.ChargeRemaining > 0f)
                {
                    creep.ChargeRemaining -= deltaTime;
                    Vector2 direction = playerPosition - (position.Value + new Vector2(9f, 9f));
                    if (direction.LengthSquared() > .01f) position.Value += Vector2.Normalize(direction) * 190f * deltaTime;
                }
                else
                {
                    creep.Angle += deltaTime * (1.4f + MathF.Sin(creep.Angle * 3f) * .45f);
                    Vector2 orbit = brainCenter + new Vector2(MathF.Cos(creep.Angle) * 118f, MathF.Sin(creep.Angle * 84f));
                    position.Value = Vector2.Lerp(position.Value, orbit - new Vector2(9f, 9f), MathHelper.Clamp(deltaTime * 3.6f, 0f, 1f));
                    if (creep.AttackTimer <= 0f) { creep.ChargeRemaining = .42f; creep.AttackTimer = 1.25f + (float)Random.Shared.NextDouble() * .8f; }
                }
                world.AddComponent(creeper, position);
                world.AddComponent(creeper, creep);
            }
            foreach (var ghost in world.Query<ArenaBrainGhostComponent, PositionComponent>().ToList())
            {
                var ghostData = world.GetComponent<ArenaBrainGhostComponent>(ghost);
                Entity brain = EntityLookup.Find(world, ghostData.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) continue;
                var position = world.GetComponent<PositionComponent>(ghost);
                if (ghostData.DashRemaining > 0f)
                {
                    ghostData.DashRemaining -= deltaTime;
                    position.Value += ghostData.DashDirection * 345f * deltaTime;
                }
                else
                {
                    Vector2 brainCenter = ArenaEnemySystem.GetCenter(world, brain, brainPosition.Value);
                    position.Value = brainCenter + ghostData.Offset - new Vector2(46f, 46f);
                }
                world.AddComponent(ghost, position);
                world.AddComponent(ghost, ghostData);
            }
            foreach (var entity in remove.Distinct()) if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        private static void BeginBrainTeleportTell(World world, ref ArenaBrainStateComponent state, Vector2 playerPosition, float minimumDistance, float maximumDistance)
        {
            Vector2 destination = playerPosition;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                float distance = minimumDistance + (float)Random.Shared.NextDouble() * (maximumDistance - minimumDistance);
                destination = playerPosition + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                destination.X = MathHelper.Clamp(destination.X, 60f, 900f);
                destination.Y = MathHelper.Clamp(destination.Y, 60f, 480f);
                if (Vector2.Distance(destination, playerPosition) >= minimumDistance * .75f) break;
            }
            state.PendingDestination = destination;
            state.TeleportTellRemaining = .72f;
            // The ring is at the selected destination for almost three quarters of a second;
            // it is a real dodge instruction, never an after-the-fact effect on the boss.
            ArenaBossSystem.SpawnBossTelegraph(world, destination, 64f, .72f);
        }
    }

    public class ArenaCameraSystem
    {
        private readonly Rectangle _arena;
        private readonly Vector2 _screenSize;

        public ArenaCameraSystem(Rectangle arena, Vector2 screenSize)
        {
            _arena = arena;
            _screenSize = screenSize;
        }

        public void Update(World world, float deltaTime)
        {
            Entity cameraEntity = null;
            CameraComponent camera = default;
            foreach (var entity in world.Query<CameraComponent>())
            {
                cameraEntity = entity;
                camera = world.GetComponent<CameraComponent>(entity);
                break;
            }
            if (cameraEntity == null) return;

            foreach (var entity in world.Query<PlayerComponent, PositionComponent, VelocityComponent>())
            {
                var position = world.GetComponent<PositionComponent>(entity).Value;
                var velocity = world.GetComponent<VelocityComponent>(entity).Value;
                Vector2 viewport = _screenSize / camera.Zoom;
                Vector2 drag = velocity * 0.16f;
                if (world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                    drag += hurt.NudgeDirection * (hurt.Lifetime / hurt.InitialLifetime) * 6f;
                Vector2 target = position + new Vector2(8f, 8f) - viewport * 0.5f + drag;
                float maxX = Math.Max(_arena.Left, _arena.Right - viewport.X);
                float maxY = Math.Max(_arena.Top, _arena.Bottom - viewport.Y);
                target.X = MathHelper.Clamp(target.X, _arena.Left, maxX);
                target.Y = MathHelper.Clamp(target.Y, _arena.Top, maxY);
                camera.Position = Vector2.Lerp(camera.Position, target, MathHelper.Clamp(deltaTime * 4f, 0f, 1f));
                camera.TargetPosition = target;
                world.AddComponent(cameraEntity, camera);
                return;
            }
        }
    }

    public class ArenaEnemySystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerPosition)) return;
            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, VelocityComponent>())
            {
                // Boss phase actions own their velocity. Normal archetype steering must not erase a dash next frame.
                if (world.HasComponent<ArenaBossComponent>(entity)) continue;
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                if (world.TryGetComponent<ArenaFrozenComponent>(entity, out var frozen) && frozen.Remaining > 0f)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (world.TryGetComponent<ArenaLeapChargeComponent>(entity, out var leap))
                {
                    leap.Cooldown = Math.Max(0f, leap.Cooldown - deltaTime);
                    Vector2 leapOffset = playerPosition - GetCenter(world, entity, position.Value);
                    float leapDistance = leapOffset.Length();
                    if (leap.IsWindingUp)
                    {
                        leap.WindupRemaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var windingVisual)) { windingVisual.FillColor = new Color(255, 224, 178); world.AddComponent(entity, windingVisual); }
                        if (leap.WindupRemaining <= 0f) leap.LeapRemaining = enemy.Role == ArenaEnemyRole.Charger ? .42f : .32f;
                    }
                    else if (leap.IsLeaping)
                    {
                        leap.LeapRemaining -= deltaTime;
                        velocity.Value = leap.Direction * (enemy.Role == ArenaEnemyRole.Charger ? 355f : 300f);
                    }
                    else if (leap.Cooldown <= 0f && leapDistance < (enemy.Role == ArenaEnemyRole.Charger ? 285f : 240f) && leapDistance > 38f)
                    {
                        leap.Direction = leapDistance > .01f ? leapOffset / leapDistance : Vector2.UnitX;
                        leap.WindupRemaining = enemy.Role == ArenaEnemyRole.Charger ? .38f : .24f;
                        leap.Cooldown = enemy.Role == ArenaEnemyRole.Charger ? 2.0f : 2.7f;
                        velocity.Value = Vector2.Zero;
                    }
                    else if (enemy.Role == ArenaEnemyRole.Charger)
                        velocity.Value = leapDistance > .01f ? leapOffset / leapDistance * enemy.Speed : Vector2.Zero;
                    else
                        velocity.Value = leapDistance > .01f ? leapOffset / leapDistance * enemy.Speed : Vector2.Zero;
                    // Windup is the only time the body uses the warm tell color.  Always
                    // restore its authored colour on recovery so a completed charge cannot
                    // look permanently armed.
                    if (!leap.IsWindingUp && world.TryGetComponent<ArenaVisualComponent>(entity, out var recoveredVisual))
                    {
                        recoveredVisual.FillColor = enemy.Role == ArenaEnemyRole.Charger
                            ? new Color(255, 104, 65)
                            : new Color(113, 205, 123);
                        world.AddComponent(entity, recoveredVisual);
                    }
                    world.AddComponent(entity, leap);
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (enemy.Role == ArenaEnemyRole.Bomber && world.TryGetComponent<ArenaBomberFuseComponent>(entity, out var fuse))
                {
                    float bomberDistance = Vector2.Distance(playerPosition, GetCenter(world, entity, position.Value));
                    if (!fuse.Armed && bomberDistance < 92f) { fuse.Armed = true; fuse.Remaining = .78f; }
                    if (fuse.Armed)
                    {
                        fuse.Remaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual)) { visual.FillColor = Color.Lerp(new Color(62, 105, 202), new Color(255, 100, 86), 1f - MathHelper.Clamp(fuse.Remaining / .78f, 0f, 1f)); world.AddComponent(entity, visual); }
                        if (fuse.Remaining <= 0f)
                        {
                            Vector2 origin = GetCenter(world, entity, position.Value);
                            for (int i = 0; i < 8; i++) SpawnProjectile(world, origin, new Vector2(MathF.Cos(i * MathF.Tau / 8f), MathF.Sin(i * MathF.Tau / 8f)), false, new Color(238, 72, 82), 1.2f, 145f, 0, 3f);
                            stats.Health = 0f; stats.IsDead = true; world.AddComponent(entity, stats);
                        }
                        world.AddComponent(entity, fuse);
                        world.AddComponent(entity, velocity);
                        continue;
                    }
                    world.AddComponent(entity, fuse);
                }
                // Core chase archetypes are owned by the shared targeting movement system.
                if (world.HasComponent<ChaseTargetComponent>(entity) || world.HasComponent<ChargeAtTargetComponent>(entity))
                {
                    enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                    world.AddComponent(entity, enemy);
                    continue;
                }
                Vector2 toPlayer = playerPosition - GetCenter(world, entity, position.Value);
                float distance = toPlayer.Length();
                Vector2 direction = distance > 0.01f ? toPlayer / distance : Vector2.Zero;
                if (enemy.Role == ArenaEnemyRole.Orbiter && distance > 0.01f)
                    direction = Vector2.Normalize(direction * 0.35f + new Vector2(-direction.Y, direction.X) * 0.9f);
                enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                enemy.ShotCooldown = Math.Max(0f, enemy.ShotCooldown - deltaTime);
                float moveSpeed = enemy.Speed;
                if (enemy.Role == ArenaEnemyRole.Charger && distance < 210f)
                    moveSpeed *= 2.2f;
                velocity.Value = direction * moveSpeed;
                if (enemy.Role == ArenaEnemyRole.Turret)
                    velocity.Value = Vector2.Zero;
                // Spikes are stationary only until a player shot imparts knockback.  Leaving
                // their velocity alone while the impulse exists makes Piercer shots visibly
                // shove them through the arena instead of immediately cancelling that force.
                if (enemy.Role == ArenaEnemyRole.Walls ||
                    (enemy.Role == ArenaEnemyRole.Spikes && !world.HasComponent<KnockbackComponent>(entity)))
                    velocity.Value = Vector2.Zero;
                if (enemy.Role == ArenaEnemyRole.Rayer && enemy.ShotCooldown <= 0f)
                {
                    var beam = world.CreateEntity();
                    Vector2 beamOrigin = GetCenter(world, entity, position.Value);
                    world.AddComponent(beam, new PositionComponent(beamOrigin.X, beamOrigin.Y));
                    world.AddComponent(beam, new TelegraphedLineHazardComponent(direction, 1200f, 13f, 2f, Faction.Player));
                    world.AddComponent(beam, new ArenaAttachedSourceComponent(entity.Id));
                    enemy.ShotCooldown = 2.3f;
                }
                world.AddComponent(entity, enemy);
                world.AddComponent(entity, velocity);
            }
    }

    /// <summary>Maintains a charging line hazard at its emitter's center rather than leaving it behind when the emitter moves.</summary>
    public class ArenaAttachedHazardSystem
    {
        public void Update(World world)
        {
            foreach (var hazard in world.Query<ArenaAttachedSourceComponent, PositionComponent>())
            {
                var attached = world.GetComponent<ArenaAttachedSourceComponent>(hazard);
                Entity source = EntityLookup.Find(world, attached.SourceId);
                if (source == null || !world.TryGetComponent<PositionComponent>(source, out var sourcePosition)) continue;
                var position = world.GetComponent<PositionComponent>(hazard);
                position.Value = ArenaEnemySystem.GetCenter(world, source, sourcePosition.Value);
                world.AddComponent(hazard, position);
            }
        }
    }

    /// <summary>Vector Arena presentation adapter for reusable combat projectile requests.</summary>
    public class ArenaProjectileRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();
            // This adapter spawns a projectile for each request, so it must snapshot the live entity list first.
            foreach (var requestEntity in world.Query<ProjectileSpawnRequestComponent, PositionComponent>().ToList())
            {
                var request = world.GetComponent<ProjectileSpawnRequestComponent>(requestEntity);
                Color color = request.OwnerFaction == Faction.Enemy ? new Color(238, 72, 82) : Color.White;
                ArenaEnemySystem.SpawnProjectile(world, world.GetComponent<PositionComponent>(requestEntity).Value, request.Direction, request.OwnerFaction == Faction.Player, color, request.Damage, request.Speed, 0, 3.6f);
                remove.Add(requestEntity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 position)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                position = GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            position = Vector2.Zero;
            return false;
        }

        internal static Vector2 GetCenter(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return position;
        }

        /// <summary>Creates an arena presentation for a generic projectile request and returns the created entity.</summary>
        internal static Entity SpawnProjectile(World world, Vector2 center, Vector2 direction, bool playerOwned, Color color, float damage, float speed, int pierces, float lifetime = 2.4f)
        {
            if (direction.LengthSquared() < 0.001f) return null;
            direction.Normalize();
            var projectile = world.CreateEntity();
            int size = playerOwned ? 6 : 10;
            world.AddComponent(projectile, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(projectile, new VelocityComponent(direction.X * speed, direction.Y * speed));
            world.AddComponent(projectile, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(projectile, new ArenaProjectileComponent(playerOwned, damage, lifetime, pierces, direction));
            if (playerOwned)
                world.AddComponent(projectile, new ProjectileComponent((int)MathF.Ceiling(damage), lifetime, direction * speed, ProjectileComponent.ProjectileOwner.Player));
            return projectile;
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle); float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }
    }

    public class ArenaWeaponSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var keyboard = Keyboard.GetState();
            // Keyboard: Space primary, E secondary, Q ability, Left Shift dash. Mouse/controller remain available too.
            bool primaryHeld = mouse.LeftButton == ButtonState.Pressed || keyboard.IsKeyDown(Keys.Space) || (gamePad.IsConnected && gamePad.Triggers.Right > 0.20f);
            bool secondaryHeld = mouse.RightButton == ButtonState.Pressed || keyboard.IsKeyDown(Keys.E) || (gamePad.IsConnected && gamePad.Triggers.Left > 0.20f);
            // Weapons are distinct commitments: holding both cannot become a free DPS stack.
            if (primaryHeld) secondaryHeld = false;
            bool abilityPressed = (keyboard.IsKeyDown(Keys.Q) && _previousKeyboard.IsKeyUp(Keys.Q)) ||
                (gamePad.IsConnected && gamePad.Buttons.RightShoulder == ButtonState.Pressed && _previousGamePad.Buttons.RightShoulder == ButtonState.Released);
            foreach (var entity in world.Query<ArenaWeaponComponent, ArenaAimComponent, PositionComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                weapon.FireCooldown = Math.Max(0f, weapon.FireCooldown - deltaTime);
                weapon.SecondaryCooldown = Math.Max(0f, weapon.SecondaryCooldown - deltaTime);
                weapon.AbilityCooldown = Math.Max(0f, weapon.AbilityCooldown - deltaTime);
                var loadout = world.TryGetComponent<ArenaLoadoutComponent>(entity, out var equipped)
                    ? equipped
                    : new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Bomb);
                if (primaryHeld && aim.HasAim && weapon.FireCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    weapon.FireCooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Primary, weapon) * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f);
                }
                if (secondaryHeld && aim.HasAim && weapon.SecondaryCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    weapon.SecondaryCooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Secondary, weapon) * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f);
                }
                if (abilityPressed && weapon.AbilityCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    var definition = ArenaLoadouts.Ability(loadout.Ability);
                    if (loadout.Ability == ArenaLoadoutAbility.Bomb)
                    {
                        SpawnBombCluster(world, center, weapon.AreaRadiusBonus);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Freeze)
                    {
                        var freeze = world.CreateEntity();
                        world.AddComponent(freeze, new ArenaFreezeFieldComponent(entity.Id));
                        world.AddComponent(freeze, new PositionComponent(center.X, center.Y));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Shield)
                    {
                        world.AddComponent(entity, new TimedDamageModifierComponent(0f, 3.2f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.BlackHole)
                    {
                        var hole = world.CreateEntity();
                        world.AddComponent(hole, new PositionComponent(center.X + aim.Direction.X * 88f, center.Y + aim.Direction.Y * 88f));
                        world.AddComponent(hole, new ArenaBlackHoleComponent(5f, 220f, 285f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Blink && world.TryGetComponent<PositionComponent>(entity, out var position))
                    {
                        position.Value += aim.Direction * 145f;
                        world.AddComponent(entity, position);
                        world.AddComponent(entity, new InvulnerabilityComponent(.18f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.DashBurst && world.TryGetComponent<ArenaDashComponent>(entity, out var dashBurst))
                    {
                        dashBurst.Direction = aim.Direction;
                        dashBurst.ActiveTime = .34f;
                        world.AddComponent(entity, dashBurst);
                        world.AddComponent(entity, new InvulnerabilityComponent(.38f));
                        var burst = world.CreateEntity();
                        world.AddComponent(burst, new PositionComponent(center.X, center.Y));
                        world.AddComponent(burst, new ArenaBombComponent(.18f));
                        world.AddComponent(burst, new AreaDamageComponent(92f, 12f, Faction.Enemy, 0f, .18f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.PhaseDash && world.TryGetComponent<ArenaDashComponent>(entity, out var phaseDash))
                    {
                        phaseDash.Direction = aim.Direction;
                        phaseDash.ActiveTime = .42f;
                        world.AddComponent(entity, phaseDash);
                        world.AddComponent(entity, new InvulnerabilityComponent(.72f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Overdrive)
                        world.AddComponent(entity, new TimedCombatModifierComponent(5f, .58f));
                    else if (loadout.Ability == ArenaLoadoutAbility.Repulse)
                    {
                        foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
                        {
                            var enemyPosition = world.GetComponent<PositionComponent>(enemy).Value;
                            Vector2 away = ArenaEnemySystem.GetCenter(world, enemy, enemyPosition) - center;
                            float distance = away.Length();
                            if (distance <= 150f && distance > .01f)
                            {
                                away /= distance;
                                world.AddComponent(enemy, new KnockbackComponent(away * (420f * (1f - distance / 170f)), 5f));
                            }
                        }
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.TimeSlow)
                    {
                        foreach (var enemy in world.Query<ArenaEnemyComponent>()) world.AddComponent(enemy, new ArenaFrozenComponent(2.8f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.MissileBarrage)
                    {
                        for (int missile = -2; missile <= 2; missile++)
                            ArenaEnemySystem.SpawnProjectile(world, center, Rotate(aim.Direction, missile * .09f), true, new Color(255, 150, 105), 4.5f, 290f, 1, 3.2f);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Drone)
                    {
                        var drone = world.CreateEntity(); world.AddComponent(drone, new PositionComponent(center.X, center.Y));
                        world.AddComponent(drone, new ArenaDroneComponent(entity.Id)); world.AddComponent(drone, new ArenaVisualComponent(new Vector2(15, 15), new Color(135, 218, 255), Color.Black, 2f, ArenaGlyphType.Diamond));
                    }
                    weapon.AbilityCooldown = definition.Cooldown;
                }
                world.AddComponent(entity, weapon);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }

        private static void SpawnBombCluster(World world, Vector2 center, float radiusBonus)
        {
            // A fast, overlapping cluster reads as a violent local detonation rather than one expanding polygon.
            const int count = 5;
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.Tau / count + .21f;
                float distance = i == 0 ? 0f : 34f + (i % 2) * 22f;
                Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                var bomb = world.CreateEntity();
                world.AddComponent(bomb, new PositionComponent(center.X + offset.X, center.Y + offset.Y));
                world.AddComponent(bomb, new ArenaBombComponent(.32f));
                world.AddComponent(bomb, new AreaDamageComponent(76f + radiusBonus * .52f, i == 0 ? 10f : 3f, Faction.Enemy, i * .05f, .32f));
            }
        }

        private static float FireWeapon(World world, Entity owner, Vector2 center, Vector2 direction, ArenaLoadoutWeapon weapon, ArenaWeaponComponent upgrades)
        {
            var definition = ArenaLoadouts.Weapon(weapon);
            if (weapon == ArenaLoadoutWeapon.Pulse)
            {
                var pulse = world.CreateEntity();
                world.AddComponent(pulse, new PositionComponent(center.X, center.Y));
                world.AddComponent(pulse, new ArenaBombComponent(.42f));
                world.AddComponent(pulse, new AreaDamageComponent(104f + upgrades.AreaRadiusBonus, definition.Damage + upgrades.ProjectileDamage * .35f, Faction.Enemy, 0f, .42f));
            }
            else if (weapon == ArenaLoadoutWeapon.MineLayer)
            {
                var mine = world.CreateEntity();
                world.AddComponent(mine, new PositionComponent(center.X + direction.X * 38f, center.Y + direction.Y * 38f));
                world.AddComponent(mine, new ArenaMineComponent());
                world.AddComponent(mine, new ArenaVisualComponent(new Vector2(18, 18), definition.Color, Color.Black, 2f, ArenaGlyphType.Octagon));
            }
            else if (definition.IsRay)
            {
                var ray = world.CreateEntity();
                world.AddComponent(ray, new PositionComponent(center.X, center.Y));
                world.AddComponent(ray, new ArenaRayComponent(direction, 410f, definition.Damage + upgrades.ProjectileDamage * .45f, definition.Lifetime));
                world.AddComponent(ray, new LineDamageComponent(direction, 410f, 15f, definition.Damage + upgrades.ProjectileDamage * .45f, Faction.Enemy));
            }
            else
            {
                int projectileCount = definition.Projectiles + upgrades.SpreadLevel;
                int middle = (projectileCount - 1) / 2;
                float spread = definition.Spread > 0f ? definition.Spread : .11f;
                for (int i = 0; i < projectileCount; i++)
                {
                    Vector2 shotDirection = Rotate(direction, (i - middle) * spread);
                    var spawned = ArenaEnemySystem.SpawnProjectile(world, center, shotDirection, true, definition.Color, definition.Damage + upgrades.ProjectileDamage * .20f, definition.Speed + upgrades.ProjectileSpeedBonus, definition.Pierces + upgrades.PierceLevel, definition.Lifetime);
                    if (spawned == null) continue;
                    if (weapon == ArenaLoadoutWeapon.Ricochet)
                    {
                        world.AddComponent(spawned, new BoundsBounceComponent(3));
                    }
                    if (weapon == ArenaLoadoutWeapon.Boomerang)
                    {
                        world.AddComponent(spawned, new ReturnToOwnerComponent(owner.Id));
                    }
                    if (weapon == ArenaLoadoutWeapon.OrbitShot)
                    {
                        world.AddComponent(spawned, new OrbitOwnerComponent(owner.Id, i == 0 ? 0f : MathF.PI));
                    }
                }
            }
            if (world.TryGetComponent<ArenaVisualComponent>(owner, out var visual)) { visual.RecoilTimer = .10f; world.AddComponent(owner, visual); }
            var flash = world.CreateEntity();
            world.AddComponent(flash, new PositionComponent(center.X + direction.X * 10f, center.Y + direction.Y * 10f));
            world.AddComponent(flash, new ArenaMuzzleFlashComponent(direction));
            return Math.Max(.075f, definition.Cooldown - upgrades.FireRateLevel * .025f);
        }
    }

    public class ArenaMineSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ArenaMineComponent, PositionComponent>())
            {
                var mine = world.GetComponent<ArenaMineComponent>(entity); mine.ArmTime -= deltaTime; mine.Remaining -= deltaTime;
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                bool detonate = mine.Remaining <= 0f;
                if (mine.ArmTime <= 0f) foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>()) if (Vector2.DistanceSquared(position, world.GetComponent<PositionComponent>(enemy).Value) < 58f * 58f) { detonate = true; break; }
                if (detonate) { world.AddComponent(entity, new ArenaBombComponent(.22f)); world.AddComponent(entity, new AreaDamageComponent(72f, 8f, Faction.Enemy, 0f, .22f)); remove.Add(entity); }
                else world.AddComponent(entity, mine);
            }
            foreach (var entity in remove) world.RemoveComponent<ArenaMineComponent>(entity);
        }
    }

    public class ArenaDroneSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ArenaDroneComponent, PositionComponent>())
            {
                var drone = world.GetComponent<ArenaDroneComponent>(entity); drone.Remaining -= deltaTime; drone.FireCooldown -= deltaTime;
                var owner = EntityLookup.Find(world, drone.OwnerId); if (owner == null || !world.TryGetComponent<PositionComponent>(owner, out var ownerPosition) || drone.Remaining <= 0f) { remove.Add(entity); continue; }
                var position = world.GetComponent<PositionComponent>(entity); position.Value = Vector2.Lerp(position.Value, ownerPosition.Value + new Vector2(34f, -30f), MathHelper.Clamp(deltaTime * 6f, 0f, 1f));
                if (drone.FireCooldown <= 0f) { foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>()) { Vector2 delta = world.GetComponent<PositionComponent>(enemy).Value - position.Value; if (delta.LengthSquared() < 240f * 240f) { ArenaEnemySystem.SpawnProjectile(world, position.Value, delta, true, new Color(135, 218, 255), 2f, 340f, 0, 1.2f); drone.FireCooldown = .45f; break; } } }
                world.AddComponent(entity, position); world.AddComponent(entity, drone);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }

    /// <summary>Resolves temporary player-created world effects without coupling their creation to weapon input.</summary>
    public class ArenaAbilityEffectSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removeEffects = new List<Entity>();
            var removeFrozen = new List<Entity>();
            foreach (var field in world.Query<ArenaFreezeFieldComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                freeze.Remaining -= deltaTime;
                Entity owner = EntityLookup.Find(world, freeze.OwnerId);
                if (owner != null && world.TryGetComponent<PositionComponent>(owner, out var ownerPosition))
                {
                    Vector2 ownerCenter = ArenaEnemySystem.GetCenter(world, owner, ownerPosition.Value);
                    world.AddComponent(field, new PositionComponent(ownerCenter.X, ownerCenter.Y));
                }
                if (freeze.Remaining <= 0f) removeEffects.Add(field); else world.AddComponent(field, freeze);
            }
            foreach (var field in world.Query<ArenaFreezeFieldComponent, PositionComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
                {
                    Vector2 enemyCenter = ArenaEnemySystem.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                    if (Vector2.DistanceSquared(center, enemyCenter) <= freeze.Radius * freeze.Radius)
                    {
                        world.AddComponent(enemy, new ArenaFrozenComponent(.14f));
                        if (world.TryGetComponent<VelocityComponent>(enemy, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(enemy, velocity); }
                    }
                }
            }

            foreach (var entity in world.Query<ArenaFrozenComponent>())
            {
                var frozen = world.GetComponent<ArenaFrozenComponent>(entity); frozen.Remaining -= deltaTime;
                if (frozen.Remaining <= 0f) removeFrozen.Add(entity); else world.AddComponent(entity, frozen);
            }
            foreach (var hole in world.Query<ArenaBlackHoleComponent, PositionComponent>())
            {
                var effect = world.GetComponent<ArenaBlackHoleComponent>(hole);
                effect.Remaining -= deltaTime;
                if (effect.Remaining <= 0f) { removeEffects.Add(hole); continue; }
                Vector2 center = world.GetComponent<PositionComponent>(hole).Value;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, VelocityComponent>())
                {
                    if (world.TryGetComponent<StatsComponent>(enemy, out var stats) && stats.IsDead) continue;
                    var position = world.GetComponent<PositionComponent>(enemy);
                    // PositionComponent is an entity's top-left, while arena effects are centered.
                    // Pulling top-left toward the hole visibly piles every target at its lower-right edge.
                    Vector2 enemyCenter = ArenaEnemySystem.GetCenter(world, enemy, position.Value);
                    Vector2 offset = center - enemyCenter;
                    float distance = offset.Length();
                    if (distance < 3f || distance > effect.Radius) continue;
                    var velocity = world.GetComponent<VelocityComponent>(enemy);
                    Vector2 inward = offset / distance;
                    Vector2 tangent = new Vector2(-inward.Y, inward.X) * (enemy.Id % 2 == 0 ? 1f : -1f);
                    float influence = 1f - distance / effect.Radius;
                    // Leave a soft core instead of collapsing enemies into a single stuck point, then curve
                    // their motion around the well so they visibly fight the pull and orbit the center.
                    float coreResistance = MathHelper.Clamp((distance - 18f) / 64f, .10f, 1f);
                    Vector2 force = inward * (effect.PullSpeed * .32f * influence * coreResistance) +
                                    tangent * (effect.PullSpeed * .62f * (.25f + influence * .75f));
                    Vector2 displacement = force * deltaTime;
                    // This system runs after normal steering. Direct position movement makes gravity authoritative,
                    // while the stored velocity lets the enemy's own steering still fight its way outward.
                    position.Value += displacement;
                    velocity.Value += displacement * 2f;
                    world.AddComponent(enemy, position);
                    world.AddComponent(enemy, velocity);
                }
                world.AddComponent(hole, effect);
            }
            foreach (var entity in removeFrozen) world.RemoveComponent<ArenaFrozenComponent>(entity);
            foreach (var entity in removeEffects.Distinct()) world.RemoveEntity(entity);
        }
    }

    public class ArenaRaySystem
    {
        private readonly StatsSystem _stats;
        public ArenaRaySystem(StatsSystem stats) { _stats = stats; }
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaRayComponent, PositionComponent>())
            {
                var ray = world.GetComponent<ArenaRayComponent>(entity);
                ray.Lifetime -= deltaTime;
                ray.HasHit = true;
                if (ray.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ray);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static float ApplyShield(World world, Entity target, float damage)
        {
            return world.TryGetComponent<TimedDamageModifierComponent>(target, out var shield) ? damage * shield.Multiplier : damage;
        }
    }

    public class ArenaProjectileSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                projectile.PreviousPosition = position.Value;
                projectile.Lifetime -= deltaTime;
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value.LengthSquared() < 1f)
                    projectile.StationaryTime += deltaTime;
                else
                    projectile.StationaryTime = 0f;
                if (projectile.Lifetime <= 0f || projectile.StationaryTime > 0.04f)
                    removals.Add(entity);
                else
                    world.AddComponent(entity, projectile);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }

    /// <summary>Runs after collision resolution so any projectile stopped by an arena wall is removed immediately.</summary>
    public class ArenaProjectileWallCleanupSystem
    {
        private readonly Rectangle _arena;
        public ArenaProjectileWallCleanupSystem(Rectangle arena) { _arena = arena; }
        public void Update(World world)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity).Value;
                var collider = world.GetComponent<ColliderComponent>(entity).Bounds;
                Rectangle bounds = new Rectangle((int)position.X + collider.X, (int)position.Y + collider.Y, collider.Width, collider.Height);
                bool touchedArenaEdge = bounds.Left <= _arena.Left || bounds.Right >= _arena.Right || bounds.Top <= _arena.Top || bounds.Bottom >= _arena.Bottom;
                bool stopped = world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value.LengthSquared() < 1f;
                if (touchedArenaEdge && world.TryGetComponent<BoundsBounceComponent>(entity, out var bounce) && bounce.RemainingBounces > 0) continue;
                if (projectile.PreviousPosition != Vector2.Zero && (stopped || touchedArenaEdge))
                    remove.Add(entity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }

    /// <summary>Restores a reflected impulse after shared collision resolution stops a knocked-back Spike at an arena wall.</summary>
    public class ArenaSpikeRicochetSystem
    {
        private readonly Rectangle _arena;
        public ArenaSpikeRicochetSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent, KnockbackComponent, PositionComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Spikes) continue;
                if (!world.TryGetComponent<ColliderComponent>(entity, out var colliderComponent)) continue;
                var knockback = world.GetComponent<KnockbackComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = colliderComponent.Bounds;
                float left = position.Value.X + collider.X;
                float right = left + collider.Width;
                float top = position.Value.Y + collider.Y;
                float bottom = top + collider.Height;
                const float restitution = .82f;
                bool bounced = false;

                if (left <= _arena.Left + .5f && knockback.Velocity.X < 0f)
                {
                    position.Value.X = _arena.Left - collider.X;
                    knockback.Velocity.X = MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                else if (right >= _arena.Right - .5f && knockback.Velocity.X > 0f)
                {
                    position.Value.X = _arena.Right - collider.Width - collider.X;
                    knockback.Velocity.X = -MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                if (top <= _arena.Top + .5f && knockback.Velocity.Y < 0f)
                {
                    position.Value.Y = _arena.Top - collider.Y;
                    knockback.Velocity.Y = MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                else if (bottom >= _arena.Bottom - .5f && knockback.Velocity.Y > 0f)
                {
                    position.Value.Y = _arena.Bottom - collider.Height - collider.Y;
                    knockback.Velocity.Y = -MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                if (!bounced) continue;
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
                world.AddComponent(entity, knockback);
            }
        }
    }

    public class ArenaCombatSystem
    {
        private readonly StatsSystem _stats;
        private readonly Rectangle _arena;

        public ArenaCombatSystem(StatsSystem stats, Rectangle arena)
        {
            _stats = stats;
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerBounds)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                if (!Bounds(world, entity).Intersects(_arena))
                {
                    removals.Add(entity);
                    continue;
                }
                Rectangle bounds = SweptBounds(world, entity, projectile.PreviousPosition);
                if (!projectile.IsPlayerOwned && bounds.Intersects(playerBounds))
                {
                    bool phasing = world.TryGetComponent<StatsComponent>(player, out var playerDamageStats) && playerDamageStats.IsInvulnerable;
                    if (phasing && world.TryGetComponent<ArenaDashComponent>(player, out var phaseDash) && phaseDash.IsDashing && !world.HasComponent<ArenaPerfectPhaseComponent>(entity))
                    {
                        if (Vector2.DistanceSquared(playerBounds.Center.ToVector2(), Bounds(world, entity).Center.ToVector2()) <= 20f * 20f)
                        {
                            phaseDash.Cooldown = Math.Max(0f, phaseDash.Cooldown - .18f);
                            world.AddComponent(player, phaseDash);
                            world.AddComponent(entity, new ArenaPerfectPhaseComponent());
                        }
                    }
                    if (!phasing && _stats.ApplyDamage(world, player, projectile.Damage, entity) > 0f)
                        world.AddComponent(player, new ArenaHurtFeedbackComponent(projectile.Direction));
                    // A dash is a true phase: bullets remain in play and pass through the player rather than
                    // being silently consumed at the collision point.
                    if (!phasing) removals.Add(entity);
                }
                if (!removals.Contains(entity)) world.AddComponent(entity, projectile);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, entity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, entity).Center.ToVector2();
                float contactDamage = enemy.Role == ArenaEnemyRole.Tank ? 2f : 1f;
                if (_stats.ApplyDamage(world, player, contactDamage, entity) > 0f)
                {
                    world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                    if (enemy.Role == ArenaEnemyRole.Spikes)
                    {
                        Vector2 direction = nudge.LengthSquared() > .001f ? Vector2.Normalize(nudge) : Vector2.UnitX;
                        world.AddComponent(player, new KnockbackComponent(direction * 240f, 9f));
                    }
                }
                enemy.ContactCooldown = 0.7f;
                world.AddComponent(entity, enemy);
            }
            foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(ghostEntity);
                if (ghost.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, ghostEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, ghostEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, ghostEntity) > 0f) world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                ghost.ContactCooldown = .75f;
                world.AddComponent(ghostEntity, ghost);
            }
            // Mirrors are intentionally not damageable enemies.  A player shot reveals a
            // wrong choice by provoking one committed lunge, rather than silently passing
            // through and making the feint inconsequential.
            foreach (var projectileEntity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(projectileEntity);
                if (!projectile.IsPlayerOwned || removals.Contains(projectileEntity)) continue;
                Rectangle projectileBounds = SweptBounds(world, projectileEntity, projectile.PreviousPosition);
                foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
                {
                    if (!projectileBounds.Intersects(Bounds(world, ghostEntity))) continue;
                    var ghost = world.GetComponent<ArenaBrainGhostComponent>(ghostEntity);
                    Vector2 origin = Bounds(world, ghostEntity).Center.ToVector2();
                    Vector2 direction = playerBounds.Center.ToVector2() - origin;
                    ghost.DashDirection = direction.LengthSquared() > .001f ? Vector2.Normalize(direction) : Vector2.UnitX;
                    ghost.DashRemaining = .46f;
                    world.AddComponent(ghostEntity, ghost);
                    removals.Add(projectileEntity);
                    break;
                }
            }
            foreach (var creeperEntity in world.Query<ArenaBrainCreeperComponent, PositionComponent, ColliderComponent>())
            {
                var creeper = world.GetComponent<ArenaBrainCreeperComponent>(creeperEntity);
                if (creeper.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, creeperEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, creeperEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, creeperEntity) > 0f)
                    world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                creeper.ContactCooldown = .65f;
                world.AddComponent(creeperEntity, creeper);
            }

            if (world.TryGetComponent<StatsComponent>(player, out var playerStats) && (playerStats.IsDead || playerStats.Health <= 0f))
                SetGameOver(world);
            foreach (var entity in removals)
                if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        internal static void SpawnPickup(World world, Vector2 position, ArenaEnemyRole role)
        {
            var pickup = world.CreateEntity();
            ArenaEnergyType type = ArenaEnergyType.Chaser;
            Color color = new Color(104, 220, 238);
            world.AddComponent(pickup, new PositionComponent(position.X - 4, position.Y - 4));
            world.AddComponent(pickup, new ColliderComponent(new Rectangle(0, 0, 8, 8), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pickup, new ArenaPickupComponent(type));
            world.AddComponent(pickup, new ArenaVisualComponent(new Vector2(8, 8), color, Color.Black, 1f, ArenaGlyphType.Pickup));
        }

        internal static void IncrementKills(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.Kills++;
                world.AddComponent(entity, run);
                ArenaStyleChainSystem.RegisterKill(world);
                return;
            }
        }

        private static void SetGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.IsGameOver = true;
                world.AddComponent(entity, run);
            }
            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                modal.IsOpen = true;
                world.AddComponent(entity, modal);
            }
        }

        private static bool TryGetPlayer(World world, out Entity player, out Rectangle bounds)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = entity;
                bounds = Bounds(world, entity);
                return true;
            }
            player = null;
            bounds = Rectangle.Empty;
            return false;
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var pos = world.GetComponent<PositionComponent>(entity);
            var collider = world.GetComponent<ColliderComponent>(entity);
            return new Rectangle((int)pos.Value.X + collider.Bounds.X, (int)pos.Value.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
        }

        private static Rectangle SweptBounds(World world, Entity entity, Vector2 previousPosition)
        {
            var current = Bounds(world, entity);
            if (previousPosition == Vector2.Zero) return current;
            var collider = world.GetComponent<ColliderComponent>(entity);
            var previous = new Rectangle((int)previousPosition.X + collider.Bounds.X, (int)previousPosition.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
            return Rectangle.Union(previous, current);
        }
    }

    public class ArenaPickupSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world) || ArenaProgressionSystem.IsUpgradeOpen(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerCenter)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaPickupComponent, PositionComponent>())
            {
                var pickup = world.GetComponent<ArenaPickupComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = position.Value + new Vector2(4f, 4f);
                Vector2 toPlayer = playerCenter - center;
                float distance = toPlayer.Length();
                if (distance < pickup.MagnetRange && distance > 1f)
                {
                    position.Value += toPlayer / distance * pickup.MagnetSpeed * deltaTime;
                    world.AddComponent(entity, position);
                }
                if (distance < 13f)
                {
                    AddExperience(world, player);
                    removals.Add(entity);
                }
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            center = Vector2.Zero;
            return false;
        }

        private static void AddExperience(World world, Entity player)
        {
            if (!world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) return;
            experience.Current++;
            if (experience.Current >= experience.Required && !experience.Choosing)
            {
                experience.Choosing = true;
                var choices = ArenaProgressionSystem.AvailableUpgrades(world, player, experience.Level);
                experience.First = choices[0];
                experience.Second = choices[1];
                experience.Third = choices[2];
                experience.InputLockout = .35f;
            }
            world.AddComponent(player, experience);
            SyncSharedExperience(world, player, experience);
        }

        private static void SyncSharedExperience(World world, Entity player, ArenaExperienceComponent arenaExperience)
        {
            var experience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(arenaExperience.Required);
            experience.Current = arenaExperience.Current;
            experience.Required = arenaExperience.Required;
            experience.Level = arenaExperience.Level;
            world.AddComponent(player, experience);
        }
    }

    public class ArenaDeathSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            // Death effects create pickup/shard/child entities; materialize before mutating the World's live list.
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (!stats.IsDead || enemy.IsResolved) continue;

                enemy.IsResolved = true;
                world.AddComponent(entity, enemy);
                ArenaCombatSystem.SpawnPickup(world, ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), enemy.Role);
                Vector2 center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                var visual = world.TryGetComponent<ArenaVisualComponent>(entity, out var existingVisual)
                    ? existingVisual : new ArenaVisualComponent(new Vector2(24f), Color.White, Color.Black);
                SpawnDeathBurst(world, center, visual.FillColor, visual.Glyph, enemy.Role, entity.Id);
                if (world.TryGetComponent<SplitOnDeathComponent>(entity, out var split))
                    SpawnSplitChildren(world, center, split);
                if (world.TryGetComponent<ArenaWormSegmentComponent>(entity, out var worm))
                    SplitWormAtDestroyedSegment(world, entity, worm);
                ArenaCombatSystem.IncrementKills(world);
                removals.Add(entity);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static void SpawnDeathBurst(World world, Vector2 center, Color accent, ArenaGlyphType glyph, ArenaEnemyRole role, int seed)
        {
            ArenaDeathEffectStyle style = role switch
            {
                ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker => ArenaDeathEffectStyle.ImpactStar,
                ArenaEnemyRole.Hunter or ArenaEnemyRole.Spikes => ArenaDeathEffectStyle.ShapeShatter,
                ArenaEnemyRole.Splitter or ArenaEnemyRole.Orbiter => ArenaDeathEffectStyle.PixelBurst,
                ArenaEnemyRole.Shooter => ArenaDeathEffectStyle.ShockCollapse,
                ArenaEnemyRole.Shielder => ArenaDeathEffectStyle.Hybrid,
                ArenaEnemyRole.Turret or ArenaEnemyRole.Warder => ArenaDeathEffectStyle.ShockCollapse,
                _ => ArenaDeathEffectStyle.Hybrid
            };
            if (style is ArenaDeathEffectStyle.ImpactStar or ArenaDeathEffectStyle.Hybrid)
            {
                for (int i = 0; i < (style == ArenaDeathEffectStyle.Hybrid ? 3 : 5); i++)
                {
                    float angle = seed * .37f + i * MathF.Tau / (style == ArenaDeathEffectStyle.Hybrid ? 3 : 5);
                    var shard = world.CreateEntity();
                    world.AddComponent(shard, new PositionComponent(center.X, center.Y));
                    world.AddComponent(shard, new ArenaShardComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), 145f, 13f, accent, .22f));
                }
            }
            if (style is ArenaDeathEffectStyle.ShockCollapse or ArenaDeathEffectStyle.Hybrid)
            {
                var ring = world.CreateEntity();
                world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                world.AddComponent(ring, new ArenaDeathRingComponent(8f, style == ArenaDeathEffectStyle.Hybrid ? 92f : 126f, accent));
            }
            if (style == ArenaDeathEffectStyle.GhostStamp)
                SpawnDeathFragment(world, center + new Vector2(5f, 6f), Vector2.Zero, glyph, accent, 30f, .34f, 0f);
            if (style is ArenaDeathEffectStyle.ShapeShatter or ArenaDeathEffectStyle.PixelBurst or ArenaDeathEffectStyle.Hybrid)
            {
                int count = style == ArenaDeathEffectStyle.Hybrid ? 3 : style == ArenaDeathEffectStyle.PixelBurst ? 9 : 5;
                ArenaGlyphType fragmentGlyph = style == ArenaDeathEffectStyle.PixelBurst ? ArenaGlyphType.Square : glyph;
                for (int i = 0; i < count; i++)
                {
                    float angle = seed * .21f + i * MathF.Tau / count;
                    Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (style == ArenaDeathEffectStyle.ShapeShatter ? 118f : 142f);
                    SpawnDeathFragment(world, center, velocity, fragmentGlyph, accent, style == ArenaDeathEffectStyle.PixelBurst ? 7f : 13f, .30f, style == ArenaDeathEffectStyle.PixelBurst ? 0f : angle);
                }
            }
        }

        private static void SpawnDeathFragment(World world, Vector2 center, Vector2 velocity, ArenaGlyphType glyph, Color color, float size, float lifetime, float rotation)
        {
            var fragment = world.CreateEntity();
            world.AddComponent(fragment, new PositionComponent(center.X - size * .5f, center.Y - size * .5f));
            world.AddComponent(fragment, new ArenaDeathFragmentComponent(velocity, color, lifetime));
            var visual = new ArenaVisualComponent(new Vector2(size), color, Color.Transparent, 0f, glyph) { Rotation = rotation };
            world.AddComponent(fragment, visual);
        }

        private static void SpawnSplitChildren(World world, Vector2 center, SplitOnDeathComponent split)
        {
            for (int i = 0; i < split.Count; i++)
            {
                float angle = i * MathF.Tau / split.Count;
                var child = world.CreateEntity();
                world.AddComponent(child, new PositionComponent(center.X + MathF.Cos(angle) * 8f, center.Y + MathF.Sin(angle) * 8f));
                world.AddComponent(child, new VelocityComponent());
                world.AddComponent(child, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(child, new StatsComponent(split.ChildHealth, 1f, 0f, 1f));
                world.AddComponent(child, new EnemyComponent());
                world.AddComponent(child, new FactionComponent(Faction.Enemy));
                world.AddComponent(child, new DeathDespawnComponent(1f));
                world.AddComponent(child, new ArenaEnemyComponent(ArenaEnemyRole.Hunter, split.ChildSpeed));
                world.AddComponent(child, new ArenaVisualComponent(new Vector2(12, 12), new Color(213, 150, 239), Color.Black, 1f, ArenaGlyphType.Triangle));
            }
        }

        private static void SplitWormAtDestroyedSegment(World world, Entity destroyed, ArenaWormSegmentComponent worm)
        {
            // Only the direct child needs to become a new head; its own followers remain connected to it.
            foreach (var segment in world.Query<FollowEntityComponent, ArenaWormSegmentComponent>().ToList())
            {
                var follow = world.GetComponent<FollowEntityComponent>(segment);
                if (follow.LeaderId != destroyed.Id) continue;
                world.RemoveComponent<FollowEntityComponent>(segment);
                world.AddComponent(segment, new SeekTargetComponent(Faction.Player));
                world.AddComponent(segment, new ArenaLeapChargeComponent(.9f));
                if (world.TryGetComponent<ArenaEnemyComponent>(segment, out var enemy))
                {
                    enemy.Speed = worm.HeadSpeed;
                    world.AddComponent(segment, enemy);
                }
            }
        }
    }

    public class ArenaFeedbackSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaMuzzleFlashComponent>())
            {
                var flash = world.GetComponent<ArenaMuzzleFlashComponent>(entity);
                flash.Lifetime -= deltaTime;
                if (flash.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, flash);
            }
            foreach (var entity in world.Query<ArenaSpawnTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaSpawnTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaDashTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaDashTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                shard.Lifetime -= deltaTime;
                position.Value += shard.Direction * shard.Speed * deltaTime;
                if (shard.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, shard); world.AddComponent(entity, position); }
            }
            foreach (var entity in world.Query<ArenaSplatterComponent>())
            {
                var splatter = world.GetComponent<ArenaSplatterComponent>(entity);
                splatter.Lifetime -= deltaTime;
                if (splatter.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, splatter);
            }
            foreach (var entity in world.Query<ArenaDeathFragmentComponent, PositionComponent, ArenaVisualComponent>())
            {
                var fragment = world.GetComponent<ArenaDeathFragmentComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                fragment.Lifetime -= deltaTime;
                position.Value += fragment.Velocity * deltaTime;
                fragment.Velocity *= MathF.Exp(-deltaTime * 6f);
                float fade = MathHelper.Clamp(fragment.Lifetime / fragment.InitialLifetime, 0f, 1f);
                visual.FillColor = new Color(fragment.Color.R, fragment.Color.G, fragment.Color.B, (byte)(fade * 255f));
                visual.Rotation += deltaTime * 5f;
                if (fragment.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, fragment); world.AddComponent(entity, position); world.AddComponent(entity, visual); }
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                ring.Lifetime -= deltaTime;
                ring.Radius += ring.Growth * deltaTime;
                if (ring.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ring);
            }
            foreach (var entity in world.Query<ArenaHurtFeedbackComponent>())
            {
                var hurt = world.GetComponent<ArenaHurtFeedbackComponent>(entity);
                hurt.Lifetime -= deltaTime;
                if (hurt.Lifetime <= 0f) world.RemoveComponent<ArenaHurtFeedbackComponent>(entity); else world.AddComponent(entity, hurt);
            }
            foreach (var entity in world.Query<ArenaBrainGhostComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(entity);
                ghost.Remaining -= deltaTime;
                ghost.ContactCooldown = Math.Max(0f, ghost.ContactCooldown - deltaTime);
                if (ghost.Remaining <= 0f) removals.Add(entity); else world.AddComponent(entity, ghost);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }

    public class ArenaVisualSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _trailBrush;
        private readonly Texture2D _triangleMask;
        private readonly Texture2D _diamondMask;
        private readonly Texture2D _octagonMask;
        private readonly Texture2D _circleMask;
        private readonly Texture2D _pentagonMask;
        private readonly Texture2D _hexagonMask;
        private readonly Texture2D _plusMask;
        private readonly Texture2D _roundedSquareMask;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private readonly Rectangle _arena;

        public ArenaVisualSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Rectangle arena)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _trailBrush = CreateTrailBrush(graphicsDevice);
            _triangleMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Triangle);
            _diamondMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Diamond);
            _octagonMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Octagon);
            _circleMask = CreatePremultipliedCircleMask(graphicsDevice);
            _pentagonMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Pentagon);
            _hexagonMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Hexagon);
            _plusMask = CreatePremultipliedGlyphMask(graphicsDevice, ArenaGlyphType.Plus);
            _roundedSquareMask = CreateRoundedSquareMask(graphicsDevice);
            _cameraSystem = cameraSystem;
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaVisualComponent>())
            {
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 target = visual.BaseSize;
                bool isPlayer = world.HasComponent<PlayerComponent>(entity);
                if (isPlayer && world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                {
                    float speed = velocity.Value.Length();
                    float speedDelta = speed - visual.LastMotionSpeed;
                    if (MathF.Abs(speedDelta) > 24f) visual.AccelerationPulse = MathHelper.Clamp(MathF.Abs(speedDelta) / 170f, 0f, .22f);
                    visual.AccelerationPulse = Math.Max(0f, visual.AccelerationPulse - deltaTime * 2.8f);
                    float accelerationPulse = MathHelper.Clamp(speedDelta / 260f + visual.AccelerationPulse, -0.10f, 0.24f);
                    float stretch = MathHelper.Clamp(speed / 180f + accelerationPulse, 0f, 0.32f);
                    if (MathF.Abs(velocity.Value.Y) > MathF.Abs(velocity.Value.X))
                        target = new Vector2(visual.BaseSize.X * (1f - stretch * .45f), visual.BaseSize.Y * (1f + stretch));
                    else
                        target = new Vector2(visual.BaseSize.X * (1f + stretch), visual.BaseSize.Y * (1f - stretch * .45f));
                    visual.LastMotionSpeed = speed;
                }
                else if (isPlayer)
                {
                    visual.AccelerationPulse = Math.Max(0f, visual.AccelerationPulse - deltaTime * 2.8f);
                    visual.LastMotionSpeed = 0f;
                }
                if (isPlayer && world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                {
                    float progress = 1f - MathHelper.Clamp(hurt.Lifetime / hurt.InitialLifetime, 0f, 1f);
                    float punch = MathF.Sin(progress * MathF.PI);
                    target *= 1f + punch * .24f;
                }
                if (visual.RecoilTimer > 0f)
                {
                    visual.RecoilTimer = Math.Max(0f, visual.RecoilTimer - deltaTime);
                    target *= new Vector2(0.86f, 1.15f);
                }
                if (world.TryGetComponent<ArenaVisualMotionComponent>(entity, out var motion))
                {
                    motion.Phase += deltaTime;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.ConstantSpin))
                        visual.Rotation += motion.SpinRate * deltaTime;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.MovementBank) && world.TryGetComponent<VelocityComponent>(entity, out var moving))
                    {
                        float speed = moving.Value.Length();
                        float bank = speed > 4f ? MathHelper.Clamp(moving.Value.X / speed, -1f, 1f) * motion.BankAngle : 0f;
                        // Smooth bank changes so a collider pushing an enemy against a wall
                        // cannot make its presentation snap or accumulate a bad angle.
                        float smoothedBank = MathHelper.Lerp(motion.AppliedBank, bank, MathHelper.Clamp(deltaTime * 8f, 0f, 1f));
                        visual.Rotation += smoothedBank - motion.AppliedBank;
                        motion.AppliedBank = smoothedBank;
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.FaceTarget) && world.TryGetComponent<SeekTargetComponent>(entity, out var seek))
                    {
                        Entity targetEntity = EntityLookup.Find(world, seek.TargetId);
                        if (targetEntity != null && world.TryGetComponent<PositionComponent>(targetEntity, out var targetPosition) && world.TryGetComponent<PositionComponent>(entity, out var selfPosition))
                        {
                            Vector2 offset = targetPosition.Value - selfPosition.Value;
                            if (offset.LengthSquared() > .001f)
                            {
                                float desired = MathF.Atan2(offset.Y, offset.X) + MathF.PI * .5f;
                                float difference = MathHelper.WrapAngle(desired - visual.Rotation);
                                visual.Rotation += difference * MathHelper.Clamp(deltaTime * 5f, 0f, 1f);
                            }
                        }
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.Wave))
                    {
                        float wave = MathF.Sin(motion.Phase * motion.PulseFrequency) * motion.BankAngle;
                        visual.Rotation += wave - motion.AppliedWave;
                        motion.AppliedWave = wave;
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.Pulse))
                        target *= 1f + MathF.Sin(motion.Phase * motion.PulseFrequency) * motion.PulseAmount;
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.ChargeAnticipation) && world.TryGetComponent<ArenaLeapChargeComponent>(entity, out var leap) && leap.IsWindingUp)
                    {
                        // A non-uniform ellipse is rotated into the exact locked leap vector,
                        // not merely one of the screen axes.
                        float desired = MathF.Atan2(leap.Direction.Y, leap.Direction.X);
                        visual.Rotation += MathHelper.WrapAngle(desired - visual.Rotation) * MathHelper.Clamp(deltaTime * 13f, 0f, 1f);
                        // A readable anticipation, not a cartoon snap: Charger is a circle, so this needs to stay restrained.
                        target *= new Vector2(1.15f, .88f);
                    }
                    if (motion.Mode.HasFlag(ArenaVisualMotionMode.KnockbackSpin) && world.TryGetComponent<KnockbackComponent>(entity, out var knockback))
                    {
                        float direction = knockback.Velocity.X < 0f ? -1f : 1f;
                        visual.Rotation += direction * motion.SpinRate * MathHelper.Clamp(knockback.Velocity.Length() / 300f, .25f, 2.2f) * deltaTime;
                    }
                    world.AddComponent(entity, motion);
                }
                if (world.TryGetComponent<TimedRadialFireComponent>(entity, out var radial) && radial.Cooldown > radial.Interval - .10f)
                    target *= 1.15f;
                if (world.TryGetComponent<DamageFlashComponent>(entity, out var impactFlash) && impactFlash.FlashOn)
                    target *= Math.Max(visual.BaseSize.X, visual.BaseSize.Y) >= 48f ? 1.04f : 1.09f;
                if (isPlayer)
                {
                    // Spring response belongs to the controllable player; enemy silhouettes remain crisp and readable.
                    visual.DeformationVelocity += (target - visual.DisplaySize) * (190f * deltaTime) - visual.DeformationVelocity * (15f * deltaTime);
                    visual.DisplaySize += visual.DeformationVelocity * deltaTime;
                }
                else
                {
                    // Pulse, recoil and anticipation ease into their target dimensions.
                    // This also prevents the old one-frame growth that read as an offset jump.
                    visual.DisplaySize = Vector2.Lerp(visual.DisplaySize, target, MathHelper.Clamp(deltaTime * 12f, 0f, 1f));
                    visual.DeformationVelocity = Vector2.Zero;
                }
                world.AddComponent(entity, visual);
            }
        }

        public void Draw(World world)
        {
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);
            _spriteBatch.Draw(_pixel, _arena, new Color(34, 24, 42));
            foreach (var entity in world.Query<ArenaTrailComponent>())
            {
                var trail = world.GetComponent<ArenaTrailComponent>(entity);
                DrawTrail(trail);
            }
            foreach (var entity in world.Query<PlayerComponent, ArenaAimComponent, PositionComponent>())
            {
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (!aim.HasAim) continue;
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(14f, 14f);
                Vector2 reticle = center + aim.Direction * 42f;
                DrawSmoothCircle(reticle, 4f, new Color(235, 240, 244, 210));
            }
            DrawFeedback(world);
            DrawOffscreenEnemyMarkers(world);
            foreach (var entity in world.Query<ArenaVisualComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                if (world.TryGetComponent<DamageFlashComponent>(entity, out var flash) && flash.FlashOn)
                    visual.FillColor = flash.FlashColor;
                if (world.HasComponent<PlayerComponent>(entity) && world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                {
                    float progress = 1f - MathHelper.Clamp(hurt.Lifetime / hurt.InitialLifetime, 0f, 1f);
                    float punch = MathF.Sin(progress * MathF.PI);
                    visual.FillColor = Color.Lerp(visual.FillColor, new Color(245, 58, 72), .82f * punch);
                    visual.DisplaySize *= 1f + punch * .16f;
                }
                var pos = world.GetComponent<PositionComponent>(entity).Value + (visual.BaseSize - visual.DisplaySize) * .5f;
                DrawGlyph(pos, visual);
            }
            _spriteBatch.End();
        }

        private void DrawTrail(ArenaTrailComponent trail)
        {
            if (trail.Count < 1) return;
            // Afterimage version: discrete player-shaped shadow frames, sampled from real movement history.
            const float afterimageLife = .62f;
            for (int i = 0; i < trail.Count; i++)
            {
                var frame = trail.GetOldest(i);
                float freshness = MathHelper.Clamp(1f - frame.Age / afterimageLife, 0f, 1f);
                if (freshness <= .03f) continue;
                float size = MathHelper.Lerp(7f, 28f, freshness);
                var bounds = new Rectangle((int)(frame.Position.X - size * .5f), (int)(frame.Position.Y - size * .5f), (int)size, (int)size);
                _spriteBatch.Draw(_roundedSquareMask, new Rectangle(bounds.X + 2, bounds.Y + 3, bounds.Width, bounds.Height), new Color(5, 4, 10, (int)(freshness * 95f)));
                _spriteBatch.Draw(_roundedSquareMask, bounds, new Color(54, 42, 76, (int)(freshness * 72f)));
            }
            return;
            for (int i = 0; i < trail.Count - 1; i++)
            {
                ArenaTrailPoint a = trail.GetOldest(i);
                ArenaTrailPoint b = trail.GetOldest(i + 1);
                float age = (a.Age + b.Age) * 0.5f;
                float life = .18f + trail.Strength * .36f;
                float freshness = MathHelper.Clamp(1f - age / life, 0f, 1f);
                Vector2 direction = b.Position - a.Position;
                if (direction.LengthSquared() < 0.01f) continue;
                direction.Normalize();
                Vector2 perpendicular = new Vector2(-direction.Y, direction.X);
                // The plume leaves the player's exact center, then develops its wave farther back.
                float wind = MathF.Sin(trail.FlowTime * 10f - age * 15f) * MathHelper.Lerp(.3f, 1.4f, trail.Strength) * freshness * (1f - freshness);
                float halfWidth = MathHelper.Lerp(.65f, MathHelper.Lerp(3.5f, 8f, trail.Strength), freshness);
                Vector2 offset = perpendicular * wind;
                Vector2 midpoint = (a.Position + b.Position) * 0.5f + offset;
                float length = Vector2.Distance(a.Position, b.Position) + halfWidth * 2f;
                float rotation = MathF.Atan2(direction.Y, direction.X);
                DrawSoftTrailSegment(midpoint, rotation, length, halfWidth * 2f, new Color(205, 212, 216, (int)(freshness * MathHelper.Lerp(75f, 170f, trail.Strength))));
                if (freshness > 0.32f)
                {
                    DrawSoftTrailSegment(midpoint, rotation, length, halfWidth * 0.72f, new Color(255, 255, 255, (int)(freshness * MathHelper.Lerp(55f, 135f, trail.Strength))));
                }
            }
        }

        private void DrawFeedback(World world)
        {
            // Support effects are intentionally rendered from the same relationship components that apply damage modifiers.
            foreach (var provider in world.Query<NearbyAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<NearbyAllyProtectionComponent>(provider);
                Vector2 origin = ArenaEnemySystem.GetCenter(world, provider, world.GetComponent<PositionComponent>(provider).Value);
                Entity target = EntityLookup.Find(world, protection.ProtectedEntityId);
                if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition)) continue;
                Vector2 protectedCenter = ArenaEnemySystem.GetCenter(world, target, targetPosition.Value);
                DrawLine(origin, protectedCenter, new Color(102, 165, 255, 175), 2f);
                DrawSmoothCircle(protectedCenter, 24f, new Color(34, 43, 52, 52));
                DrawSmoothCircle(protectedCenter, 21f, new Color(5, 8, 12, 12));
            }
            foreach (var provider in world.Query<AreaAllyProtectionComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(provider).IsDead) continue;
                var protection = world.GetComponent<AreaAllyProtectionComponent>(provider);
                Vector2 origin = ArenaEnemySystem.GetCenter(world, provider, world.GetComponent<PositionComponent>(provider).Value);
                // Two antialiased circle masks give the Warder a defined vector rim rather
                // than the fuzzy, low-contrast disc it previously read as.
                DrawSmoothCircle(origin, protection.Radius + 1.5f, new Color(21, 51, 38, 54));
                DrawSmoothCircle(origin, Math.Max(1f, protection.Radius - 1.5f), new Color(3, 8, 6, 12));
            }
            // Impact stains deliberately render before projectiles and actors, so deaths leave a little color in the arena.
            foreach (var entity in world.Query<ArenaSplatterComponent, PositionComponent>())
            {
                var splatter = world.GetComponent<ArenaSplatterComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                Color fill = new Color((byte)(splatter.Color.R * .82f), (byte)(splatter.Color.G * .82f), (byte)(splatter.Color.B * .82f), (byte)255);
                DrawSmoothCircle(center, splatter.Radius, fill);
                DrawSmoothCircle(center + new Vector2(splatter.Radius * .52f, -splatter.Radius * .26f), splatter.Radius * .52f, fill);
            }
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(projectile.IsPlayerOwned ? 3f : 5f);
                float radius = projectile.IsPlayerOwned ? 3.5f : 5.5f;
                Color fill = projectile.IsPlayerOwned ? new Color(240, 244, 238) : new Color(238, 72, 82);
                // Deliberately drawn as a larger vector disc with an offset ink shadow, not a pixel tile.
                DrawSmoothCircle(center + new Vector2(1.5f, 2f), radius + 1f, new Color(12, 10, 16, 210));
                DrawSmoothCircle(center, radius, fill);
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent, PositionComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                float fade = MathHelper.Clamp(ring.Lifetime / ring.InitialLifetime, 0f, 1f);
                DrawPolygon(Octagon(world.GetComponent<PositionComponent>(entity).Value, ring.Radius), new Color(ring.Color.R, ring.Color.G, ring.Color.B, (byte)(fade * 255f)), 2.5f);
            }
            foreach (var entity in world.Query<ArenaRayComponent, PositionComponent>())
            {
                var ray = world.GetComponent<ArenaRayComponent>(entity);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(start, start + ray.Direction * ray.Range, new Color(245, 238, 214, 190), 3f);
                DrawLine(start, start + ray.Direction * ray.Range, Color.White, 1f);
            }
            foreach (var entity in world.Query<ArenaBombComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<AreaDamageComponent>(entity, out var area)) continue;
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                float progress = area.HasApplied
                    ? 1f - MathHelper.Clamp(area.VisualRemaining / Math.Max(.001f, area.VisualLifetime), 0f, 1f)
                    : MathHelper.Clamp(1f - area.Delay / .2f, 0f, 1f);
                float eased = MathF.Sin(progress * MathF.PI * .5f);
                float radius = area.HasApplied ? MathHelper.Lerp(24f, area.Radius, eased) : MathHelper.Lerp(9f, 24f, eased);
                float alpha = area.HasApplied ? MathHelper.Lerp(255f, 0f, progress) : 255f;
                Color red = new Color((byte)92, (byte)18, (byte)32, (byte)alpha);
                DrawSmoothCircle(position, radius, red);
            }
            foreach (var entity in world.Query<ArenaBlackHoleComponent, PositionComponent>())
            {
                var hole = world.GetComponent<ArenaBlackHoleComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                float life = MathHelper.Clamp(hole.Remaining / hole.InitialRemaining, 0f, 1f);
                float pulse = 1f + MathF.Sin(hole.Remaining * 9f) * .08f;
                DrawSmoothCircle(center + new Vector2(3f, 4f), 31f * pulse, new Color(9, 6, 16, 240));
                DrawSmoothCircle(center, 27f * pulse, new Color(64, 31, 104, 255));
                DrawSmoothCircle(center, 13f * pulse, new Color(7, 5, 12, 255));
                DrawPolygon(Octagon(center, hole.Radius), new Color((byte)178, (byte)121, (byte)235, (byte)(105f * life)), 2f);
            }
            foreach (var field in world.Query<ArenaFreezeFieldComponent, PositionComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                float life = MathHelper.Clamp(freeze.Remaining / freeze.InitialRemaining, 0f, 1f);
                DrawSmoothCircle(center, freeze.Radius, new Color((byte)84, (byte)184, (byte)235, (byte)(32f * life)));
                DrawPolygon(Octagon(center, freeze.Radius), new Color((byte)160, (byte)234, (byte)255, (byte)(210f * life)), 2f);
                DrawPolygon(Octagon(center, freeze.Radius * .74f), new Color((byte)135, (byte)218, (byte)255, (byte)(125f * life)), 1f);
            }
            foreach (var player in world.Query<PlayerComponent, TimedDamageModifierComponent, PositionComponent>())
            {
                var shield = world.GetComponent<TimedDamageModifierComponent>(player);
                if (shield.Multiplier > 0f) continue;
                Vector2 center = ArenaEnemySystem.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value);
                float pulse = 1f + MathF.Sin(shield.Remaining * 10f) * .06f;
                DrawSmoothCircle(center, 25f * pulse, new Color((byte)94, (byte)151, (byte)255, (byte)42));
                DrawPolygon(Octagon(center, 27f * pulse), new Color((byte)158, (byte)205, (byte)255, (byte)215), 2f);
            }
            foreach (var entity in world.Query<ArenaSpawnTelegraphComponent, PositionComponent>())
            {
                var telegraph = world.GetComponent<ArenaSpawnTelegraphComponent>(entity);
                float progress = 1f - telegraph.Lifetime / telegraph.InitialLifetime;
                float radius = MathHelper.Lerp(3f, telegraph.Radius, progress);
                byte alpha = (byte)(MathHelper.Clamp(1f - progress, 0f, 1f) * 150f);
                DrawPolygon(Octagon(world.GetComponent<PositionComponent>(entity).Value, radius), new Color((byte)220, (byte)228, (byte)235, alpha), 1.2f);
            }
            foreach (var entity in world.Query<ArenaDashTelegraphComponent, PositionComponent>())
            {
                var telegraph = world.GetComponent<ArenaDashTelegraphComponent>(entity);
                float fade = MathHelper.Clamp(telegraph.Lifetime / telegraph.InitialLifetime, 0f, 1f);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(start, start + telegraph.Direction * 420f, new Color((byte)255, (byte)108, (byte)124, (byte)(fade * 190f)), 3.5f);
                DrawLine(start, start + telegraph.Direction * 420f, new Color((byte)255, (byte)232, (byte)214, (byte)(fade * 220f)), 1f);
            }
            foreach (var entity in world.Query<TelegraphedLineHazardComponent, PositionComponent>())
            {
                var beam = world.GetComponent<TelegraphedLineHazardComponent>(entity);
                Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                Color color = beam.IsActive ? new Color(255, 109, 188, 225) : new Color(255, 156, 211, 125);
                DrawLine(start, start + beam.Direction * beam.Range, color, beam.IsActive ? 4f : 1f);
                float capRadius = beam.IsActive ? 2f : .75f;
                DrawSmoothCircle(start, capRadius, color);
                DrawSmoothCircle(start + beam.Direction * beam.Range, capRadius, color);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                float fade = MathHelper.Clamp(shard.Lifetime / shard.InitialLifetime, 0f, 1f);
                Color color = new Color(shard.Color.R, shard.Color.G, shard.Color.B, (byte)(fade * 220f));
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(position - shard.Direction * shard.Length * (1f - fade), position + shard.Direction * shard.Length * fade, color, shard.Length >= 10f ? 3.5f : 1.5f);
            }
            foreach (var entity in world.Query<ArenaMuzzleFlashComponent, PositionComponent>())
            {
                var flash = world.GetComponent<ArenaMuzzleFlashComponent>(entity);
                float fade = MathHelper.Clamp(flash.Lifetime / flash.InitialLifetime, 0f, 1f);
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                DrawLine(position - flash.Direction * 3f, position + flash.Direction * (8f + fade * 5f), new Color((byte)255, (byte)255, (byte)255, (byte)(fade * 230f)), 2f);
            }
        }

        private void DrawOffscreenEnemyMarkers(World world)
        {
            CameraComponent camera = default;
            bool hasCamera = false;
            foreach (var entity in world.Query<CameraComponent>()) { camera = world.GetComponent<CameraComponent>(entity); hasCamera = true; break; }
            if (!hasCamera) return;
            Vector2 visible = new Vector2(_graphicsDevice.Viewport.Width, _graphicsDevice.Viewport.Height) / camera.Zoom;
            float left = camera.Position.X, top = camera.Position.Y;
            float right = left + visible.X, bottom = top + visible.Y;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(enemy).IsDead) continue;
                Vector2 target = ArenaEnemySystem.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                if (target.X >= left && target.X <= right && target.Y >= top && target.Y <= bottom) continue;
                Vector2 clamped = new Vector2(MathHelper.Clamp(target.X, left + 18f, right - 18f), MathHelper.Clamp(target.Y, top + 18f, bottom - 18f));
                Vector2 direction = target - clamped;
                if (direction.LengthSquared() < .01f) continue;
                direction.Normalize();
                Vector2 side = new Vector2(-direction.Y, direction.X) * 4f;
                Color color = world.TryGetComponent<ArenaBossComponent>(enemy, out _) ? new Color(255, 225, 135) : new Color(220, 228, 235, 180);
                DrawFilledPolygon(new[] { clamped + direction * 8f, clamped - direction * 5f + side, clamped - direction * 5f - side }, color);
            }
        }

        private void DrawSoftTrailSegment(Vector2 position, float rotation, float length, float width, Color color)
        {
            _spriteBatch.Draw(_trailBrush, position, null, color, rotation, new Vector2(16f, 16f), new Vector2(length / 32f, width / 32f), SpriteEffects.None, 0f);
        }

        private static Texture2D CreateTrailBrush(GraphicsDevice graphicsDevice)
        {
            const int size = 32;
            var brush = new Texture2D(graphicsDevice, size, size);
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                float alpha = MathHelper.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                data[y * size + x] = new Color((byte)255, (byte)255, (byte)255, (byte)(alpha * alpha * 255f));
            }
            brush.SetData(data);
            return brush;
        }

        private static Texture2D CreatePremultipliedGlyphMask(GraphicsDevice graphicsDevice, ArenaGlyphType glyph)
        {
            const int size = 128, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = ((x + (sx + .5f) / supersample) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / supersample) / size) * 2f - 1f;
                    var point = new Vector2(px, py);
                    bool inside = glyph switch
                    {
                        ArenaGlyphType.Triangle => IsRoundedTriangle(point),
                        ArenaGlyphType.Diamond => IsRoundedDiamond(point),
                        ArenaGlyphType.Pentagon => IsRoundedRegularPolygon(point, 5, -MathF.PI / 2f),
                        ArenaGlyphType.Hexagon => IsRoundedRegularPolygon(point, 6, MathF.PI / 6f),
                        ArenaGlyphType.Plus => IsRoundedPlus(point),
                        _ => MathF.Max(MathF.Abs(px), MathF.Abs(py)) + .4142f * MathF.Min(MathF.Abs(px), MathF.Abs(py)) <= .82f
                    };
                    if (inside) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                // AlphaBlend is premultiplied: fully transparent texels must have zero RGB too.
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static bool IsRoundedTriangle(Vector2 point)
        {
            Vector2 center = new Vector2(0f, .16f);
            // Base width follows the equilateral-triangle ratio for this 1.22-unit height.
            Vector2[] vertices = { Vector2.Lerp(new Vector2(0f, -.64f), center, .13f), Vector2.Lerp(new Vector2(.705f, .58f), center, .13f), Vector2.Lerp(new Vector2(-.705f, .58f), center, .13f) };
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .105f;
        }

        private static bool IsRoundedDiamond(Vector2 point)
        {
            Vector2[] vertices = { new Vector2(0f, -.69f), new Vector2(.69f, 0f), new Vector2(0f, .69f), new Vector2(-.69f, 0f) };
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .12f;
        }

        private static bool IsRoundedRegularPolygon(Vector2 point, int sides, float startAngle)
        {
            var vertices = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = startAngle + MathF.Tau * i / sides;
                vertices[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * .68f;
            }
            return IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= .105f;
        }

        private static bool IsRoundedPlus(Vector2 point)
        {
            // Thick crossbars retain the rectangular Wall silhouette, while rounded corners
            // keep it in the same softened vector language as the other arena glyphs.
            return IsInsideRoundedRectangle(point, .75f, .32f, .13f) ||
                   IsInsideRoundedRectangle(point, .32f, .75f, .13f);
        }

        private static bool IsInsideRoundedRectangle(Vector2 point, float halfWidth, float halfHeight, float radius)
        {
            float dx = Math.Max(MathF.Abs(point.X) - (halfWidth - radius), 0f);
            float dy = Math.Max(MathF.Abs(point.Y) - (halfHeight - radius), 0f);
            return dx * dx + dy * dy <= radius * radius;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = MathHelper.Clamp(Vector2.Dot(point - a, edge) / edge.LengthSquared(), 0f, 1f);
            return Vector2.Distance(point, a + edge * t);
        }

        private static bool IsInsideConvex(Vector2 point, Vector2[] vertices)
        {
            float sign = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 edge = vertices[(i + 1) % vertices.Length] - vertices[i];
                float cross = edge.X * (point.Y - vertices[i].Y) - edge.Y * (point.X - vertices[i].X);
                if (MathF.Abs(cross) < .0001f) continue;
                if (sign == 0f) sign = MathF.Sign(cross); else if (MathF.Sign(cross) != sign) return false;
            }
            return true;
        }

        private static float DistanceToPolygon(Vector2 point, Vector2[] vertices)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 a = vertices[i], b = vertices[(i + 1) % vertices.Length], edge = b - a;
                float t = MathHelper.Clamp(Vector2.Dot(point - a, edge) / edge.LengthSquared(), 0f, 1f);
                nearest = Math.Min(nearest, Vector2.Distance(point, a + edge * t));
            }
            return nearest;
        }

        private static Texture2D CreateRoundedSquareMask(GraphicsDevice graphicsDevice)
        {
            const int size = 128, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size); var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = MathF.Abs(((x + (sx + .5f) / supersample) / size) * 2f - 1f);
                    float py = MathF.Abs(((y + (sy + .5f) / supersample) / size) * 2f - 1f);
                    float dx = Math.Max(px - .68f, 0f), dy = Math.Max(py - .68f, 0f);
                    if (dx * dx + dy * dy <= .14f * .14f) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample)); pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels); return texture;
        }

        private static Texture2D CreatePremultipliedCircleMask(GraphicsDevice graphicsDevice)
        {
            // Warder fields are much larger than bullets, so use a denser mask than the
            // original 128px version to keep their expanded edge genuinely smooth.
            const int size = 256, supersample = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < supersample; sy++) for (int sx = 0; sx < supersample; sx++)
                {
                    float px = ((x + (sx + .5f) / supersample) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / supersample) / size) * 2f - 1f;
                    if (px * px + py * py <= .82f * .82f) coverage++;
                }
                byte alpha = (byte)(coverage * 255 / (supersample * supersample));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private void DrawSmoothCircle(Vector2 center, float radius, Color color)
        {
            int diameter = Math.Max(1, (int)MathF.Ceiling(radius * 2f));
            _spriteBatch.Draw(_circleMask, new Rectangle((int)(center.X - radius), (int)(center.Y - radius), diameter, diameter), color);
        }

        private void DrawGlyph(Vector2 position, ArenaVisualComponent visual)
        {
            float width = Math.Max(1, visual.DisplaySize.X);
            float height = Math.Max(1, visual.DisplaySize.Y);
            Vector2 center = position + new Vector2(width, height) * .5f;
            if (visual.Glyph == ArenaGlyphType.Square)
            {
                DrawRotatedGlyph(_roundedSquareMask, center + new Vector2(2f, 3f), width, height, visual.Rotation, new Color(10, 8, 14, 210));
                DrawRotatedGlyph(_roundedSquareMask, center, width, height, visual.Rotation, visual.FillColor);
                return;
            }

            Texture2D mask = visual.Glyph switch
            {
                ArenaGlyphType.Triangle => _triangleMask,
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => _diamondMask,
                ArenaGlyphType.Circle => _circleMask,
                ArenaGlyphType.Pentagon => _pentagonMask,
                ArenaGlyphType.Hexagon => _hexagonMask,
                ArenaGlyphType.Plus => _plusMask,
                _ => _octagonMask
            };
            float glyphScale = visual.Glyph == ArenaGlyphType.Triangle ? 1.25f : 1f;
            float drawWidth = width * glyphScale, drawHeight = height * glyphScale;
            DrawRotatedGlyph(mask, center + new Vector2(2f, 3f), drawWidth, drawHeight, visual.Rotation, new Color(10, 8, 14, 210));
            DrawRotatedGlyph(mask, center, drawWidth, drawHeight, visual.Rotation, visual.FillColor);
            return;

            Vector2 legacyCenter = position + new Vector2(width, height) * 0.5f;
            Vector2[] points = visual.Glyph switch
            {
                ArenaGlyphType.Triangle => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.65f), legacyCenter + new Vector2(width * 0.6f, height * 0.5f), legacyCenter + new Vector2(-width * 0.6f, height * 0.5f)
                },
                ArenaGlyphType.Diamond => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.65f), legacyCenter + new Vector2(width * 0.65f, 0), legacyCenter + new Vector2(0, height * 0.65f), legacyCenter + new Vector2(-width * 0.65f, 0)
                },
                ArenaGlyphType.Octagon => Octagon(legacyCenter, Math.Max(width, height) * 0.62f),
                _ => new[]
                {
                    legacyCenter + new Vector2(0, -height * 0.5f), legacyCenter + new Vector2(width * 0.5f, 0), legacyCenter + new Vector2(0, height * 0.5f), legacyCenter + new Vector2(-width * 0.5f, 0)
                }
            };
            // Ink shadow gives the shapes separation without the chunky nested outline that made small triangles look pixelated.
            Vector2[] shadow = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) shadow[i] = points[i] + new Vector2(2f, 3f);
            DrawFilledPolygon(shadow, new Color(10, 8, 14, 210));
            DrawFilledPolygon(ScalePoints(points, legacyCenter, 0.90f), visual.FillColor);
            if (visual.Glyph == ArenaGlyphType.Octagon)
                _spriteBatch.Draw(_pixel, new Rectangle((int)legacyCenter.X - 2, (int)legacyCenter.Y - 2, 4, 4), visual.FillColor);
        }

        private void DrawRotatedGlyph(Texture2D texture, Vector2 center, float width, float height, float rotation, Color color)
        {
            _spriteBatch.Draw(texture, center, null, color, rotation,
                new Vector2(texture.Width * .5f, texture.Height * .5f),
                new Vector2(width / texture.Width, height / texture.Height), SpriteEffects.None, 0f);
        }

        private static Vector2[] ScalePoints(Vector2[] points, Vector2 center, float scale)
        {
            var scaled = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                scaled[i] = center + (points[i] - center) * scale;
            return scaled;
        }

        private static Vector2[] Octagon(Vector2 center, float radius)
        {
            var points = new Vector2[8];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = MathF.PI / 8f + i * MathF.Tau / 8f;
                points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        private void DrawPolygon(Vector2[] points, Color color, float thickness)
        {
            for (int i = 0; i < points.Length; i++)
                DrawLine(points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private void DrawFilledPolygon(Vector2[] points, Color color)
        {
            float minY = points[0].Y;
            float maxY = points[0].Y;
            for (int i = 1; i < points.Length; i++)
            {
                minY = Math.Min(minY, points[i].Y);
                maxY = Math.Max(maxY, points[i].Y);
            }
            for (int y = (int)MathF.Ceiling(minY); y <= (int)MathF.Floor(maxY); y++)
            {
                var intersections = new List<float>();
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[(i + 1) % points.Length];
                    if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                        intersections.Add(a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                }
                intersections.Sort();
                for (int i = 0; i + 1 < intersections.Count; i += 2)
                {
                    int left = (int)MathF.Ceiling(intersections[i]);
                    int right = (int)MathF.Floor(intersections[i + 1]);
                    if (right >= left)
                        _spriteBatch.Draw(_pixel, new Rectangle(left, y, right - left + 1, 1), color);
                }
            }
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), Vector2.Zero, new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }

    /// <summary>Dedicated full-screen state treatment for menu, upgrade, and results screens.
    /// It is drawn after the arena but before the shared UI panels, so these screens never read
    /// as text laid on top of live gameplay.</summary>
    public class ArenaMenuScreenSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;

        public ArenaMenuScreenSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            bool home = ArenaMetaSystem.IsHomeOpen(world);
            bool upgrade = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool gameOver = ArenaRunSystem.IsGameOver(world);
            if (!home && !upgrade && !gameOver) return;
            Color fill = home ? new Color(19, 14, 28, 255) : new Color(14, 12, 21, 242);
            _spriteBatch.Begin();
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, _graphicsDevice.Viewport.Width, _graphicsDevice.Viewport.Height), fill);
            _spriteBatch.End();
        }
    }

    public class ArenaHudSystem
    {
        public void Update(World world)
        {
            bool frontEndOpen = ArenaMetaSystem.IsHomeOpen(world);
            ArenaRunComponent run = default;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); break; }
            foreach (var entity in world.Query<UITextComponent, ArenaHudTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                {
                    if (frontEndOpen) { text.Text = string.Empty; world.AddComponent(entity, text); continue; }
                    ArenaWeaponComponent weapon = default;
                    foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>()) { weapon = world.GetComponent<ArenaWeaponComponent>(player); break; }
                    string readiness = $"RT PRIMARY   LT RAY {(weapon.SecondaryCooldown <= 0f ? "READY" : weapon.SecondaryCooldown.ToString("0.0"))}   LB BOMB {(weapon.AbilityCooldown <= 0f ? "READY" : weapon.AbilityCooldown.ToString("0.0"))}";
                    ArenaExperienceComponent experience = default;
                    foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(player); break; }
                    ArenaStyleChainComponent chain = default;
                    foreach (var chainEntity in world.Query<ArenaStyleChainComponent>()) { chain = world.GetComponent<ArenaStyleChainComponent>(chainEntity); break; }
                    string boss = string.Empty;
                    foreach (var bossEntity in world.Query<ArenaBossComponent, StatsComponent>())
                    {
                        var bossComponent = world.GetComponent<ArenaBossComponent>(bossEntity);
                        var bossStats = world.GetComponent<StatsComponent>(bossEntity);
                        boss = $"\nBOSS {bossComponent.Kind.ToString().ToUpper()}  HP {Math.Max(0, bossStats.Health):0}/{bossStats.MaxHealth:0}";
                        break;
                    }
                    string style = chain.Count > 0 ? $"  STYLE x{chain.Count} {chain.Remaining:0.0}s" : string.Empty;
                    text.Text = run.IsGameOver ? $"RUN OVER  SCORE {run.Score}\nWAVE {run.Wave}  {run.Kills} KILLS  {run.ElapsedTime:0.0}s\nPEAK STYLE x{chain.Peak}  R / START TO RESTART" : $"ARENA: {run.Score}{style}\nWAVE {run.Wave}  KILLS {run.Kills}   TIME {run.ElapsedTime:0.0}\nXP {experience.Current}/{experience.Required}  LEVEL {experience.Level}\n{readiness}{boss}";
                }
                world.AddComponent(entity, text);
            }
            ArenaExperienceComponent xp = default;
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { xp = world.GetComponent<ArenaExperienceComponent>(player); break; }
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaXpBarComponent>())
            {
                var bar = world.GetComponent<UIProgressBarComponent>(entity);
                bar.CurrentValue = xp.Current; bar.MaxValue = xp.Required; bar.Visible = !frontEndOpen;
                world.AddComponent(entity, bar);
            }
            bool hasBoss = false;
            float bossHealth = 0f, bossMax = 1f;
            string bossName = string.Empty;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>()) { var stats = world.GetComponent<StatsComponent>(boss); var kind = world.GetComponent<ArenaBossComponent>(boss).Kind; hasBoss = !stats.IsDead; bossHealth = stats.Health; bossMax = stats.MaxHealth; bossName = kind == ArenaBossKind.Eye ? "THE WATCHER" : kind == ArenaBossKind.Worm ? "THE DIVIDER" : "THE FALSE MIND"; break; }
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaBossBarComponent>())
            {
                var bar = world.GetComponent<UIProgressBarComponent>(entity);
                bar.CurrentValue = hasBoss ? bossHealth : 0; bar.MaxValue = hasBoss ? bossMax : 1; bar.Visible = hasBoss && !frontEndOpen;
                world.AddComponent(entity, bar);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaBossNameTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = hasBoss ? bossName : string.Empty;
                world.AddComponent(entity, text);
            }
        }
    }

    public class ArenaProgressionSystem
    {
        public void Update(World world, float deltaTime)
        {
            bool upgradeOpen = IsUpgradeOpen(world);
            foreach (var pauseEntity in world.Query<GameplayPauseComponent>())
                world.AddComponent(pauseEntity, new GameplayPauseComponent(upgradeOpen));
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
            {
                var experience = world.GetComponent<ArenaExperienceComponent>(player);
                var screen = world.GetComponent<UIScreenComponent>(player);
                screen.Visible = experience.Choosing;
                world.AddComponent(player, screen);
                if (!experience.Choosing) continue;
                experience.InputLockout = Math.Max(0f, experience.InputLockout - deltaTime);
                foreach (var inputEntity in world.Query<InputComponent>())
                {
                    var input = world.GetComponent<InputComponent>(inputEntity);
                    input.Movement = Vector2.Zero;
                    world.AddComponent(inputEntity, input);
                }
                // Freeze every already-moving body before movement systems run this frame.
                foreach (var entity in world.Query<VelocityComponent>())
                {
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                }
                var cursor = world.GetComponent<UISelectionCursorComponent>(player);
                var command = world.GetComponent<UISelectionCommandComponent>(player);
                cursor.Count = 3;
                experience.SelectedIndex = cursor.Index;
                int choice = experience.InputLockout <= 0f && command.Confirm ? experience.SelectedIndex + 1 : 0;
                if (choice != 0)
                {
                    ApplyUpgrade(world, player, choice == 1 ? experience.First : choice == 2 ? experience.Second : experience.Third);
                    experience.Current -= experience.Required;
                    experience.Level++;
                    experience.Required = 6 + experience.Level * 3;
                    experience.Choosing = false;
                }
                // Persist the lockout countdown and selection cursor even before a choice is made.
                world.AddComponent(player, experience);
                cursor.Index = experience.SelectedIndex;
                world.AddComponent(player, cursor);
                var sharedExperience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(experience.Required);
                sharedExperience.Current = experience.Current;
                sharedExperience.Required = experience.Required;
                sharedExperience.Level = experience.Level;
                world.AddComponent(player, sharedExperience);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaUpgradeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                menu.Visible = experience.Choosing;
                menu.Title = "LEVEL UP // CHOOSE A MODULE";
                Entity player = null;
                foreach (var candidate in world.Query<PlayerComponent, ArenaExperienceComponent>()) { player = candidate; break; }
                menu.Entries = new[] { UpgradeLabel(world, player, experience.First), UpgradeLabel(world, player, experience.Second), UpgradeLabel(world, player, experience.Third) };
                menu.Details = new[] { UpgradeDescription(experience.First) + "\nA / ENTER SELECT", UpgradeDescription(experience.Second) + "\nA / ENTER SELECT", UpgradeDescription(experience.Third) + "\nA / ENTER SELECT" };
                menu.EntryPreviewShapes = new[] { UpgradePreview(experience.First), UpgradePreview(experience.Second), UpgradePreview(experience.Third) };
                menu.EntryPreviewColors = new[] { UpgradeColor(experience.First), UpgradeColor(experience.Second), UpgradeColor(experience.Third) };
                menu.HorizontalLayout = true;
                menu.UseLargeCardLayout = true;
                menu.SelectedIndex = experience.SelectedIndex;
                menu.ShowControls = false;
                world.AddComponent(entity, menu);
            }
        }

        public static bool IsUpgradeOpen(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
                return world.GetComponent<ArenaExperienceComponent>(player).Choosing;
            return false;
        }

        internal static ArenaUpgradeKind[] AvailableUpgrades(World world, Entity player, int level)
        {
            var available = new List<ArenaUpgradeKind>
            {
                ArenaUpgradeKind.RapidFire, ArenaUpgradeKind.PowerShot, ArenaUpgradeKind.SpreadShot,
                ArenaUpgradeKind.PiercingRounds, ArenaUpgradeKind.SwiftBolts, ArenaUpgradeKind.AbilityCapacitor,
                ArenaUpgradeKind.BlastRadius, ArenaUpgradeKind.DashDrive, ArenaUpgradeKind.ReinforcedHull
            };
            if (world.TryGetComponent<ArenaLoadoutComponent>(player, out var loadout) &&
                (loadout.Primary == ArenaLoadoutWeapon.RayGun || loadout.Secondary == ArenaLoadoutWeapon.RayGun))
                available.Add(ArenaUpgradeKind.RayCapacitor);
            if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
                available = available.Where(upgrade => (int)upgrade >= ranks.Ranks.Length || ranks.Ranks[(int)upgrade] < UpgradeMaxRank(upgrade)).ToList();
            if (available.Count == 0) available.Add(ArenaUpgradeKind.ReinforcedHull);
            int start = (level * 3) % available.Count;
            return new[] { available[start], available[(start + 3) % available.Count], available[(start + 6) % available.Count] };
        }

        private static string Describe(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE  // faster primary shots",
            ArenaUpgradeKind.PowerShot => "POWER SHOT  // +1 primary damage",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT  // add two side rounds",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR  // ray recharges faster",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS  // shots pass through +1 target",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS  // projectile speed +45",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR  // ability recharges faster",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS  // pulse and bomb area +20",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE  // recharge faster and travel farther",
            _ => "REINFORCED HULL  // restore 2 health"
        };

        internal static string UpgradeName(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE",
            ArenaUpgradeKind.PowerShot => "POWER SHOT",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE",
            _ => "REINFORCED HULL"
        };

        internal static string UpgradeDescription(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "Increase primary firing cadence.",
            ArenaUpgradeKind.PowerShot => "Increase primary projectile damage.",
            ArenaUpgradeKind.SpreadShot => "Add two extra side rounds per level.",
            ArenaUpgradeKind.PiercingRounds => "Each projectile pierces one additional enemy.",
            ArenaUpgradeKind.SwiftBolts => "Increase projectile travel speed by 45.",
            ArenaUpgradeKind.AbilityCapacitor => "Shorten the equipped ability's recharge.",
            ArenaUpgradeKind.RayCapacitor => "Shorten secondary ray recharge.",
            ArenaUpgradeKind.BlastRadius => "Increase bomb and pulse radius by 20.",
            ArenaUpgradeKind.DashDrive => "Shorten recharge and extend dash distance.",
            _ => "Restore two points of hull integrity."
        };

        internal static UIPreviewShape UpgradePreview(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => UIPreviewShape.Triangle,
            ArenaUpgradeKind.PowerShot => UIPreviewShape.Octagon,
            ArenaUpgradeKind.SpreadShot => UIPreviewShape.Diamond,
            ArenaUpgradeKind.PiercingRounds => UIPreviewShape.Hexagon,
            ArenaUpgradeKind.SwiftBolts => UIPreviewShape.Triangle,
            ArenaUpgradeKind.AbilityCapacitor => UIPreviewShape.Circle,
            ArenaUpgradeKind.RayCapacitor => UIPreviewShape.Diamond,
            ArenaUpgradeKind.BlastRadius => UIPreviewShape.Circle,
            ArenaUpgradeKind.DashDrive => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        internal static Color UpgradeColor(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => new Color(248, 221, 112),
            ArenaUpgradeKind.PowerShot => new Color(244, 126, 104),
            ArenaUpgradeKind.SpreadShot => new Color(157, 226, 213),
            ArenaUpgradeKind.PiercingRounds => new Color(135, 218, 255),
            ArenaUpgradeKind.SwiftBolts => new Color(255, 185, 95),
            ArenaUpgradeKind.AbilityCapacitor => new Color(178, 121, 235),
            ArenaUpgradeKind.RayCapacitor => new Color(247, 230, 183),
            ArenaUpgradeKind.BlastRadius => new Color(255, 142, 97),
            ArenaUpgradeKind.DashDrive => new Color(124, 228, 240),
            _ => new Color(192, 255, 203)
        };

        internal static int UpgradeMaxRank(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire or ArenaUpgradeKind.PowerShot or ArenaUpgradeKind.ReinforcedHull => 4,
            ArenaUpgradeKind.SpreadShot or ArenaUpgradeKind.PiercingRounds or ArenaUpgradeKind.SwiftBolts or
                ArenaUpgradeKind.AbilityCapacitor or ArenaUpgradeKind.RayCapacitor or ArenaUpgradeKind.BlastRadius or ArenaUpgradeKind.DashDrive => 3,
            _ => 1
        };

        internal static string UpgradeLabel(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            int rank = 0;
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                rank = ranks.Ranks[(int)upgrade];
            return $"{UpgradeName(upgrade)}  {rank}/{UpgradeMaxRank(upgrade)}";
        }

        internal static void ApplyUpgrade(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            var ranks = world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var existingRanks) ? existingRanks : new ArenaUpgradeRanksComponent();
            if (ranks.Ranks == null || ranks.Ranks.Length != Enum.GetValues(typeof(ArenaUpgradeKind)).Length) ranks = new ArenaUpgradeRanksComponent();
            int index = (int)upgrade;
            if (ranks.Ranks[index] >= UpgradeMaxRank(upgrade)) return;
            ranks.Ranks[index]++;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel++; break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage += 1f; break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel++; break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel++; break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus += 45f; break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval = Math.Max(.35f, weapon.SecondaryInterval - .2f); break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval = Math.Max(3f, weapon.AbilityInterval - .8f); break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus += 20f; break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = Math.Max(.22f, dash.CooldownDuration - .06f); dash.DistanceLevel++; world.AddComponent(player, dash); }
                    break;
                case ArenaUpgradeKind.ReinforcedHull:
                    if (world.TryGetComponent<StatsComponent>(player, out var stats)) { stats.Health = Math.Min(stats.MaxHealth, stats.Health + 2f); world.AddComponent(player, stats); }
                    break;
            }
                world.AddComponent(player, weapon);
        }

        internal static void ChangeUpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade, int direction)
        {
            if (direction > 0) { ApplyUpgrade(world, player, upgrade); return; }
            if (!world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) || ranks.Ranks == null) return;
            int index = (int)upgrade;
            if (index >= ranks.Ranks.Length || ranks.Ranks[index] <= 0) return;
            ranks.Ranks[index]--;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel = Math.Max(0, weapon.FireRateLevel - 1); break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage = Math.Max(0f, weapon.ProjectileDamage - 1f); break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel = Math.Max(0, weapon.SpreadLevel - 1); break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel = Math.Max(0, weapon.PierceLevel - 1); break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus = Math.Max(0f, weapon.ProjectileSpeedBonus - 45f); break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval += .2f; break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval += .8f; break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus = Math.Max(0f, weapon.AreaRadiusBonus - 20f); break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration += .06f; dash.DistanceLevel = Math.Max(0, dash.DistanceLevel - 1); world.AddComponent(player, dash); }
                    break;
            }
            world.AddComponent(player, weapon);
        }
    }

    public class ArenaDebugSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            bool toggle = keyboard.IsKeyDown(Keys.F3) && _previousKeyboard.IsKeyUp(Keys.F3);
            var gamePad = GamePad.GetState(PlayerIndex.One);
            ArenaDebugComponent debug = default;
            Entity state = null;
            foreach (var entity in world.Query<ArenaDebugComponent>()) { state = entity; debug = world.GetComponent<ArenaDebugComponent>(entity); break; }
            if (state != null && toggle) { debug.Enabled = !debug.Enabled; world.AddComponent(state, debug); }
            ArenaDebugSandboxComponent sandboxState = default;
            bool sandbox = state != null && world.TryGetComponent<ArenaDebugSandboxComponent>(state, out sandboxState) && sandboxState.Active;
            if (state != null && world.TryGetComponent<UIScreenComponent>(state, out var sandboxScreen))
            {
                sandboxScreen.Visible = sandbox && sandboxState.MenuOpen;
                world.AddComponent(state, sandboxScreen);
            }
            if (sandbox)
            {
                bool menuToggle = (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M)) ||
                    (gamePad.IsConnected && gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
                if (menuToggle) { sandboxState.MenuOpen = !sandboxState.MenuOpen; sandboxState.Selection = 0; world.AddComponent(state, sandboxState); }
                if (sandboxState.MenuOpen)
                {
                    int roleCount = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
                    int count = sandboxState.Page == 0 ? 3 : sandboxState.Page == 1 ? roleCount + 3 : sandboxState.Page == 2 ? Enum.GetValues(typeof(ArenaUpgradeKind)).Length : sandboxState.Page == 3 ? 3 : sandboxState.Page == 4 || sandboxState.Page == 5 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : Enum.GetValues(typeof(ArenaLoadoutAbility)).Length;
                    int step = sandboxState.Page == 1 ? 4 : 1;
                    if ((keyboard.IsKeyDown(Keys.Down) && _previousKeyboard.IsKeyUp(Keys.Down)) || (gamePad.DPad.Down == ButtonState.Pressed && _previousGamePad.DPad.Down == ButtonState.Released)) sandboxState.Selection = (sandboxState.Selection + step) % count;
                    if ((keyboard.IsKeyDown(Keys.Up) && _previousKeyboard.IsKeyUp(Keys.Up)) || (gamePad.DPad.Up == ButtonState.Pressed && _previousGamePad.DPad.Up == ButtonState.Pressed)) sandboxState.Selection = (sandboxState.Selection + count - step) % count;
                    bool right = (keyboard.IsKeyDown(Keys.Right) && _previousKeyboard.IsKeyUp(Keys.Right)) || (gamePad.DPad.Right == ButtonState.Pressed && _previousGamePad.DPad.Right == ButtonState.Released);
                    bool left = (keyboard.IsKeyDown(Keys.Left) && _previousKeyboard.IsKeyUp(Keys.Left)) || (gamePad.DPad.Left == ButtonState.Pressed && _previousGamePad.DPad.Left == ButtonState.Released);
                    if (sandboxState.Page == 1 && right) sandboxState.Selection = (sandboxState.Selection + 1) % count;
                    if (sandboxState.Page == 1 && left) sandboxState.Selection = (sandboxState.Selection + count - 1) % count;
                    bool accept = (keyboard.IsKeyDown(Keys.Enter) && _previousKeyboard.IsKeyUp(Keys.Enter)) || (gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released);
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
                        else if (index < roleCount + 3)
                        {
                            int bossIndex = index - roleCount;
                            int wave = bossIndex == 0 ? 5 : bossIndex == 1 ? 10 : 15;
                            foreach (var runEntity in world.Query<ArenaRunComponent>()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); run.Wave = wave; run.SpawnRemaining = 0; run.BossSpawnedWave = -1; world.AddComponent(runEntity, run); }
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
                menu.Visible = sandbox && sandboxState.MenuOpen;
                menu.SelectedIndex = sandboxState.Selection;
                menu.ShowControls = true;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseUpgradeTableLayout = false;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                menu.EntryCurrentRanks = Array.Empty<int>();
                menu.EntryMaxRanks = Array.Empty<int>();
                if (sandboxState.Page == 0)
                {
                    menu.Title = "SANDBOX // M CLOSE";
                    menu.Entries = new[] { "ENEMIES + BOSSES", "RUN UPGRADES", "WEAPONS + ABILITIES" };
                    menu.Details = new[] { "Choose a hostile design or any boss to spawn in the arena.", "Inspect and change every in-run upgrade rank.", "Swap equipped weapons and abilities while testing." };
                }
                else if (sandboxState.Page == 1)
                {
                    menu.Title = "SANDBOX // ENEMIES + BOSSES // DELETE BACK";
                    string[] all = Enum.GetNames(typeof(ArenaEnemyRole));
                    menu.Entries = all.Concat(new[] { "THE WATCHER", "THE DIVIDER", "THE FALSE MIND" }).ToArray();
                    menu.EntryPreviewShapes = new UIPreviewShape[all.Length + 3];
                    menu.EntryPreviewColors = new Color[all.Length + 3];
                    for (int i = 0; i < all.Length; i++) { var definition = ArenaArchetypes.Enemy((ArenaEnemyRole)i); menu.EntryPreviewShapes[i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[i] = definition.Color; }
                    for (int i = 0; i < 3; i++) { var definition = ArenaBossArchetypes.Boss((ArenaBossKind)i); menu.EntryPreviewShapes[all.Length + i] = UIPreviewShape.Octagon; menu.EntryPreviewColors[all.Length + i] = definition.Color; }
                    menu.Details = new[] { "Arrow keys / D-pad move the grid. ENTER / A spawns the selected card." };
                    menu.GridColumns = 4;
                }
                else if (sandboxState.Page == 2)
                {
                    menu.Title = "SANDBOX // RUN UPGRADES // DELETE BACK";
                    var upgrades = Enum.GetValues(typeof(ArenaUpgradeKind)).Cast<ArenaUpgradeKind>().ToArray();
                    Entity player = null;
                    foreach (var candidate in world.Query<PlayerComponent, ArenaWeaponComponent>()) { player = candidate; break; }
                    menu.Entries = upgrades.Select(ArenaProgressionSystem.UpgradeName).ToArray();
                    menu.Details = upgrades.Select(ArenaProgressionSystem.UpgradeDescription).ToArray();
                    menu.EntryPreviewShapes = upgrades.Select(ArenaProgressionSystem.UpgradePreview).ToArray();
                    menu.EntryPreviewColors = upgrades.Select(ArenaProgressionSystem.UpgradeColor).ToArray();
                    menu.EntryCurrentRanks = upgrades.Select(upgrade => UpgradeRank(world, player, upgrade)).ToArray();
                    menu.EntryMaxRanks = upgrades.Select(ArenaProgressionSystem.UpgradeMaxRank).ToArray();
                    menu.UseUpgradeTableLayout = true;
                    menu.ShowControls = false;
                }
                else if (sandboxState.Page == 3)
                {
                    menu.Title = "SANDBOX // LOADOUT TEST // DELETE BACK";
                    menu.Entries = new[] { "PRIMARY WEAPON", "SECONDARY WEAPON", "ABILITY" };
                    menu.Details = new[] { "Swap the right-trigger weapon.", "Swap the left-trigger weapon.", "Swap the right-bumper ability." };
                }
                else if (sandboxState.Page == 4 || sandboxState.Page == 5)
                {
                    bool primary = sandboxState.Page == 4;
                    var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                    menu.Title = primary ? "SANDBOX // PRIMARY WEAPON // DELETE BACK" : "SANDBOX // SECONDARY WEAPON // DELETE BACK";
                    menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                    menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                    menu.GridColumns = 3;
                }
                else
                {
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    menu.Title = "SANDBOX // ABILITY // DELETE BACK";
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
            _ => UIPreviewShape.Octagon
        };

        private static UIPreviewShape AbilityPreview(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle,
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
            _ => new Color(247, 230, 183)
        };
    }

    public class ArenaRestartSystem
    {
        private readonly ECS_Base.Game1 _game;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public ArenaRestartSystem(ECS_Base.Game1 game)
        {
            _game = game;
        }

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            if (ArenaRunSystem.IsGameOver(world))
            {
                bool restart = (keyboard.IsKeyDown(Keys.R) && _previousKeyboard.IsKeyUp(Keys.R)) ||
                               (gamePad.IsConnected && gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released);
                if (restart)
                {
                    bool sandbox = world.Query<ArenaDebugSandboxComponent>().Any(entity => world.GetComponent<ArenaDebugSandboxComponent>(entity).Active);
                    if (sandbox) _game.RequestRestartIntoSandbox(); else _game.RequestRestartIntoGameplay();
                }
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }
    }
}
