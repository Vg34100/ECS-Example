using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeNpcShape : byte { Beaver, Mole, Hedgehog, Heron, Owl, Badger, Hare, Otter, Swallow, Goat, Bear, Stoat, Raccoon, Gull, Crow, Bat }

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
        /// <summary>Only out at night (round 4). Nothing a night-only NPC gives is needed to finish.</summary>
        public bool NightOnly;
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
        /// <summary>Which shop <see cref="HikeTalkAction.OpenShop"/> opens (round 4).</summary>
        public HikeShopKind Shop;
    }

    public enum HikeGearItem : byte { Claws, Cape, Goggles, Boots, Charm }

    public sealed class HikeRegion
    {
        public string Name;
        public Rectangle Tiles;
        /// <summary>Surface color (grass, sand, snow), rock color, sky tint.</summary>
        public Color Top, Rock, Back;
        /// <summary>Tree kind on open flat ground (-1 none, 0 round, 1 palm-ish, 2 pine) and its leaf color.</summary>
        public int Trees = 0;
        /// <summary>Underground (cave music, no sky).</summary>
        public bool Cave;
        /// <summary>Glowworms hang from the ceilings (the grotto).</summary>
        public bool Glowworms;
        public Color Leaves = new Color(96, 160, 80);
    }

    public sealed class HikeWare
    {
        public string Id, Name, Text;
        public int Price;
        public Func<HikeProgress, bool> Owned;
        public Action<HikeProgress> Give;
        /// <summary>Round 4: can be bought again (snacks); <see cref="Owned"/> then means "can't carry more".</summary>
        public bool Repeat;
        /// <summary>Round 4: worn/used item that the shop can switch on and off once owned (hats).</summary>
        public Func<HikeProgress, bool> Worn;
        public Action<HikeProgress> Wear;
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
            new HikeNpc { Id = 9, Name = "WREN", Role = "Mail carrier", Shape = HikeNpcShape.Swallow, Body = new Color(54, 70, 118), Accent = new Color(226, 112, 76), Width = 12, Height = 16 },
            new HikeNpc { Id = 10, Name = "TANSY", Role = "Bell keeper", Shape = HikeNpcShape.Goat, Body = new Color(232, 226, 210), Accent = new Color(150, 120, 90), Width = 16, Height = 22 },
            new HikeNpc { Id = 11, Name = "HOLLIS", Role = "Beekeeper", Shape = HikeNpcShape.Bear, Body = new Color(146, 100, 64), Accent = new Color(240, 220, 150), Width = 20, Height = 24 },
            // Round 3.
            new HikeNpc { Id = 12, Name = "SORREL", Role = "Trail builder", Shape = HikeNpcShape.Stoat, Body = new Color(184, 120, 70), Accent = new Color(246, 236, 214), Width = 12, Height = 18 },
            new HikeNpc { Id = 13, Name = "ASTER", Role = "Painter", Shape = HikeNpcShape.Raccoon, Body = new Color(126, 124, 130), Accent = new Color(60, 56, 64), Width = 16, Height = 18 },
            new HikeNpc { Id = 14, Name = "LUMEN", Role = "Lighthouse keeper", Shape = HikeNpcShape.Gull, Body = new Color(236, 238, 242), Accent = new Color(120, 130, 146), Width = 14, Height = 20 },
            new HikeNpc { Id = 15, Name = "ROOK", Role = "Fossil hunter", Shape = HikeNpcShape.Crow, Body = new Color(52, 54, 70), Accent = new Color(200, 170, 90), Width = 14, Height = 20 },
            new HikeNpc { Id = 16, Name = "GLIM", Role = "Lantern keeper", Shape = HikeNpcShape.Bat, Body = new Color(96, 78, 100), Accent = new Color(170, 240, 200), Width = 14, Height = 16 },
            // Round 4: a night visitor and two shopkeepers.
            new HikeNpc { Id = 17, Name = "VESPER", Role = "Stargazer", Shape = HikeNpcShape.Owl, Body = new Color(70, 70, 110), Accent = new Color(220, 220, 255), Width = 16, Height = 20, NightOnly = true },
            new HikeNpc { Id = 18, Name = "QUILL", Role = "Mapmaker", Shape = HikeNpcShape.Hedgehog, Body = new Color(150, 120, 150), Accent = new Color(90, 70, 96), Width = 16, Height = 15 },
            new HikeNpc { Id = 19, Name = "BRIM", Role = "Hatter", Shape = HikeNpcShape.Hare, Body = new Color(236, 226, 214), Accent = new Color(200, 120, 160), Width = 12, Height = 26 },
        };

        /// <summary>
        /// Sunseeds on the island: the ones on the map plus the rewards (shop, Pebble, Tansy, Hollis, Kip's race, and
        /// round 3: Sorrel, Aster, Lumen, Glim).
        /// </summary>
        public static int SeedTotal(HikeTerrain terrain)
        {
            int n = RewardSeeds;
            foreach (var m in terrain.Markers) if (m.Kind == HikeMarker.Seed) n++;
            return n;
        }

        /// <summary>Round 4: sunseeds given as rewards (Kip's race, Pebble's kite, Hollis's bees, Lumen's lenses).</summary>
        public const int RewardSeeds = 4;

        /// <summary>Lost bees for Hollis (the 'y' markers on the map).</summary>
        public const int BeesNeeded = 3;

        public static int BeesFound(HikeProgress p)
        {
            int n = 0;
            foreach (var id in p.Collected) if (id.StartsWith("y:")) n++;
            return n;
        }

        public static HikeNpc Npc(int id) => Array.Find(Npcs, n => n.Id == id);

        // ------------------------------------------------------------------ round 3 collections

        /// <summary>How many markers of a kind the island has (cairns, lookouts, fossils, lenses, lanterns).</summary>
        public static int CountOnMap(HikeTerrain terrain, HikeMarker kind)
        {
            int n = 0;
            foreach (var m in terrain.Markers) if (m.Kind == kind) n++;
            return n;
        }

        /// <summary>Collected markers of one char ("j:" cairns topped, "w:" lookouts sat at, "f:" fossils...).</summary>
        public static int Found(HikeProgress p, char marker)
        {
            int n = 0;
            string prefix = marker + ":";
            foreach (var id in p.Collected) if (id.StartsWith(prefix)) n++;
            return n;
        }

        /// <summary>Errand sizes (the map has at least this many of each; the tests check it).</summary>
        public const int CairnsNeeded = 6, LookoutsNeeded = 5, FossilsNeeded = 3, LensesNeeded = 3, LanternsNeeded = 4;
        public const int CacheCoins = 8, CairnCoins = 3, FossilCoins = 40;
        /// <summary>Round 4 rewards that used to be sunseeds.</summary>
        public const int BellCoins = 25, CairnsDoneCoins = 30, LookoutsDoneCoins = 25, LanternsDoneCoins = 30, MoonpetalCoins = 40;
        public const int MoonpetalsNeeded = 3;

        /// <summary>Summit trail stages, bottom to top: what comes after each checkpoint stone (the chimney is stage 1).</summary>
        public static readonly string[] SummitStages = { "CLIMB", "GLIDE", "DASH", "SWIM", "SLAM", "GUST" };

        /// <summary>The toast of a summit trail checkpoint: stones are numbered bottom to top.</summary>
        public static string CheckpointText(HikeTerrain terrain, HikeMarkerSpot spot)
        {
            int below = 0, total = 0;
            foreach (var m in terrain.Markers)
            {
                if (m.Kind != HikeMarker.Checkpoint) continue;
                total++;
                if (m.Tile.Y > spot.Tile.Y || (m.Tile.Y == spot.Tile.Y && m.Tile.X < spot.Tile.X)) below++;
            }
            int next = Math.Min(SummitStages.Length - 1, below + 1);
            return $"SUMMIT TRAIL {next + 1} OF {SummitStages.Length}: {SummitStages[next]}";
        }

        /// <summary>The name of a landmark marker, from where it stands.</summary>
        public static string LandmarkName(HikeMarkerSpot spot) => RegionAt(spot.Tile.X, spot.Tile.Y).Name switch
        {
            "ROOT CATHEDRAL" => "THE TAPROOT",
            "FOSSIL HALL" => "THE GREAT FOSSIL",
            "STRAIT" => "THE WRECK",
            "TIDE CAVES" => "THE DROWNED ARCH",
            "WINDY HEATH" => "THE STANDING STONES",
            "LIGHTHOUSE" => "THE LIGHTHOUSE",
            "SUNKEN GROTTO" => "THE OLD ANCHOR",
            "WIND CAVES" => "THE WIND CHIMES",
            "OLD TUNNEL" => "THE OLD CART",
            "BARROW CAVES" => "THE BARROW",
            var n => n,
        };

        public static HikeGear AbilityOf(HikeGearItem gear) => gear switch
        {
            HikeGearItem.Claws => HikeGear.Climb,
            HikeGearItem.Cape => HikeGear.Glide,
            HikeGearItem.Goggles => HikeGear.Swim,
            HikeGearItem.Boots => HikeGear.Pound,
            _ => HikeGear.Dash,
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

        /// <summary>Buys a ware (see <see cref="HikeShops"/>).</summary>
        public static bool Buy(HikeProgress p, HikeWare ware) => HikeShops.Buy(p, ware);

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
                    if (!p.HasGear(HikeGear.Climb)) return Lines("Nettle in the village is always looking for someone to run lunch down to the mine.",
                        "Bram the miner has climbing claws he never uses. Help him out and he might lend them.");
                    if (!p.HasGear(HikeGear.Pound)) return Lines("Wren at the mail hut has a letter for Tansy, up on the old watch.",
                        "Tansy used to climb in heavy stone boots. Ask her about them.");
                    if (!p.HasGear(HikeGear.Glide)) return Lines("Juniper the tailor lives on the forest shelf, up the rock face past the village.",
                        "She always needs a hand with something.");
                    if (!p.HasGear(HikeGear.Swim)) return Lines("There's an old tunnel under the mine that runs all the way to the east beach.",
                        "Ferris fishes off the dock over there. He has spare goggles, I think.");
                    if (!p.HasGear(HikeGear.Dash)) return Lines("A gust charm fell into the lake on the high terrace years ago.",
                        "The lake drains into a deep spring. With goggles you could follow it down.");
                    if (p.Segments < HikeTuning.SummitSegments) return Lines($"The summit trail tests everything you've learned. You'll want {HikeTuning.SummitSegments} stamina segments.",
                        "Sunseeds add a segment each. Kip, Pebble, Hollis and Lumen all have one for a favor, and one lies in the sunken grotto.");
                    return Lines("You have everything you need. The summit trail starts in the ice cave behind the high terrace.",
                        "Climb, glide, dash, slam, swim and ride the wind. There's a campfire after each part.");

                case 2: // MARLA, trader
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met ? new[] { "Back again? Snacks are fresh." } : new[] { "Hello, I'm Marla. I sell trail food.", "A handful of trail mix refills your stamina, even halfway up a wall." },
                        Apply = Meet,
                        Then = HikeTalkAction.OpenShop,
                        Shop = HikeShopKind.TrailGoods,
                    };

                case 3: // NETTLE, cook: the lunch delivery
                    if (p.Has(HikeFlags.LunchDelivered)) return Lines("Bram says thank you for the lunch. Come by any time.");
                    if (p.Has(HikeFlags.LunchCarried)) return Lines("Bram is down the mine. The ladder is at the east end of the village.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Hi, Moss. Bram went down to the cave this morning and forgot his lunch again.",
                            "Could you take it to him? The mine ladder is at the east end of the village.",
                            "He has a pair of climbing claws gathering dust. I bet he'd lend them to whoever brings lunch.",
                        },
                        Apply = q => { Meet(q); q.Set(HikeFlags.LunchCarried); },
                        Toast = "GOT BRAM'S LUNCH",
                    };

                case 4: // FERRIS, fisher: fishing minigame, goggles after three fish
                    if (p.Has(HikeFlags.FishingDone))
                        return new HikeTalk { Lines = new[] { "Fish anywhere you see a fishing spot. I'll buy whatever you catch, big ones pay more.", "Need tackle?" }, Apply = Meet, Then = HikeTalkAction.OpenShop, Shop = HikeShopKind.FishingGear };
                    if (p.FishCaught >= HikeTuning.FishNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[]
                            {
                                "Three fish. That's dinner sorted.",
                                "Take my old dive goggles. I can't see a thing through them anymore, but you might.",
                                "With those on you can swim. There's a sea cave off the west shore, and the lake up on the high terrace goes deep.",
                            },
                            Apply = q => { Meet(q); q.Set(HikeFlags.FishingDone); q.GiveGear(HikeGear.Swim); },
                            Toast = "GOT THE DIVE GOGGLES",
                        };
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met
                            ? new[] { $"You've caught {p.FishCaught} of {HikeTuning.FishNeeded}. Ready for another cast?" }
                            : new[]
                            {
                                "Fish are biting off the dock today. Catch three and I'll give you something useful.",
                                "Here, borrow a rod. Aim with {Up} and {Down}, hold {Jump} and let go to cast.",
                                "When the float goes right under, press {Jump}. Hold it to reel, and ease off when the fish pulls.",
                                "There are good spots all over the island. Look for the little posts by the water.",
                            },
                        Apply = Meet,
                        Toast = met ? null : "GOT A FISHING ROD",
                        Then = HikeTalkAction.StartFishing,
                    };

                case 5: // JUNIPER, tailor: the spool fetch
                    if (p.Has(HikeFlags.SpoolDelivered)) return Lines("The cape suits you. Mind the edges when it's windy.");
                    if (p.Has(HikeFlags.SpoolCarried))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "My spool! Thank you, Moss. Give me a moment.", "Here, a leaf cape. Hold {Jump} while falling to glide.", "The canyon past the forest has a strong updraft. Glide into it and it will carry you up." },
                            Apply = q => { q.Set(HikeFlags.SpoolDelivered); q.GiveGear(HikeGear.Glide); },
                            Toast = "GOT THE LEAF CAPE",
                        };
                    if (p.Has(HikeFlags.SpoolAsked)) return Lines("The spool fell down the hole at the west end of the shelf. There's a hollow under the forest.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[] { "Oh, hello. I dropped my good spool of thread and it rolled down the hole into the hollow below.", "If you bring it back, I'll sew you a leaf cape. It catches the wind." },
                        Apply = q => { Meet(q); q.Set(HikeFlags.SpoolAsked); },
                    };

                case 6: // BRAM, miner: lunch -> climbing claws
                    if (p.Has(HikeFlags.LunchDelivered)) return Lines("The rock face past the village is a good first climb. Rest on the ledges.",
                        "Cracked floors like the one at the end of this mine give way to something heavy. Tansy on the old watch would know.");
                    if (p.Has(HikeFlags.LunchCarried))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "Is that lunch from Nettle? Thank you.", "Here, take my climbing claws. I dig, I don't climb.", "Push into a wall to climb. It uses stamina, so rest on ledges." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.LunchDelivered); q.GiveGear(HikeGear.Climb); },
                            Toast = "GOT THE CLIMBING CLAWS",
                        };
                    return new HikeTalk { Lines = new[] { "I'm digging a new tunnel. Hungry work.", "Nettle usually sends something down around now." }, Apply = Meet, HasNews = !met };

                case 7: // KIP, runner: the race
                    if (!p.HasGear(HikeGear.Glide)) return new HikeTalk { Lines = new[] { "I race up to the flag on the high terrace every morning.", "You'd need a cape to keep up. The updraft only lifts you if you glide." }, Apply = Meet, HasNews = !met };
                    return new HikeTalk
                    {
                        HasNews = !p.Has(HikeFlags.RaceWon),
                        Lines = p.Has(HikeFlags.RaceWon)
                            ? new[] { $"Best time {p.BestRace:0.0} s. Again?" }
                            : new[] { $"Race me to the flag on the high terrace. You have {HikeTuning.RaceLimit:0} seconds.", "Glide into the updraft right here to get up there. Ready?" },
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
                        Lines = new[] { "My kite blew all the way up to the summit wall, above the snow col.", "It's stuck on a little ledge. Maybe you could glide to it from Gale Ridge?" },
                        Apply = q => { Meet(q); q.Set(HikeFlags.KiteAsked); },
                    };

                case 9: // WREN, mail carrier: a letter for Tansy
                    if (p.Has(HikeFlags.LetterThanked)) return Lines("Tansy writes back now. I've never had so much mail to carry uphill.");
                    if (p.Has(HikeFlags.LetterDelivered))
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "You got the letter all the way up to the old watch? Thank you.", "Here, take this for the climb." },
                            Apply = q => { q.Set(HikeFlags.LetterThanked); q.Coins += HikeTuning.LetterCoins; },
                            Toast = $"GOT {HikeTuning.LetterCoins} COINS",
                        };
                    if (p.Has(HikeFlags.LetterCarried)) return Lines("Tansy lives at the top of the old watch, the west peak. You can see it from here.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Hi, Moss. I've got a letter for Tansy, the bell keeper up on the old watch.",
                            "My wings aren't what they were. Could you carry it up? It's a long climb.",
                        },
                        Apply = q => { Meet(q); q.Set(HikeFlags.LetterCarried); },
                        Toast = "GOT A LETTER FOR TANSY",
                    };

                case 10: // TANSY, bell keeper: reads the letter, asks for her bell, gives a sunseed
                {
                    var talk = new HikeTalk { Apply = Meet };
                    var lines = new List<string>();
                    Action<HikeProgress> extra = null;
                    if (p.Has(HikeFlags.LetterCarried) && !p.Has(HikeFlags.LetterDelivered))
                    {
                        lines.Add("A letter from Wren? That's kind. Tell her I'm well.");
                        lines.Add("You climbed all this way for an old goat. Take my stone boots, I'm done with them.");
                        lines.Add("In the air, hold {Down} and press {Jump} to slam down. Cracked floors break under them.");
                        extra += q => { q.Set(HikeFlags.LetterDelivered); q.GiveGear(HikeGear.Pound); };
                        talk.Toast = "GOT THE STONE BOOTS";
                        talk.HasNews = true;
                    }
                    if (p.Has(HikeFlags.BellDelivered)) lines.Add("Listen. You can hear the bell from the whole island when the wind is right.");
                    else if (p.Has(HikeFlags.BellCarried))
                    {
                        lines.Add("My bell! Let me hang it back up.");
                        lines.Add($"Here, {BellCoins} coins. I kept them for whoever brought the bell home.");
                        extra += q => { q.Set(HikeFlags.BellDelivered); q.Coins += BellCoins; };
                        talk.Toast ??= $"GOT {BellCoins} COINS";
                        talk.HasNews = true;
                    }
                    else if (p.Has(HikeFlags.BellAsked)) lines.Add("The bell landed on the snow col, east of the summit. Look between the summit and Gale Ridge.");
                    else
                    {
                        if (!met) lines.Add("Hello up there. Not many make the climb to the old watch.");
                        lines.Add("The big storm took my bell right off its post. It came down somewhere on the snow col.");
                        lines.Add("If you find it, bring it back here.");
                        extra += q => q.Set(HikeFlags.BellAsked);
                        talk.HasNews = true;
                    }
                    talk.Lines = lines.ToArray();
                    talk.Apply = q => { Meet(q); extra?.Invoke(q); };
                    return talk;
                }

                case 11: // HOLLIS, beekeeper: three lost bees
                {
                    int found = BeesFound(p);
                    if (p.Has(HikeFlags.BeesDelivered)) return Lines("The hives are calm again. Help yourself to the orchard any time.");
                    if (found >= BeesNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "You found all three? They followed you right home.", "Here, a sunseed from the orchard. The bees like them too." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.BeesDelivered); q.Seeds++; },
                            Toast = "GOT A SUNSEED",
                        };
                    if (p.Has(HikeFlags.BeesAsked)) return Lines($"You've found {found} of {BeesNeeded}. One was heading for the meadow, one for the cliffs, one into the hollow.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Oh, a visitor. Sorry, I'm a bit busy. Three of my bees wandered off.",
                            $"If you see one, walk up to it and it'll follow you home. There are {BeesNeeded} of them.",
                        },
                        Apply = q => { Meet(q); q.Set(HikeFlags.BeesAsked); },
                    };
                }

                case 12: // SORREL, trail builder: top the cairns at the ends of the hard routes
                {
                    int found = Found(p, 'j');
                    if (p.Has(HikeFlags.CairnsDone)) return Lines($"You've topped {found} cairns now. I'll have to build harder ones.");
                    if (found >= CairnsNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { $"{found} cairns? You really went everywhere.", $"Here, {CairnsDoneCoins} coins from the trail fund." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.CairnsDone); q.Coins += CairnsDoneCoins; },
                            Toast = $"GOT {CairnsDoneCoins} COINS",
                        };
                    if (met) return Lines($"You've topped {found} of {CairnsNeeded}. Cairns are at the ends of the hardest routes: brambles, steep faces, steam.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Hello. I'm Sorrel. I build the trails on this island.",
                            "At the end of every hard route I leave a cairn. Touch the top stone when you get there.",
                            $"Top {CairnsNeeded} of them and come tell me. There's one in the roots right under this mine.",
                        },
                        Apply = Meet,
                    };
                }

                case 13: // ASTER, painter: sit at the lookouts
                {
                    int found = Found(p, 'w');
                    if (p.Has(HikeFlags.LookoutsDone)) return Lines("I'm painting the far isle next. The lighthouse in the morning light.");
                    if (found >= LookoutsNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { $"You sat at {found} lookouts? Then you've seen what I see.", "Take this painting of the island. And these coins, I sold a few." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.LookoutsDone); q.Coins += LookoutsDoneCoins; },
                            Toast = $"GOT ASTER'S PAINTING AND {LookoutsDoneCoins} COINS",
                        };
                    if (met) return Lines($"You've sat at {found} of {LookoutsNeeded} lookouts. Press {{Talk}} at a bench to sit and take in the view.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Oh, hello. I'm Aster. I paint the island from its best spots.",
                            "There are benches at the lookouts. Sit at one with {Talk} and just look for a while.",
                            $"Sit at {LookoutsNeeded} of them and tell me what you saw. This bench counts.",
                        },
                        Apply = Meet,
                    };
                }

                case 14: // LUMEN, lighthouse keeper: three lamp lenses
                {
                    int found = Found(p, 'p');
                    if (p.Has(HikeFlags.LensesDone)) return Lines("The lamp is lit. The beam sweeps the strait every night now.");
                    if (found >= LensesNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "All three lenses. Let me fit them.", "There. The lamp is lit again. Take this sunseed, I've kept it by the lamp for years." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.LensesDone); q.Seeds++; },
                            Toast = "THE LIGHTHOUSE IS LIT. GOT A SUNSEED",
                        };
                    if (met) return Lines($"You've found {found} of {LensesNeeded} lenses. One went down with the wreck, one is in a gull nest, one in the tide caves.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "A visitor, up here? I'm Lumen. I keep the light.",
                            "The storm broke the lamp and scattered its three lenses.",
                            "One sank with the wreck in the strait, one a gull took to its nest on the cliffs, one washed into the tide caves.",
                        },
                        Apply = Meet,
                    };
                }

                case 15: // ROOK, fossil hunter: three fossil pieces
                {
                    int found = Found(p, 'f');
                    if (p.Has(HikeFlags.FossilsDone)) return Lines("The skull fits. It's a fish, I think. A very big one.");
                    if (found >= FossilsNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "All three pieces. Look, they fit together.", $"Here's {FossilCoins} coins for your trouble." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.FossilsDone); q.Coins += FossilCoins; },
                            Toast = $"GOT {FossilCoins} COINS",
                        };
                    if (met) return Lines($"You've found {found} of {FossilsNeeded} pieces. One is in this hall, one in the still water, one in the sea cave.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Careful, that's a very old bone. I'm Rook.",
                            "This fossil is missing three pieces. They broke off and ended up all over the deep.",
                            "If you find them, bring them here.",
                        },
                        Apply = Meet,
                    };
                }

                case 16: // GLIM, lantern keeper: light the deep lanterns
                {
                    int found = Found(p, 'l');
                    if (p.Has(HikeFlags.LanternsDone)) return Lines("The deep is lit. The glowworms like it too.");
                    if (found >= LanternsNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "All four lanterns are lit. I can see the whole deep from here.", $"Take these {LanternsDoneCoins} coins. People drop them in the dark." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.LanternsDone); q.Coins += LanternsDoneCoins; },
                            Toast = $"GOT {LanternsDoneCoins} COINS",
                        };
                    if (met) return Lines($"You've lit {found} of {LanternsNeeded}. Walk up to a lantern to light it.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Oh! A visitor. I'm Glim. I look after the lanterns down here.",
                            $"The damp put out {LanternsNeeded} of them: two in the root cathedral, one here, one by the still water.",
                            "Walk up to one and it lights again.",
                        },
                        Apply = Meet,
                    };
                }

                case 17: // VESPER, stargazer (night only): moonpetals
                {
                    int found = Found(p, 'Z');
                    if (p.Has(HikeFlags.MoonpetalsDone)) return Lines("Clear skies tonight. The moonpetals open again every night.");
                    if (found >= MoonpetalsNeeded)
                        return new HikeTalk
                        {
                            HasNews = true,
                            Lines = new[] { "Moonpetals! They only open after dark, you know.", $"Here's {MoonpetalCoins} coins, and my star chart: it shows where the night things are." },
                            Apply = q => { Meet(q); q.Set(HikeFlags.MoonpetalsDone); q.Coins += MoonpetalCoins; },
                            Toast = $"GOT VESPER'S STAR CHART AND {MoonpetalCoins} COINS",
                        };
                    if (met) return Lines($"You've found {found} of {MoonpetalsNeeded} moonpetals. They glow, you can't miss them at night.");
                    return new HikeTalk
                    {
                        HasNews = true,
                        Lines = new[]
                        {
                            "Shh. Look up. I'm Vesper. I only come out when the stars do.",
                            $"Moonpetals open at night all over the island. They glow blue. Bring me {MoonpetalsNeeded}?",
                            "Wisps drift about after dark too. They're harmless. Rest at a campfire to wait for night.",
                        },
                        Apply = Meet,
                    };
                }

                case 18: // QUILL, mapmaker on the high terrace: maps shop
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met ? new[] { "Need a better map?" } : new[] { "Oh, a hiker. I'm Quill. I draw maps of the island.", "My maps mark things yours doesn't. Have a look." },
                        Apply = Meet, Then = HikeTalkAction.OpenShop, Shop = HikeShopKind.Maps,
                    };

                case 19: // BRIM, hatter in the driftwood cove: hats
                    return new HikeTalk
                    {
                        HasNews = !met,
                        Lines = met ? new[] { "Something for your head?" } : new[] { "A customer! I'm Brim. I make hats out of whatever washes up.", "Try one on." },
                        Apply = Meet, Then = HikeTalkAction.OpenShop, Shop = HikeShopKind.Hats,
                    };
            }
            return Lines("...");
        }

        private static HikeTalk Lines(params string[] lines) => new HikeTalk { Lines = lines };

        public static string Sign(HikeMarkerSpot spot) => "HIGHPINE VILLAGE. The summit trail climbs the rock face to the forest shelf.";

        // ------------------------------------------------------------------ regions

        /// <summary>Looks per region name (the rectangles come from <see cref="HikeWorldMap.Regions"/>).</summary>
        private static HikeRegion Look(string name) => name switch
        {
            "SHORE" => new HikeRegion { Top = new Color(236, 218, 164), Rock = new Color(150, 128, 100), Back = new Color(156, 206, 230), Trees = 1 },
            "SEA CAVE" => new HikeRegion { Top = new Color(90, 120, 130), Rock = new Color(60, 74, 90), Back = new Color(24, 36, 52), Trees = -1, Cave = true },
            "VILLAGE" => new HikeRegion { Top = new Color(112, 176, 90), Rock = new Color(128, 106, 84), Back = new Color(150, 200, 226) },
            "LOWER CAVES" => new HikeRegion { Top = new Color(120, 110, 96), Rock = new Color(84, 78, 74), Back = new Color(34, 30, 34), Trees = -1, Cave = true },
            "UPDRAFT CANYON" => new HikeRegion { Top = new Color(126, 170, 96), Rock = new Color(112, 100, 92), Back = new Color(120, 170, 210) },
            "FOREST" => new HikeRegion { Top = new Color(92, 160, 80), Rock = new Color(112, 96, 80), Back = new Color(130, 186, 214), Trees = 3, Leaves = new Color(70, 140, 70) },
            "ROOT HOLLOW" => new HikeRegion { Top = new Color(120, 98, 70), Rock = new Color(92, 72, 58), Back = new Color(40, 34, 30), Trees = -1, Cave = true },
            "OLD WATCH" => new HikeRegion { Top = new Color(150, 176, 110), Rock = new Color(126, 116, 104), Back = new Color(140, 180, 214), Trees = 2, Leaves = new Color(76, 130, 84) },
            "HIGH TERRACE" or "LAKE" => new HikeRegion { Top = new Color(222, 232, 240), Rock = new Color(120, 122, 140), Back = new Color(140, 176, 214), Trees = 2, Leaves = new Color(70, 124, 92) },
            "DEEP SPRING" => new HikeRegion { Top = new Color(96, 138, 136), Rock = new Color(62, 84, 96), Back = new Color(24, 40, 56), Trees = -1, Cave = true },
            "OLD TUNNEL" => new HikeRegion { Top = new Color(120, 110, 96), Rock = new Color(78, 72, 70), Back = new Color(30, 28, 32), Trees = -1, Cave = true },
            "ICE CAVE" => new HikeRegion { Top = new Color(206, 224, 240), Rock = new Color(110, 124, 150), Back = new Color(40, 50, 70), Trees = -1, Cave = true },
            "SUMMIT" => new HikeRegion { Top = new Color(240, 246, 255), Rock = new Color(132, 138, 158), Back = new Color(150, 180, 220), Trees = -1 },
            "SNOW COL" => new HikeRegion { Top = new Color(236, 242, 250), Rock = new Color(128, 134, 152), Back = new Color(150, 180, 220), Trees = -1 },
            "GALE RIDGE" => new HikeRegion { Top = new Color(204, 216, 176), Rock = new Color(130, 124, 120), Back = new Color(145, 182, 220), Trees = 2, Leaves = new Color(80, 128, 90) },
            "MEADOW" => new HikeRegion { Top = new Color(150, 196, 96), Rock = new Color(128, 110, 90), Back = new Color(150, 196, 226) },
            "ORCHARD" => new HikeRegion { Top = new Color(128, 180, 84), Rock = new Color(130, 108, 86), Back = new Color(150, 198, 226), Leaves = new Color(110, 170, 80) },
            "EAST BEACH" => new HikeRegion { Top = new Color(232, 214, 160), Rock = new Color(124, 112, 104), Back = new Color(140, 190, 220), Trees = 1 },
            "HIVE HOLLOW" => new HikeRegion { Top = new Color(196, 160, 84), Rock = new Color(112, 92, 64), Back = new Color(66, 52, 34), Trees = -1, Cave = true },
            // Round 3: the deep, the far isle, new pockets.
            "ROOT CATHEDRAL" => new HikeRegion { Top = new Color(132, 100, 70), Rock = new Color(92, 70, 56), Back = new Color(40, 30, 26), Trees = -1, Cave = true },
            "GLOWWORM GROTTO" => new HikeRegion { Top = new Color(90, 132, 120), Rock = new Color(58, 70, 74), Back = new Color(20, 30, 36), Trees = -1, Cave = true, Glowworms = true },
            "STILL WATER" => new HikeRegion { Top = new Color(96, 118, 140), Rock = new Color(58, 66, 86), Back = new Color(22, 28, 44), Trees = -1, Cave = true, Glowworms = true },
            "FOSSIL HALL" => new HikeRegion { Top = new Color(196, 180, 150), Rock = new Color(120, 104, 88), Back = new Color(46, 38, 34), Trees = -1, Cave = true },
            "WARM VENTS" => new HikeRegion { Top = new Color(170, 120, 90), Rock = new Color(110, 76, 62), Back = new Color(52, 30, 30), Trees = -1, Cave = true },
            "TIDE CAVES" => new HikeRegion { Top = new Color(96, 150, 150), Rock = new Color(60, 84, 96), Back = new Color(20, 40, 52), Trees = -1, Cave = true },
            "SUNKEN GROTTO" => new HikeRegion { Top = new Color(90, 130, 150), Rock = new Color(54, 70, 92), Back = new Color(18, 30, 48), Trees = -1, Cave = true },
            "ICEFALL" => new HikeRegion { Top = new Color(214, 232, 246), Rock = new Color(116, 132, 160), Back = new Color(48, 62, 90), Trees = -1, Cave = true },
            "BARROW CAVES" => new HikeRegion { Top = new Color(150, 130, 150), Rock = new Color(96, 88, 100), Back = new Color(36, 30, 42), Trees = -1, Cave = true },
            "WIND CAVES" => new HikeRegion { Top = new Color(186, 196, 170), Rock = new Color(120, 118, 116), Back = new Color(56, 58, 66), Trees = -1, Cave = true },
            "STRAIT" => new HikeRegion { Top = new Color(234, 214, 160), Rock = new Color(124, 112, 104), Back = new Color(140, 190, 220), Trees = -1 },
            "DRIFTWOOD COVE" => new HikeRegion { Top = new Color(238, 222, 172), Rock = new Color(140, 120, 100), Back = new Color(150, 198, 226), Trees = 1 },
            "GULL CLIFFS" => new HikeRegion { Top = new Color(176, 194, 120), Rock = new Color(138, 124, 112), Back = new Color(150, 194, 226), Trees = -1 },
            "WINDY HEATH" => new HikeRegion { Top = new Color(166, 140, 170), Rock = new Color(130, 118, 120), Back = new Color(156, 190, 226), Trees = 2, Leaves = new Color(86, 120, 96) },
            "LIGHTHOUSE" => new HikeRegion { Top = new Color(200, 210, 196), Rock = new Color(124, 126, 140), Back = new Color(150, 184, 222), Trees = -1 },
            _ => new HikeRegion { Top = new Color(112, 176, 90), Rock = new Color(124, 108, 92), Back = new Color(150, 198, 226) },
        };

        /// <summary>Regions in match order (first rectangle containing a tile wins); the last one is the whole island.</summary>
        public static readonly HikeRegion[] Regions = BuildRegions();

        private static HikeRegion[] BuildRegions()
        {
            var list = new List<HikeRegion>();
            foreach (var (name, tiles) in HikeWorldMap.Regions)
            {
                var r = Look(name);
                r.Name = name;
                r.Tiles = tiles;
                list.Add(r);
            }
            var all = Look("HIGHPINE");
            all.Name = "HIGHPINE";
            all.Tiles = new Rectangle(0, 0, HikeWorldMap.Rows[0].Length, HikeWorldMap.Rows.Length);
            list.Add(all);
            return list.ToArray();
        }

        /// <summary>
        /// Island rock: one color for the whole island that cools from warm brown at the shore to blue-gray near the
        /// summit (regions only color surfaces and cave walls, so no hard region edges show inside the rock).
        /// </summary>
        public static Color RockAt(int ty, int tilesHigh)
        {
            float k = Math.Clamp(1f - ty / (tilesHigh * .85f), 0f, 1f);
            return Color.Lerp(new Color(126, 106, 88), new Color(128, 132, 150), k * k);
        }

        public static HikeRegion RegionAt(int tx, int ty)
        {
            foreach (var r in Regions) if (r.Tiles.Contains(tx, ty)) return r;
            return Regions[Regions.Length - 1];
        }

        public static string CampfireName(HikeMarkerSpot spot) => RegionAt(spot.Tile.X, spot.Tile.Y).Name switch
        {
            "LOWER CAVES" => "MINE CAMP",
            "HIGH TERRACE" => "HIGH CAMP",
            "UPDRAFT CANYON" => "CANYON CAMP",
            "GLOWWORM GROTTO" => "GROTTO CAMP",
            "ROOT CATHEDRAL" => "ROOT CAMP",
            "LIGHTHOUSE" => spot.Tile.Y < 20 ? "LAMP CAMP" : "CRAG CAMP",
            var n => n + " CAMP",
        };

        public static readonly string[] Ending =
        {
            "Moss reached the summit of Highpine.",
            "The whole island is down there: the shore, the village, the old watch, the orchard, the dock.",
            "From up here you can hear Tansy's bell. Odo said the view was worth the climb. He was right.",
        };

        public static readonly string[] Credits =
        {
            "HIGHPINE",
            "",
            "A round 3 prototype",
            "Built on the ECS-Base shared mechanics",
            "",
            "Moss, a marmot with a red scarf",
            "Odo, Marla, Nettle, Ferris",
            "Juniper, Bram, Kip, Pebble",
            "Wren, Tansy and Hollis",
            "Sorrel, Aster, Lumen, Rook and Glim",
            "",
            "Programmer art and procedural sound",
            "",
            "Thanks for playing",
        };
    }
}
