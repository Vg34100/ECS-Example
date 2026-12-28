using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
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
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaProgressionSystem
    {
        private static readonly Rectangle Screen = new Rectangle(0, 0, 1280, 720);
        private MouseState _previousMouse;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private UIClickGate _clickGate;
        private float _cardTime;

        /// <summary>Level-up card under a game-frame pointer position (menus may be drawn scaled), or -1.</summary>
        internal static int PointerCard(Point screenPoint, float uiScale, int cards = 3) =>
            UIMenuGeometry.FindLevelUpCard(Screen, cards, UIScaling.MenuPointer(screenPoint, uiScale));

        public void Update(World world, float deltaTime)
        {
            var mouse = InputDevices.Mouse();
            var previousMouse = _previousMouse;
            _previousMouse = mouse;
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            // REROLL (R / pad Y) and BANISH (X / pad X): fresh presses only, so a key held from play does nothing.
            bool rerollPressed = (keyboard.IsKeyDown(Keys.R) && _previousKeyboard.IsKeyUp(Keys.R)) ||
                                 (gamePad.IsConnected && gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
            bool banishPressed = (keyboard.IsKeyDown(Keys.X) && _previousKeyboard.IsKeyUp(Keys.X)) ||
                                 (gamePad.IsConnected && gamePad.Buttons.X == ButtonState.Pressed && _previousGamePad.Buttons.X == ButtonState.Released);
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            if (ArenaStorySystem.IsInStoryRun(world))
            {
                bool isStoryPaused = ArenaPauseSystem.IsPaused(world);
                foreach (var pauseEntity in world.Query<GameplayPauseComponent>()) world.AddComponent(pauseEntity, new GameplayPauseComponent(isStoryPaused));
                foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent, UIScreenComponent>())
                {
                    var experience = world.GetComponent<ArenaExperienceComponent>(player); experience.Choosing = false; world.AddComponent(player, experience);
                    var screen = world.GetComponent<UIScreenComponent>(player); screen.Visible = false; world.AddComponent(player, screen);
                }
                foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
                {
                    var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity); menu.Visible = false; world.AddComponent(menuEntity, menu);
                }
                _clickGate = default;
                return;
            }
            bool upgradeOpen = IsUpgradeOpen(world);
            if (!upgradeOpen) { _clickGate = default; _cardTime = 0f; }
            else _cardTime += deltaTime;
            bool isPaused = upgradeOpen || ArenaPauseSystem.IsPaused(world) || ArenaFinale.IsModalOpen(world); // vr2-finale: RUN COMPLETE / LOOP screens
            foreach (var pauseEntity in world.Query<GameplayPauseComponent>())
                world.AddComponent(pauseEntity, new GameplayPauseComponent(isPaused));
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
                int cards = CardCount(world, experience); // VOLTAGE NARROW CHOICE: 2
                cursor.Count = cards;
                cursor.Index = Math.Clamp(cursor.Index, 0, cards - 1);
                // Mouse: hovering a card selects it (only when the pointer moves, so a resting cursor does not fight the
                // keys); a click picks it, but only a press that started here after the lockout (see UIClickGate).
                bool accepting = experience.InputLockout <= 0f && !ArenaPauseSystem.IsPaused(world);
                int hovered = PointerCard(mouse.Position, UIScaling.Scale, cards);
                if (hovered >= 0 && mouse.Position != previousMouse.Position) cursor.Index = hovered;
                // REROLL / BANISH buttons under the cards: a full click (press and release) on the button.
                int actionCount = ArenaOfferActions.Count(world, player);
                var pointer = UIScaling.MenuPointer(mouse.Position, UIScaling.Scale);
                _hoveredAction = UIMenuGeometry.FindCardAction(Screen, actionCount, pointer);
                bool pressedNow = mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released;
                bool releasedNow = mouse.LeftButton == ButtonState.Released && previousMouse.LeftButton == ButtonState.Pressed;
                if (pressedNow) _actionPressStarted = _hoveredAction;
                bool actionClick = releasedNow && _hoveredAction >= 0 && _hoveredAction == _actionPressStarted;
                if (releasedNow) _actionPressStarted = -1;
                int clicked = _clickGate.Update(accepting, hovered,
                    mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released,
                    mouse.LeftButton == ButtonState.Released && previousMouse.LeftButton == ButtonState.Pressed);
                if (clicked >= 0) cursor.Index = clicked;
                if (cursor.Index != experience.SelectedIndex) VectorAudioService.PlayUiSound(UiSound.Move);
                experience.SelectedIndex = cursor.Index;
                if (accepting)
                {
                    var action = ArenaOfferActions.None;
                    if (rerollPressed || (actionClick && ArenaOfferActions.At(world, player, _hoveredAction) == ArenaOfferActions.Reroll)) action = ArenaOfferActions.Reroll;
                    else if (banishPressed || (actionClick && ArenaOfferActions.At(world, player, _hoveredAction) == ArenaOfferActions.Banish)) action = ArenaOfferActions.Banish;
                    if (action != ArenaOfferActions.None)
                    {
                        if (ArenaOfferActions.TryUse(world, player, ref experience, action, ArenaModeRun.UpgradeRandom(world)))
                        {
                            VectorAudioService.PlayUiSound(UiSound.Purchase);
                            experience.InputLockout = ArenaOfferActions.LockoutAfterUse;
                            _cardTime = 0f;
                        }
                        else VectorAudioService.PlayUiSound(UiSound.Error);
                    }
                }
                int choice = accepting && experience.InputLockout <= 0f && (command.Confirm || clicked >= 0) ? experience.SelectedIndex + 1 : 0;
                if (choice != 0)
                {
                    var card = Cards(world, experience)[Math.Clamp(choice - 1, 0, cards - 1)];
                    VectorAudioService.PlayUiSound(UiSound.Equip);
                    if (card.Evolution.HasValue)
                    {
                        ArenaEvolutionRules.Grant(world, player, card.Evolution.Value);
                        Codex.VectorCodex.EvolutionTaken(card.Evolution.Value);
                    }
                    else
                    {
                        ApplyUpgrade(world, player, card.Upgrade);
                        Codex.VectorCodex.UpgradePicked(card.Upgrade);
                    }
                    experience.EvolutionOffered = false;
                    experience.Current -= experience.Required;
                    experience.Level++;
                    experience.Required = ArenaXpCurve.Required(experience.Level);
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
            SyncUpgradeViews(world);
        }

        /// <summary>Level-up card menu and text, from the player's experience (Choosing = visible).</summary>
        private void SyncUpgradeViews(World world)
        {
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
                menu.Title = "LEVEL UP";
                menu.SideTitle = "CHOOSE A MODULE";
                menu.Hints = new[] { UIKeyHints.Horizontal("BROWSE"), UIKeyHints.Confirm("SELECT") };
                Entity player = null;
                foreach (var candidate in world.Query<PlayerComponent, ArenaExperienceComponent>()) { player = candidate; break; }
                var offers = Cards(world, experience);
                menu.Entries = offers.Select(card => card.Evolution.HasValue ? ArenaEvolutions.Get(card.Evolution.Value).Name : UpgradeName(card.Upgrade)).ToArray();
                menu.EntryOfferedRanks = offers.Select(card => card.Evolution.HasValue ? 1 : ArenaUpgradeIcons.OfferedRank(card.Upgrade, UpgradeRank(world, player, card.Upgrade))).ToArray();
                menu.EntryRare = offers.Select(card => !card.Evolution.HasValue && IsRareUpgrade(card.Upgrade)).ToArray();
                menu.EntryEvolved = offers.Select(card => card.Evolution.HasValue).ToArray();
                menu.EvolvedAccent = ArenaEvolutionTuning.Accent;
                menu.AnimationTime = _cardTime;
                menu.CalmMotion = ArenaImpactFeedback.ReducedFlashing(world);
                menu.Details = offers.Select(card => card.Evolution.HasValue
                    ? ArenaEvolutionRules.CardText(world, player, ArenaEvolutions.Get(card.Evolution.Value)) : UpgradeDescription(card.Upgrade)).ToArray();
                menu.EntryPreviewShapes = offers.Select(card => UpgradePreview(card.Upgrade)).ToArray();
                menu.EntryPreviewColors = offers.Select(card => card.Evolution.HasValue ? ArenaUpgradeIcons.EvolvedColor(card.Evolution.Value) : UpgradeColor(card.Upgrade)).ToArray();
                menu.EntryCurrentRanks = offers.Select(card => card.Evolution.HasValue || ArenaRoundUpgrades.IsRepeatable(card.Upgrade) ? 0 : UpgradeRank(world, player, card.Upgrade)).ToArray();
                // Card icons show the rank the card would give; an evolution shows its base at max rank inside a halo.
                menu.EntryPreviewIcons = offers.Select(card => card.Evolution.HasValue ? ArenaUpgradeIcons.EvolvedIcon(card.Evolution.Value)
                    : ArenaUpgradeIcons.Icon(card.Upgrade, ArenaUpgradeIcons.OfferedRank(card.Upgrade, UpgradeRank(world, player, card.Upgrade)))).ToArray();
                menu.EntryMaxRanks = offers.Select(card => card.Evolution.HasValue ? 1 : UpgradeMaxRank(card.Upgrade)).ToArray();
                menu.CardActions = ArenaOfferActions.Buttons(world, player, experience);
                menu.HoveredCardAction = _hoveredAction;
                menu.HorizontalLayout = true;
                menu.UseLargeCardLayout = true;
                menu.SelectedIndex = experience.SelectedIndex;
                menu.ShowControls = false;
                world.AddComponent(entity, menu);
            }
            _syncedChoosing = IsUpgradeOpen(world);
        }

        private bool _syncedChoosing;
        private int _hoveredAction = -1, _actionPressStarted = -1;

        /// <summary>
        /// Late pass (<see cref="ArenaViewSyncSystem"/>, end of the update): XP is gained after this system runs, so the cards
        /// used to open one frame after the dark backdrop (ArenaMenuScreenSystem reads <see cref="IsUpgradeOpen"/> directly).
        /// </summary>
        internal void SyncViewsIfChanged(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world)) return; // Story never shows level-up cards (Update closes them)
            bool choosing = IsUpgradeOpen(world);
            if (choosing == _syncedChoosing) return;
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent, UIScreenComponent>().ToList())
            {
                var screen = world.GetComponent<UIScreenComponent>(player);
                screen.Visible = world.GetComponent<ArenaExperienceComponent>(player).Choosing;
                world.AddComponent(player, screen);
            }
            SyncUpgradeViews(world);
        }

        /// <summary>One level-up card: a round upgrade, or an evolution (then Upgrade is its base).</summary>
        internal readonly struct LevelUpCard
        {
            public readonly ArenaUpgradeKind Upgrade;
            public readonly ArenaEvolutionKind? Evolution;
            public LevelUpCard(ArenaUpgradeKind upgrade, ArenaEvolutionKind? evolution = null) { Upgrade = upgrade; Evolution = evolution; }
        }

        /// <summary>
        /// The cards this level-up shows, in order: the EVOLVED card first when one is offered, then the normal draws, as many
        /// as the run allows (VOLTAGE NARROW CHOICE = 2), so an evolution never pushes out every normal choice.
        /// </summary>
        internal static LevelUpCard[] Cards(World world, ArenaExperienceComponent experience)
        {
            int count = CardCount(world, experience);
            var cards = new List<LevelUpCard>(count);
            if (experience.EvolutionOffered)
                cards.Add(new LevelUpCard(ArenaEvolutions.Get(experience.Evolution).Base, experience.Evolution));
            foreach (var upgrade in new[] { experience.First, experience.Second, experience.Third })
                if (cards.Count < count) cards.Add(new LevelUpCard(upgrade));
            return cards.ToArray();
        }

        /// <summary>How many cards this level-up shows (an evolution always leaves at least one normal card beside it).</summary>
        internal static int CardCount(World world, ArenaExperienceComponent experience)
        {
            int count = ArenaVoltageRun.UpgradeChoices(world);
            return experience.EvolutionOffered ? Math.Max(2, count) : count;
        }

        public static bool IsUpgradeOpen(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
                return world.GetComponent<ArenaExperienceComponent>(player).Choosing;
            return false;
        }

        private static readonly Random UpgradeRandom = new Random();

        /// <summary>
        /// Three distinct random upgrade offers from the upgrades the player can still rank up, plus the cards outside the
        /// capped pool (see ArenaRoundUpgrades.Extras). Never a capped card (it used to pad with a maxed REINFORCED HULL that did nothing).
        /// </summary>
        internal static ArenaUpgradeKind[] AvailableUpgrades(World world, Entity player, Random random = null) => AvailableUpgrades(world, player, random, null);

        /// <summary>
        /// As above, never offering a BANISHed upgrade, and avoiding <paramref name="avoid"/> (the cards on screen, for a
        /// REROLL) while enough others are left.
        /// </summary>
        internal static ArenaUpgradeKind[] AvailableUpgrades(World world, Entity player, Random random, ICollection<ArenaUpgradeKind> avoid)
        {
            var available = new List<ArenaUpgradeKind>
            {
                ArenaUpgradeKind.RapidFire, ArenaUpgradeKind.PowerShot, ArenaUpgradeKind.SpreadShot,
                ArenaUpgradeKind.PiercingRounds, ArenaUpgradeKind.SwiftBolts, ArenaUpgradeKind.AbilityCapacitor,
                ArenaUpgradeKind.BlastRadius, ArenaUpgradeKind.DashDrive, ArenaUpgradeKind.ReinforcedHull,
                ArenaUpgradeKind.BouncingShots, ArenaUpgradeKind.LargerShots, ArenaUpgradeKind.LongerRange, ArenaUpgradeKind.CriticalShot,
                ArenaUpgradeKind.ExplosiveShots, ArenaUpgradeKind.SplittingShots, ArenaUpgradeKind.HomingShots, ArenaUpgradeKind.Knockback,
                ArenaUpgradeKind.Execution, ArenaUpgradeKind.Momentum, ArenaUpgradeKind.LastShot, ArenaUpgradeKind.CloseQuarters,
                ArenaUpgradeKind.Crossfire, ArenaUpgradeKind.Aftershock, ArenaUpgradeKind.DashShot, ArenaUpgradeKind.PerfectReload,
                ArenaUpgradeKind.Deflector, ArenaUpgradeKind.ReflectDash, ArenaUpgradeKind.Uplink, ArenaUpgradeKind.Loyalty, ArenaUpgradeKind.Sidearm,
                ArenaUpgradeKind.Surge, ArenaUpgradeKind.GlassCannon, ArenaUpgradeKind.HeavyRounds, ArenaUpgradeKind.Redline, ArenaUpgradeKind.Salvage
            };
            if (world.TryGetComponent<ArenaLoadoutComponent>(player, out var loadout))
            {
                if (loadout.Primary == ArenaLoadoutWeapon.RayGun || loadout.Secondary == ArenaLoadoutWeapon.RayGun)
                    available.Add(ArenaUpgradeKind.RayCapacitor);
                // Never offer a card that changes nothing for this loadout (balance pass 2026-12-27).
                available = available.Where(upgrade => ArenaUpgradeRelevance.DoesSomething(upgrade, loadout)).ToList();
            }
            if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
                available = available.Where(upgrade => (int)upgrade >= ranks.Ranks.Length || ranks.Ranks[(int)upgrade] < UpgradeMaxRank(upgrade)).ToList();
            if (world.TryGetComponent<ECS_Base.Mechanics.Progression.Components.OfferTokensComponent>(player, out var tokens))
                available = available.Where(upgrade => !ECS_Base.Mechanics.Progression.Data.OfferTokens.IsBanned(tokens, (int)upgrade)).ToList();
            // Cards outside the capped pool: REPAIR competes with the rest whenever the hull is damaged; OVERCLOCK, BOUNTY and
            // DIVIDEND only fill the offer once fewer than three capped cards are left, so a full build still gets a real choice.
            var extras = ArenaRoundUpgrades.Extras.Where(upgrade => ArenaRoundUpgrades.RepeatableUseful(world, player, upgrade) && !IsBanished(world, player, upgrade)).ToList();
            if (extras.Contains(ArenaUpgradeKind.Repair)) available.Add(ArenaUpgradeKind.Repair);
            if (available.Count(upgrade => !ArenaRoundUpgrades.IsExtra(upgrade)) < 3)
                foreach (var upgrade in extras) if (!available.Contains(upgrade)) available.Add(upgrade);
            if (avoid != null && avoid.Count > 0 && available.Count(upgrade => !avoid.Contains(upgrade)) >= 3)
                available = available.Where(upgrade => !avoid.Contains(upgrade)).ToList();
            random ??= UpgradeRandom;
            // Weighted draw without replacement: rare one-level upgrades show up less often than normal ones.
            var offers = new List<ArenaUpgradeKind>();
            while (offers.Count < 3 && available.Count > 0)
            {
                double total = available.Sum(UpgradeWeight);
                double roll = random.NextDouble() * total;
                int pick = available.Count - 1;
                for (int i = 0; i < available.Count; i++)
                {
                    roll -= UpgradeWeight(available[i]);
                    if (roll < 0) { pick = i; break; }
                }
                offers.Add(available[pick]);
                available.RemoveAt(pick);
            }
            // Never a capped card. Only if every card is banished: repeatables that always work.
            foreach (var filler in new[] { ArenaUpgradeKind.OverclockDamage, ArenaUpgradeKind.OverclockCycle, ArenaUpgradeKind.Bounty })
                if (offers.Count < 3 && !offers.Contains(filler)) offers.Add(filler);
            return offers.ToArray();
        }

        private static bool IsBanished(World world, Entity player, ArenaUpgradeKind upgrade) =>
            player != null && world.TryGetComponent<ECS_Base.Mechanics.Progression.Components.OfferTokensComponent>(player, out var tokens) &&
            ECS_Base.Mechanics.Progression.Data.OfferTokens.IsBanned(tokens, (int)upgrade);

        /// <summary>Relative chance of a card in a level-up draw (normal upgrades weigh 1).</summary>
        public const double RareUpgradeWeight = .3;

        /// <summary>Rare upgrades are the single-rank rule-changers; they are offered at <see cref="RareUpgradeWeight"/>.</summary>
        internal static bool IsRareUpgrade(ArenaUpgradeKind upgrade) => upgrade is ArenaUpgradeKind.Momentum or ArenaUpgradeKind.LastShot or
            ArenaUpgradeKind.CloseQuarters or ArenaUpgradeKind.Crossfire or ArenaUpgradeKind.Aftershock or ArenaUpgradeKind.DashShot or ArenaUpgradeKind.PerfectReload or
            ArenaUpgradeKind.ReflectDash or ArenaUpgradeKind.Surge or ArenaUpgradeKind.GlassCannon or ArenaUpgradeKind.Redline;

        internal static double UpgradeWeight(ArenaUpgradeKind upgrade) =>
            upgrade == ArenaUpgradeKind.Repair ? ArenaRoundUpgrades.RepeatableWeight : IsRareUpgrade(upgrade) ? RareUpgradeWeight : 1.0;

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
            ArenaUpgradeKind.BouncingShots => "BOUNCING SHOTS",
            ArenaUpgradeKind.LargerShots => "LARGER SHOTS",
            ArenaUpgradeKind.LongerRange => "LONGER RANGE",
            ArenaUpgradeKind.CriticalShot => "CRITICAL SHOT",
            ArenaUpgradeKind.ExplosiveShots => "EXPLOSIVE SHOTS",
            ArenaUpgradeKind.SplittingShots => "SPLITTING SHOTS",
            ArenaUpgradeKind.HomingShots => "HOMING SHOTS",
            ArenaUpgradeKind.Knockback => "KNOCKBACK",
            ArenaUpgradeKind.Execution => "EXECUTION",
            ArenaUpgradeKind.Momentum => "MOMENTUM",
            ArenaUpgradeKind.LastShot => "LAST SHOT",
            ArenaUpgradeKind.CloseQuarters => "CLOSE QUARTERS",
            ArenaUpgradeKind.Crossfire => "CROSSFIRE",
            ArenaUpgradeKind.Aftershock => "AFTERSHOCK",
            ArenaUpgradeKind.DashShot => "DASH SHOT",
            ArenaUpgradeKind.PerfectReload => "PERFECT RELOAD",
            ArenaUpgradeKind.Deflector => "DEFLECTOR",
            ArenaUpgradeKind.ReflectDash => "REFLECT DASH",
            ArenaUpgradeKind.Uplink => "UPLINK",
            ArenaUpgradeKind.Loyalty => "LOYALTY",
            ArenaUpgradeKind.Sidearm => "SIDEARM",
            ArenaUpgradeKind.Surge => "SURGE",
            ArenaUpgradeKind.GlassCannon => "GLASS CANNON",
            ArenaUpgradeKind.HeavyRounds => "HEAVY ROUNDS",
            ArenaUpgradeKind.Redline => "REDLINE",
            ArenaUpgradeKind.Salvage => "SALVAGE",
            ArenaUpgradeKind.Repair => "REPAIR",
            ArenaUpgradeKind.Bounty => "BOUNTY",
            ArenaUpgradeKind.Dividend => "DIVIDEND",
            ArenaUpgradeKind.OverclockDamage => "OVERCLOCK DAMAGE",
            ArenaUpgradeKind.OverclockCycle => "OVERCLOCK CYCLE",
            ArenaUpgradeKind.OverclockThrust => "OVERCLOCK THRUST",
            ArenaUpgradeKind.OverclockPlating => "OVERCLOCK PLATING",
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
            ArenaUpgradeKind.BouncingShots => "Shots rebound off walls. +1 bounce per level.",
            ArenaUpgradeKind.LargerShots => "Bigger shots with a bigger hitbox.",
            ArenaUpgradeKind.LongerRange => "Shots fly 20% farther per level.",
            ArenaUpgradeKind.CriticalShot => "10/17/25% chance for a hit to deal double damage.",
            ArenaUpgradeKind.ExplosiveShots => "Enemies your shots kill explode. Bigger blast per level.",
            ArenaUpgradeKind.SplittingShots => "Shots burst into weaker shards when they hit.",
            ArenaUpgradeKind.HomingShots => "Shots curve toward enemies ahead. Tracks harder per level.",
            ArenaUpgradeKind.Knockback => "Shots shove enemies back. Bosses and turrets hold firm.",
            ArenaUpgradeKind.Execution => "+60% damage to enemies below 15/25/35% health.",
            ArenaUpgradeKind.Momentum => "Shots gain damage the farther they travel (up to +80%).",
            ArenaUpgradeKind.LastShot => "Every 8th shot is a final round dealing 3x damage.",
            ArenaUpgradeKind.CloseQuarters => "Up to 2x damage at point-blank range.",
            ArenaUpgradeKind.Crossfire => "Every 5th shot also fires backward.",
            ArenaUpgradeKind.Aftershock => "Using your ability makes your next shot deal 2.5x damage.",
            ArenaUpgradeKind.DashShot => "Dashing throws a ring of bolts outward.",
            ArenaUpgradeKind.PerfectReload => "Your first shot after a short pause deals 2x damage.",
            ArenaUpgradeKind.Deflector => "A shield blocks one hit. Recharges in 20/15/11 s.",
            ArenaUpgradeKind.ReflectDash => "Dashing through enemy shots sends them back.",
            ArenaUpgradeKind.Uplink => "REWRITE channels 20% faster per level.",
            ArenaUpgradeKind.Loyalty => "Allies last 30% longer and are 25% tougher per level.",
            ArenaUpgradeKind.Sidearm => "Secondary weapon recharges 12% faster per level.",
            ArenaUpgradeKind.Surge => "Using your ability gives 4 s of 50% faster fire.",
            ArenaUpgradeKind.GlassCannon => "x1.4 weapon damage, but 3 less max hull.",
            ArenaUpgradeKind.HeavyRounds => "+25% weapon damage, 8% slower primary fire per level.",
            ArenaUpgradeKind.Redline => "Up to +60% damage as your hull runs low.",
            ArenaUpgradeKind.Salvage => "XP is pulled in from farther away.",
            ArenaUpgradeKind.Repair => "Repair one point of hull. Can be taken again.",
            ArenaUpgradeKind.Bounty => "+4% score for the rest of the run. Can be taken again.",
            ArenaUpgradeKind.Dividend => "+3% CORE at the end of the run. Can be taken again.",
            ArenaUpgradeKind.OverclockDamage => "+3% weapon damage. Stacks.",
            ArenaUpgradeKind.OverclockCycle => "Weapons recharge 2.5% faster. Stacks.",
            ArenaUpgradeKind.OverclockThrust => "+15 shot speed. Stacks.",
            ArenaUpgradeKind.OverclockPlating => "+1 max hull, filled. Up to 4 times.",
            _ => "+1 max hull, filled. Up to 4 levels."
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
            ArenaUpgradeKind.BouncingShots => UIPreviewShape.Diamond,
            ArenaUpgradeKind.LargerShots => UIPreviewShape.Ring,
            ArenaUpgradeKind.LongerRange => UIPreviewShape.Pentagon,
            ArenaUpgradeKind.CriticalShot => UIPreviewShape.Star,
            ArenaUpgradeKind.ExplosiveShots => UIPreviewShape.Burst,
            ArenaUpgradeKind.SplittingShots => UIPreviewShape.TripleDot,
            ArenaUpgradeKind.HomingShots => UIPreviewShape.Bullseye,
            ArenaUpgradeKind.Knockback => UIPreviewShape.Hexagon,
            ArenaUpgradeKind.Execution => UIPreviewShape.RoundedSquare,
            ArenaUpgradeKind.Momentum => UIPreviewShape.Triangle,
            ArenaUpgradeKind.LastShot => UIPreviewShape.Octagon,
            ArenaUpgradeKind.CloseQuarters => UIPreviewShape.Burst,
            ArenaUpgradeKind.Crossfire => UIPreviewShape.Plus,
            ArenaUpgradeKind.Aftershock => UIPreviewShape.Ring,
            ArenaUpgradeKind.DashShot => UIPreviewShape.Star,
            ArenaUpgradeKind.PerfectReload => UIPreviewShape.Circle,
            ArenaUpgradeKind.Deflector => UIPreviewShape.Hexagon,
            ArenaUpgradeKind.ReflectDash => UIPreviewShape.Chevron,
            ArenaUpgradeKind.Uplink => UIPreviewShape.Arc,
            ArenaUpgradeKind.Loyalty => UIPreviewShape.TripleDot,
            ArenaUpgradeKind.Sidearm => UIPreviewShape.Diamond,
            ArenaUpgradeKind.Surge => UIPreviewShape.Triangle,
            ArenaUpgradeKind.GlassCannon => UIPreviewShape.Diamond,
            ArenaUpgradeKind.HeavyRounds => UIPreviewShape.Octagon,
            ArenaUpgradeKind.Redline => UIPreviewShape.Bar,
            ArenaUpgradeKind.Salvage => UIPreviewShape.Bullseye,
            ArenaUpgradeKind.Repair => UIPreviewShape.Plus,
            ArenaUpgradeKind.Bounty => UIPreviewShape.Star,
            ArenaUpgradeKind.Dividend => UIPreviewShape.Pentagon,
            ArenaUpgradeKind.OverclockDamage => UIPreviewShape.RoundedSquare,
            ArenaUpgradeKind.OverclockCycle => UIPreviewShape.Capsule,
            ArenaUpgradeKind.OverclockThrust => UIPreviewShape.Triangle,
            ArenaUpgradeKind.OverclockPlating => UIPreviewShape.Plus,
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
            ArenaUpgradeKind.BouncingShots => new Color(255, 177, 98),
            ArenaUpgradeKind.LargerShots => new Color(236, 240, 250),
            ArenaUpgradeKind.LongerRange => new Color(146, 218, 246),
            ArenaUpgradeKind.CriticalShot => new Color(255, 232, 120),
            ArenaUpgradeKind.ExplosiveShots => new Color(255, 120, 90),
            ArenaUpgradeKind.SplittingShots => new Color(132, 236, 168),
            ArenaUpgradeKind.HomingShots => new Color(198, 158, 246),
            ArenaUpgradeKind.Knockback => new Color(160, 200, 255),
            ArenaUpgradeKind.Execution => new Color(235, 90, 105),
            ArenaUpgradeKind.Deflector => new Color(158, 205, 255),
            ArenaUpgradeKind.Uplink => new Color(255, 120, 220),
            ArenaUpgradeKind.Loyalty => new Color(240, 150, 235),
            ArenaUpgradeKind.Sidearm => new Color(247, 230, 183),
            ArenaUpgradeKind.HeavyRounds => new Color(220, 120, 96),
            ArenaUpgradeKind.Salvage => new Color(178, 121, 235),
            // Repeatable cards: a calm grey-green so they read as small, not as build pieces; OVERCLOCK a hot magenta-white.
            ArenaUpgradeKind.Repair or ArenaUpgradeKind.Bounty or ArenaUpgradeKind.Dividend => new Color(170, 214, 190),
            ArenaUpgradeKind.OverclockDamage or ArenaUpgradeKind.OverclockCycle or ArenaUpgradeKind.OverclockThrust or ArenaUpgradeKind.OverclockPlating => new Color(255, 170, 235),
            // Rare upgrades share a warm gold family so the card reads as special.
            ArenaUpgradeKind.Momentum or ArenaUpgradeKind.LastShot or ArenaUpgradeKind.CloseQuarters or ArenaUpgradeKind.Crossfire or
                ArenaUpgradeKind.Aftershock or ArenaUpgradeKind.DashShot or ArenaUpgradeKind.PerfectReload or ArenaUpgradeKind.ReflectDash or
                ArenaUpgradeKind.Surge or ArenaUpgradeKind.GlassCannon or ArenaUpgradeKind.Redline => new Color(255, 204, 92),
            _ => new Color(192, 255, 203)
        };

        // Per-rank steps of the stat upgrades (the projectile-modifier ranks live in ArenaShotUpgrades). The Codex shows them.
        internal const float PowerShotStep = 1f, SwiftBoltsStep = 45f, RayCapacitorStep = .2f, AbilityCapacitorStep = .8f,
            BlastRadiusStep = 20f, DashDriveStep = .06f, HullRepair = 2f;

        internal static int UpgradeMaxRank(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire or ArenaUpgradeKind.PowerShot or ArenaUpgradeKind.ReinforcedHull or ArenaUpgradeKind.LargerShots or ArenaUpgradeKind.OverclockPlating => 4,
            ArenaUpgradeKind.SpreadShot or ArenaUpgradeKind.PiercingRounds or ArenaUpgradeKind.SwiftBolts or
                ArenaUpgradeKind.AbilityCapacitor or ArenaUpgradeKind.RayCapacitor or ArenaUpgradeKind.BlastRadius or ArenaUpgradeKind.DashDrive or
                ArenaUpgradeKind.BouncingShots or ArenaUpgradeKind.LongerRange or ArenaUpgradeKind.CriticalShot or ArenaUpgradeKind.ExplosiveShots or
                ArenaUpgradeKind.SplittingShots or ArenaUpgradeKind.HomingShots or ArenaUpgradeKind.Knockback or ArenaUpgradeKind.Execution or
                ArenaUpgradeKind.Deflector or ArenaUpgradeKind.Uplink or ArenaUpgradeKind.Loyalty or ArenaUpgradeKind.Sidearm or
                ArenaUpgradeKind.HeavyRounds or ArenaUpgradeKind.Salvage => 3,
            _ => 1
        };

        internal static int UpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) &&
                ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                return ranks.Ranks[(int)upgrade];
            return 0;
        }

        internal static void ApplyUpgrade(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            var ranks = world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var existingRanks) ? existingRanks : new ArenaUpgradeRanksComponent();
            if (ranks.Ranks == null || ranks.Ranks.Length != Enum.GetValues(typeof(ArenaUpgradeKind)).Length) ranks = new ArenaUpgradeRanksComponent();
            int index = (int)upgrade;
            if (ranks.Ranks[index] >= UpgradeMaxRank(upgrade) && !ArenaRoundUpgrades.IsRepeatable(upgrade)) return;
            ranks.Ranks[index]++;
            world.AddComponent(player, ranks);
            ArenaRoundUpgrades.OnGained(world, player, upgrade, ranks.Ranks[index]);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            // Projectile-modifier upgrades (BouncingShots and later) have no case here: ArenaShotUpgrades reads their rank at fire time.
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel++; break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage += PowerShotStep; break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel++; break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel++; break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus += SwiftBoltsStep; break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval = Math.Max(.35f, weapon.SecondaryInterval - RayCapacitorStep); break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval = Math.Max(3f, weapon.AbilityInterval - AbilityCapacitorStep); break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus += BlastRadiusStep; break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = Math.Max(.22f, dash.CooldownDuration - DashDriveStep); dash.DistanceLevel++; world.AddComponent(player, dash); }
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
            ArenaRoundUpgrades.OnLost(world, player, upgrade, ranks.Ranks[index]);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel = Math.Max(0, weapon.FireRateLevel - 1); break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage = Math.Max(0f, weapon.ProjectileDamage - PowerShotStep); break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel = Math.Max(0, weapon.SpreadLevel - 1); break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel = Math.Max(0, weapon.PierceLevel - 1); break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus = Math.Max(0f, weapon.ProjectileSpeedBonus - SwiftBoltsStep); break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval += RayCapacitorStep; break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval += AbilityCapacitorStep; break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus = Math.Max(0f, weapon.AreaRadiusBonus - BlastRadiusStep); break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration += DashDriveStep; dash.DistanceLevel = Math.Max(0, dash.DistanceLevel - 1); world.AddComponent(player, dash); }
                    break;
            }
            world.AddComponent(player, weapon);
        }
    }
}
