using System;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Input.Rumble
{
    /// <summary>World singleton: this world's pending rumble and the last mixed motor values (also kept while output is
    /// blocked, so footage can draw a meter of what the pad would have felt).</summary>
    public struct RumbleComponent
    {
        public RumbleMixer Mixer;
        public float LastLow;
        public float LastHigh;
    }

    /// <summary>Where mixed motor values go. The default sends them to player one's pad.</summary>
    public interface IRumbleSink
    {
        void Send(float low, float high);
    }

    /// <summary>Sends to <see cref="Microsoft.Xna.Framework.Input.GamePad"/> player one, through <see cref="RumbleOutput"/>'s gate.</summary>
    public sealed class GamePadRumbleSink : IRumbleSink
    {
        public void Send(float low, float high)
        {
            try { Microsoft.Xna.Framework.Input.GamePad.SetVibration(PlayerIndex.One, low, high); }
            catch (Exception) { /* no pad / backend without rumble: nothing to do */ }
        }
    }

    /// <summary>
    /// Process-wide gate on the real controller. Rumble never reaches a pad while <see cref="Blocked"/> is set (autoplay
    /// and the test assembly set it) or while <see cref="InputDevices.Override"/> drives the input (a bot is playing).
    /// </summary>
    public static class RumbleOutput
    {
        public static bool Blocked { get; set; }

        public static bool CanVibrate(bool windowFocused) => CanVibrate(windowFocused, Blocked, InputDevices.Override != null);

        /// <summary>The rule itself: focused, not blocked, and no bot driving the input.</summary>
        public static bool CanVibrate(bool windowFocused, bool blocked, bool inputOverridden) => windowFocused && !blocked && !inputOverridden;
    }

    /// <summary>Game-side API: queue a request in this world (no-op until a <see cref="RumbleSystem"/> mixes it).</summary>
    public static class Rumble
    {
        /// <summary>Queues a request. Worlds without rumble state (no <see cref="Ensure"/>, no <see cref="RumbleSystem"/> yet)
        /// drop it: this is called from inside query loops, where creating the holder entity would break the enumeration.</summary>
        public static void Request(World world, RumbleRequest request)
        {
            foreach (var entity in world.Query<RumbleComponent>())
            {
                var state = world.GetComponent<RumbleComponent>(entity);
                if (state.Mixer == null) return;
                state.Mixer.Add(request);
                return; // the mixer is a reference: no write-back needed
            }
        }

        /// <summary>The last mixed values (0,0 when nothing ran yet).</summary>
        public static (float Low, float High) Last(World world)
        {
            foreach (var entity in world.Query<RumbleComponent>())
            {
                var state = world.GetComponent<RumbleComponent>(entity);
                return (state.LastLow, state.LastHigh);
            }
            return (0f, 0f);
        }

        /// <summary>Requests currently queued (tests, footage).</summary>
        public static int Pending(World world)
        {
            foreach (var entity in world.Query<RumbleComponent>())
                return world.GetComponent<RumbleComponent>(entity).Mixer?.Count ?? 0;
            return 0;
        }

        /// <summary>Creates the world's rumble state up front. Call when building the world: <see cref="Request"/> is often
        /// called inside a query loop, where creating the holder entity would break the enumeration.</summary>
        public static void Ensure(World world) => GetOrCreate(world);

        public static void Clear(World world)
        {
            foreach (var entity in world.Query<RumbleComponent>())
                world.GetComponent<RumbleComponent>(entity).Mixer?.Clear();
        }

        internal static (Entity, RumbleComponent) GetOrCreate(World world)
        {
            foreach (var entity in world.Query<RumbleComponent>())
            {
                var existing = world.GetComponent<RumbleComponent>(entity);
                if (existing.Mixer == null) { existing.Mixer = new RumbleMixer(); world.AddComponent(entity, existing); }
                return (entity, existing);
            }
            var holder = world.CreateEntity();
            var state = new RumbleComponent { Mixer = new RumbleMixer() };
            world.AddComponent(holder, state);
            return (holder, state);
        }
    }
}
