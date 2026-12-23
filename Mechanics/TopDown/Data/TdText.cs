using System;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>THORNVALE's words: item banners, NPC lines, shop wares. Plain and functional.</summary>
    public static class TdText
    {
        public const string Title = "THORNVALE";
        public const string Currency = "GLINTS";

        /// <summary>Banner title and hint for an item or reward id ("seeds", "key", "glints:30"...).</summary>
        public static (string title, string sub) ItemBanner(string id)
        {
            var (kind, amount) = Parse(id);
            return kind switch
            {
                "seeds" => ("BLAST SEEDS", $"Press {Prompt(TdControls.Seeds)} to plant one. Blasts open cracked stone."),
                "boots" => ("DASH BOOTS", $"Press {Prompt(TdControls.Dash)} to dash. Smash brittle rock, jump short pits."),
                "hook" => ("VINE HOOK", $"Press {Prompt(TdControls.Hook)} to throw it. Pulls you to posts, stuns enemies."),
                "heft" => ("HEFT CHARM", $"Press {Prompt(TdControls.Gimmick)} to turn to STONE and back. Stone sinks, holds heavy plates, stands its ground. Feather rides the wind."),
                "swap" => ("SWAP STAFF", $"Press {Prompt(TdControls.Gimmick)} to throw a swap bolt. You trade places with what it hits."),
                "bind" => ("BIND VINE", $"Press {Prompt(TdControls.Gimmick)} twice to tie two things. The lighter one is pulled to the heavier."),
                "key" => ("SMALL KEY", "Opens one locked door in this dungeon."),
                "greatkey" => ("GREAT KEY", "Opens the great door to this dungeon's keeper."),
                "piece" => ("HEART PIECE", "Four pieces make a new heart."),
                "container" => ("HEART CONTAINER", "One more heart."),
                "stone" => ("WARDSTONE", "Bring it to the shrine on the lake."),
                "glints" => ($"{amount} {Currency}", null),
                "tonic" => ("RED TONIC", "Hearts refilled."),
                _ => (id.ToUpperInvariant(), null),
            };
        }

        public static (string kind, int amount) Parse(string id)
        {
            if (string.IsNullOrEmpty(id)) return ("", 0);
            int colon = id.IndexOf(':');
            if (colon < 0) return (id, 0);
            int.TryParse(id.Substring(colon + 1), out int amount);
            return (id.Substring(0, colon), amount);
        }

        public static string WareName(string kind) => kind switch
        {
            "boots" => "DASH BOOTS",
            "piece" => "HEART PIECE",
            "tonic" => "RED TONIC",
            _ => kind.ToUpperInvariant(),
        };

        public static string Prompt(string action) => "[" + TdControls.Prompt(action) + "]";

        public static string NpcName(string id) => id switch
        {
            TdWorld.ElderId => "ELDER MAREN",
            TdWorld.FisherId => "FISHER OSK",
            TdWorld.ScoutId => "SCOUT TALLY",
            TdWorld.ShopkeeperId => "SHOPKEEPER",
            TdWorld.HermitId => "THE HERMIT",
            _ => id.ToUpperInvariant(),
        };

        /// <summary>What an NPC says now (depends on progress).</summary>
        public static string[] NpcLines(string id, TdSave save)
        {
            switch (id)
            {
                case TdWorld.ElderId:
                    if (save.Wardstones >= TdTuning.WardstonesNeeded) return new[] { "All three wardstones. Take them to the shrine on the lake.", "The shore path is north of here. The hook will get you across." };
                    if (save.Wardstones == 2) return new[] { "Two home. The last one went down with the old mill.", "The mill sits on the island in the river, west of the old bridge. The hook will get you onto it." };
                    if (save.Wardstones == 1) return new[] { "One wardstone home. The next is in the Mire Temple.", "It lies past the old bridge to the north-west. Brittle rock blocks the bridge, and the temple door is cracked stone." };
                    return new[]
                    {
                        "The three wardstones that kept the vale safe were carried underground.",
                        "One lies in the Rootcellar, east along the road. One in the Mire Temple, north-west across the river. One under the old mill on the river.",
                        "Bring them to the shrine on the lake. Start with the Rootcellar.",
                    };
                case TdWorld.FisherId:
                    return save.HasHook
                        ? new[] { "A hook! Throw it at the post on the island and it will pull you over." }
                        : new[] { "The shrine sits on the island out there. Nobody crosses since the bridge fell.", "Something to pull yourself across would do it.", "There is a shiny thing on the islet in the glade, south-west of the village. Same problem." };
                case TdWorld.ScoutId:
                    return save.HasSeeds
                        ? new[] { "Blast seeds! The cliff north of here sounds hollow in one spot.", "If you have not yet: the shop in the village sells dash boots for the brittle rocks." }
                        : new[] { "The Rootcellar is just east of here.", "Cracked stone gives way to a good blast. Brittle rock breaks if you run into it hard.", "The shop in the village sells dash boots." };
                case TdWorld.ShopkeeperId:
                    return new[] { $"Walk up to a ware and press {Prompt(TdControls.Interact)} to buy it.", $"Cut grass and beat creatures for {Currency.ToLowerInvariant()}." };
                case TdWorld.HermitId:
                    return save.Flags.Contains("gift:hermit")
                        ? new[] { "The cliff face south of here sounds hollow. Try a blast seed." }
                        : new[] { "You broke through my rocks. Fine, take this, I have no use for it." };
                default:
                    return new[] { "..." };
            }
        }

        public static string[] ShrineLines(TdSave save)
        {
            int need = TdTuning.WardstonesNeeded, have = Math.Min(save.Wardstones, need);
            if (have >= need) return new[] { "You set the wardstones into the shrine." };
            return new[] { $"{need} hollows in the stone. " + (have == 0 ? "All are empty." : $"{have} filled, {need - have} missing.") };
        }

        public static string FormatTime(float seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0f, seconds));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        }
    }
}
