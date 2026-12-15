using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Bot <c>front</c> (footage of the front screens, 2026-12-15): holds the title ~4 s, PLAY; on the first-shift
    /// intake card holds ~3 s then starts; holds the hub ~4 s with the pointer on an upgrade card, START SHIFT; in the
    /// shift waits 2 s then ends it as a clock-out with sample numbers, and holds the shift report. Footage only: the
    /// run's numbers are written straight into the run component.
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private bool _frontEnded;

        private void StepFront(World world, DigScreenComponent screen, float onScreen, BotInput input)
        {
            var style = DigFrontStyles.For(world, screen.Screen);
            switch (screen.Screen)
            {
                case DigScreen.Title:
                    if (screen.Intro)
                    {
                        input.MousePosition = DigMenus.IntroButton.Center.ToVector2();
                        if (screen.ScreenTime > 3.2f && ((int)(onScreen * 4)) % 4 == 0) input.Tap(Keys.Enter);
                        break;
                    }
                    input.MousePosition = DigMenus.Row(DigScreen.Title, 0, style).Center.ToVector2() + new Vector2(0, (int)(onScreen * 2) % 2);
                    if (onScreen > 4f && ((int)(onScreen * 4)) % 4 == 0) input.Tap(Keys.Enter);
                    break;
                case DigScreen.Hub:
                    var meta = DigMetaStore.Current;
                    if (meta.PendingCards != null && meta.PendingCards.Count > 0)
                    {
                        input.MousePosition = DigMenus.CardButton.Center.ToVector2();
                        if (onScreen > 1.5f && ((int)(onScreen * 2)) % 2 == 0) input.Tap(Keys.Enter);
                        break;
                    }
                    input.MousePosition = DigMenus.Row(DigScreen.Hub, 1, style).Center.ToVector2() + new Vector2(0, (int)(onScreen * 2) % 2);
                    if (onScreen > 4.5f) input.Click(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, style).Center.ToVector2());
                    break;
                case DigScreen.Run:
                    if (onScreen > 2f && !_frontEnded)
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
                    break;
                default:
                    input.MousePosition = DigMenus.Row(screen.Screen, 0, style).Center.ToVector2();
                    break; // hold the report for the still
            }
        }
    }
}
