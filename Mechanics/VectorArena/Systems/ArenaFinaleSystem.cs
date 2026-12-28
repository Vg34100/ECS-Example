using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The Arcade finish line's stage machine (vr2-finale): watches the final fight, plays out the win, then RUN COMPLETE,
    /// CASH OUT or LOOP, and the loop modifier pick. Also counts waves for the secret fight and plays its radio hint.
    /// Runs right after ArenaDeathSystem. The menu entity (cards) carries <see cref="ArenaFinaleMenuComponent"/>.
    /// </summary>
    public class ArenaFinaleSystem
    {
        private static readonly Rectangle Screen = new(0, 0, 1280, 720);
        private const float InputLockout = .55f;
        private MouseState _previousMouse;
        private UIClickGate _clickGate;

        public void Update(World world, float deltaTime)
        {
            var mouse = InputDevices.Mouse();
            var previousMouse = _previousMouse;
            _previousMouse = mouse;
            if (!ArenaFinale.IsActive(world) || !ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run) || run.Wave <= 0)
            {
                HideMenu(world);
                _clickGate = default;
                return;
            }
            var state = ArenaFinale.Ensure(world, out runEntity);
            if (run.IsGameOver && state.Stage != ArenaFinaleStage.CashedOut)
            {
                HideMenu(world);
                return;
            }
            bool modal = state.IsModal;
            if (!modal)
            {
                state.BannerTimer = Math.Max(0f, state.BannerTimer - deltaTime);
                state.RadioTimer = Math.Max(0f, state.RadioTimer - deltaTime);
                TrackWaves(world, ref state, run);
            }
            switch (state.Stage)
            {
                case ArenaFinaleStage.Fighting:
                    if (FinalBossDown(world, state, out var center))
                    {
                        if (world.TryGetComponent<ArenaVisualComponent>(EntityLookup.Find(world, state.FinalBossId) ?? runEntity, out var visual) == false)
                            visual = new ArenaVisualComponent(new Vector2(70f), ArenaBossArchetypes.Boss(state.FinalKind).Color, Color.Black);
                        if (world.HasComponent<HealthPoolComponent>(EntityLookup.Find(world, state.FinalBossId) ?? runEntity))
                            ArenaJuice.BossDefeated(world, center, visual, state.FinalBossId);
                        ArenaFinale.OnFinalDefeated(world, runEntity, ref state);
                    }
                    break;
                case ArenaFinaleStage.Defeated:
                    state.StageTimer -= deltaTime;
                    if (state.StageTimer <= 0f)
                    {
                        state.Stage = ArenaFinaleStage.Victory;
                        state.StageTimer = 0f;
                        VectorAudioService.PlayJingle(JingleKind.NewBest);
                    }
                    break;
                case ArenaFinaleStage.Victory:
                case ArenaFinaleStage.Choice:
                case ArenaFinaleStage.Pick:
                    state.StageTimer += deltaTime;
                    HandleMenu(world, runEntity, ref state, mouse, previousMouse);
                    break;
            }
            ArenaFinale.Write(world, runEntity, state);
            SyncMenu(world, state);
        }

        /// <summary>Waves really played this loop (one at a time; jumps from the sandbox or footage keys do not count) and the hint.</summary>
        private static void TrackWaves(World world, ref ArenaFinaleRunComponent state, ArenaRunComponent run)
        {
            if (run.Wave != state.LastWaveSeen)
            {
                if (state.LastWaveSeen > 0 && run.Wave == state.LastWaveSeen + 1) state.WavesPlayedThisLoop++;
                state.LastWaveSeen = run.Wave;
            }
            if (!state.HintShownThisLoop && ArenaFinale.LocalWave(world, run.Wave) == ArenaFinaleRules.HintWave && ArenaFinale.SecretStillPossible(world, state))
            {
                state.HintShownThisLoop = true;
                state.RadioTimer = 6.5f;
                if (!ArenaVoltageRun.IsUnranked(world)) ArenaFinaleProgress.NoteHint();
                VectorAudioService.PlayRadioChirp();
                Console.WriteLine("[finale] secret hint on the radio");
            }
        }

        private static bool FinalBossDown(World world, in ArenaFinaleRunComponent state, out Vector2 center)
        {
            center = new Vector2(480f, 200f);
            var boss = EntityLookup.Find(world, state.FinalBossId);
            if (boss == null) return true;
            if (world.HasComponent<HealthPoolComponent>(boss)) HealthPoolSystem.Aggregate(world);
            if (!world.TryGetComponent<StatsComponent>(boss, out var stats)) return true;
            if (world.TryGetComponent<PositionComponent>(boss, out var position)) center = ArenaWorld.GetCenter(world, boss, position.Value);
            return stats.IsDead;
        }

        private void HandleMenu(World world, Entity runEntity, ref ArenaFinaleRunComponent state, MouseState mouse, MouseState previousMouse)
        {
            Entity menuEntity = MenuEntity(world);
            if (menuEntity == null)
            {
                // Headless (simulator worlds carry the marker): nobody to ask, so the pilot cashes out.
                if (state.Stage == ArenaFinaleStage.Victory && world.GetComponents<ArenaFinaleAutoCashOutComponent>().Any())
                    ArenaFinale.CashOut(world, runEntity, ref state);
                return;
            }
            var command = world.TryGetComponent<UISelectionCommandComponent>(menuEntity, out var c) ? c : default;
            var cursor = world.TryGetComponent<UISelectionCursorComponent>(menuEntity, out var k) ? k : new UISelectionCursorComponent(0);
            bool accepting = state.StageTimer >= InputLockout;
            int count = state.Stage == ArenaFinaleStage.Choice ? 2 : state.Stage == ArenaFinaleStage.Pick ? state.Offers().Length : 0;
            int hovered = count > 0 ? UIMenuGeometry.FindLevelUpCard(Screen, count, UIScaling.MenuPointer(mouse.Position, UIScaling.Scale)) : -1;
            bool pressed = mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released;
            bool released = mouse.LeftButton == ButtonState.Released && previousMouse.LeftButton == ButtonState.Pressed;
            int clicked = _clickGate.Update(accepting && count > 0, hovered, pressed, released);
            if (count > 0)
            {
                int index = Math.Clamp(cursor.Index, 0, count - 1);
                if (hovered >= 0 && mouse.Position != previousMouse.Position) index = hovered;
                if (clicked >= 0) index = clicked;
                if (index != state.Selection) VectorAudioService.PlayUiSound(UiSound.Move);
                state.Selection = index;
            }
            bool confirm = accepting && (command.Confirm || clicked >= 0 || (state.Stage == ArenaFinaleStage.Victory && released));
            bool cancel = accepting && command.Cancel;
            switch (state.Stage)
            {
                case ArenaFinaleStage.Victory:
                    if (confirm) { Go(ref state, ArenaFinaleStage.Choice, 0); VectorAudioService.PlayUiSound(UiSound.Confirm); }
                    break;
                case ArenaFinaleStage.Choice:
                    if (confirm)
                    {
                        VectorAudioService.PlayUiSound(UiSound.Confirm);
                        if (state.Selection == 0) { ArenaFinale.CashOut(world, runEntity, ref state); HideMenu(world); }
                        else { ArenaFinale.OfferModifiers(world, ref state); state.StageTimer = 0f; }
                    }
                    else if (cancel) { Go(ref state, ArenaFinaleStage.Victory, 0); VectorAudioService.PlayUiSound(UiSound.Back); }
                    break;
                case ArenaFinaleStage.Pick:
                    if (confirm)
                    {
                        var offers = state.Offers();
                        ArenaLoopModifier? picked = offers.Length > 0 ? (ArenaLoopModifier)offers[Math.Clamp(state.Selection, 0, offers.Length - 1)] : null;
                        VectorAudioService.PlayUiSound(UiSound.Purchase);
                        ArenaFinale.BeginNextLoop(world, runEntity, ref state, picked);
                    }
                    else if (cancel) { Go(ref state, ArenaFinaleStage.Choice, 1); VectorAudioService.PlayUiSound(UiSound.Back); }
                    break;
            }
            cursor.Count = state.Stage == ArenaFinaleStage.Choice ? 2 : state.Stage == ArenaFinaleStage.Pick ? state.Offers().Length : 0;
            cursor.Index = state.Selection;
            world.AddComponent(menuEntity, cursor);
        }

        private void Go(ref ArenaFinaleRunComponent state, ArenaFinaleStage stage, int selection)
        {
            state.Stage = stage; state.Selection = selection; state.StageTimer = 0f; _clickGate = default;
        }

        private static Entity MenuEntity(World world)
        {
            foreach (var e in world.Query<UISelectionMenuComponent, ArenaFinaleMenuComponent>()) return e;
            return null;
        }

        private static void HideMenu(World world)
        {
            var menuEntity = MenuEntity(world);
            if (menuEntity == null) return;
            var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity);
            if (menu.Visible) { menu.Visible = false; world.AddComponent(menuEntity, menu); }
            if (world.TryGetComponent<UIScreenComponent>(menuEntity, out var screen) && screen.Visible) { screen.Visible = false; world.AddComponent(menuEntity, screen); }
        }

        /// <summary>CORE the run would pay if it ended now (the CASH OUT card and the RUN COMPLETE panel).</summary>
        public static int CashOutCore(World world)
        {
            if (ArenaVoltageRun.IsUnranked(world) || ArenaModeRun.IsPractice(world)) return 0;
            int reward = ArenaFinale.ApplyToReward(world, ArenaMetaSystem.CalculateRunReward(world));
            return ArenaVoltage.Ladder.ScaleReward(ArenaModeRun.ScaleCore(world, reward), ArenaVoltageRun.ActiveTier(world));
        }

        /// <summary>Fills the card menu for CASH OUT / LOOP and the modifier pick (shown only on those stages).</summary>
        internal static void SyncMenu(World world, in ArenaFinaleRunComponent state)
        {
            var menuEntity = MenuEntity(world);
            if (menuEntity == null) return;
            var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity);
            bool cards = state.Stage is ArenaFinaleStage.Choice or ArenaFinaleStage.Pick;
            var screen = world.TryGetComponent<UIScreenComponent>(menuEntity, out var s) ? s : new UIScreenComponent("finale");
            screen.Visible = state.IsModal;
            world.AddComponent(menuEntity, screen);
            menu.Visible = cards;
            menu.HorizontalLayout = true;
            menu.UseLargeCardLayout = true;
            menu.ShowControls = false;
            menu.SelectedIndex = state.Selection;
            menu.AnimationTime = state.StageTimer;
            menu.CalmMotion = ArenaImpactFeedback.ReducedFlashing(world);
            menu.CardActions = Array.Empty<UICardAction>();
            menu.EntryEvolved = null; menu.EntryRare = null; menu.EntryPreviewIcons = null;
            if (state.Stage == ArenaFinaleStage.Choice)
            {
                int core = CashOutCore(world);
                int nextFinal = (state.LoopsCompleted + 1) * ArenaFinaleHooks.FinalWave(world);
                menu.Title = "RUN COMPLETE";
                menu.SideTitle = "CASH OUT OR LOOP";
                menu.Entries = new[] { "CASH OUT", "LOOP" };
                menu.Details = new[]
                {
                    core > 0 ? $"End the run here and bank {core} CORE." : "End the run here.",
                    $"Keep this ship and every upgrade. Pick a modifier, then play on: harder waves, more score and CORE. The final fight returns at wave {nextFinal}.",
                };
                menu.EntryPreviewShapes = new[] { UIPreviewShape.Bullseye, UIPreviewShape.Burst };
                menu.EntryPreviewColors = new[] { new Color(255, 214, 120), new Color(120, 196, 255) };
                menu.EntryMaxRanks = new[] { 0, 0 }; menu.EntryCurrentRanks = new[] { 0, 0 }; menu.EntryOfferedRanks = new[] { 0, 0 };
                menu.Hints = new[] { UIKeyHints.Horizontal("BROWSE"), UIKeyHints.Confirm("SELECT") };
            }
            else if (state.Stage == ArenaFinaleStage.Pick)
            {
                var offers = state.Offers().Select(o => ArenaLoopModifiers.Get((ArenaLoopModifier)o)).ToArray();
                ulong stacks = state.Stacks;
                menu.Title = $"LOOP {state.LoopsCompleted + 1}";
                menu.SideTitle = "PICK A LOOP MODIFIER";
                menu.Entries = offers.Select(o => o.Name).ToArray();
                menu.Details = offers.Select(o =>
                {
                    int have = ArenaLoopModifiers.Stacks(stacks, o.Id);
                    string stacked = have > 0 ? $" Picked {have} time{(have == 1 ? "" : "s")} already." : "";
                    return $"{o.Text} Score +{o.ScoreBonus * 100f:0}%, CORE +{o.CoreBonus * 100f:0}%.{stacked}";
                }).ToArray();
                menu.EntryPreviewShapes = offers.Select(o => o.Shape).ToArray();
                menu.EntryPreviewColors = offers.Select(o => o.Color).ToArray();
                menu.EntryMaxRanks = offers.Select(_ => 0).ToArray();
                menu.EntryCurrentRanks = offers.Select(_ => 0).ToArray();
                menu.EntryOfferedRanks = offers.Select(_ => 0).ToArray();
                menu.Hints = new[] { UIKeyHints.Horizontal("BROWSE"), UIKeyHints.Confirm("PICK"), UIKeyHints.Back() };
            }
            world.AddComponent(menuEntity, menu);
        }
    }
}
