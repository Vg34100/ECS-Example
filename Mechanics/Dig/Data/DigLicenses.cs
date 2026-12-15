using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Tool licenses (bits, kept on the player as <see cref="DigPlayerComponent.Licenses"/>). The pickaxe needs none.</summary>
    [Flags]
    public enum DigLicense
    {
        None = 0,
        Grapple = 1,
        Bombs = 2,
        Drill = 4,
        /// <summary>Scanner ping (its own key): shows nearby pockets, creatures and the relic for a few seconds.</summary>
        Scanner = 8,
        All = Grapple | Bombs | Drill | Scanner,
    }

    /// <summary>One license: its save id (never rename), name, what it allows and whether its tool exists yet.</summary>
    public sealed class DigLicenseInfo
    {
        public DigLicense License { get; init; }
        public string Id { get; init; }
        public string Name { get; init; }
        public string Text { get; init; }
        public DigToolType? Tool { get; init; }
        /// <summary>False = a stub license (the scanner): shown on the hub board, nothing to use yet.</summary>
        public bool ToolBuilt { get; init; } = true;
    }

    /// <summary>
    /// Licenses (plan step 3): a new inmate starts with the pickaxe only; debt milestones grant the rest (DigMilestones).
    /// Saved as ids in <see cref="DigMetaState.Licenses"/>; a shift's player carries them as bits. DIVE and CONTRACT keep
    /// the full kit (the player component defaults to <see cref="DigLicense.All"/>; only the shift factory narrows it).
    /// Locked tools cannot fire (a notice says why), show a lock on the HUD tool strip, and their wares, hub upgrades, pickups and
    /// station offers are left out.
    /// </summary>
    public static class DigLicenses
    {
        public static readonly IReadOnlyList<DigLicenseInfo> All = new List<DigLicenseInfo>
        {
            new DigLicenseInfo { License = DigLicense.Grapple, Id = "grapple", Name = "GRAPPLE", Text = "HOOK AND SWING UP SHAFTS", Tool = DigToolType.Grapple },
            new DigLicenseInfo { License = DigLicense.Bombs, Id = "bombs", Name = "BOMBS", Text = "CHARGES BLAST BEDROCK AND NESTS", Tool = DigToolType.Bomb },
            new DigLicenseInfo { License = DigLicense.Drill, Id = "drill", Name = "DRILL", Text = "FAST DIGGING ON FUEL. STATIONS REFILL IT", Tool = DigToolType.Drill },
            new DigLicenseInfo { License = DigLicense.Scanner, Id = "scanner", Name = "SCANNER", Text = "PING TO FIND ORE, CREATURES AND RELICS", Tool = DigToolType.Scanner },
        };

        public static DigLicenseInfo Info(DigLicense license)
        {
            foreach (var l in All) if (l.License == license) return l;
            return null;
        }

        /// <summary>The license a tool needs (None for the pickaxe).</summary>
        public static DigLicense ForTool(DigToolType tool) => tool switch
        {
            DigToolType.Grapple => DigLicense.Grapple,
            DigToolType.Bomb => DigLicense.Bombs,
            DigToolType.Drill => DigLicense.Drill,
            DigToolType.Scanner => DigLicense.Scanner,
            _ => DigLicense.None,
        };

        public static bool Allows(DigLicense held, DigToolType tool) => (held & ForTool(tool)) == ForTool(tool);

        /// <summary>The license a shop ware needs (fuel and drill mods need the drill, bomb packs the bombs).</summary>
        public static DigLicense ForShopItem(DigShopItemType type) => type switch
        {
            DigShopItemType.DrillMod or DigShopItemType.FuelCanister => DigLicense.Drill,
            DigShopItemType.BombPack => DigLicense.Bombs,
            _ => DigLicense.None,
        };

        public static bool AllowsShopItem(DigLicense held, DigShopItemType type) => (held & ForShopItem(type)) == ForShopItem(type);

        /// <summary>The licenses held in the save.</summary>
        public static DigLicense Of(DigMetaState meta)
        {
            if (meta?.Licenses == null) return DigLicense.None;
            var held = DigLicense.None;
            foreach (var l in All) if (meta.Licenses.Contains(l.Id)) held |= l.License;
            return held;
        }

        public static bool Has(DigMetaState meta, DigLicense license) => (Of(meta) & license) == license;

        /// <summary>Adds a license to the save; false if it was already held.</summary>
        public static bool Grant(DigMetaState meta, DigLicense license)
        {
            if (meta == null) return false;
            meta.Licenses ??= new List<string>();
            bool added = false;
            foreach (var l in All)
                if ((license & l.License) != 0 && !meta.Licenses.Contains(l.Id)) { meta.Licenses.Add(l.Id); added = true; }
            return added;
        }

        /// <summary>Replaces the save's licenses (footage keys, tests).</summary>
        public static void Set(DigMetaState meta, DigLicense held)
        {
            meta.Licenses = new List<string>();
            Grant(meta, held);
        }

        /// <summary>Parses <c>none</c>, <c>all</c> or ids joined by '+' (<c>grapple+bombs</c>).</summary>
        public static DigLicense Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return DigLicense.None;
            text = text.Trim().ToLowerInvariant();
            if (text == "all") return DigLicense.All;
            var held = DigLicense.None;
            foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries))
                foreach (var l in All)
                    if (l.Id == part.Trim() || (part.Trim() == "bomb" && l.License == DigLicense.Bombs)) held |= l.License;
            return held;
        }

        /// <summary>A shift player's kit under <paramref name="held"/>: the bits, no bombs without the bombs license, no
        /// tank without the drill license (fuel pickups then lie untouched), the pickaxe in hand if the tool isn't allowed.
        /// Only for a fresh player (level 1 of a shift); later levels carry the snapshot.</summary>
        public static void ApplyToPlayer(ref DigPlayerComponent player, DigLicense held)
        {
            player.Licenses = held;
            if ((held & DigLicense.Bombs) == 0) player.Bombs = 0;
            if ((held & DigLicense.Drill) == 0) { player.FuelMax = 0f; player.Fuel = 0f; }
            if ((held & DigLicense.Grapple) == 0) player.GrappleAttached = false;
            if (!Allows(held, player.SelectedTool)) player.SelectedTool = DigToolType.Pickaxe;
        }
    }
}
