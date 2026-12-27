using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Bot "screens-audit": the "screens-all" tour with the readability audit on. One second into every front-end screen
    /// (and every 1.4 s of the in-run tour) it checks the frame just drawn and prints one line per finding:
    /// <c>[text-audit] t=12.3 screen=challenges size=1280x800 items=88 smallest=7.9 small=12 offframe=0 overlap=1</c>
    /// followed by <c>[text-audit]   small: "..."</c> lines. Record with --size 1280x800 (Steam Deck) to apply the rule there.
    /// </summary>
    public sealed class VectorAuditBot : IPlaytestBot
    {
        private const float FrontStart = .8f, PerScreen = 1.4f, AuditAt = 1.0f;
        private readonly VectorPlaytestBot _inner;
        private int _lastAudited = -1;
        private int _lastPlaySlot = -1;
        private static readonly float FrontEnd = FrontStart + VectorScreenTour.FrontEnd.Length * PerScreen + .4f;

        public VectorAuditBot(string scenario)
        {
            _inner = new VectorPlaytestBot("screens-all", scenario);
            UITextAudit.Enabled = true;
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            // Items recorded since the last update = the frame drawn after it.
            var items = UITextAudit.Flush();
            if (time < FrontEnd)
            {
                int index = (int)((time - FrontStart) / PerScreen);
                float on = time - FrontStart - index * PerScreen;
                if (index >= 0 && index < VectorScreenTour.FrontEnd.Length && index != _lastAudited && on >= AuditAt)
                {
                    _lastAudited = index;
                    Print(time, VectorScreenTour.FrontEnd[index], items);
                }
            }
            else
            {
                int slot = (int)((time - FrontEnd) / PerScreen);
                if (slot != _lastPlaySlot && (time - FrontEnd) - slot * PerScreen >= AuditAt)
                {
                    _lastPlaySlot = slot;
                    string state = ECS_Base.Mechanics.VectorArena.Systems.ArenaMetaSystem.IsHomeOpen(world) ? "home"
                        : ECS_Base.Mechanics.VectorArena.Systems.ArenaRunSystem.IsGameOver(world) ? "gameover"
                        : ECS_Base.Mechanics.VectorArena.Systems.ArenaPauseSystem.IsPaused(world) ? "pause"
                        : ECS_Base.Mechanics.VectorArena.Systems.ArenaProgressionSystem.IsUpgradeOpen(world) ? "levelup" : "play";
                    Print(time, $"play-{slot}-{state}", items);
                }
            }
            _inner.Step(world, time, deltaTime, input);
        }

        private static void Print(float time, string screen, System.Collections.Generic.List<UITextAudit.Item> items)
        {
            var report = UITextAudit.Analyze(items);
            float scale = RenderResolution.LastFrameScale;
            Console.WriteLine($"[text-audit] t={time:0.0} screen={screen} scale={scale:0.00} items={report.Count} smallest={report.SmallestCap:0.0} small={report.TooSmall.Count} under-comfort={report.BelowComfort.Count} offframe={report.OffFrame.Count} overlap={report.Overlaps.Count}");
            foreach (var text in report.TooSmall.Take(40))
            {
                float cap = items.Where(i => i.Text == text).Min(i => i.CapPixels);
                Console.WriteLine($"[text-audit]   small {cap:0.0}px: \"{Clip(text)}\"");
            }
            foreach (var text in report.OffFrame.Take(20)) Console.WriteLine($"[text-audit]   offframe: \"{Clip(text)}\"");
            foreach (var (a, b) in report.Overlaps.Take(20)) Console.WriteLine($"[text-audit]   overlap: \"{Clip(a)}\" / \"{Clip(b)}\"");
        }

        private static string Clip(string text)
        {
            text = (text ?? "").Replace('\n', ' ').Replace('"', '\'');
            return text.Length > 70 ? text.Substring(0, 70) + "..." : text;
        }
    }
}
