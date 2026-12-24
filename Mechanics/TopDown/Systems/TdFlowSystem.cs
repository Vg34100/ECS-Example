using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.Tutorial.Components;
using ECS_Base.Mechanics.Tutorial.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// The game shell: title (continue / new game / settings / quit), pause (resume / map / settings / controls /
    /// quit to title), settings (volumes), controls (rebinding), the map, the death screen, the ending, dialogue
    /// paging, banners and toasts, play time. Menus are data in <see cref="TdMenus"/>.
    /// </summary>
    public class TdFlowSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        private readonly Action _quit;

        public TdFlowSystem(Action quit = null) { _quit = quit; }

        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            var input = session.Input;
            session.BannerTime = Math.Max(0f, session.BannerTime - deltaTime);
            session.ToastTime = Math.Max(0f, session.ToastTime - deltaTime);
            session.AreaTitleTime = Math.Max(0f, session.AreaTitleTime - deltaTime);

            switch (session.Screen)
            {
                case TdScreen.Title: Title(world, session, input); break;
                case TdScreen.Play: Play(world, session, input, deltaTime); break;
                case TdScreen.Pause: Pause(world, session, input); break;
                case TdScreen.Settings: Settings(session, input); break;
                case TdScreen.Controls: Controls(session, input); break;
                case TdScreen.Map:
                    if (input.MapPressed || input.Back || input.Confirm || input.PausePressed) { session.Screen = TdScreen.Play; TdSounds.Play(TdSounds.Menu); }
                    break;
                case TdScreen.Dead: Dead(world, session, input, deltaTime); break;
                case TdScreen.Ending:
                    session.EndingTime += deltaTime;
                    if (session.EndingTime > TdMenus.EndingMinSeconds && (input.Confirm || input.Back))
                    {
                        session.Screen = TdScreen.Title;
                        session.MenuIndex = 0;
                        TdSounds.Play(TdSounds.Confirm);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ title

        private void Title(World world, TdSession session, TdInput input)
        {
            if (session.Pitch.Picker) { Pitches.TdPitchMenu.Update(world, session, input); return; }
            var items = TdMenus.TitleItems(TdSaveStore.HasSave());
            if (Navigate(session, input, items.Count)) TdSounds.Play(TdSounds.Menu);
            if (!input.Confirm) return;
            TdSounds.Play(TdSounds.Confirm);
            switch (items[session.MenuIndex])
            {
                case TdMenus.Pitches: session.Pitch.Picker = true; session.SubIndex = 0; break;
                case TdMenus.Continue: StartGame(world, session, TdSaveStore.Load() ?? TdSave.NewGame()); break;
                case TdMenus.NewGame: StartGame(world, session, TdSave.NewGame()); break;
                case TdMenus.SettingsItem: OpenSettings(session, TdScreen.Title); break;
                case TdMenus.Quit: _quit?.Invoke(); break;
            }
        }

        /// <summary>Starts (or continues) an adventure: resets the hero and loads the saved spot.</summary>
        public static void StartGame(World world, TdSession session, TdSave save)
        {
            session.Save = save;
            session.Pitch.Reset(); // a pitch sets itself up again after this
            if (save.Health <= 0) save.Health = save.MaxHealth;
            session.Screen = TdScreen.Play;
            session.Dialogue = null;
            session.Transition = TdTransition.None;
            session.Banner = null; session.BannerTime = 0f;
            session.Walked = 0f; session.Cuts = 0;
            ResetPlayer(world);
            string area = save.Area ?? TdWorld.StartArea;
            Point tile = save.TileX >= 0 && TdWorld.Areas.ContainsKey(area) ? new Point(save.TileX, save.TileY) : TdWorld.StartTile();
            if (save.TileX < 0) area = TdWorld.StartArea;
            session.EntryArea = area;
            session.EntryTile = tile;
            TdRoomSystem.EnterArea(world, session, area, tile);
            TdActions.SyncPlayerHealth(world, session);
            foreach (var e in world.Query<TutorialSequenceComponent>().ToList()) world.RemoveEntity(e);
            if (!save.TutorialDone) TutorialSequenceSystem.Start(world);
            TdSaveStore.Save(save);
        }

        private static void ResetPlayer(World world)
        {
            var player = TdQuery.Player(world);
            if (player == null) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            pc.Action = TdPlayerAction.Free;
            pc.ActionTime = 0f;
            pc.Facing = Vector2.UnitY;
            pc.HurtFlash = 0f;
            pc.HeldItem = null;
            world.AddComponent(player, pc);
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.RemoveComponent<KnockbackComponent>(player);
        }

        // ------------------------------------------------------------------ play

        private static void Play(World world, TdSession session, TdInput input, float deltaTime)
        {
            if (session.Transition == TdTransition.None && session.Dialogue == null)
            {
                session.Save.PlaySeconds += deltaTime;
            }

            if (session.Dialogue != null)
            {
                TdDialogueFlow.Update(session, input, deltaTime);
                return;
            }

            var player = TdQuery.Player(world);
            if (player != null && world.TryGetComponent<TdPlayerComponent>(player, out var pc) && pc.Action == TdPlayerAction.Dead)
            {
                if (pc.ActionTime >= 1.1f)
                {
                    session.Screen = TdScreen.Dead;
                    session.MenuIndex = 0;
                    session.DeadTime = 0f;
                }
                return;
            }
            if (session.Transition != TdTransition.None) return;
            if (input.PausePressed) { session.Screen = TdScreen.Pause; session.MenuIndex = 0; TdSounds.Play(TdSounds.Menu); }
            else if (input.MapPressed) { session.Screen = TdScreen.Map; TdSounds.Play(TdSounds.Menu); }
        }

        // ------------------------------------------------------------------ pause

        private static void Pause(World world, TdSession session, TdInput input)
        {
            if (input.PausePressed || input.Back) { session.Screen = TdScreen.Play; TdSounds.Play(TdSounds.Menu); return; }
            var items = TdMenus.PauseItems;
            if (Navigate(session, input, items.Count)) TdSounds.Play(TdSounds.Menu);
            if (!input.Confirm) return;
            TdSounds.Play(TdSounds.Confirm);
            switch (items[session.MenuIndex])
            {
                case TdMenus.Resume: session.Screen = TdScreen.Play; break;
                case TdMenus.MapItem: session.Screen = TdScreen.Map; break;
                case TdMenus.SettingsItem: OpenSettings(session, TdScreen.Pause); break;
                case TdMenus.QuitToTitle:
                    TdSaveStore.Save(session.Save);
                    QuitToTitle(world, session);
                    break;
            }
        }

        public static void QuitToTitle(World world, TdSession session)
        {
            TdRoomSystem.DespawnRoom(world);
            foreach (var e in world.Query<TutorialSequenceComponent>().ToList()) world.RemoveEntity(e);
            session.Screen = TdScreen.Title;
            session.MenuIndex = 0;
            session.Dialogue = null;
            session.BossAlive = false;
        }

        // ------------------------------------------------------------------ settings / controls

        private static void OpenSettings(TdSession session, TdScreen back)
        {
            session.SettingsReturn = back;
            session.Screen = TdScreen.Settings;
            session.SubIndex = 0;
        }

        private static void Settings(TdSession session, TdInput input)
        {
            var settings = TdSaveStore.Settings;
            int count = TdMenus.SettingsItems.Count;
            if (input.Up) { session.SubIndex = (session.SubIndex + count - 1) % count; TdSounds.Play(TdSounds.Menu); }
            if (input.Down) { session.SubIndex = (session.SubIndex + 1) % count; TdSounds.Play(TdSounds.Menu); }
            string item = TdMenus.SettingsItems[session.SubIndex];
            int step = input.Right ? 1 : input.Left ? -1 : 0;
            if (step != 0)
            {
                switch (item)
                {
                    case TdMenus.Master: settings.Master = Step(settings.Master, step); break;
                    case TdMenus.Music: settings.Music = Step(settings.Music, step); break;
                    case TdMenus.Sfx: settings.Sfx = Step(settings.Sfx, step); break;
                    case TdMenus.Fullscreen: ToggleFullscreen(settings); break;
                }
                TdSounds.Play(TdSounds.Menu);
                TdSaveStore.SaveSettings();
            }
            if (input.Back) { CloseSettings(session); return; }
            if (!input.Confirm) return;
            switch (item)
            {
                case TdMenus.Fullscreen: ToggleFullscreen(settings); TdSounds.Play(TdSounds.Confirm); TdSaveStore.SaveSettings(); break;
                case TdMenus.ControlsItem: session.Screen = TdScreen.Controls; session.SubIndex = 0; session.RebindAction = null; TdSounds.Play(TdSounds.Confirm); break;
                case TdMenus.Back: CloseSettings(session); TdSounds.Play(TdSounds.Confirm); break;
            }
        }

        /// <summary>Switches the window mode (the config wires it to Game1.SetFullscreen; null in tests).</summary>
        public static Action<bool> SetFullscreen;

        private static void ToggleFullscreen(TdSettings settings)
        {
            settings.Fullscreen = !settings.Fullscreen;
            SetFullscreen?.Invoke(settings.Fullscreen);
        }

        private static float Step(float value, int step) => MathF.Round(Math.Clamp(value + step * 0.1f, 0f, 1f) * 10f) / 10f;

        private static void CloseSettings(TdSession session)
        {
            TdSaveStore.SaveSettings();
            session.Screen = session.SettingsReturn;
            session.MenuIndex = 0;
        }

        private static void Controls(TdSession session, TdInput input)
        {
            if (session.RebindAction != null)
            {
                if (!input.NewBinding.IsNone)
                {
                    if (input.NewBinding.Device == Input.InputBindingDevice.Key && input.NewBinding.Key == Microsoft.Xna.Framework.Input.Keys.Escape && session.RebindAction != TdControls.Pause)
                    {
                        session.RebindAction = null; // cancel
                        return;
                    }
                    TdControls.Bindings.Assign(session.RebindAction, 0, input.NewBinding);
                    TdSaveStore.SaveSettings();
                    session.RebindAction = null;
                    TdSounds.Play(TdSounds.Confirm);
                }
                return;
            }
            int count = TdControls.Actions.Count + 2; // actions, RESET, BACK
            if (input.Up) { session.SubIndex = (session.SubIndex + count - 1) % count; TdSounds.Play(TdSounds.Menu); }
            if (input.Down) { session.SubIndex = (session.SubIndex + 1) % count; TdSounds.Play(TdSounds.Menu); }
            if (input.Back) { session.Screen = TdScreen.Settings; session.SubIndex = 0; return; }
            if (!input.Confirm) return;
            if (session.SubIndex < TdControls.Actions.Count)
            {
                if (Input.InputDeviceTracker.IsGamepad) { session.ShowToast("THE PAD LAYOUT IS FIXED. USE THE KEYBOARD TO REBIND."); return; }
                session.RebindAction = TdControls.Actions[session.SubIndex];
                TdSounds.Play(TdSounds.Menu);
            }
            else if (session.SubIndex == TdControls.Actions.Count)
            {
                TdControls.Bindings.ResetToDefaults();
                TdSaveStore.SaveSettings();
                TdSounds.Play(TdSounds.Confirm);
            }
            else { session.Screen = TdScreen.Settings; session.SubIndex = 0; TdSounds.Play(TdSounds.Confirm); }
        }

        // ------------------------------------------------------------------ death

        private static void Dead(World world, TdSession session, TdInput input, float deltaTime)
        {
            session.DeadTime += deltaTime;
            if (session.DeadTime < 0.6f) return;
            var items = TdMenus.DeadItems;
            if (Navigate(session, input, items.Count)) TdSounds.Play(TdSounds.Menu);
            if (!input.Confirm) return;
            TdSounds.Play(TdSounds.Confirm);
            if (items[session.MenuIndex] == TdMenus.TryAgain) Respawn(world, session);
            else { TdSaveStore.Save(session.Save); QuitToTitle(world, session); }
        }

        /// <summary>Back on your feet at the area's entrance with 3 hearts (or all of them, if fewer).</summary>
        public static void Respawn(World world, TdSession session)
        {
            session.Save.Health = Math.Min(session.Save.MaxHealth, TdTuning.StartHearts * 2);
            session.Screen = TdScreen.Play;
            ResetPlayer(world);
            TdRoomSystem.EnterArea(world, session, session.EntryArea ?? TdWorld.StartArea, session.EntryArea != null ? session.EntryTile : TdWorld.StartTile());
            TdActions.SyncPlayerHealth(world, session);
            var player = TdQuery.Player(world);
            if (player != null) Stats.Systems.InvulnerabilitySystem.Grant(world, player, 1.2f);
            TdSaveStore.Save(session.Save);
        }

        // ------------------------------------------------------------------ ending

        public static void BeginEnding(World world, TdSession session)
        {
            session.Save.Finished = true;
            TdSaveStore.Save(session.Save);
            session.Screen = TdScreen.Ending;
            session.EndingTime = 0f;
            TdSounds.Play(TdSounds.Item);
        }

        // ------------------------------------------------------------------ helpers

        private static bool Navigate(TdSession session, TdInput input, int count)
        {
            if (count <= 0) return false;
            session.MenuIndex = Math.Clamp(session.MenuIndex, 0, count - 1);
            if (input.Up) { session.MenuIndex = (session.MenuIndex + count - 1) % count; return true; }
            if (input.Down) { session.MenuIndex = (session.MenuIndex + 1) % count; return true; }
            return false;
        }
    }

    /// <summary>Menu rows (labels are the ids).</summary>
    public static class TdMenus
    {
        public const string Continue = "CONTINUE", NewGame = "NEW GAME", SettingsItem = "SETTINGS", Quit = "QUIT",
            Resume = "RESUME", MapItem = "MAP", QuitToTitle = "QUIT TO TITLE",
            Master = "MASTER VOLUME", Music = "MUSIC", Sfx = "SOUND EFFECTS", Fullscreen = "FULLSCREEN", ControlsItem = "CONTROLS", Back = "BACK",
            TryAgain = "TRY AGAIN",
            /// <summary>Round 4 (DevMode only): the direction pitches.</summary>
            Pitches = "PITCHES";
        public const float EndingMinSeconds = 4f;

        public static IReadOnlyList<string> TitleItems(bool hasSave)
        {
            var items = new List<string>(hasSave ? new[] { Continue, NewGame, SettingsItem, Quit } : new[] { NewGame, SettingsItem, Quit });
            // second row: keeps every other row's distance from the bottom (the menus bot counts rows up from the top)
            if (DevMode.Enabled) items.Insert(1, Pitches);
            return items;
        }

        public static readonly IReadOnlyList<string> PauseItems = new[] { Resume, MapItem, SettingsItem, QuitToTitle };
        public static readonly IReadOnlyList<string> SettingsItems = new[] { Master, Music, Sfx, Fullscreen, ControlsItem, Back };
        public static readonly IReadOnlyList<string> DeadItems = new[] { TryAgain, QuitToTitle };
    }
}
