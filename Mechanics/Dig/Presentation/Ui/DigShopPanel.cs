using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Draws the one Dig shop (<see cref="DigShop"/>): header with the title and wallet, the offer list (icon, name,
    /// rank pips, price or state), the selected offer's detail pane (big icon, name, rank, what it does, price) and the
    /// BUY button. Used by the hub workshop and every in-run shop, in the terminal look (<see cref="DigTerminal"/>).
    /// Geometry comes from <see cref="DigShop"/>, so what is drawn is what is hit-tested.
    /// </summary>
    public sealed class DigShopPanel
    {
        private readonly DigUiPainter _ui;

        public DigShopPanel(DigUiPainter ui) { _ui = ui; }

        public void Draw(Rectangle panel, DigShopView view, bool pad, float alpha = 1f)
        {
            DigTerminal.PanelBox(_ui, panel, null, alpha);
            _ui.Text(view.Title, new Vector2(panel.X + DigShop.Padding, panel.Y + 15), DigTerminal.Text * alpha, 2, false);
            Wallet(new Vector2(panel.Right - DigShop.Padding, panel.Y + 15), view, alpha);
            _ui.Rect(new Rectangle(panel.X + 1, panel.Y + DigShop.HeaderHeight, panel.Width - 2, 1), DigTerminal.Line * alpha);

            int count = view.Offers.Count;
            if (count == 0)
            {
                var list = DigShop.ListArea(panel);
                _ui.Text(view.EmptyText, new Vector2(list.X, list.Y + 8), DigTerminal.Dim * alpha, 2, false);
            }
            for (int i = 0; i < count; i++)
            {
                var r = DigShop.Row(panel, i, count, view.Selected);
                if (r.IsEmpty) continue;
                ListRow(r, view.Offers[i], i == view.Selected, alpha);
            }
            // Scroll marks when the list is longer than the panel.
            int first = DigShop.FirstVisible(panel, count, view.Selected), cap = DigShop.Capacity(panel, count);
            var area = DigShop.ListArea(panel);
            if (first > 0) Arrow(new Point(area.Center.X, area.Y - 8), -1, alpha);
            if (first + cap < count) Arrow(new Point(area.Center.X, area.Bottom + 2), 1, alpha);

            _ui.Rect(new Rectangle(DigShop.Detail(panel).X - DigShop.Padding / 2 - 1, panel.Y + DigShop.HeaderHeight + 8, 1, panel.Height - DigShop.HeaderHeight - 16), DigTerminal.Line * alpha);
            var selected = view.Selected >= 0 && view.Selected < count ? view.Offers[view.Selected] : null;
            DetailPane(panel, selected, view, pad, alpha);
        }

        private void Wallet(Vector2 topRight, DigShopView view, float alpha)
        {
            float x = topRight.X;
            for (int i = view.Wallet.Count - 1; i >= 0; i--)
            {
                var (currency, amount) = view.Wallet[i];
                string label = DigShop.CurrencyName(currency, 2);
                string value = amount.ToString();
                _ui.TextRight(label, new Vector2(x, topRight.Y + 4), DigTerminal.Dim * alpha, 1, false);
                x -= DigPixelFont.Measure(label, 1).X + 6;
                _ui.TextRight(value, new Vector2(x, topRight.Y), DigTerminal.Currency(currency) * alpha, 2, false);
                x -= DigPixelFont.Measure(value, 2).X + 22;
            }
        }

        private void ListRow(Rectangle r, DigShopOffer offer, bool focused, float alpha)
        {
            bool dark = offer.State == DigShopOfferState.Locked || offer.State == DigShopOfferState.Sold;
            if (focused)
            {
                _ui.Rect(r, DigTerminal.Raised * alpha);
                _ui.Frame(r, DigTerminal.Focus * alpha, 2);
            }
            int iconSize = Math.Min(22, r.Height - 6);
            Icon(offer, new Point(r.X + 8 + iconSize / 2, r.Center.Y), iconSize, (dark ? 0.35f : 1f) * alpha);
            int x = r.X + 16 + iconSize;

            string tag = offer.State switch
            {
                DigShopOfferState.Locked => "LOCKED",
                DigShopOfferState.Maxed => "MAX",
                DigShopOfferState.Sold => "SOLD",
                _ => offer.Price.ToString(),
            };
            Color tagInk = offer.State switch
            {
                DigShopOfferState.Buy => DigTerminal.Currency(offer.Currency),
                DigShopOfferState.CantAfford => DigTerminal.Bad,
                DigShopOfferState.Maxed => DigTerminal.Good,
                _ => DigTerminal.Dim,
            };
            int tagW = (int)DigPixelFont.Measure(tag, 2).X;
            _ui.TextRight(tag, new Vector2(r.Right - 10, r.Center.Y - 7), tagInk * alpha, 2, false);
            int pipsW = 0;
            if (offer.MaxRank > 1)
            {
                pipsW = offer.MaxRank * 8;
                int px = r.Right - 18 - tagW - pipsW;
                for (int p = 0; p < offer.MaxRank; p++)
                    _ui.Rect(new Rectangle(px + p * 8, r.Center.Y - 3, 6, 6), (p < offer.Rank ? DigTerminal.Text : DigTerminal.Line) * alpha);
                pipsW += 8;
            }
            int nameRoom = r.Right - 18 - tagW - pipsW - x;
            Color ink = focused ? DigTerminal.Bright : dark ? DigTerminal.Dim : DigTerminal.Text;
            int scale = DigUiPainter.FitScale(offer.Name, nameRoom, 2);
            _ui.Text(offer.Name, new Vector2(x, r.Center.Y - scale * 7 / 2f), ink * alpha, scale, false);
        }

        private void DetailPane(Rectangle panel, DigShopOffer offer, DigShopView view, bool pad, float alpha)
        {
            var d = DigShop.Detail(panel);
            if (offer == null)
            {
                if (string.IsNullOrEmpty(view.Hint)) return;
                int hy = d.Y + 4;
                foreach (var line in DigPixelFont.Wrap(view.Hint, d.Width, 2)) { _ui.Text(line, new Vector2(d.X, hy), DigTerminal.Dim * alpha, 2, false); hy += 22; }
                return;
            }
            bool dark = offer.State == DigShopOfferState.Locked || offer.State == DigShopOfferState.Sold;
            var well = new Rectangle(d.X, d.Y, 80, 80);
            _ui.Rect(well, DigTerminal.Back * alpha);
            _ui.Frame(well, DigTerminal.Line * alpha, 1);
            Icon(offer, well.Center, 60, (dark ? 0.4f : 1f) * alpha);
            int x = well.Right + 14;
            _ui.Text(offer.Name, new Vector2(x, d.Y + 4), DigTerminal.Bright * alpha, DigUiPainter.FitScale(offer.Name, d.Right - x, 3), false);
            if (offer.MaxRank > 0)
            {
                _ui.Text($"RANK {offer.Rank} / {offer.MaxRank}", new Vector2(x, d.Y + 36), DigTerminal.Dim * alpha, 2, false);
                for (int p = 0; p < offer.MaxRank; p++)
                    _ui.Rect(new Rectangle(x + p * 18, d.Y + 60, 14, 10), (p < offer.Rank ? DigTerminal.Text : DigTerminal.Line) * alpha);
            }
            int y = well.Bottom + 14;
            string what = (offer.Description ?? string.Empty).ToUpperInvariant();
            if (what.Length > 0 && !what.EndsWith(".")) what += ".";
            foreach (var line in DigPixelFont.Wrap(what, d.Width, 2))
            {
                if (y > d.Bottom - DigShop.BuyHeight - 40) break;
                _ui.Text(line, new Vector2(d.X, y), DigTerminal.Text * alpha, 2, false);
                y += 22;
            }

            // Price line, then the BUY button (or why it can't be bought).
            var buy = DigShop.BuyButton(panel);
            if (offer.State == DigShopOfferState.Locked || offer.State == DigShopOfferState.Maxed || offer.State == DigShopOfferState.Sold)
            {
                _ui.Rect(buy, DigTerminal.Back * alpha);
                _ui.Frame(buy, DigTerminal.Line * alpha, 1);
                string text = DigShop.StateText(offer);
                _ui.TextCentered(text, buy.Center.ToVector2(), (offer.State == DigShopOfferState.Maxed ? DigTerminal.Good : DigTerminal.Dim) * alpha, DigUiPainter.FitScale(text, buy.Width - 20, 2), false);
                return;
            }
            string price = DigShop.PriceText(offer);
            _ui.Text("PRICE", new Vector2(d.X, buy.Y - 28), DigTerminal.Dim * alpha, 2, false);
            _ui.TextRight(price, new Vector2(d.Right, buy.Y - 30), (offer.CanBuy ? DigTerminal.Currency(offer.Currency) : DigTerminal.Bad) * alpha, 2, false);
            if (offer.CanBuy)
            {
                _ui.Rect(buy, DigTerminal.Raised * alpha);
                _ui.Frame(buy, DigTerminal.LineBright * alpha, 2);
                var hint = DigPrompts.Confirm(pad, "BUY");
                _ui.Prompts(new[] { hint }, buy.Center.ToVector2(), DigTerminal.Bright, 2, alpha);
            }
            else
            {
                _ui.Rect(buy, DigTerminal.Back * alpha);
                _ui.Frame(buy, DigTerminal.Line * alpha, 1);
                string text = DigShop.StateText(offer);
                _ui.TextCentered(text, buy.Center.ToVector2(), DigTerminal.Bad * alpha, DigUiPainter.FitScale(text, buy.Width - 20, 2), false);
            }
        }

        private void Arrow(Point tip, int dir, float alpha)
        {
            for (int i = 0; i < 4; i++)
            {
                int w = (dir < 0 ? i : 3 - i) * 2 + 1;
                _ui.Rect(new Rectangle(tip.X - w, tip.Y + i, w * 2, 1), DigTerminal.Dim * alpha);
            }
        }

        /// <summary>An offer's icon centred on <paramref name="center"/>, about <paramref name="size"/> px.</summary>
        public void Icon(DigShopOffer offer, Point center, int size, float alpha)
        {
            string[] mask;
            DigShopItemType? ware = offer.Ware;
            bool relic = false;
            Color main = new Color(206, 210, 222);
            if (ware.HasValue) mask = DigSpritePalettes.WareMask(ware.Value);
            else
            {
                switch (offer.UpgradeId)
                {
                    case "pick": mask = DigSprites.IconPick; break;
                    case "cable": mask = DigSprites.IconGrapple; break;
                    case "drill": ware = DigShopItemType.DrillMod; mask = DigSpritePalettes.WareMask(ware.Value); break;
                    case "hull": ware = DigShopItemType.ReinforcedSuit; mask = DigSpritePalettes.WareMask(ware.Value); break;
                    case "lantern": ware = DigShopItemType.LanternOil; mask = DigSpritePalettes.WareMask(ware.Value); break;
                    case "satchel": ware = DigShopItemType.SatchelStrap; mask = DigSpritePalettes.WareMask(ware.Value); break;
                    case "bombs": ware = DigShopItemType.BombPack; mask = DigSpritePalettes.WareMask(ware.Value); break;
                    case DigUpgrades.FuelTankId: mask = DigSprites.IconDrill; main = DigUiPalette.Amber; break;
                    case "secondwind": mask = DigSprites.Relic; relic = true; break;
                    default: mask = DigSprites.IconIron; break;
                }
            }
            int cols = mask[0].Length, rows = mask.Length;
            int scale = Math.Max(1, size / Math.Max(cols, rows));
            var at = new Vector2(center.X - cols * scale / 2, center.Y - rows * scale / 2);
            if (relic) _ui.Sprite(mask, "relic", DigSpriteFamily.Relic, 0, at, scale, alpha);
            else if (ware.HasValue) _ui.Sprite(mask, "ware-" + ware.Value, DigSpriteFamily.Ware, (int)ware.Value, at, scale, alpha);
            else _ui.Icon(mask, "shop-" + offer.UpgradeId, at, scale, main, alpha);
        }
    }
}
