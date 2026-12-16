using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig's screen flow: title, prison hub (upgrades), run (pause), run summary, win (sentence served).
    /// Screens that need a different world (title, hub, a new run) go through <see cref="IDigHost.Request"/>, which
    /// rebuilds the world; pause, summary, win and the DIVE perk pick are overlays on the run world. Gameplay is
    /// blocked through a UIModalStateComponent (<see cref="ScreenModalId"/>) kept in sync here. Real time.
    /// </summary>
    public class DigFlowSystem : IRealtimeSystem
    {
        public const string ScreenModalId = "DigScreen";
        private readonly IDigHost _host;
        private readonly Func<DigMetaState> _meta;
        private readonly Action _save;
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousGamePad;
        private bool _hasPrevious;

        public DigFlowSystem(IDigHost host, Func<DigMetaState> meta, Action save)
        {
            _host = host;
            _meta = meta;
            _save = save;
        }

        public static bool BlocksGameplay(World world)
        {
            foreach (var e in world.Query<DigScreenComponent>())
            {
                var screen = world.GetComponent<DigScreenComponent>(e);
                if (screen.Screen != DigScreen.Run || screen.Paused) return true;
            }
            foreach (var e in world.Query<DigRunComponent>())
                if (world.GetComponent<DigRunComponent>(e).PerkPending) return true;
            return ECS_Base.Mechanics.UI.Systems.UIStateUtils.IsGameplayBlocked(world);
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var pad = InputDevices.GamePad();
            if (!_hasPrevious) { _previousKeyboard = keyboard; _previousMouse = mouse; _previousGamePad = pad; _hasPrevious = true; }

            Entity screenEntity = null;
            foreach (var e in world.Query<DigScreenComponent>()) { screenEntity = e; break; }
            if (screenEntity != null)
            {
                var screen = world.GetComponent<DigScreenComponent>(screenEntity);
                screen.ScreenTime += deltaTime;
                screen.NoticeTime = Math.Max(0f, screen.NoticeTime - deltaTime);
                var input = new MenuInput(keyboard, _previousKeyboard, mouse, _previousMouse, pad, _previousGamePad, screen.ScreenTime > 0.25f);
                Step(world, ref screen, input);
                world.AddComponent(screenEntity, screen);
                SyncModal(world, screen);
            }

            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _previousGamePad = pad;
        }

        /// <summary>Menu input for one frame (edge-triggered), from keyboard, mouse or pad.</summary>
        public readonly struct MenuInput
        {
            public readonly bool Up, Down, Left, Right, Confirm, Back, Pause, PointerMoved, Click;
            public readonly Point Pointer;
            public readonly int Number;

            public MenuInput(KeyboardState k, KeyboardState pk, MouseState m, MouseState pm, GamePadState g, GamePadState pg, bool enabled)
            {
                bool P(Keys key) => enabled && k.IsKeyDown(key) && pk.IsKeyUp(key);
                bool B(Buttons b) => enabled && g.IsConnected && g.IsButtonDown(b) && pg.IsButtonUp(b);
                Up = P(Keys.W) || P(Keys.Up) || B(Buttons.DPadUp) || B(Buttons.LeftThumbstickUp);
                Down = P(Keys.S) || P(Keys.Down) || B(Buttons.DPadDown) || B(Buttons.LeftThumbstickDown);
                Left = P(Keys.A) || P(Keys.Left) || B(Buttons.DPadLeft) || B(Buttons.LeftThumbstickLeft);
                Right = P(Keys.D) || P(Keys.Right) || B(Buttons.DPadRight) || B(Buttons.LeftThumbstickRight);
                Confirm = P(Keys.Enter) || P(Keys.Space) || B(Buttons.A);
                Back = P(Keys.Escape) || B(Buttons.B);
                Pause = P(Keys.Escape) || P(Keys.P) || B(Buttons.Start);
                Pointer = new Point(m.X, m.Y);
                PointerMoved = m.X != pm.X || m.Y != pm.Y;
                Click = enabled && m.LeftButton == ButtonState.Pressed && pm.LeftButton == ButtonState.Released;
                Number = P(Keys.D1) ? 1 : P(Keys.D2) ? 2 : P(Keys.D3) ? 3 : 0;
            }
        }

        public void Step(World world, ref DigScreenComponent screen, MenuInput input)
        {
            var meta = _meta();
            var style = DigFrontStyles.For(world, screen.Screen);
            switch (screen.Screen)
            {
                case DigScreen.Title: StepTitle(ref screen, input, meta, style); break;
                case DigScreen.Hub: StepHub(ref screen, input, meta, style); break;
                case DigScreen.Run: StepRun(world, ref screen, input, meta); break;
                case DigScreen.Summary: StepSummary(world, ref screen, input, meta, style); break;
                case DigScreen.Win: StepWin(ref screen, input, meta); break;
            }
        }

        private static int Navigate(ref DigScreenComponent screen, MenuInput input, int count, Func<int, Rectangle> row, out bool clicked)
        {
            clicked = false;
            if (count <= 0) return -1;
            if (input.Up) screen.MenuIndex = (screen.MenuIndex - 1 + count) % count;
            if (input.Down) screen.MenuIndex = (screen.MenuIndex + 1) % count;
            screen.MenuIndex = Math.Clamp(screen.MenuIndex, 0, count - 1);
            int hover = DigMenus.HitTest(Enumerable.Range(0, count).Select(row), input.Pointer);
            if (hover >= 0 && input.PointerMoved) screen.MenuIndex = hover;
            if (input.Click && hover >= 0) { screen.MenuIndex = hover; clicked = true; }
            return screen.MenuIndex;
        }

        /// <summary>Like <see cref="Navigate"/>, but arrows move to the nearest row on screen in that direction (grids).</summary>
        private static int NavigateSpatial(ref DigScreenComponent screen, MenuInput input, int count, Func<int, Rectangle> row, out bool clicked)
        {
            clicked = false;
            if (count <= 0) return -1;
            var rects = Enumerable.Range(0, count).Select(row).ToList();
            screen.MenuIndex = Math.Clamp(screen.MenuIndex, 0, count - 1);
            int dx = input.Left ? -1 : input.Right ? 1 : 0, dy = input.Up ? -1 : input.Down ? 1 : 0;
            if (dx != 0 || dy != 0) screen.MenuIndex = DigMenus.Spatial(rects, screen.MenuIndex, dx, dy);
            int hover = DigMenus.HitTest(rects, input.Pointer);
            if (hover >= 0 && input.PointerMoved) screen.MenuIndex = hover;
            if (input.Click && hover >= 0) { screen.MenuIndex = hover; clicked = true; }
            return screen.MenuIndex;
        }

        private void StepTitle(ref DigScreenComponent screen, MenuInput input, DigMetaState meta, DigFrontStyle style)
        {
            if (screen.Intro)
            {
                // The first-shift intake card: confirm starts the shift, back closes the card.
                if (input.Back) { screen.Intro = false; screen.ScreenTime = 0.3f; return; }
                bool go = input.Confirm || (input.Click && DigMenus.IntroButton.Contains(input.Pointer));
                if (go && screen.ScreenTime > 0.4f) StartShift(meta, 0);
                return;
            }
            int index = Navigate(ref screen, input, DigMenus.Title.Length, i => DigMenus.Row(DigScreen.Title, i, style), out bool clicked);
            if (!(input.Confirm || clicked)) return;
            switch (index)
            {
                case 0: Play(ref screen, meta); break;
                case 1: _host.Request(new DigScreenRequest(DigScreen.Run, DigMode.Dive)); break;
                case 2: _host.Request(new DigScreenRequest(DigScreen.Run, DigMode.Contract, 0, 1)); break;
                case 3: _host.Quit(); break;
            }
        }

        /// <summary>PLAY: the hub if it has something to do (DigHubAgenda), else straight into a shift; the very first
        /// shift shows the intake card first.</summary>
        private void Play(ref DigScreenComponent screen, DigMetaState meta)
        {
            if (DigHubAgenda.HasSomethingToDo(meta)) { _host.Request(new DigScreenRequest(DigScreen.Hub, DigMode.Main)); return; }
            if (DigHubAgenda.IsFirstShift(meta)) { screen.Intro = true; screen.ScreenTime = 0f; return; }
            StartShift(meta, 0);
        }

        /// <summary>Requests a Main shift (at the tunneller's start level, if any).</summary>
        private void StartShift(DigMetaState meta, int seed)
        {
            int level = DigShortcuts.StartLevel(meta);
            var request = new DigScreenRequest(DigScreen.Run, DigMode.Main, seed);
            // A tunneller shortcut; with no seed yet the config picks one and starts at the save's start level itself.
            if (level > 0 && seed != 0) request.Shift = DigShiftState.New(seed, level);
            _host.Request(request);
        }

        private void StepHub(ref DigScreenComponent screen, MenuInput input, DigMetaState meta, DigFrontStyle style)
        {
            if (meta.SentenceServed) { screen.Screen = DigScreen.Win; screen.MenuIndex = 0; screen.ScreenTime = 0f; return; }
            // Warden cards first: one per confirm, nothing else until they are read.
            if (meta.PendingCards != null && meta.PendingCards.Count > 0)
            {
                bool next = input.Confirm || input.Back || (input.Click && DigMenus.CardButton.Contains(input.Pointer));
                if (next && screen.ScreenTime > 0.6f)
                {
                    meta.PendingCards.RemoveAt(0);
                    screen.ScreenTime = 0.3f; // a short beat before the next card takes input
                    _save();
                }
                return;
            }
            if (screen.Tunneller) { StepTunneller(ref screen, input, meta); return; }
            if (input.Back) { _host.Request(new DigScreenRequest(DigScreen.Title, DigMode.Main)); return; }
            if (screen.MenuIndex == DigMenus.HubStartAtIndex && (input.Left || input.Right))
            {
                CycleStart(ref screen, meta, input.Left ? -1 : 1);
                return;
            }
            int index = NavigateSpatial(ref screen, input, DigMenus.HubCount, i => DigMenus.Row(DigScreen.Hub, i, style), out bool clicked);
            if (!(input.Confirm || clicked)) return;
            if (index < DigMenus.HubTunnelIndex)
            {
                var upgrade = DigUpgrades.All[index];
                int cost = DigRunRules.NextCost(meta, upgrade);
                if (!DigLicenses.Has(meta, upgrade.License)) Notice(ref screen, $"NEEDS THE {DigLicenses.Info(upgrade.License)?.Name} LICENSE");
                else if (cost < 0) Notice(ref screen, $"{upgrade.Name} IS MAXED");
                else if (DigRunRules.BuyUpgrade(meta, upgrade.Id)) { Notice(ref screen, $"{upgrade.Name} RANK {meta.RankOf(upgrade.Id)}"); _save(); }
                else Notice(ref screen, $"NOT ENOUGH {DigEconomy.CurrencyName(DigRunRules.NextCurrency(meta, upgrade))}");
            }
            else if (index == DigMenus.HubTunnelIndex)
            {
                if (!DigShortcuts.Open(meta)) Notice(ref screen, "THE TUNNELLER ONLY WORKS FOR THE WORK CREW");
                else { screen.Tunneller = true; screen.TunnelIndex = 0; screen.ScreenTime = 0f; }
            }
            else if (index == DigMenus.HubStartAtIndex) CycleStart(ref screen, meta, 1);
            else if (index == DigMenus.HubStartIndex) StartShift(meta, screen.NextSeed);
            else
                _host.Request(new DigScreenRequest(DigScreen.Title, DigMode.Main));
        }

        private void CycleStart(ref DigScreenComponent screen, DigMetaState meta, int delta)
        {
            if (meta.Shortcuts <= 0) { Notice(ref screen, "NO SHORTCUTS YET: PAY THE TUNNELLER"); return; }
            DigShortcuts.CycleStart(meta, delta);
            Notice(ref screen, $"SHIFTS START IN {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name}");
            _save();
        }

        /// <summary>The tunneller overlay: pay iron from the bank, set the gold DIVERT share, back.</summary>
        private void StepTunneller(ref DigScreenComponent screen, MenuInput input, DigMetaState meta)
        {
            if (input.Back) { screen.Tunneller = false; return; }
            if (input.Up) screen.TunnelIndex = (screen.TunnelIndex - 1 + DigMenus.TunnelRows) % DigMenus.TunnelRows;
            if (input.Down) screen.TunnelIndex = (screen.TunnelIndex + 1) % DigMenus.TunnelRows;
            int hover = DigMenus.HitTest(Enumerable.Range(0, DigMenus.TunnelRows).Select(DigMenus.TunnelRow), input.Pointer);
            if (hover >= 0 && input.PointerMoved) screen.TunnelIndex = hover;
            bool clicked = input.Click && hover >= 0;
            if (clicked) screen.TunnelIndex = hover;
            bool divertStep = screen.TunnelIndex == DigMenus.TunnelDivert && (input.Left || input.Right);
            if (!(input.Confirm || clicked || divertStep) || screen.ScreenTime < 0.2f) return;
            var project = DigShortcuts.Project(meta);
            switch (screen.TunnelIndex)
            {
                case DigMenus.TunnelPayIron:
                    if (project == null) { Notice(ref screen, "NOTHING TO DIG RIGHT NOW"); break; }
                    int owed = DigShortcuts.IronOwed(meta);
                    if (owed <= 0) { Notice(ref screen, "IRON PAID: DIVERT GOLD AT CLOCK-OUT"); break; }
                    int paid = DigShortcuts.PayIron(meta);
                    Notice(ref screen, paid > 0 ? $"PAID {paid} IRON" : "NO IRON IN THE BANK");
                    if (paid > 0) _save();
                    break;
                case DigMenus.TunnelDivert:
                    if (project == null) { meta.TunnelDivert = 0; Notice(ref screen, "NOTHING TO DIG RIGHT NOW"); break; }
                    int i = Array.IndexOf(DigShortcuts.DivertSteps, meta.TunnelDivert);
                    int step = input.Left ? -1 : 1;
                    meta.TunnelDivert = DigShortcuts.DivertSteps[((i < 0 ? 0 : i) + step + DigShortcuts.DivertSteps.Length) % DigShortcuts.DivertSteps.Length];
                    _save();
                    break;
                default:
                    screen.Tunneller = false;
                    break;
            }
        }

        private static void Notice(ref DigScreenComponent screen, string text)
        {
            screen.Notice = text;
            screen.NoticeTime = 1.6f;
        }

        private void StepRun(World world, ref DigScreenComponent screen, MenuInput input, DigMetaState meta)
        {
            if (!TryGetRun(world, out var runEntity, out var run)) return;

            if (run.Ended)
            {
                FinishRun(world, run, meta);
                screen.Screen = DigScreen.Summary;
                screen.Paused = false;
                screen.MenuIndex = 0;
                screen.ScreenTime = 0f;
                return;
            }

            if (run.PerkPending)
            {
                StepPerkPick(world, runEntity, ref run, input);
                return;
            }

            bool shopOpen = false;
            foreach (var e in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(e);
                if ((modal.ScreenId == "Shop" || modal.ScreenId == DigShiftSystem.LiftModalId) && modal.IsOpen) shopOpen = true;
            }

            if (!screen.Paused)
            {
                if (input.Pause && !shopOpen) { screen.Paused = true; screen.PauseIndex = 0; }
                return;
            }

            if (input.Back) { screen.Paused = false; return; }
            int count = DigMenus.Pause.Length;
            if (input.Up) screen.PauseIndex = (screen.PauseIndex - 1 + count) % count;
            if (input.Down) screen.PauseIndex = (screen.PauseIndex + 1) % count;
            int hover = DigMenus.HitTest(Enumerable.Range(0, count).Select(DigMenus.PauseRow), input.Pointer);
            if (hover >= 0 && input.PointerMoved) screen.PauseIndex = hover;
            bool clicked = input.Click && hover >= 0;
            if (clicked) screen.PauseIndex = hover;
            if (!(input.Confirm || clicked)) return;
            switch (screen.PauseIndex)
            {
                case 0: screen.Paused = false; break;
                case 1:
                case 2:
                    Abandon(world, runEntity, ref run, meta);
                    if (screen.PauseIndex == 2) { FinishRun(world, run, meta); _host.Request(new DigScreenRequest(DigScreen.Title, run.Mode)); }
                    else screen.Paused = false; // the summary takes over next frame
                    break;
            }
        }

        private static void Abandon(World world, Entity runEntity, ref DigRunComponent run, DigMetaState meta)
        {
            foreach (var p in world.Query<DigPlayerComponent>().ToList())
            {
                var player = world.GetComponent<DigPlayerComponent>(p);
                DigRunRules.Die(run.Mode == DigMode.Main ? meta : null, ref player, ref run, "walked away");
                world.AddComponent(p, player);
                break;
            }
            run.Outcome = DigRunOutcome.Abandoned;
            world.AddComponent(runEntity, run);
        }

        private void StepPerkPick(World world, Entity runEntity, ref DigRunComponent run, MenuInput input)
        {
            int choice = input.Number;
            int hover = DigMenus.HitTest(Enumerable.Range(0, 3).Select(DigMenus.PerkCard), input.Pointer);
            if (hover >= 0 && input.PointerMoved) run.PerkIndex = hover;
            if (input.Left) run.PerkIndex = (run.PerkIndex + 2) % 3;
            if (input.Right) run.PerkIndex = (run.PerkIndex + 1) % 3;
            if (input.Confirm) choice = Math.Clamp(run.PerkIndex, 0, 2) + 1;
            if (input.Click && hover >= 0) choice = hover + 1;
            if (choice == 0) { world.AddComponent(runEntity, run); return; }
            run.PerkIndex = 0;
            var perk = (DigPerk)(choice == 1 ? run.PerkOptionA : choice == 2 ? run.PerkOptionB : run.PerkOptionC);
            foreach (var p in world.Query<DigPlayerComponent, StatsComponent>().ToList())
            {
                var player = world.GetComponent<DigPlayerComponent>(p);
                var stats = world.GetComponent<StatsComponent>(p);
                DigVariantRules.ApplyPerk(perk, ref player, ref stats, ref run);
                world.AddComponent(p, player);
                world.AddComponent(p, stats);
                break;
            }
            world.AddComponent(runEntity, run);
        }

        /// <summary>Records the run in the meta save (report, records) and saves.</summary>
        private void FinishRun(World world, DigRunComponent run, DigMetaState meta)
        {
            int surface = DigWorldUtils.TryGetWorld(world, out _, out var map) ? map.SurfaceY : 0;
            var report = DigRunRules.Report(run, surface);
            Console.WriteLine($"[dig] run ended: {run.Mode} {report.Outcome} levels={report.LevelsDescended} cause='{report.Cause}' depth={report.DepthMetres}m time={report.Seconds:0.0}s banked={report.GoldBanked} lost={report.GoldLost} iron={report.IronBanked} objective={report.Objective} done={report.ObjectiveDone}");
            if (run.Mode == DigMode.Main)
            {
                int fired = DigMilestones.Check(meta).Count; // debt milestones (and the first shift's): cards wait on the hub
                if (fired > 0) Console.WriteLine($"[dig] milestones fired: {fired} (pending cards {meta.PendingCards.Count})");
                meta.LastRun = report;
                meta.BestDepthMetres = Math.Max(meta.BestDepthMetres, report.DepthMetres);
            }
            else if (run.Mode == DigMode.Dive) meta.DiveBestMetres = Math.Max(meta.DiveBestMetres, report.DepthMetres);
            else if (run.Mode == DigMode.Contract && run.Contract != null)
            {
                // The day is over: keep the kit, decide the contract on its last day (DigContractRules.CloseDay).
                foreach (var p in world.Query<DigPlayerComponent, StatsComponent>().ToList())
                {
                    DigContractRules.CloseDay(run.Contract, run, world.GetComponent<DigPlayerComponent>(p), world.GetComponent<StatsComponent>(p));
                    break;
                }
                var c = run.Contract;
                Console.WriteLine($"[dig-contract] day closed: contract={c.Contract} day={c.Day + 1}/{c.Days} end={c.LastDay} banked={c.BankedToday} lost={c.LostToday} spent={c.SpentToday} total={c.Banked}/{c.Quota} verdict={c.Verdict}");
                if (c.Verdict == DigContractVerdict.Paid) meta.ContractBest = Math.Max(meta.ContractBest, c.Contract);
            }
            _save();
        }

        private void StepSummary(World world, ref DigScreenComponent screen, MenuInput input, DigMetaState meta, DigFrontStyle style)
        {
            if (!TryGetRun(world, out _, out var run)) return;
            var rows = DigMenus.Summary(run, meta);
            int index = Navigate(ref screen, input, rows.Length, i => DigMenus.Row(DigScreen.Summary, i, style), out bool clicked);
            if (!(input.Confirm || clicked) || screen.ScreenTime < 0.8f) return;
            switch (run.Mode)
            {
                case DigMode.Dive:
                    _host.Request(index == 0 ? new DigScreenRequest(DigScreen.Run, DigMode.Dive) : new DigScreenRequest(DigScreen.Title, DigMode.Dive));
                    break;
                case DigMode.Contract:
                    // NEXT DAY / NEXT CONTRACT / NEW CONTRACT: the next world is built from the carried contract.
                    if (index == 0 && run.Contract != null)
                    {
                        var next = DigContractRules.Next(run.Contract);
                        _host.Request(new DigScreenRequest(DigScreen.Run, DigMode.Contract, next.SiteSeed, next.Contract) { Contract = next });
                    }
                    else if (index == 0) _host.Request(new DigScreenRequest(DigScreen.Run, DigMode.Contract, 0, 1));
                    else _host.Request(new DigScreenRequest(DigScreen.Title, DigMode.Contract));
                    break;
                default:
                    if (meta.SentenceServed) { screen.Screen = DigScreen.Win; screen.MenuIndex = 0; screen.ScreenTime = 0f; }
                    else if (DigHubAgenda.HasSomethingToDo(meta)) _host.Request(new DigScreenRequest(DigScreen.Hub, DigMode.Main));
                    else if (index == 0) StartShift(meta, 0); // nothing to do in the hub: NEXT SHIFT
                    else _host.Request(new DigScreenRequest(DigScreen.Title, DigMode.Main));
                    break;
            }
        }

        private void StepWin(ref DigScreenComponent screen, MenuInput input, DigMetaState meta)
        {
            int index = Navigate(ref screen, input, DigMenus.Win.Length, i => DigMenus.Row(DigScreen.Win, i), out bool clicked);
            if (!(input.Confirm || clicked) || screen.ScreenTime < 1f) return;
            if (index == 0)
            {
                DigRunRules.StartNextSentence(meta);
                _save();
                _host.Request(new DigScreenRequest(DigScreen.Hub, DigMode.Main));
            }
            else _host.Request(new DigScreenRequest(DigScreen.Title, DigMode.Main));
        }

        private static bool TryGetRun(World world, out Entity entity, out DigRunComponent run)
        {
            foreach (var e in world.Query<DigRunComponent>())
            {
                entity = e;
                run = world.GetComponent<DigRunComponent>(e);
                return true;
            }
            entity = null;
            run = default;
            return false;
        }

        private static void SyncModal(World world, DigScreenComponent screen)
        {
            bool blocked = screen.Screen != DigScreen.Run || screen.Paused;
            foreach (var e in world.Query<DigRunComponent>())
                blocked |= world.GetComponent<DigRunComponent>(e).PerkPending;
            foreach (var e in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(e);
                if (modal.ScreenId != ScreenModalId || modal.IsOpen == blocked) continue;
                modal.IsOpen = blocked;
                world.AddComponent(e, modal);
            }
        }
    }
}
