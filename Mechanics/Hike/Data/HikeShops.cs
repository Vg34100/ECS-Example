using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>The four shop kinds (round 4): each region's shop sells a different kind of thing. Nothing that moves you is sold.</summary>
    public enum HikeShopKind : byte { TrailGoods, FishingGear, Maps, Hats }

    public sealed class HikeShop
    {
        public HikeShopKind Kind;
        public string Title;
        /// <summary>The NPC behind the counter.</summary>
        public int Keeper;
        public HikeWare[] Wares;
    }

    /// <summary>
    /// Shops as data (round 4). Prices in <see cref="HikeTuning"/>. Snacks are the repeatable sink; maps, fishing gear,
    /// hats and the gate key are one-time buys. The coin economy (coins on the map vs. what the shops can take) is checked
    /// by the tests (<see cref="SpendableOnce"/>).
    /// </summary>
    public static class HikeShops
    {
        public const string SatchelFlag = "own:satchel", GateKeyFlag = "key:gate";
        public const string CacheMapFlag = "map:caches", TrailMapFlag = "map:cairns", FishChartFlag = "map:fish";
        public const string FishLineFlag = "fish:line", FishReelFlag = "fish:reel", FishLureFlag = "fish:lure";

        /// <summary>Snacks the satchel holds.</summary>
        public static int SnackCap(HikeProgress p) => p.Has(SatchelFlag) ? HikeTuning.BigSatchel : HikeTuning.Satchel;

        public static readonly (string Id, string Name, int Price)[] HatList =
        {
            ("straw", "STRAW HAT", 30),
            ("beanie", "WOOL BEANIE", 40),
            ("acorn", "ACORN CAP", 55),
            ("flowers", "FLOWER CROWN", 70),
            ("keeper", "KEEPER'S CAP", 90),
        };

        public static readonly HikeShop[] All =
        {
            new HikeShop
            {
                Kind = HikeShopKind.TrailGoods, Title = "MARLA'S TRAIL GOODS", Keeper = 2,
                Wares = new[]
                {
                    new HikeWare { Id = "snack", Name = "TRAIL MIX", Text = "Eat one with {Snack} to refill your stamina, even mid-climb.", Price = HikeTuning.SnackPrice,
                        Repeat = true, Owned = p => p.Snacks >= SnackCap(p), Give = p => p.Snacks++ },
                    new HikeWare { Id = "satchel", Name = "BIG SATCHEL", Text = $"Carry {HikeTuning.BigSatchel} snacks instead of {HikeTuning.Satchel}.", Price = HikeTuning.SatchelPrice,
                        Owned = p => p.Has(SatchelFlag), Give = p => p.Set(SatchelFlag) },
                    new HikeWare { Id = "gatekey", Name = "OLD GATE KEY", Text = "Opens the barred gate between the canyon floor and the deep spring.", Price = HikeTuning.GateKeyPrice,
                        Owned = p => p.Has(GateKeyFlag), Give = p => p.Set(GateKeyFlag) },
                },
            },
            new HikeShop
            {
                Kind = HikeShopKind.FishingGear, Title = "FERRIS'S TACKLE", Keeper = 4,
                Wares = new[]
                {
                    new HikeWare { Id = "line", Name = "STRONG LINE", Text = "Takes more pull before it snaps.", Price = HikeTuning.LinePrice,
                        Owned = p => p.Has(FishLineFlag), Give = p => p.Set(FishLineFlag) },
                    new HikeWare { Id = "reel", Name = "QUICK REEL", Text = "Reels a fish in faster.", Price = HikeTuning.ReelPrice,
                        Owned = p => p.Has(FishReelFlag), Give = p => p.Set(FishReelFlag) },
                    new HikeWare { Id = "lure", Name = "GLOW LURE", Text = "Night fish bite more often.", Price = HikeTuning.LurePrice,
                        Owned = p => p.Has(FishLureFlag), Give = p => p.Set(FishLureFlag) },
                },
            },
            new HikeShop
            {
                Kind = HikeShopKind.Maps, Title = "QUILL'S MAPS", Keeper = 18,
                Wares = new[]
                {
                    new HikeWare { Id = "compass", Name = "SEED COMPASS", Text = "Marks every sunseed on your map.", Price = HikeTuning.CompassPrice,
                        Owned = p => p.Has(HikeFlags.CompassBought), Give = p => p.Set(HikeFlags.CompassBought) },
                    new HikeWare { Id = "caches", Name = "CACHE MAP", Text = "Marks the hidden coin caches.", Price = HikeTuning.CacheMapPrice,
                        Owned = p => p.Has(CacheMapFlag), Give = p => p.Set(CacheMapFlag) },
                    new HikeWare { Id = "trails", Name = "TRAIL MAP", Text = "Marks cairns, lookouts and, at night, moonpetals.", Price = HikeTuning.TrailMapPrice,
                        Owned = p => p.Has(TrailMapFlag), Give = p => p.Set(TrailMapFlag) },
                    new HikeWare { Id = "fishchart", Name = "FISH CHART", Text = "Marks the fishing spots.", Price = HikeTuning.FishChartPrice,
                        Owned = p => p.Has(FishChartFlag), Give = p => p.Set(FishChartFlag) },
                },
            },
            new HikeShop
            {
                Kind = HikeShopKind.Hats, Title = "BRIM'S HATS", Keeper = 19,
                Wares = HatList.Select(h => new HikeWare
                {
                    Id = "hat:" + h.Id, Name = h.Name, Text = "Wear it on the trail. Buy once, put it on or take it off here.", Price = h.Price,
                    Owned = p => p.Has("hat:" + h.Id), Give = p => { p.Set("hat:" + h.Id); p.Hat = h.Id; },
                    Worn = p => p.Hat == h.Id, Wear = p => p.Hat = p.Hat == h.Id ? string.Empty : h.Id,
                }).ToArray(),
            },
        };

        public static HikeShop Of(HikeShopKind kind) => All.First(s => s.Kind == kind);

        /// <summary>Buys a ware: false (nothing changes) if owned/full or too expensive. Owned hats are put on or taken off instead.</summary>
        public static bool Buy(HikeProgress p, HikeWare ware)
        {
            if (ware.Wear != null && ware.Owned(p)) { ware.Wear(p); return true; }
            if (ware.Owned(p) || p.Coins < ware.Price) return false;
            p.Coins -= ware.Price;
            ware.Give(p);
            return true;
        }

        /// <summary>Every one-time ware's price summed (what the shops can take besides snacks).</summary>
        public static int SpendableOnce => All.SelectMany(s => s.Wares).Where(w => !w.Repeat).Sum(w => w.Price);

        /// <summary>Hats (cosmetic) of <see cref="SpendableOnce"/>.</summary>
        public static int CosmeticOnce => HatList.Sum(h => h.Price);

        /// <summary>
        /// Coins the island gives once: loose coins, caches, cairn tops and the errand rewards. Fishing pay and dropped
        /// critter coins come on top (repeatable). Round 4 target: enough for every useful ware, not for every hat too.
        /// </summary>
        public static int EarnableOnce
        {
            get
            {
                int loose = 0, caches = 0, cairns = 0;
                foreach (var row in HikeWorldMap.Rows)
                    foreach (char c in row)
                    {
                        if (c == 'c' || c == 'o') loose++;
                        else if (c == 'n') caches++;
                        else if (c == 'j') cairns++;
                    }
                int errands = HikeTuning.LetterCoins + HikeContent.BellCoins + HikeContent.CairnsDoneCoins + HikeContent.LookoutsDoneCoins
                    + HikeContent.FossilCoins + HikeContent.LanternsDoneCoins + HikeContent.MoonpetalCoins;
                return loose + caches * HikeContent.CacheCoins + cairns * HikeContent.CairnCoins + errands;
            }
        }
    }
}
