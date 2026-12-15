using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What the HUD may show this frame (see <see cref="DigAidRules"/>).</summary>
    public readonly struct DigAidView
    {
        /// <summary>Dev view: everything, everywhere.</summary>
        public readonly bool All;
        /// <summary>A scanner ping is showing.</summary>
        public readonly bool Pinging;
        /// <summary>Range of the ping (px; 0 = no ping).</summary>
        public readonly float PingRange;
        /// <summary>Passive compass (SCANNER rank 3): LIFT and RELIC arrows always.</summary>
        public readonly bool Compass;

        public DigAidView(bool all, bool pinging, float pingRange, bool compass)
        {
            All = all; Pinging = pinging; PingRange = pingRange; Compass = compass;
        }

        public static DigAidView For(in DigPlayerComponent player, bool all) =>
            new DigAidView(all, player.ScanTimer > 0f, player.ScanTimer > 0f ? player.ScanRange : 0f,
                player.ScanCompass && DigLicenses.Allows(player.Licenses, DigToolType.Scanner));

        /// <summary>Pocket value tags / arrows: only from a ping (or the dev view). Range in px (0 = none).</summary>
        public float PocketRange => All ? DigAidRules.DevRange : Pinging ? PingRange : 0f;

        /// <summary>Creature blips: only from a ping (or the dev view).</summary>
        public float CreatureRange => PocketRange;

        public bool ShowRelic(float distance) => All || Pinging || Compass || distance <= DigAidRules.SightRange;

        public bool ShowNest(float distance) => All || (Pinging && distance <= PingRange) || distance <= DigAidRules.SightRange;

        /// <summary>The lift: when there is a reason to go (objective done, relic in hand, quota met), when close, from a
        /// ping in range, or always with the compass.</summary>
        public bool ShowLift(float distance, bool reasonToGo) =>
            All || Compass || reasonToGo || distance <= DigAidRules.LiftNearRange || (Pinging && distance <= PingRange);
    }

    /// <summary>
    /// The SCANNER (2026-12-15): a ping on its own key (DigControls.Scan) that shows nearby ore pockets, creatures and
    /// the relic's direction for a few seconds, then cools down. Numbers by rank in <see cref="DigToolTuning.Scanner"/>.
    /// Also owns the dev "all aids" view (F4 / scenario <c>aids:all</c>, DevMode only).
    /// </summary>
    public static class DigScanner
    {
        /// <summary>Session flag for the dev view (F4 / <c>aids:all</c>); only honoured while <see cref="DevMode.Enabled"/>.</summary>
        public static bool DevShowAll { get; set; }

        public const Keys DevToggleKey = Keys.F4;

        public static bool ShowAll => DevMode.Enabled && DevShowAll;

        public static DigAidView View(in DigPlayerComponent player) => DigAidView.For(player, ShowAll);

        /// <summary>Starts a ping if the scanner is ready. False (and nothing changes) while it cools down.</summary>
        public static bool TryPing(World world, ref DigPlayerComponent player, Vector2 at)
        {
            if (player.ScanCooldown > 0f) return false;
            player.ScanTimer = player.ScanDuration;
            player.ScanCooldown = player.ScanCooldownTime;
            if (world != null) Console.WriteLine($"[dig-scan] ping at {at.X:0},{at.Y:0} range {player.ScanRange:0} for {player.ScanDuration:0.0}s");
            return true;
        }

        /// <summary>0..1 through the ping ring's growth (1 = done or no ping).</summary>
        public static float RingProgress(in DigPlayerComponent player)
        {
            if (player.ScanTimer <= 0f) return 1f;
            float since = player.ScanDuration - player.ScanTimer;
            return Math.Clamp(since / DigAidRules.PingRingTime, 0f, 1f);
        }
    }

    /// <summary>F4 (dev builds only) toggles the "all aids" view for footage and playtests.</summary>
    public class DigAidsDevToggleSystem
    {
        private KeyboardState _previous;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            if (DevMode.Enabled && keyboard.IsKeyDown(DigScanner.DevToggleKey) && _previous.IsKeyUp(DigScanner.DevToggleKey))
            {
                DigScanner.DevShowAll = !DigScanner.DevShowAll;
                DigFeedbackUtils.Announce(world, DigScanner.DevShowAll ? "DEV: ALL AIDS ON" : "DEV: ALL AIDS OFF");
            }
            _previous = keyboard;
        }
    }
}
