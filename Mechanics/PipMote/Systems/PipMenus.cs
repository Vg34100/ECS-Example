using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.PipMote.Data;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>One menu row: label, optional value text, what confirm does, what left/right does.</summary>
    public sealed class PipMenuItem
    {
        public string Label;
        public string Value;
        public bool Enabled = true;
        public Action Confirm;
        public Action<int> Adjust;
        public string Detail;
        public PipMenuItem(string label, Action confirm = null, string value = null) { Label = label; Confirm = confirm; Value = value; }
    }

    /// <summary>
    /// Every menu of the game as data (title, pause, settings, controls, shop, confirm). The flow system navigates them and
    /// the renderer draws the same rows, so what you see is what you select.
    /// </summary>
    public static class PipMenus
    {
        public static List<PipMenuItem> Title(PipContext ctx)
        {
            var list = new List<PipMenuItem>();
            if (ctx.Save.Started) list.Add(new PipMenuItem("CONTINUE", () => ctx.Host.Go(new PipRequest(PipScreen.Map))));
            list.Add(new PipMenuItem("NEW GAME", () =>
            {
                if (ctx.Save.Started) { Open(ctx, PipOverlay.Confirm); return; }
                StartNewGame(ctx);
            }));
            list.Add(new PipMenuItem("SETTINGS", () => Open(ctx, PipOverlay.Settings)));
            list.Add(new PipMenuItem("QUIT", () => ctx.Host.Quit()));
            return list;
        }

        public static void StartNewGame(PipContext ctx)
        {
            ctx.Save = ctx.Save.FreshGameKeepingSettings();
            ctx.Persist();
            ctx.Host.Go(new PipRequest(PipScreen.Map));
        }

        public static List<PipMenuItem> Confirm(PipContext ctx) => new List<PipMenuItem>
        {
            new PipMenuItem("START OVER", () => { Close(ctx); StartNewGame(ctx); }) { Detail = "Your saved progress will be replaced." },
            new PipMenuItem("KEEP MY SAVE", () => Close(ctx)),
        };

        public static List<PipMenuItem> Pause(PipContext ctx)
        {
            var list = new List<PipMenuItem> { new PipMenuItem("RESUME", () => Close(ctx)) };
            if (ctx.Screen == PipScreen.Level && ctx.Level != null)
            {
                var id = ctx.Level.Def.Id;
                list.Add(new PipMenuItem("RESTART LEVEL", () => ctx.Host.Go(new PipRequest(PipScreen.Level, id))));
                list.Add(new PipMenuItem("SETTINGS", () => Open(ctx, PipOverlay.Settings)));
                list.Add(new PipMenuItem("QUIT TO MAP", () => ctx.Host.Go(new PipRequest(PipScreen.Map))));
            }
            else list.Add(new PipMenuItem("SETTINGS", () => Open(ctx, PipOverlay.Settings)));
            list.Add(new PipMenuItem("QUIT TO TITLE", () => ctx.Host.Go(new PipRequest(PipScreen.Title))));
            return list;
        }

        public static List<PipMenuItem> Settings(PipContext ctx)
        {
            string Pct(float v) => $"{(int)MathF.Round(v * 100)}%";
            return new List<PipMenuItem>
            {
                new PipMenuItem("MUSIC", null, Pct(ctx.Save.MusicVolume)) { Adjust = d => { ctx.Save.MusicVolume = Step(ctx.Save.MusicVolume, d); ctx.Persist(); } },
                new PipMenuItem("SOUND", null, Pct(ctx.Save.SoundVolume)) { Adjust = d => { ctx.Save.SoundVolume = Step(ctx.Save.SoundVolume, d); ctx.Audio.Volume = ctx.Save.SoundVolume; ctx.Audio.Play(PipSound.Seed); ctx.Persist(); } },
                new PipMenuItem("FULLSCREEN", ToggleFullscreen(ctx), ctx.Save.Fullscreen ? "ON" : "OFF") { Adjust = _ => ToggleFullscreen(ctx)() },
                new PipMenuItem("CONTROLS", () => Open(ctx, PipOverlay.Controls)),
                new PipMenuItem("BACK", () => Back(ctx)),
            };
        }

        private static Action ToggleFullscreen(PipContext ctx) => () =>
        {
            ctx.Save.Fullscreen = !ctx.Save.Fullscreen;
            ctx.Host.SetFullscreen(ctx.Save.Fullscreen);
            ctx.Persist();
        };

        private static float Step(float v, int d) => MathF.Round(Math.Clamp(v + d * 0.1f, 0f, 1f) * 10f) / 10f;

        public static List<PipMenuItem> Controls(PipContext ctx)
        {
            var list = new List<PipMenuItem>();
            foreach (var action in PipControls.Rebindable)
            {
                var a = action;
                string Slot(int s) { var b = ctx.Input.Map.Get(a, s); return b.IsNone ? "-" : b.Label; }
                list.Add(new PipMenuItem(a, () => { ctx.Rebinding = true; ctx.RebindSlot = 0; }, $"{Slot(0)}   {Slot(1)}"));
            }
            list.Add(new PipMenuItem("RESET TO DEFAULTS", () => { ctx.Input.Map.ResetToDefaults(); ctx.Persist(); }));
            list.Add(new PipMenuItem("BACK", () => Back(ctx)));
            return list;
        }

        public static List<PipMenuItem> Shop(PipContext ctx)
        {
            var list = new List<PipMenuItem>();
            foreach (var badge in PipBadges.All)
            {
                var b = badge;
                bool owned = ModifierFlags.Has(ctx.Save.BadgesOwned, b.Index);
                bool worn = ModifierFlags.Has(ctx.Save.BadgesEquipped, b.Index);
                string value = !owned ? (b.EarnedIn != null ? "WIN IN " + PipOverworld.SpotName(b.EarnedIn) : $"{b.Price} SEEDS") : worn ? "WORN" : "OWNED";
                list.Add(new PipMenuItem(b.Name, () => ShopPick(ctx, b), value) { Detail = $"{b.Text}  Uses {b.Points} badge point{(b.Points > 1 ? "s" : "")}." });
            }
            for (int i = 0; i < PipOverworld.Decor.Length; i++)
            {
                int index = i;
                var (name, text, price) = PipOverworld.Decor[i];
                bool have = (ctx.Save.Decor & (1 << i)) != 0;
                list.Add(new PipMenuItem(name, () => BuyDecor(ctx, index), have ? "IN THE GARDEN" : $"{price} SEEDS") { Detail = text + "  For Wren's garden, on the map." });
            }
            list.Add(new PipMenuItem("LEAVE", () => Close(ctx)));
            return list;
        }

        public static void BuyDecor(PipContext ctx, int index)
        {
            var save = ctx.Save;
            var (name, _, price) = PipOverworld.Decor[index];
            if ((save.Decor & (1 << index)) != 0) { ctx.Audio.Play(PipSound.MenuBack); return; }
            if (save.Seeds < price) { ctx.Audio.Play(PipSound.MenuBack); ctx.ShowToast("NOT ENOUGH SEEDS"); return; }
            save.Seeds -= price;
            save.Decor |= 1 << index;
            ctx.Audio.Play(PipSound.Buy);
            ctx.ShowToast($"BOUGHT THE {name}");
            Console.WriteLine($"[pip] bought decoration {name}");
            ctx.Persist();
        }

        /// <summary>The Mossy Inn: pack a power-up to wear at the start of the next level.</summary>
        public static List<PipMenuItem> Inn(PipContext ctx)
        {
            var list = new List<PipMenuItem>();
            foreach (var power in new[] { PipPower.Cape, PipPower.Burr, PipPower.Helm, PipPower.Firefly })
            {
                var p = power;
                var info = PipPowers.Info(p);
                bool packed = ctx.Save.InnPower == (int)p;
                list.Add(new PipMenuItem(info.Name, () => PackPower(ctx, p), packed ? "PACKED" : $"{PipOverworld.InnPrice} SEEDS")
                    { Detail = info.Text + "  You start your next level wearing it." });
            }
            list.Add(new PipMenuItem("LEAVE", () => Close(ctx)));
            return list;
        }

        public static void PackPower(PipContext ctx, PipPower p)
        {
            var save = ctx.Save;
            if (save.InnPower == (int)p) { ctx.Audio.Play(PipSound.MenuBack); return; }
            if (save.Seeds < PipOverworld.InnPrice) { ctx.Audio.Play(PipSound.MenuBack); ctx.ShowToast("NOT ENOUGH SEEDS"); return; }
            save.Seeds -= PipOverworld.InnPrice;
            save.InnPower = (int)p;
            ctx.Audio.Play(PipSound.Buy);
            ctx.ShowToast($"{PipPowers.Info(p).Name} PACKED FOR THE NEXT LEVEL");
            Console.WriteLine($"[pip] inn packed {p}");
            ctx.Persist();
        }

        /// <summary>Buy a badge you do not own (if you can afford it), otherwise wear / take off.</summary>
        public static void ShopPick(PipContext ctx, PipBadge b)
        {
            var save = ctx.Save;
            if (!ModifierFlags.Has(save.BadgesOwned, b.Index) && b.EarnedIn != null)
            {
                ctx.Audio.Play(PipSound.MenuBack);
                ctx.ShowToast("WIN IT IN THE " + PipOverworld.SpotName(b.EarnedIn));
                return;
            }
            if (!ModifierFlags.Has(save.BadgesOwned, b.Index))
            {
                int owned = save.BadgesOwned, seeds = save.Seeds;
                if (ModifierFlags.TryPurchase(ref owned, ref seeds, b.Index, b.Price))
                {
                    save.BadgesOwned = owned;
                    save.Seeds = seeds;
                    if (PipBadges.CanWear(save.BadgesEquipped, b.Index)) save.BadgesEquipped |= 1 << b.Index;
                    ctx.Audio.Play(PipSound.Buy);
                    ctx.ShowToast($"BOUGHT {b.Name}");
                    ctx.Persist();
                }
                else { ctx.Audio.Play(PipSound.MenuBack); ctx.ShowToast("NOT ENOUGH SEEDS"); }
                return;
            }
            if (ModifierFlags.Has(save.BadgesEquipped, b.Index)) save.BadgesEquipped &= ~(1 << b.Index);
            else if (PipBadges.CanWear(save.BadgesEquipped, b.Index)) save.BadgesEquipped |= 1 << b.Index;
            else { ctx.Audio.Play(PipSound.MenuBack); ctx.ShowToast("NOT ENOUGH BADGE POINTS"); return; }
            ctx.Audio.Play(PipSound.MenuConfirm);
            ctx.Persist();
        }

        public static List<PipMenuItem> For(PipContext ctx, PipOverlay overlay) => overlay switch
        {
            PipOverlay.Pause => Pause(ctx),
            PipOverlay.Settings => Settings(ctx),
            PipOverlay.Controls => Controls(ctx),
            PipOverlay.Shop => Shop(ctx),
            PipOverlay.Inn => Inn(ctx),
            PipOverlay.Confirm => Confirm(ctx),
            _ => new List<PipMenuItem>(),
        };

        public static void Open(PipContext ctx, PipOverlay overlay)
        {
            if (overlay == PipOverlay.Settings) ctx.OverlayReturn = ctx.Overlay;
            ctx.Overlay = overlay;
            ctx.SubIndex = 0;
        }

        public static void Close(PipContext ctx)
        {
            ctx.Overlay = PipOverlay.None;
            ctx.OverlayReturn = PipOverlay.None;
            ctx.SubIndex = 0;
        }

        /// <summary>Back out of a sub-menu: controls -> settings -> wherever settings was opened from.</summary>
        public static void Back(PipContext ctx)
        {
            if (ctx.Overlay == PipOverlay.Controls) { ctx.Overlay = PipOverlay.Settings; ctx.SubIndex = 3; return; }
            if (ctx.Overlay == PipOverlay.Settings)
            {
                ctx.Overlay = ctx.OverlayReturn;
                ctx.OverlayReturn = PipOverlay.None;
                ctx.SubIndex = 0;
                return;
            }
            Close(ctx);
        }
    }
}
