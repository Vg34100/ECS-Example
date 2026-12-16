using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Bots <c>front</c> and <c>shop</c> (footage of the front screens and the shop, 2026-12-15), driven with the
    /// virtual pad so the prompts show pad buttons: holds the title ~4 s, A; on the first-shift intake card holds ~3 s,
    /// A; on the hub walks down the workshop list, buys the first thing it can afford, then drops to START SHIFT and
    /// presses A. <c>front</c>: in the shift waits 2 s then ends it as a clock-out with sample numbers and holds the
    /// shift report. <c>shop</c>: in the shift steps next to the first shop ware, opens the shop (X), browses, buys
    /// (A) and leaves (B). Footage only: the run's numbers are written straight into the run component.
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private bool _frontEnded, _shopPlaced;
        private float _nextPadTap;
        private bool _hubBought;

        private void StepFront(World world, DigScreenComponent screen, float onScreen, BotInput input)
        {
            input.PadConnected = true;
            input.MousePosition = new Vector2(-50, -50); // pointer parked off-frame: no hover steals the pad's focus
            if (onScreen < 0.05f) _nextPadTap = 0f;
            switch (screen.Screen)
            {
                case DigScreen.Title:
                    if (screen.Intro) { if (screen.ScreenTime > 3.2f) Tap(input, onScreen, Buttons.A, 1f); break; }
                    if (onScreen > 4f) Tap(input, onScreen, Buttons.A, 1f);
                    break;
                case DigScreen.Hub:
                    var meta = DigMetaStore.Current;
                    if (meta.PendingCards != null && meta.PendingCards.Count > 0) { if (onScreen > 1.5f) Tap(input, onScreen, Buttons.A, 2f); break; }
                    StepHubPad(screen, meta, onScreen, input);
                    break;
                case DigScreen.Run:
                    if (_name == "shop") { StepShopPad(world, onScreen, input); break; }
                    if (onScreen > 2f && !_frontEnded) EndWithSampleReport(world);
                    break;
                default:
                    break; // hold the report for the still
            }
        }

        /// <summary>Hub with the pad: down through the list to the first affordable upgrade, A (buy), then down to
        /// START SHIFT and A.</summary>
        private void StepHubPad(DigScreenComponent screen, DigMetaState meta, float onScreen, BotInput input)
        {
            if (onScreen < 1.5f) return;
            int items = DigUpgrades.All.Count;
            int target = -1;
            for (int i = 0; i < items && !_hubBought; i++)
                if (DigShop.UpgradeOffer(meta, DigUpgrades.All[i]).CanBuy) { target = i; break; }
            if (target < 0 && !_hubBought) target = System.Math.Min(4, items - 1); // nothing affordable: browse a few rows
            if (!_hubBought && target >= 0)
            {
                if (screen.MenuIndex < target) Tap(input, onScreen, Buttons.DPadDown, 0.55f);
                else if (screen.MenuIndex == target && onScreen > _nextPadTap + 0.4f) { Tap(input, onScreen, Buttons.A, 1.2f); _hubBought = true; }
                return;
            }
            if (onScreen < _nextPadTap) return;
            if (screen.MenuIndex < items) Tap(input, onScreen, Buttons.DPadDown, 0.3f); // drops to START SHIFT after the list
            else if (screen.MenuIndex != DigMenus.HubStartIndex) Tap(input, onScreen, screen.MenuIndex < DigMenus.HubStartIndex ? Buttons.DPadRight : Buttons.DPadLeft, 0.4f);
            else Tap(input, onScreen, Buttons.A, 2f);
        }

        /// <summary>In-run shop with the pad: next to the first ware, X opens, down, A buys, down, A, up, B leaves.</summary>
        private void StepShopPad(World world, float t, BotInput input)
        {
            if (!_shopPlaced)
            {
                _shopPlaced = true;
                foreach (var e in world.Query<DigShopCounterComponent, PositionComponent>().ToList())
                {
                    // Just right of the counter (the keeper stands at its left), feet on the floor: (pos.X - 9, pos.Y - 2) below.
                    var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(world.GetComponent<ColliderComponent>(e).Bounds.Width + 11f, -4f);
                    foreach (var p in world.Query<DigPlayerComponent, PositionComponent>().ToList())
                    {
                        world.AddComponent(p, new PositionComponent(pos.X - 9f, pos.Y - 2f));
                        if (world.HasComponent<VelocityComponent>(p)) world.AddComponent(p, new VelocityComponent(0f, 0f));
                        break;
                    }
                    break;
                }
                return;
            }
            bool open = world.Query<UIModalStateComponent>().Any(e => world.GetComponent<UIModalStateComponent>(e) is { ScreenId: "Shop", IsOpen: true });
            if (t < 1.5f || t < _nextPadTap) return;
            if (t < 2.5f) { if (!open) Tap(input, t, Buttons.X, 0.5f); return; }
            if (!open) return;
            if (t < 3.2f) Tap(input, t, Buttons.DPadDown, 0.8f);
            else if (t < 4.0f) Tap(input, t, Buttons.A, 0.8f);
            else if (t < 4.8f) Tap(input, t, Buttons.DPadDown, 0.8f);
            else if (t < 5.6f) Tap(input, t, Buttons.A, 0.8f);
            else if (t < 6.4f) Tap(input, t, Buttons.DPadUp, 0.8f);
            else if (t > 8f) Tap(input, t, Buttons.B, 2f);
        }

        private void Tap(BotInput input, float now, Buttons button, float wait)
        {
            if (now < _nextPadTap) return;
            input.TapButton(button);
            _nextPadTap = now + wait;
        }

        private void EndWithSampleReport(World world)
        {
            _frontEnded = true;
            foreach (var e in world.Query<DigRunComponent>().ToList())
            {
                var run = world.GetComponent<DigRunComponent>(e);
                run.Outcome = DigRunOutcome.Extracted;
                run.GoldBanked = 236;
                run.IronBanked = 14;
                run.GoldLost = 0;
                run.Kills = 6;
                run.Time = 312f;
                run.MaxDepth = run.MaxDepth + 820f;
                run.LevelsDescended = 4;
                run.DepthBonusGold = 40;
                world.AddComponent(e, run);
            }
        }
    }
}
