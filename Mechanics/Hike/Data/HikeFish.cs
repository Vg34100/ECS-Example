using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Fishing.Data;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeFishTime : byte { Any, Day, Night }

    /// <summary>One fish of the island: where and when it bites, how it fights, what Ferris pays, a plain line about it.</summary>
    public sealed class HikeFishInfo
    {
        public string Id, Name, Text;
        /// <summary>Region names it lives in (<see cref="HikeContent.RegionAt"/>).</summary>
        public string[] Where;
        public HikeFishTime Time;
        public float MinSize, MaxSize, Strength, Bursts = .35f, Speed = 40f, Wariness = .3f, HookWindow = .6f;
        public int Coins;
        /// <summary>Pool weight (rare fish are low).</summary>
        public float Weight = 1f;
        public bool Rare => Weight < .3f;
    }

    /// <summary>
    /// The fish table (round 4 fishing) and the pool a spot offers at a time of day. Sizes are in cm. Night fish never
    /// gate anything (tests check). Caught counts live in <see cref="HikeProgress.FishLog"/> under the fish id.
    /// </summary>
    public static class HikeFish
    {
        public static readonly string[] Sea = { "SHORE", "EAST BEACH", "DRIFTWOOD COVE", "STRAIT", "TIDE CAVES", "SEA CAVE" };
        public static readonly string[] Lake = { "LAKE", "HIGH TERRACE" };
        public static readonly string[] Spring = { "DEEP SPRING" };
        public static readonly string[] Still = { "STILL WATER", "SUNKEN GROTTO" };
        public static readonly string[] Tide = { "TIDE CAVES" };

        public static readonly HikeFishInfo[] All =
        {
            // Sea.
            new HikeFishInfo { Id = "silverside", Name = "SILVERSIDE", Where = Sea, Time = HikeFishTime.Any, MinSize = 8, MaxSize = 14, Strength = .2f, Bursts = .4f, Speed = 55f, Coins = 1, Weight = 1.4f,
                Text = "A little silver fish that swims in schools near the surface." },
            new HikeFishInfo { Id = "flounder", Name = "SAND FLOUNDER", Where = Sea, Time = HikeFishTime.Day, MinSize = 18, MaxSize = 30, Strength = .4f, Bursts = .3f, Speed = 30f, Coins = 3, Weight = .9f,
                Text = "Flat and brown. It lies on the sand and waits." },
            new HikeFishInfo { Id = "perch", Name = "STRIPED PERCH", Where = Sea, Time = HikeFishTime.Any, MinSize = 20, MaxSize = 34, Strength = .5f, Bursts = .4f, Speed = 45f, Coins = 3, Weight = .8f,
                Text = "Green stripes and a spiny back fin. Pulls hard for its size." },
            new HikeFishInfo { Id = "mooneel", Name = "MOON EEL", Where = Sea, Time = HikeFishTime.Night, MinSize = 40, MaxSize = 70, Strength = .65f, Bursts = .5f, Speed = 40f, Coins = 5, Weight = .6f, Wariness = .4f,
                Text = "Only comes out after dark. Long, pale and slippery." },
            new HikeFishInfo { Id = "kingfin", Name = "OLD KINGFIN", Where = Sea, Time = HikeFishTime.Any, MinSize = 60, MaxSize = 95, Strength = .9f, Bursts = .55f, Speed = 50f, Coins = 8, Weight = .12f, Wariness = .6f, HookWindow = .45f,
                Text = "A huge fish with a tall gold fin. Fishers talk about it for years." },
            // Lake.
            new HikeFishInfo { Id = "minnow", Name = "LAKE MINNOW", Where = Lake, Time = HikeFishTime.Any, MinSize = 5, MaxSize = 10, Strength = .15f, Bursts = .35f, Speed = 60f, Coins = 1, Weight = 1.4f,
                Text = "Tiny and quick. The lake is full of them." },
            new HikeFishInfo { Id = "trout", Name = "SPECKLED TROUT", Where = Lake, Time = HikeFishTime.Day, MinSize = 22, MaxSize = 40, Strength = .5f, Bursts = .45f, Speed = 50f, Coins = 3, Weight = .9f,
                Text = "Spotted like a pebble. Likes cold, clear water." },
            new HikeFishInfo { Id = "frostpike", Name = "FROST PIKE", Where = Lake, Time = HikeFishTime.Any, MinSize = 55, MaxSize = 85, Strength = .85f, Bursts = .5f, Speed = 55f, Coins = 7, Weight = .15f, Wariness = .6f, HookWindow = .45f,
                Text = "A long blue-white hunter from the deepest part of the lake." },
            // Deep spring and still water (caves).
            new HikeFishInfo { Id = "cavefish", Name = "PALE CAVEFISH", Where = new[] { "DEEP SPRING", "STILL WATER", "SUNKEN GROTTO" }, Time = HikeFishTime.Any, MinSize = 10, MaxSize = 18, Strength = .25f, Bursts = .35f, Speed = 35f, Coins = 2, Weight = 1.3f,
                Text = "No color and no eyes to speak of. It finds food by feel." },
            new HikeFishInfo { Id = "glowloach", Name = "GLOW LOACH", Where = new[] { "DEEP SPRING", "STILL WATER", "SUNKEN GROTTO" }, Time = HikeFishTime.Night, MinSize = 12, MaxSize = 20, Strength = .35f, Bursts = .5f, Speed = 45f, Coins = 5, Weight = .7f,
                Text = "Its belly glows faint green. Easier to spot at night." },
            new HikeFishInfo { Id = "springgar", Name = "SPRING GAR", Where = Spring, Time = HikeFishTime.Any, MinSize = 50, MaxSize = 80, Strength = .8f, Bursts = .5f, Speed = 50f, Coins = 7, Weight = .15f, Wariness = .55f, HookWindow = .5f,
                Text = "A narrow fish with a long snout that hides in the spring's current." },
            new HikeFishInfo { Id = "blindcarp", Name = "BLIND CARP", Where = Still, Time = HikeFishTime.Any, MinSize = 45, MaxSize = 75, Strength = .85f, Bursts = .4f, Speed = 30f, Coins = 8, Weight = .15f, Wariness = .5f, HookWindow = .5f,
                Text = "Very old and very heavy. It has lived in the still water a long time." },
            // Tide caves.
            new HikeFishInfo { Id = "goby", Name = "TIDE GOBY", Where = Tide, Time = HikeFishTime.Any, MinSize = 6, MaxSize = 12, Strength = .2f, Bursts = .45f, Speed = 50f, Coins = 2, Weight = 1.2f,
                Text = "A round little fish that sits in rock pools." },
            new HikeFishInfo { Id = "gurnard", Name = "STAR GURNARD", Where = Tide, Time = HikeFishTime.Night, MinSize = 25, MaxSize = 40, Strength = .55f, Bursts = .45f, Speed = 40f, Coins = 6, Weight = .6f,
                Text = "It walks on the pool floor with its fins. Speckled like the night sky." },
        };

        public static HikeFishInfo Of(string id) => Array.Find(All, f => f.Id == id);

        /// <summary>Night for fish: from dusk to dawn on the day clock (0 = midnight).</summary>
        public static bool IsNight(float time01) => time01 >= .77f || time01 < .23f;

        public static bool BitesNow(HikeFishInfo f, bool night) =>
            f.Time == HikeFishTime.Any || (f.Time == HikeFishTime.Night) == night;

        public static bool LivesIn(HikeFishInfo f, string region) => Array.IndexOf(f.Where, region) >= 0;

        /// <summary>Fish of a region at this time (the region's day fish when it has none listed).</summary>
        public static List<HikeFishInfo> In(string region, bool night)
        {
            var list = new List<HikeFishInfo>();
            foreach (var f in All) if (LivesIn(f, region) && BitesNow(f, night)) list.Add(f);
            if (list.Count == 0)
                foreach (var f in All) if (LivesIn(f, "SHORE") && BitesNow(f, night)) list.Add(f);
            return list;
        }

        /// <summary>The fight numbers of a fish (a fresh copy each call).</summary>
        public static FishSpecies SpeciesOf(HikeFishInfo f) => new FishSpecies
        {
            Id = f.Id, Strength = f.Strength, BurstsPerSecond = f.Bursts, MinSize = f.MinSize, MaxSize = f.MaxSize,
            Speed = f.Speed, Wariness = f.Wariness, HookWindow = f.HookWindow,
        };

        /// <summary>The spawn pool for a region now: night fish bite more with the night lure.</summary>
        public static List<FishPoolEntry> Pool(string region, bool night, bool nightLure)
        {
            var pool = new List<FishPoolEntry>();
            foreach (var f in In(region, night))
                pool.Add(new FishPoolEntry(SpeciesOf(f), f.Weight * (nightLure && f.Time == HikeFishTime.Night ? HikeFishGear.NightLureWeight : 1f)));
            return pool;
        }

        /// <summary>Shadow length in world px for a size in cm (bigger fish, bigger shadow).</summary>
        public static float ShadowLength(float sizeCm) => Math.Clamp(10f + sizeCm * .34f, 12f, 42f);
    }

    /// <summary>
    /// Fishing gear flags (sold by the fishing shop; never required). Effects are applied in <see cref="Tuning"/>.
    /// </summary>
    public static class HikeFishGear
    {
        /// <summary>Stronger line: tension rises slower.</summary>
        public const string Line = "fish:line";
        /// <summary>Night lure: night fish bite more often.</summary>
        public const string Lure = "fish:lure";
        /// <summary>Faster reel.</summary>
        public const string Reel = "fish:reel";

        public const float LineStrength = 1.35f, ReelBoost = 1.35f, NightLureWeight = 2.5f;

        public static FishingTuning Tuning(HikeProgress p)
        {
            var t = new FishingTuning();
            if (p != null && p.Has(Line)) t.LineStrength = LineStrength;
            if (p != null && p.Has(Reel)) t.ReelSpeed *= ReelBoost;
            return t;
        }
    }
}
