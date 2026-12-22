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
                    if (save.Wardstones >= 2) return new[] { "Both wardstones. Take them to the shrine on the lake.", "The shore path is north of here. The hook will get you across." };
                    if (save.Wardstones == 1) return new[] { "One wardstone home. The other is in the Mire Temple.", "It lies past the old bridge to the north-west. Brittle rock blocks the bridge, and the temple door is cracked stone." };
                    return new[]
                    {
                        "The two wardstones that kept the vale safe were carried underground.",
                        "One lies in the Rootcellar, east along the road. The other in the Mire Temple, north-west across the river.",
                        "Bring both to the shrine on the lake. Start with the Rootcellar.",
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

        public static string[] ShrineLines(TdSave save) => save.Wardstones >= 2
            ? new[] { "You set both wardstones into the shrine." }
            : new[] { $"Two hollows in the stone. {(save.Wardstones == 1 ? "One wardstone fits. One is missing." : "Both are empty.")}" };

        public static string FormatTime(float seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0f, seconds));
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        }
    }
}
