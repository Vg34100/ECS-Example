using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>What a shop price is paid in: carried gold (in-run shops), CONTRACT's banked haul (its supply rack) or
    /// banked iron / relics / gems (the hub).</summary>
    public enum DigShopCurrency { Gold, Iron, Relic, Gem, Banked }

    /// <summary>Where an offer stands for the player right now.</summary>
    public enum DigShopOfferState { Buy, CantAfford, Locked, Maxed, Sold }

    /// <summary>One line in a shop: what it is, what it costs, whether it can be bought. Built by the shop's owner
    /// (hub upgrades: <see cref="DigShop.UpgradeOffer"/>, in-run wares: <see cref="DigShop.WareOffer"/>); drawn by
    /// the one shop panel (Presentation/Ui/DigShopPanel).</summary>
    public sealed class DigShopOffer
    {
        public string Name;
        public string Description;
        public int Price;
        public DigShopCurrency Currency;
        public DigShopOfferState State;
        /// <summary>Ranked lines (hub upgrades): rank owned and max rank. MaxRank 0 = a one-off ware.</summary>
        public int Rank, MaxRank;
        /// <summary>Why it is locked / where it comes from (Locked only).</summary>
        public string Note;
        /// <summary>Icon: a hub upgrade id, or a ware type.</summary>
        public string UpgradeId;
        public DigShopItemType? Ware;

        public bool CanBuy => State == DigShopOfferState.Buy;
    }

    /// <summary>A shop as the panel shows it: title, wallet, offers, the selected one.</summary>
    public sealed class DigShopView
    {
        public string Title = "SHOP";
        public List<DigShopOffer> Offers = new List<DigShopOffer>();
        /// <summary>Selected offer, or -1 when the focus is outside the list (the hub's START SHIFT row...).</summary>
        public int Selected;
        public List<(DigShopCurrency Currency, int Amount)> Wallet = new List<(DigShopCurrency, int)>();
        /// <summary>Short line under the list when it is empty.</summary>
        public string EmptyText = "NOTHING FOR SALE";
        /// <summary>What the detail pane says while no offer is selected.</summary>
        public string Hint;
    }

    /// <summary>
    /// The one shop every Dig shop uses (hub workshop, shop nooks, stations, DIVE and CONTRACT): a list of offers on
    /// the left, the selected offer's detail pane with a BUY button on the right, the wallet in the header. Same
    /// geometry, navigation and prompts everywhere: up/down choose, confirm (or a click on BUY) buys, back leaves;
    /// the pointer hovers rows. This class is the data side (offers, geometry, navigation); drawing is DigShopPanel.
    /// </summary>
    public static class DigShop
    {
        // ---------- geometry (1280x720 frame) ----------
        public const int HeaderHeight = 44;
        public const int Padding = 14;
        public const int RowPitchMax = 40;
        public const int RowPitchMin = 26;
        public const int BuyHeight = 44;
        /// <summary>Share of the body width the list gets; the detail pane has the rest.</summary>
        public const float ListShare = 0.47f;

        /// <summary>The in-run shop panel (nooks, stations, DIVE, CONTRACT), centred over the level.</summary>
        public static readonly Rectangle RunPanel = new Rectangle(250, 150, 780, 360);

        public static Rectangle Body(Rectangle panel) =>
            new Rectangle(panel.X + Padding, panel.Y + HeaderHeight + Padding, panel.Width - Padding * 2, panel.Height - HeaderHeight - Padding * 2);

        public static Rectangle ListArea(Rectangle panel)
        {
            var body = Body(panel);
            return new Rectangle(body.X, body.Y, (int)(body.Width * ListShare), body.Height);
        }

        public static Rectangle Detail(Rectangle panel)
        {
            var body = Body(panel);
            var list = ListArea(panel);
            int x = list.Right + Padding;
            return new Rectangle(x, body.Y, body.Right - x, body.Height);
        }

        public static Rectangle BuyButton(Rectangle panel)
        {
            var d = Detail(panel);
            return new Rectangle(d.X, d.Bottom - BuyHeight, d.Width, BuyHeight);
        }

        /// <summary>Row pitch for <paramref name="count"/> offers: as tall as fits, between the min and max pitch.</summary>
        public static int Pitch(Rectangle panel, int count) =>
            Math.Clamp(ListArea(panel).Height / Math.Max(1, count), RowPitchMin, RowPitchMax);

        /// <summary>How many rows fit at once (more offers scroll with the selection).</summary>
        public static int Capacity(Rectangle panel, int count) => Math.Max(1, ListArea(panel).Height / Pitch(panel, count));

        /// <summary>First visible row: the list scrolls so the selected row is always shown.</summary>
        public static int FirstVisible(Rectangle panel, int count, int selected)
        {
            int cap = Capacity(panel, count);
            if (count <= cap) return 0;
            return Math.Clamp(Math.Max(0, selected) - cap + 2, 0, count - cap); // one row of look-ahead below the selection
        }

        /// <summary>Row <paramref name="index"/>'s rectangle, or Empty when it is scrolled out of view.</summary>
        public static Rectangle Row(Rectangle panel, int index, int count, int selected)
        {
            int first = FirstVisible(panel, count, selected);
            int cap = Capacity(panel, count);
            if (index < first || index >= first + cap || index >= count) return Rectangle.Empty;
            var list = ListArea(panel);
            int pitch = Pitch(panel, count);
            return new Rectangle(list.X, list.Y + (index - first) * pitch, list.Width, pitch - 4);
        }

        /// <summary>The row under the pointer, or -1.</summary>
        public static int HitRow(Rectangle panel, int count, int selected, Point pointer)
        {
            for (int i = 0; i < count; i++)
                if (Row(panel, i, count, selected).Contains(pointer)) return i;
            return -1;
        }

        /// <summary>
        /// One frame of shop navigation (the in-run shop; the hub uses the same pieces plus its own rows below):
        /// up/down move with wrap, the pointer hovers rows, confirm or a click on BUY (or on the selected row) buys.
        /// Returns true when the selected offer should be bought.
        /// </summary>
        public static bool Navigate(Rectangle panel, int count, ref int selected, bool up, bool down, bool confirm, bool click, Point pointer, bool pointerMoved)
        {
            if (count <= 0) { selected = 0; return false; }
            selected = Math.Clamp(selected, 0, count - 1);
            if (up) selected = (selected - 1 + count) % count;
            if (down) selected = (selected + 1) % count;
            int hover = HitRow(panel, count, selected, pointer);
            if (hover >= 0 && pointerMoved) selected = hover;
            if (click && hover >= 0) { bool again = hover == selected; selected = hover; if (again) return true; }
            if (click && BuyButton(panel).Contains(pointer)) return true;
            return confirm;
        }

        // ---------- in-level counters (one stand per shop) ----------

        /// <summary>Counter look: built of 9 px supply crates, wares shown on top every <see cref="CounterWarePitch"/> px.</summary>
        public const int CounterCrate = 9, CounterHeight = 4, CounterWarePitch = 7;
        /// <summary>The counter answers the interact key within this many px of its box.</summary>
        public const int CounterReach = 12;
        /// <summary>Template shop slots on one floor within this many px of each other belong to one counter.</summary>
        public const float CounterGroupGap = 64f;

        /// <summary>Counter width for <paramref name="wares"/> wares: whole crates, at least two.</summary>
        public static int CounterWidth(int wares) => CounterCrate * Math.Max(2, (wares * CounterWarePitch + 4 + CounterCrate - 1) / CounterCrate);

        /// <summary>
        /// The room templates mark one <c>S</c> per ware; a shop is one counter. Groups the slots (same floor, at most
        /// <see cref="CounterGroupGap"/> apart) into counters: floor point at the group's middle, and how many wares.
        /// </summary>
        public static List<(Vector2 Floor, int Slots)> Counters(IReadOnlyList<Vector2> slots)
        {
            var result = new List<(Vector2, int)>();
            if (slots == null || slots.Count == 0) return result;
            var sorted = new List<Vector2>(slots);
            sorted.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            int start = 0;
            for (int i = 1; i <= sorted.Count; i++)
            {
                bool split = i == sorted.Count || sorted[i].Y != sorted[i - 1].Y || sorted[i].X - sorted[i - 1].X > CounterGroupGap;
                if (!split) continue;
                float x = (sorted[start].X + sorted[i - 1].X) / 2f;
                result.Add((new Vector2(MathF.Round(x), sorted[start].Y), i - start));
                start = i;
            }
            return result;
        }

        // ---------- offers ----------

        public static string CurrencyName(DigShopCurrency currency, int amount) => currency switch
        {
            DigShopCurrency.Gold => "GOLD",
            DigShopCurrency.Iron => "IRON",
            DigShopCurrency.Gem => amount == 1 ? "GEM" : "GEMS",
            DigShopCurrency.Banked => "BANKED",
            _ => amount == 1 ? "RELIC" : "RELICS",
        };

        public static string PriceText(DigShopOffer offer) => $"{offer.Price} {CurrencyName(offer.Currency, offer.Price)}";

        public static DigShopCurrency FromEconomy(DigCurrency currency) => currency switch
        {
            DigCurrency.Relic => DigShopCurrency.Relic,
            DigCurrency.Gem => DigShopCurrency.Gem,
            _ => DigShopCurrency.Iron,
        };

        /// <summary>A hub upgrade as a shop offer: next rank's price in the currency the economy sets (gems for the
        /// gem-priced lines in gems:resource), or locked by license / maxed.</summary>
        public static DigShopOffer UpgradeOffer(DigMetaState meta, DigUpgrade u)
        {
            var offer = new DigShopOffer
            {
                Name = u.Name,
                Description = u.Description,
                Rank = meta?.RankOf(u.Id) ?? 0,
                MaxRank = u.MaxRank,
                UpgradeId = u.Id,
            };
            int cost = DigRunRules.NextCost(meta, u);
            var currency = DigRunRules.NextCurrency(meta, u);
            offer.Currency = FromEconomy(currency);
            offer.Price = Math.Max(0, cost);
            if (!DigLicenses.Has(meta, u.License))
            {
                offer.State = DigShopOfferState.Locked;
                offer.Note = $"NEEDS THE {DigLicenses.Info(u.License)?.Name} LICENSE ({LicenseSource(u.License)})";
            }
            else if (cost < 0) offer.State = DigShopOfferState.Maxed;
            else offer.State = DigEconomy.Balance(meta, currency) >= cost ? DigShopOfferState.Buy : DigShopOfferState.CantAfford;
            return offer;
        }

        /// <summary>Where a license comes from, in plain words (the milestone that grants it).</summary>
        public static string LicenseSource(DigLicense license)
        {
            foreach (var m in DigMilestones.All)
                foreach (var r in m.Rewards)
                    if (r.Kind == DigRewardKind.License && r.License == license)
                        return m.AfterShifts > 0 ? "AFTER 1 SHIFT" : $"AT {m.Percent}% DEBT";
            return "LOCKED";
        }

        public static List<DigShopOffer> HubOffers(DigMetaState meta)
        {
            var list = new List<DigShopOffer>();
            foreach (var u in DigUpgrades.All) list.Add(UpgradeOffer(meta, u));
            return list;
        }

        /// <summary>The hub wallet: iron and relics, plus gems when gems are their own currency.</summary>
        public static List<(DigShopCurrency, int)> HubWallet(DigMetaState meta)
        {
            var wallet = new List<(DigShopCurrency, int)> { (DigShopCurrency.Iron, meta?.Iron ?? 0), (DigShopCurrency.Relic, meta?.Relics ?? 0) };
            if (DigEconomy.GemModeOf(meta) == DigGemMode.Resource) wallet.Add((DigShopCurrency.Gem, meta?.Gems ?? 0));
            return wallet;
        }

        /// <summary>An in-run ware as a shop offer, paid with carried gold (or, in CONTRACT, the banked haul: pass
        /// DigShopPayment.Balance / Currency).</summary>
        public static DigShopOffer WareOffer(DigShopItemComponent item, int carriedGold, DigShopCurrency currency = DigShopCurrency.Gold)
        {
            var ware = DigWares.Get(item.Type);
            return new DigShopOffer
            {
                Name = ware.Name,
                Description = ware.Line,
                Price = item.Cost,
                Currency = currency,
                Ware = item.Type,
                State = item.Purchased ? DigShopOfferState.Sold : carriedGold >= item.Cost ? DigShopOfferState.Buy : DigShopOfferState.CantAfford,
            };
        }

        /// <summary>The line the detail pane shows under the description (and the notice after a failed buy).</summary>
        public static string StateText(DigShopOffer offer) => offer.State switch
        {
            DigShopOfferState.Locked => offer.Note ?? "LOCKED",
            DigShopOfferState.Maxed => "FULLY UPGRADED",
            DigShopOfferState.Sold => "SOLD",
            DigShopOfferState.CantAfford => $"NOT ENOUGH {CurrencyName(offer.Currency, 2)}",
            _ => PriceText(offer),
        };
    }
}
