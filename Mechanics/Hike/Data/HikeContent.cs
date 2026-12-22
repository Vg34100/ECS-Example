using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.PixelPlatformer.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeNpcShape : byte { Beaver, Mole, Hedgehog, Heron, Owl, Badger, Hare, Otter }

    public enum HikeTalkAction : byte { None, OpenShop, StartFishing, StartRace }

    /// <summary>One NPC: marker digit, name, look (programmer art), home region.</summary>
    public sealed class HikeNpc
    {
        public int Id;
        public string Name;
        public string Role;
        public HikeNpcShape Shape;
        public Color Body, Accent;
        public int Width, Height;
    }

    /// <summary>
    /// What an NPC says now: lines (tokens like {Jump} become the key cap for the device in use), what changes when the
    /// talk ends, and what opens after it. <see cref="Toast"/> is the "you got" line.
    /// </summary>
    public sealed class HikeTalk
    {
        public string[] Lines = Array.Empty<string>();
        public Action<HikeProgress> Apply;
        public HikeTalkAction Then;
        public string Toast;
        /// <summary>The NPC has something new for you (draws a marker over their head).</summary>
        public bool HasNews;
    }

    public enum HikeGearItem : byte { Claws, Cape, Goggles, Boots, Charm }

    public sealed class HikeRegion
    {
        public string Name;
        public Rectangle Tiles;
        /// <summary>Surface color (grass, sand, snow), rock color, sky tint.</summary>
        public Color Top, Rock, Back;
    }

    public sealed class HikeWare
    {
        public string Id, Name, Text;
        public int Price;
        public Func<HikeProgress, bool> Owned;
        public Action<HikeProgress> Give;
    }

    /// <summary>
    /// Highpine's content as data: NPCs and their errands, gear, shop wares, regions and campfire names, signs and
    /// the credits. Plain wording (no punchlines).
    /// </summary>
    public static class HikeContent
    {
        public const string Title = "HIGHPINE";
        public const string HeroName = "Moss";

        public static readonly HikeNpc[] Npcs =
        {
            new HikeNpc { Id = 1, Name = "ODO", Role = "Ranger", Shape = HikeNpcShape.Beaver, Body = new Color(150, 98, 60), Accent = new Color(96, 64, 42), Width = 16, Height = 20 },
            new HikeNpc { Id = 2, Name = "MARLA", Role = "Trader", Shape = HikeNpcShape.Mole, Body = new Color(92, 84, 96), Accent = new Color(236, 150, 160), Width = 16, Height = 15 },
            new HikeNpc { Id = 3, Name = "NETTLE", Role = "Cook", Shape = HikeNpcShape.Hedgehog, Body = new Color(176, 140, 104), Accent = new Color(110, 80, 58), Width = 16, Height = 15 },
            new HikeNpc { Id = 4, Name = "FERRIS", Role = "Fisher", Shape = HikeNpcShape.Heron, Body = new Color(176, 196, 214), Accent = new Color(240, 186, 70), Width = 12, Height = 30 },
            new HikeNpc { Id = 5, Name = "JUNIPER", Role = "Tailor", Shape = HikeNpcShape.Owl, Body = new Color(170, 128, 84), Accent = new Color(250, 226, 150), Width = 16, Height = 20 },
            new HikeNpc { Id = 6, Name = "BRAM", Role = "Miner", Shape = HikeNpcShape.Badger, Body = new Color(70, 70, 78), Accent = new Color(236, 236, 230), Width = 18, Height = 18 },
            new HikeNpc { Id = 7, Name = "KIP", Role = "Runner", Shape = HikeNpcShape.Hare, Body = new Color(214, 196, 170), Accent = new Color(244, 170, 170), Width = 12, Height = 26 },
            new HikeNpc { Id = 8, Name = "PEBBLE", Role = "Kid", Shape = HikeNpcShape.Otter, Body = new Color(128, 92, 66), Accent = new Color(220, 196, 160), Width = 12, Height = 14 },
        };

        public static HikeNpc Npc(int id) => Array.Find(Npcs, n => n.Id == id);

        public static MoveAbility AbilityOf(HikeGearItem gear) => gear switch
        {
            HikeGearItem.Claws => MoveAbility.Climb,
            HikeGearItem.Cape => MoveAbility.Glide,
            HikeGearItem.Goggles => MoveAbility.Swim,
            HikeGearItem.Boots => MoveAbility.Pound,
            _ => MoveAbility.Dash,
        };

        public static string GearName(HikeGearItem gear) => gear switch
        {
            HikeGearItem.Claws => "CLIMBING CLAWS",
            HikeGearItem.Cape => "LEAF CAPE",
            HikeGearItem.Goggles => "DIVE GOGGLES",
            HikeGearItem.Boots => "STONE BOOTS",
            _ => "GUST CHARM",
        };

        public static string GearHelp(HikeGearItem gear) => gear switch
        {
            HikeGearItem.Claws => "Push into a wall to climb. Climbing uses stamina.",
            HikeGearItem.Cape => "Hold {Jump} while falling to glide. Updrafts lift you.",
            HikeGearItem.Goggles => "You can swim now. Hold {Jump} to rise.",
            HikeGearItem.Boots => "In the air, hold {Down} and press {Jump} to slam. Breaks cracked floors.",
            _ => "Press {Dash} to dash. Breaks cracked walls.",
        };

        public static readonly HikeGearItem[] GearOrder = { HikeGearItem.Claws, HikeGearItem.Cape, HikeGearItem.Goggles, HikeGearItem.Boots, HikeGearItem.Charm };

        public static string Give(HikeProgress p, HikeGearItem gear)
        {
            p.GiveGear(AbilityOf(gear));
            return "GOT THE " + GearName(gear);
        }

        // ------------------------------------------------------------------ shop

        public static readonly HikeWare[] Wares =
        {
            new HikeWare { Id = "claws", Name = "CLIMBING CLAWS", Text = "Climb walls. Uses stamina.", Price = HikeTuning.ClawsPrice,
                Owned = p => p.HasGear(MoveAbility.Climb), Give = p => p.GiveGear(MoveAbility.Climb) },
            new HikeWare { Id = "seed", Name = "SUNSEED", Text = "One more stamina segment.", Price = HikeTuning.SeedPrice,
                Owned = p => p.Has("bought:seed"), Give = p => { p.Set("bought:seed"); p.Seeds++; } },
            new HikeWare { Id = "compass", Name = "SEED COMPASS", Text = "Marks every sunseed on your map.", Price = HikeTuning.CompassPrice,
                Owned = p => p.Has(HikeFlags.CompassBought), Give = p => p.Set(HikeFlags.CompassBought) },
        };

        /// <summary>Buys a ware: false (and nothing changes) if owned or too expensive.</summary>
        public static bool Buy(HikeProgress p, HikeWare ware)
        {
            if (ware.Owned(p) || p.Coins < ware.Price) return false;
            p.Coins -= ware.Price;
            ware.Give(p);
            return true;
        }

        // ------------------------------------------------------------------ talk

        public static HikeTalk Talk(int npc, HikeProgress p)
        {
            bool met = p.Has(HikeFlags.Met(npc));
            void Meet(HikeProgress q) => q.Set(HikeFlags.Met(npc));
            switch (npc)
            {
                case 1: // ODO, ranger on the beach
                    if (!met) return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Morning, Moss. You're really going up to the summit today?",
                            "The trail starts in the village, then climbs through the forest terrace.",
                            "Rest at the campfires on the way. Resting saves your progress and sets where you wake up.",
                            "Take my old trail map. Press {Map} to open it. It fills in as you explore.",
                        },
                        Apply = Meet,
                        Toast = "GOT THE TRAIL MAP",
                    };
                    if (p.Has(HikeFlags.Summit)) return Lines("You made it to the top. Everyone in the village saw the beacon.");
                    if (!p.HasGear(MoveAbility.Climb)) return Lines("Marla in the village sells climbing claws. Coins wash up all along the beach.",
                        "Critters drop a coin or two when you bonk them with {Bonk}.");
                    if (!p.HasGear(MoveAbility.Glide)) return Lines("Juniper the tailor lives up on the forest terrace. She always needs a hand with something.");
                    if (!p.HasGear(MoveAbility.Dash)) return Lines("The summit trail goes through a tunnel blocked by a cracked wall.",
                        "Old stories say a gust charm is hidden under the forest.");
                    if (p.Segments < 4) return Lines("The last climb up the summit chimney is long. You'll want at least four stamina segments.",
                        "Sunseeds add a segment each. Some are hidden, some are rewards.");
                    return Lines("You have everything you need. The summit is through the high terrace tunnel.");

                case 2: // MARLA, trader
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met ? new[] { "Back again? Have a look." } : new[] { "Hello, I'm Marla. I trade gear for coins.", "Have a look at what I have." },
                        Apply = Meet,
                        Then = HikeTalkAction.OpenShop,
                    };

                case 3: // NETTLE, cook: the lunch delivery
                    if (p.Has(HikeFlags.LunchDelivered)) return Lines("Bram says thank you for the lunch. Come by any time.");
                    if (p.Has(HikeFlags.LunchCarried)) return Lines("Bram is in the cave at the east end of the village. Look for his lantern.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Hi, Moss. Bram went down to the cave this morning and forgot his lunch again.",
                            "Could you take it to him? The cave starts at the east end of the village.",
                        },
                        Apply = q => { Meet(q); q.Set(HikeFlags.LunchCarried); },
                        Toast = "GOT BRAM'S LUNCH",
                    };

                case 4: // FERRIS, fisher: fishing minigame, goggles after three fish
                    if (p.Has(HikeFlags.FishingDone))
                        return new HikeTalk { Lines = new[] { "Fancy another round? I'll pay 5 coins a fish." }, Apply = Meet, Then = HikeTalkAction.StartFishing };
                    if (p.FishCaught >= HikeTuning.FishNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[]
                            {
                                "Three fish. That's dinner sorted.",
                                "Take my old dive goggles. I can't see a thing through them anymore, but you might.",
                                "With those on you can swim. There's a sea cave under the mountain, the entrance is under this beach.",
                            },
                            Apply = q => { Meet(q); q.Set(HikeFlags.FishingDone); q.GiveGear(MoveAbility.Swim); },
                            Toast = "GOT THE DIVE GOGGLES",
                        };
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met
                            ? new[] { $"You've caught {p.FishCaught} of {HikeTuning.FishNeeded}. Ready for another cast?" }
                            : new[] { "Fish are biting off the dock today. Catch three and I'll give you something useful.", "Press {Jump} when the needle is in the green." },
                        Apply = Meet,
                        Then = HikeTalkAction.StartFishing,
                    };

                case 5: // JUNIPER, tailor: the spool fetch
                    if (p.Has(HikeFlags.SpoolDelivered)) return Lines("The cape suits you. Mind the edges when it's windy.");
                    if (p.Has(HikeFlags.SpoolCarried))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "My spool! Thank you, Moss. Give me a moment.", "Here, a leaf cape. Hold {Jump} while falling to glide.", "The canyon past the forest has a strong updraft. Glide into it and it will carry you up." },
                            Apply = q => { q.Set(HikeFlags.SpoolDelivered); q.GiveGear(MoveAbility.Glide); },
                            Toast = "GOT THE LEAF CAPE",
                        };
                    if (p.Has(HikeFlags.SpoolAsked)) return Lines("The spool rolled down into the cave below the forest. It should be on a ledge near the west end.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[] { "Oh, hello. I dropped my good spool of thread and it rolled down a crack into the cave below.", "If you bring it back, I'll sew you a leaf cape. It catches the wind." },
                        Apply = q => { Meet(q); q.Set(HikeFlags.SpoolAsked); },
                    };

                case 6: // BRAM, miner: lunch -> stone boots
                    if (p.Has(HikeFlags.LunchDelivered)) return Lines("Cracked floors give way if you slam them. There's one on the forest terrace.");
                    if (p.Has(HikeFlags.LunchCarried))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "Is that lunch from Nettle? Thank you.", "Take my spare stone boots. In the air, hold {Down} and press {Jump} to slam down.", "Cracked floors break when you slam them." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.LunchDelivered); q.GiveGear(MoveAbility.Pound); },
                            Toast = "GOT THE STONE BOOTS",
                        };
                    return new HikeTalk { Lines = new[] { "I'm digging a new tunnel. Hungry work.", "Nettle usually sends something down around now." }, Apply = Meet, HasNews = !met };

                case 7: // KIP, runner: the race
                    if (!p.HasGear(MoveAbility.Glide)) return new HikeTalk { Lines = new[] { "I race up to the flag on the high terrace every morning.", "You'd need a cape to keep up. The canyon updraft only lifts you if you glide." }, Apply = Meet, HasNews = !met };
                    return new HikeTalk
                    {
                        HasNews = !p.Has(HikeFlags.RaceWon),
                        Lines = p.Has(HikeFlags.RaceWon)
                            ? new[] { $"Best time {p.BestRace:0.0} s. Again?" }
                            : new[] { $"Race me to the flag on the high terrace. You have {HikeTuning.RaceLimit:0} seconds.", "Glide into the canyon updraft to get up there. Ready?" },
                        Apply = Meet,
                        Then = HikeTalkAction.StartRace,
                    };

                case 8: // PEBBLE, kid: the kite
                    if (p.Has(HikeFlags.KiteDelivered)) return Lines("I fly it from the dock now. It goes really high.");
                    if (p.Has(HikeFlags.KiteCarried))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "My kite! You got it down!", "Here, I found this sunseed on the beach. You can have it." },
                            Apply = q => { q.Set(HikeFlags.KiteDelivered); q.Seeds++; },
                            Toast = "GOT A SUNSEED",
                        };
                    return new HikeTalk
                    {
                        HasNews = !p.Has(HikeFlags.KiteAsked),
                        Lines = new[] { "My kite got stuck on the cliff up there. It's on the third ledge.", "Could you get it down? You'd need a lot of stamina to climb that high." },
                        Apply = q => { Meet(q); q.Set(HikeFlags.KiteAsked); },
                    };
            }
            return Lines("...");
        }

        private static HikeTalk Lines(params string[] lines) => new HikeTalk { Lines = lines };

        public static string Sign(HikeMarkerSpot spot) => "HIGHPINE VILLAGE. The summit trail climbs through the forest terrace.";

        // ------------------------------------------------------------------ regions

        public static readonly HikeRegion[] Regions =
        {
            // Order matters: the first rectangle containing a tile wins.
            new HikeRegion { Name = "SUMMIT", Tiles = new Rectangle(64, 0, 36, 9), Top = new Color(240, 246, 255), Rock = new Color(132, 138, 158), Back = new Color(150, 180, 220) },
            new HikeRegion { Name = "HIGH TERRACE", Tiles = new Rectangle(56, 9, 44, 10), Top = new Color(222, 232, 240), Rock = new Color(120, 122, 140), Back = new Color(140, 176, 214) },
            new HikeRegion { Name = "ROOT HOLLOW", Tiles = new Rectangle(48, 35, 9, 4), Top = new Color(120, 98, 70), Rock = new Color(92, 72, 58), Back = new Color(40, 34, 30) },
            new HikeRegion { Name = "UPDRAFT CANYON", Tiles = new Rectangle(57, 19, 3, 22), Top = new Color(126, 170, 96), Rock = new Color(112, 100, 92), Back = new Color(120, 170, 210) },
            new HikeRegion { Name = "SEA CAVE", Tiles = new Rectangle(40, 47, 50, 7), Top = new Color(90, 120, 130), Rock = new Color(60, 74, 90), Back = new Color(24, 36, 52) },
            new HikeRegion { Name = "LOWER CAVE", Tiles = new Rectangle(34, 41, 53, 6), Top = new Color(120, 110, 96), Rock = new Color(84, 78, 74), Back = new Color(34, 30, 34) },
            new HikeRegion { Name = "FOREST TERRACE", Tiles = new Rectangle(34, 19, 23, 22), Top = new Color(92, 160, 80), Rock = new Color(112, 96, 80), Back = new Color(130, 186, 214) },
            new HikeRegion { Name = "EAST BEACH", Tiles = new Rectangle(83, 19, 17, 37), Top = new Color(232, 214, 160), Rock = new Color(124, 112, 104), Back = new Color(140, 190, 220) },
            new HikeRegion { Name = "VILLAGE", Tiles = new Rectangle(18, 20, 16, 36), Top = new Color(112, 176, 90), Rock = new Color(128, 106, 84), Back = new Color(150, 200, 226) },
            new HikeRegion { Name = "BEACH", Tiles = new Rectangle(0, 20, 18, 36), Top = new Color(236, 218, 164), Rock = new Color(150, 128, 100), Back = new Color(156, 206, 230) },
            new HikeRegion { Name = "HIGHPINE", Tiles = new Rectangle(0, 0, 100, 56), Top = new Color(112, 176, 90), Rock = new Color(124, 108, 92), Back = new Color(150, 198, 226) },
        };

        public static HikeRegion RegionAt(int tx, int ty)
        {
            foreach (var r in Regions) if (r.Tiles.Contains(tx, ty)) return r;
            return Regions[Regions.Length - 1];
        }

        public static string CampfireName(HikeMarkerSpot spot) => RegionAt(spot.Tile.X, spot.Tile.Y).Name switch
        {
            "BEACH" => "BEACH CAMP",
            "VILLAGE" => "VILLAGE CAMP",
            "FOREST TERRACE" => "FOREST CAMP",
            "LOWER CAVE" => "CAVE CAMP",
            "HIGH TERRACE" => "HIGH CAMP",
            var n => n + " CAMP",
        };

        public static readonly string[] Ending =
        {
            "Moss reached the summit of Highpine.",
            "The whole island is down there: the beach, the village, the forest, the dock.",
            "Odo said the view was worth the climb. He was right.",
        };

        public static readonly string[] Credits =
        {
            "HIGHPINE",
            "",
            "A round 1 prototype",
            "Built on the ECS-Base shared mechanics",
            "",
            "Moss, a marmot with a red scarf",
            "Odo, Marla, Nettle, Ferris",
            "Juniper, Bram, Kip and Pebble",
            "",
            "Programmer art and procedural sound",
            "",
            "Thanks for playing",
        };
    }
}
