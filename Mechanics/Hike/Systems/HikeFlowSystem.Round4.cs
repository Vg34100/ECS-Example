using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Round 4 menus: the campfire menu (sleep till morning / wait for night / travel), return to campfire, gates.</summary>
    public sealed partial class HikeFlowSystem
    {
        public const string RestMorning = "SLEEP UNTIL MORNING", RestNight = "WAIT UNTIL NIGHT", Travel = "TRAVEL", Leave = "BACK TO THE TRAIL";

        /// <summary>Campfire menu rows (TRAVEL only once there is somewhere else to go).</summary>
        public static List<string> CampfireItems(HikeGame game)
        {
            var items = new List<string> { Leave, game.IsNight ? RestMorning : RestNight };
            if (!game.IsNight) items.Add(RestMorning);
            if (TravelTargets(game).Count > 1) items.Add(Travel);
            return items;
        }

        /// <summary>Resting already saved and refilled: this menu only chooses what happens with the clock.</summary>
        public static void OpenCampfire(HikeGame game, HikeMarkerSpot fire)
        {
            game.CampfireAt = fire;
            game.SetMode(HikeMode.Campfire);
        }

        private void CampfireMenu(World world, HikeGame game)
        {
            var items = CampfireItems(game);
            if (game.MenuBack) { game.SetMode(HikeMode.Play); return; }
            Navigate(game, items.Count);
            if (!game.MenuConfirm || game.ModeTime < .15f) return;
            game.Sounds.Play(HikeSound.Confirm);
            switch (items[game.MenuIndex])
            {
                case RestMorning:
                    game.SetTimeOfDay(HikeTuning.DayStart, true);
                    game.Fade = 1f;
                    game.Save();
                    game.Toast("YOU SLEEP BY THE FIRE UNTIL MORNING");
                    game.SetMode(HikeMode.Play);
                    break;
                case RestNight:
                    game.SetTimeOfDay(HikeTuning.NightStart, true);
                    game.Fade = 1f;
                    game.Save();
                    game.Toast("YOU WAIT BY THE FIRE UNTIL DARK");
                    game.SetMode(HikeMode.Play);
                    break;
                case Travel:
                    OpenMap(game);
                    break;
                default:
                    game.SetMode(HikeMode.Play);
                    break;
            }
        }

        /// <summary>
        /// Pause > RETURN TO CAMPFIRE: back to the last campfire (or the start) from anywhere, so no spot can trap you.
        /// </summary>
        public static void ReturnToCampfire(World world, HikeGame game)
        {
            if (!game.HasPlayer) { game.SetMode(HikeMode.Play); return; }
            if (!string.IsNullOrEmpty(game.Progress.LastCampfire) && game.Spots.TryGetValue(game.Progress.LastCampfire, out var fire))
                TravelTo(world, game, fire);
            else
            {
                var foot = HikeWorldBuilder.WakePoint(game);
                var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                body.Pixel = new Point((int)foot.X - body.Box.Width / 2, (int)foot.Y - body.Box.Height);
                body.Velocity = Vector2.Zero;
                world.AddComponent(game.Player, body);
                world.AddComponent(game.Player, new SideSafeGroundComponent { Pixel = body.Pixel, Valid = true });
                game.CameraSnap = true;
                game.Fade = 1f;
            }
            var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
            moves.Move = SideMove.None;
            world.AddComponent(game.Player, moves);
            var stamina = world.GetComponent<StaminaComponent>(game.Player);
            stamina.CurrentStamina = stamina.TotalMaxStamina;
            world.AddComponent(game.Player, stamina);
            game.SetMode(HikeMode.Play);
        }

        /// <summary>The gate key opens every barred gate ('%').</summary>
        public static void OpenGates(World world, HikeGame game)
        {
            foreach (var spot in game.Terrain.Markers.Where(m => m.Kind == HikeMarker.Gate).ToList())
                if (game.Terrain.Break(spot.Tile.X, spot.Tile.Y)) game.Progress.Broken.Add($"{spot.Tile.X},{spot.Tile.Y}");
        }
    }
}
