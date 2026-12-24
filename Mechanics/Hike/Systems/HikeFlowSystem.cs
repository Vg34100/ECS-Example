using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Minigames.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Modes and menus: title, pause, map (with campfire travel), settings and controls (rebinding), dialogue, shop,
    /// fishing, ending and credits. Takes the frame's input snapshot first. Realtime and always updating, so menus
    /// keep working during hit stops.
    /// </summary>
    public sealed partial class HikeFlowSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        public Action<bool> SetFullscreen;
        public Func<bool> IsFullscreen;

        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            game.Previous = game.Now;
            game.Now = HikeInputFrame.Capture();
            if (game.Time == 0f) game.Previous = game.Now; // no phantom presses on the first frame
            game.Time += dt;
            game.Tick(dt);
            game.Sounds.Volume = game.Settings.Master * game.Settings.Effects;

            switch (game.Mode)
            {
                case HikeMode.Title: Title(game); break;
                case HikeMode.Play:
                    game.Progress.PlayTime += dt;
                    if (game.Pressed(HikeControls.Pause)) { game.SetMode(HikeMode.Pause); game.Sounds.Play(HikeSound.Ui); }
                    else if (game.Pressed(HikeControls.Map)) OpenMap(game);
                    break;
                case HikeMode.Pause: Pause(game); break;
                case HikeMode.Map: Map(world, game); break;
                case HikeMode.Settings: Settings(game); break;
                case HikeMode.Controls: Controls(game); break;
                case HikeMode.Dialogue: Dialogue(world, game, dt); break;
                case HikeMode.Shop: Shop(world, game); break;
                case HikeMode.Fishing: Fishing(world, game, dt); break;
                case HikeMode.Campfire: CampfireMenu(world, game); break;
                case HikeMode.Ending:
                    game.EndingTime += dt;
                    if (game.EndingTime > 11f || (game.EndingTime > 2f && game.MenuConfirm)) game.SetMode(HikeMode.Credits);
                    break;
                case HikeMode.Credits:
                    if (game.ModeTime > CreditsSeconds || (game.ModeTime > 2f && game.MenuConfirm))
                    {
                        game.SetMode(HikeMode.Play);
                        game.Save();
                    }
                    break;
            }

            WriteMusicCue(world, game);
        }

        public const float CreditsSeconds = 16f;

        // ------------------------------------------------------------------ title / pause

        public static List<string> TitleItems(HikeGame game)
        {
            var items = new List<string>();
            if (game.Store?.HasSave == true) items.Add("CONTINUE");
            items.Add("NEW GAME");
            items.Add("SETTINGS");
            items.Add("QUIT");
            return items;
        }

        private void Title(HikeGame game)
        {
            var items = TitleItems(game);
            if (game.ModeTime < .4f) return;
            Navigate(game, items.Count);
            if (!game.MenuConfirm) return;
            game.Sounds.Play(HikeSound.Confirm);
            switch (items[game.MenuIndex])
            {
                case "CONTINUE": game.Request = HikeRequest.Continue; break;
                case "NEW GAME": game.Request = HikeRequest.NewGame; break;
                case "SETTINGS": game.SettingsReturn = HikeMode.Title; game.SetMode(HikeMode.Settings); break;
                case "QUIT": game.Request = HikeRequest.Quit; break;
            }
        }

        public static readonly string[] PauseItems = { "RESUME", "MAP", "RETURN TO CAMPFIRE", "SETTINGS", "QUIT TO TITLE" };

        private void Pause(HikeGame game)
        {
            if (game.MenuBack || game.Pressed(HikeControls.Pause)) { game.SetMode(HikeMode.Play); return; }
            Navigate(game, PauseItems.Length);
            if (!game.MenuConfirm) return;
            game.Sounds.Play(HikeSound.Confirm);
            switch (PauseItems[game.MenuIndex])
            {
                case "RESUME": game.SetMode(HikeMode.Play); break;
                case "MAP": OpenMap(game); break;
                case "RETURN TO CAMPFIRE": ReturnToCampfire(game.World, game); break;
                case "SETTINGS": game.SettingsReturn = HikeMode.Pause; game.SetMode(HikeMode.Settings); break;
                case "QUIT TO TITLE": game.Save(); game.Request = HikeRequest.ToTitle; break;
            }
        }

        private static void Navigate(HikeGame game, int count)
        {
            if (count <= 0) return;
            if (game.MenuUp) { game.MenuIndex = (game.MenuIndex + count - 1) % count; game.Sounds.Play(HikeSound.Ui); }
            if (game.MenuDown) { game.MenuIndex = (game.MenuIndex + 1) % count; game.Sounds.Play(HikeSound.Ui); }
            game.MenuIndex = Math.Clamp(game.MenuIndex, 0, count - 1);
        }

        // ------------------------------------------------------------------ map + campfire travel

        public static void OpenMap(HikeGame game)
        {
            game.SetMode(HikeMode.Map);
            game.Sounds.Play(HikeSound.Ui);
            var fires = TravelTargets(game);
            game.MenuIndex = Math.Max(0, fires.FindIndex(f => f.Id == game.Progress.LastCampfire));
        }

        /// <summary>Lit campfires, west to east (travel is allowed while standing at one).</summary>
        public static List<HikeMarkerSpot> TravelTargets(HikeGame game) =>
            game.Terrain.Markers.Where(m => m.Kind == HikeMarker.Bench && game.Progress.Campfires.Contains(m.Id)).OrderBy(m => m.Tile.Y < 30 ? 1 : 0).ThenBy(m => m.Tile.X).ToList();

        /// <summary>The lit campfire the hero stands at, or null.</summary>
        public static string CampfireHere(HikeGame game)
        {
            if (!game.HasPlayer) return null;
            var center = game.PlayerBody.Center;
            foreach (var spot in game.Terrain.Markers)
                if (spot.Kind == HikeMarker.Bench && game.Progress.Campfires.Contains(spot.Id) && Vector2.Distance(spot.Foot - new Vector2(0, 10), center) < HikeTuning.CampfireRange + 8f)
                    return spot.Id;
            return null;
        }

        private void Map(World world, HikeGame game)
        {
            if (game.MenuBack || game.Pressed(HikeControls.Map) || game.Pressed(HikeControls.Pause)) { game.SetMode(HikeMode.Play); return; }
            if (CampfireHere(game) == null) return;
            var fires = TravelTargets(game);
            Navigate(game, fires.Count);
            if (game.MenuConfirm && fires.Count > 0)
            {
                var target = fires[game.MenuIndex];
                if (target.Id != CampfireHere(game)) TravelTo(world, game, target);
                game.SetMode(HikeMode.Play);
            }
        }

        public static void TravelTo(World world, HikeGame game, HikeMarkerSpot fire)
        {
            if (!game.HasPlayer) return;
            var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            var foot = fire.Foot + new Vector2(14f, 0f);
            body.Pixel = new Point((int)foot.X - body.Box.Width / 2, (int)foot.Y - body.Box.Height);
            body.Velocity = Vector2.Zero;
            body.Remainder = Vector2.Zero;
            world.AddComponent(game.Player, body);
            var safe = world.GetComponent<SideSafeGroundComponent>(game.Player);
            safe.Pixel = body.Pixel; safe.Valid = true;
            world.AddComponent(game.Player, safe);
            game.CameraSnap = true;
            game.Fade = 1f;
            game.Progress.LastCampfire = fire.Id;
            game.Sounds.Play(HikeSound.Campfire);
            game.Toast("TRAVELED TO " + HikeContent.CampfireName(fire));
        }

        // ------------------------------------------------------------------ settings

        public static readonly string[] SettingsItems = { "MASTER VOLUME", "MUSIC", "EFFECTS", "FULLSCREEN", "CONTROLS", "BACK" };

        private void Settings(HikeGame game)
        {
            if (game.MenuBack) { LeaveSettings(game); return; }
            Navigate(game, SettingsItems.Length);
            int dir = game.MenuRight ? 1 : game.MenuLeft ? -1 : 0;
            var s = game.Settings;
            switch (game.MenuIndex)
            {
                case 0: if (dir != 0) { s.Master = Step(s.Master, dir); game.Sounds.Play(HikeSound.Ui); } break;
                case 1: if (dir != 0) { s.Music = Step(s.Music, dir); game.Sounds.Play(HikeSound.Ui); } break;
                case 2: if (dir != 0) { s.Effects = Step(s.Effects, dir); game.Sounds.Volume = s.Master * s.Effects; game.Sounds.Play(HikeSound.Ui); } break;
                case 3:
                    if (dir != 0 || game.MenuConfirm)
                    {
                        s.Fullscreen = !s.Fullscreen;
                        if (!game.Autoplay) SetFullscreen?.Invoke(s.Fullscreen); // autoplay records on a hidden desktop: never switch modes
                        game.Sounds.Play(HikeSound.Ui);
                    }
                    break;
                case 4: if (game.MenuConfirm) { game.SetMode(HikeMode.Controls); game.Sounds.Play(HikeSound.Confirm); } break;
                case 5: if (game.MenuConfirm) LeaveSettings(game); break;
            }
        }

        private static float Step(float v, int dir) => MathF.Round(Math.Clamp(v + dir * .1f, 0f, 1f) * 10f) / 10f;

        private static void LeaveSettings(HikeGame game)
        {
            game.SaveSettings();
            game.SetMode(game.SettingsReturn);
            if (game.SettingsReturn == HikeMode.Pause) game.MenuIndex = Array.IndexOf(PauseItems, "SETTINGS");
            if (game.SettingsReturn == HikeMode.Title) game.MenuIndex = TitleItems(game).IndexOf("SETTINGS");
        }

        /// <summary>Rows of the controls screen: every action, then RESET DEFAULTS and BACK.</summary>
        public static int ControlsRowCount => HikeControls.Actions.Length + 2;
        public int ControlsSlot;

        private void Controls(HikeGame game)
        {
            if (game.Rebinding)
            {
                var now = new InputSnapshot(game.Now.Keyboard, game.Now.Mouse);
                var before = new InputSnapshot(game.Previous.Keyboard, game.Previous.Mouse);
                var press = now.FirstNewPress(before);
                if (press.IsNone) return;
                if (press.Device == InputBindingDevice.Key && press.Key == Microsoft.Xna.Framework.Input.Keys.Escape && game.RebindAction != HikeControls.Pause)
                {
                    game.Rebinding = false;
                    return;
                }
                game.Controls.Bindings.Assign(game.RebindAction, game.RebindSlot, press);
                game.Rebinding = false;
                game.Sounds.Play(HikeSound.Confirm);
                game.SaveSettings();
                return;
            }
            if (game.MenuBack) { game.SetMode(HikeMode.Settings); game.MenuIndex = 4; return; }
            Navigate(game, ControlsRowCount);
            if (game.MenuLeft) game.RebindSlot = 0;
            if (game.MenuRight) game.RebindSlot = 1;
            if (!game.MenuConfirm) return;
            int row = game.MenuIndex;
            if (row < HikeControls.Actions.Length)
            {
                game.Rebinding = true;
                game.RebindAction = HikeControls.Actions[row];
                game.Sounds.Play(HikeSound.Ui);
            }
            else if (row == HikeControls.Actions.Length)
            {
                game.Controls.Bindings.ResetToDefaults();
                game.SaveSettings();
                game.Sounds.Play(HikeSound.Confirm);
            }
            else { game.SetMode(HikeMode.Settings); game.MenuIndex = 4; }
        }

        // ------------------------------------------------------------------ dialogue

        public static void OpenTalk(World world, HikeGame game, int npc)
        {
            game.TalkNpc = npc;
            game.SignText = null;
            game.Talk = HikeContent.Talk(npc, game.Progress);
            game.TalkLine = 0;
            game.TalkReveal = 0f;
            game.TalkedOnce = true;
            game.SetMode(HikeMode.Dialogue);
            game.Sounds.Play(HikeSound.Talk);
        }

        public static void OpenSign(HikeGame game, string text)
        {
            game.TalkNpc = 0;
            game.Talk = new HikeTalk { Lines = new[] { text } };
            game.TalkLine = 0;
            game.TalkReveal = 0f;
            game.SetMode(HikeMode.Dialogue);
        }

        public const float RevealPerSecond = 60f;

        private void Dialogue(World world, HikeGame game, float dt)
        {
            var talk = game.Talk;
            if (talk == null || talk.Lines.Length == 0) { game.SetMode(HikeMode.Play); return; }
            string line = game.Keys(talk.Lines[Math.Min(game.TalkLine, talk.Lines.Length - 1)]);
            float before = game.TalkReveal;
            game.TalkReveal = Math.Min(line.Length, game.TalkReveal + RevealPerSecond * dt);
            if ((int)(game.TalkReveal / 3f) != (int)(before / 3f) && game.TalkReveal < line.Length) game.Sounds.Play(HikeSound.Talk, .5f, game.TalkNpc * .07f - .2f);
            bool advance = game.Pressed(HikeControls.Talk) || game.Pressed(HikeControls.Jump) || game.KeyPressed(Microsoft.Xna.Framework.Input.Keys.Enter)
                || game.PadPressed(Microsoft.Xna.Framework.Input.Buttons.A);
            if (!advance || game.ModeTime < .15f) return;
            if (game.TalkReveal < line.Length) { game.TalkReveal = line.Length; return; }
            if (game.TalkLine + 1 < talk.Lines.Length) { game.TalkLine++; game.TalkReveal = 0f; return; }
            FinishTalk(world, game, talk);
        }

        /// <summary>The last line was read: apply the errand change, save if anything was given, then open what follows.</summary>
        public static void FinishTalk(World world, HikeGame game, HikeTalk talk)
        {
            int gearBefore = game.Progress.Gear, seedsBefore = game.Progress.Seeds;
            talk.Apply?.Invoke(game.Progress);
            HikeWorldBuilder.SyncPlayerToProgress(world, game);
            if (!string.IsNullOrEmpty(talk.Toast))
            {
                game.Toast(talk.Toast);
                game.Sounds.Play(game.Progress.Gear != gearBefore ? HikeSound.Gear : game.Progress.Seeds != seedsBefore ? HikeSound.Seed : HikeSound.Confirm);
                if (game.Progress.Gear != gearBefore)
                    foreach (var gear in HikeContent.GearOrder)
                        if ((gearBefore & (int)HikeContent.AbilityOf(gear)) == 0 && game.Progress.HasGear(HikeContent.AbilityOf(gear)))
                            game.Toast(game.Keys(HikeContent.GearHelp(gear)));
            }
            game.Save();
            switch (talk.Then)
            {
                case HikeTalkAction.OpenShop: game.ShopKind = talk.Shop; game.SetMode(HikeMode.Shop); break;
                case HikeTalkAction.StartFishing: StartFishing(game); break;
                case HikeTalkAction.StartRace:
                    game.SetMode(HikeMode.Play);
                    game.Race.Start(HikeTuning.RaceCountdown, HikeTuning.RaceLimit);
                    game.Sounds.Play(HikeSound.Confirm);
                    break;
                default: game.SetMode(HikeMode.Play); break;
            }
        }

        // ------------------------------------------------------------------ shop

        private void Shop(World world, HikeGame game)
        {
            var wares = HikeShops.Of(game.ShopKind).Wares;
            int count = wares.Length + 1;
            if (game.MenuBack) { game.SetMode(HikeMode.Play); return; }
            Navigate(game, count);
            if (!game.MenuConfirm || game.ModeTime < .15f) return;
            if (game.MenuIndex >= wares.Length) { game.SetMode(HikeMode.Play); return; }
            var ware = wares[game.MenuIndex];
            bool wearing = ware.Wear != null && ware.Owned(game.Progress);
            if (HikeContent.Buy(game.Progress, ware))
            {
                HikeWorldBuilder.SyncPlayerToProgress(world, game);
                if (!wearing) game.Toast(ware.Repeat ? $"BOUGHT {ware.Name} ({game.Progress.Snacks} OF {HikeShops.SnackCap(game.Progress)})" : "BOUGHT THE " + ware.Name);
                if (ware.Id == "gatekey") OpenGates(world, game);
                game.Sounds.Play(HikeSound.Seed, wearing ? .5f : 1f);
                game.Save();
            }
            else game.Sounds.Play(HikeSound.Lose, .6f);
        }

        // ------------------------------------------------------------------ fishing

        public static void StartFishing(HikeGame game)
        {
            game.SetMode(HikeMode.Fishing);
            game.FishPhase = 0;
            game.FishTimer = 1.2f + (float)WorldRandom.Get(game.World).NextDouble() * 1.3f;
            game.FishResult = null;
        }

        /// <summary>Zone width for the next fish: shrinks as you catch more.</summary>
        public static float FishZone(int caught) => Math.Max(.1f, .26f - caught * .04f);

        private void Fishing(World world, HikeGame game, float dt)
        {
            if (game.MenuBack) { game.SetMode(HikeMode.Play); game.Save(); return; }
            bool press = game.Pressed(HikeControls.Jump) || game.Pressed(HikeControls.Talk) || game.PadPressed(Microsoft.Xna.Framework.Input.Buttons.A);
            switch (game.FishPhase)
            {
                case 0: // waiting for a bite
                    game.FishTimer -= dt;
                    if (game.FishTimer <= 0f)
                    {
                        game.FishPhase = 1;
                        var rng = WorldRandom.Get(world);
                        game.Needle.Reset(.25f + (float)rng.NextDouble() * .5f, FishZone(game.Progress.FishCaught), 1.1f + game.Progress.FishCaught * .1f);
                        game.Sounds.Play(HikeSound.Fish);
                    }
                    break;
                case 1:
                    game.Needle.Update(dt);
                    if (!press) break;
                    bool caught = game.Needle.InZone;
                    game.FishPhase = 2;
                    game.FishTimer = 1.6f;
                    if (caught)
                    {
                        game.Progress.FishCaught++;
                        game.FishThisSession++;
                        bool paid = game.Progress.Has(HikeFlags.FishingDone);
                        if (paid) game.Progress.Coins += HikeTuning.FishCoins;
                        game.FishResult = paid ? $"CAUGHT ONE. +{HikeTuning.FishCoins} COINS" : $"CAUGHT ONE ({Math.Min(game.Progress.FishCaught, HikeTuning.FishNeeded)} OF {HikeTuning.FishNeeded})";
                        game.Sounds.Play(HikeSound.Win);
                    }
                    else
                    {
                        game.FishResult = "IT GOT AWAY";
                        game.Sounds.Play(HikeSound.Lose);
                    }
                    break;
                case 2:
                    game.FishTimer -= dt;
                    if (game.FishTimer > 0f) break;
                    if (!game.Progress.Has(HikeFlags.FishingDone) && game.Progress.FishCaught >= HikeTuning.FishNeeded)
                    {
                        game.Save();
                        OpenTalk(world, game, 4); // Ferris hands over the goggles
                    }
                    else StartFishing(game);
                    break;
            }
        }

        // ------------------------------------------------------------------ music

        private static void WriteMusicCue(World world, HikeGame game)
        {
            string track = HikeMusic.Trail;
            float intensity = .15f;
            if (game.Mode == HikeMode.Ending || game.Mode == HikeMode.Credits) track = HikeMusic.Summit;
            else if (game.HasPlayer)
            {
                var c = game.PlayerBody.Center;
                var region = HikeContent.RegionAt((int)(c.X / HikeTerrain.TileSize), (int)(c.Y / HikeTerrain.TileSize));
                bool cave = region.Cave;
                track = cave ? HikeMusic.Cave : HikeMusic.Trail;
                intensity = game.Race.IsActive ? 1f : Math.Abs(game.PlayerBody.Velocity.X) > 40f ? .6f : .4f;
            }
            float duck = game.Mode is HikeMode.Pause or HikeMode.Settings or HikeMode.Controls or HikeMode.Map ? .5f : 1f;
            Entity cueEntity = null;
            foreach (var e in world.Query<MusicCueComponent>()) { cueEntity = e; break; }
            cueEntity ??= world.CreateEntity();
            world.AddComponent(cueEntity, new MusicCueComponent(track, intensity, duck));
        }
    }
}
