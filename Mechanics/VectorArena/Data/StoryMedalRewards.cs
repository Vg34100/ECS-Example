using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    public enum StoryRewardKind { ShipColor, Ship, Expert, Route }

    /// <summary>One step of the medal reward track.</summary>
    public sealed class StoryMedalReward
    {
        public string Id { get; init; }
        /// <summary>Medals (Story + Expert) needed.</summary>
        public int Medals { get; init; }
        public StoryRewardKind Kind { get; init; }
        public string Title { get; init; }
        public string Detail { get; init; }
        /// <summary>ShipColor: the palette id (ArenaShipColors).</summary>
        public string ColorId { get; init; }
        /// <summary>Ship: the ship it unlocks.</summary>
        public ArenaShip Ship { get; init; }
        /// <summary>Route: the route id handed to <see cref="StoryMedalRewards.RouteUnlocker"/>.</summary>
        public string RouteId { get; init; }
    }

    /// <summary>
    /// Opens a reward-gated Story route. vr2-routes owns routes: once its <c>StoryRoutes</c> is merged, wire
    /// <see cref="StoryMedalRewards.RouteUnlocker"/> to a class that calls <c>StoryRoutes.Unlock(id)</c> (one line).
    /// Until then the default only remembers the ids it was asked to open.
    /// </summary>
    public interface IStoryRouteUnlocker
    {
        void Unlock(string routeId);
    }

    /// <summary>Stand-in until the routes API is merged: keeps the requested ids (tests read them).</summary>
    public sealed class PendingRouteUnlocker : IStoryRouteUnlocker
    {
        public List<string> Requested { get; } = new();
        public void Unlock(string routeId) { if (!Requested.Contains(routeId)) Requested.Add(routeId); }
    }

    /// <summary>
    /// The medal reward track (approved plan: ship colors, one new ship, EXPERT MODE, the true-ending route). Counts every
    /// medal, Story and Expert. Append rows only: ids are save keys (Announced) and color ids are saved per ship.
    /// </summary>
    public static class StoryMedalRewards
    {
        public const string ExpertId = "expert-mode", ShipId = "ship-halo", TrueEndingId = "route-true-ending";
        /// <summary>The mission the true-ending reward opens: vr2-routes' <c>StoryRoutes.TrueEndingId</c> (THE KEY).</summary>
        public const string TrueEndingRoute = "the-key";

        public static readonly StoryMedalReward[] Track =
        {
            new() { Id = "colors-signal", Medals = 3, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Signal, Title = "SIGNAL COLORS", Detail = "Every ship in its own signal color." },
            new() { Id = "colors-dawn", Medals = 9, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Dawn, Title = "DAWN COLORS", Detail = "A warm gold hull for every ship." },
            new() { Id = ShipId, Medals = 16, Kind = StoryRewardKind.Ship, Ship = ArenaShip.Halo, Title = "HALO", Detail = "A new ship: its REWRITE allies take hits for it." },
            new() { Id = ExpertId, Medals = 24, Kind = StoryRewardKind.Expert, Title = "EXPERT MODE", Detail = "Remixed missions with their own medals. Needs the campaign finished." },
            new() { Id = "colors-mint", Medals = 32, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Mint, Title = "MINT COLORS", Detail = "A cool mint hull for every ship." },
            new() { Id = TrueEndingId, Medals = 40, Kind = StoryRewardKind.Route, RouteId = TrueEndingRoute, Title = "TRUE ENDING ROUTE", Detail = "Opens the hidden route after THE CHORUS." },
            new() { Id = "colors-rose", Medals = 50, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Rose, Title = "ROSE COLORS", Detail = "A rose hull for every ship." },
            new() { Id = "colors-chrome", Medals = 70, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Chrome, Title = "CHROME COLORS", Detail = "A pale steel hull for every ship." },
            new() { Id = "colors-gold", Medals = 90, Kind = StoryRewardKind.ShipColor, ColorId = ArenaShipColors.Gold, Title = "GOLD COLORS", Detail = "Solid gold. For the medal collectors." },
        };

        public static IStoryRouteUnlocker RouteUnlocker { get; set; } = new Story.StoryRoutesUnlocker();

        public static StoryMedalReward Get(string id) => Track.FirstOrDefault(r => r.Id == id);

        public static Color ColorOf(StoryMedalReward reward) => reward.Kind switch
        {
            StoryRewardKind.ShipColor => ArenaShipColors.Swatch(reward.ColorId),
            StoryRewardKind.Ship => ArenaShips.Get(reward.Ship).Accent,
            StoryRewardKind.Expert => StoryExpertTuning.Accent,
            _ => new Color(126, 225, 246),
        };

        /// <summary>The reward's medal count is reached and (EXPERT MODE) the campaign is finished.</summary>
        public static bool IsEarned(StoryMedalReward reward, int total)
        {
            if (reward == null || total < reward.Medals) return false;
            return reward.Kind != StoryRewardKind.Expert || StoryProgress.Save.CampaignComplete;
        }

        public static bool IsEarned(StoryMedalReward reward) => IsEarned(reward, StoryMedals.Total());
        public static bool IsEarned(string id) => IsEarned(Get(id));

        /// <summary>The next reward not earned yet (null when the track is done).</summary>
        public static StoryMedalReward Next()
        {
            int total = StoryMedals.Total();
            return Track.FirstOrDefault(r => !IsEarned(r, total));
        }

        /// <summary>
        /// Hands out what the medals have reached: the ship (vector_ships.json) and the route (routes API). Idempotent;
        /// called after every clear and when the saves load (so an older save catches up).
        /// </summary>
        public static void ApplyEarned()
        {
            int total = StoryMedals.Total();
            foreach (var reward in Track)
            {
                if (!IsEarned(reward, total)) continue;
                if (reward.Kind == StoryRewardKind.Ship && ArenaShipProgress.Unlock(reward.Ship)) Console.WriteLine($"[medals] {reward.Title} unlocked at {total} medals");
                if (reward.Kind == StoryRewardKind.Route) RouteUnlocker?.Unlock(reward.RouteId);
            }
        }

        /// <summary>Rewards earned but not shown yet; marks them shown (saved by the caller).</summary>
        public static List<StoryMedalReward> TakeUnannounced()
        {
            var data = StoryMedalProgress.Data;
            int total = StoryMedals.Total();
            var list = Track.Where(r => IsEarned(r, total) && !data.Announced.Contains(r.Id)).ToList();
            foreach (var r in list) data.Announced.Add(r.Id);
            return list;
        }
    }
}
