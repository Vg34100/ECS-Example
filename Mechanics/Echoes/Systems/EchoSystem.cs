using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Echoes.Systems
{
    /// <summary>
    /// Echoes: a recorder samples an entity's position and aim at fixed steps (plus the fire events the game reports);
    /// a spawner turns the last N seconds into an echo entity every N seconds; each echo replays its frames exactly
    /// (same path, same shots, through the game's fire callback with a damage multiplier; silent echoes only move), loops
    /// a set number of times (or until removed) and is removed. Echoes can also be earned instead of timed
    /// (<see cref="EchoChargeComponent"/>, <see cref="AddCharge"/>, <see cref="Shatter"/>), and given a damaging body
    /// (<see cref="EchoHullComponent"/>, <see cref="EchoHullSystem"/>). Echoes have only a position and their playback: the game adds visuals in the spawn callback, and
    /// they can neither be hit nor deal contact damage unless the game gives them those components.
    /// </summary>
    public class EchoSystem
    {
        private const float Epsilon = 1e-4f;
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Entity, Vector2> _aimOf;
        private readonly Action<World, Entity, RecordedFrame, float> _onFire;
        private readonly Action<World, Entity, Entity> _onSpawned;

        /// <param name="isSuspended">True while gameplay is paused (menus): nothing records, spawns or replays.</param>
        /// <param name="aimOf">The recorded entity's aim direction.</param>
        /// <param name="onFire">An echo fires: (world, echo, frame with FireMask, damage multiplier).</param>
        /// <param name="onSpawned">Optional: (world, echo, source) right after an echo is created.</param>
        public EchoSystem(Func<World, bool> isSuspended, Func<World, Entity, Vector2> aimOf,
            Action<World, Entity, RecordedFrame, float> onFire, Action<World, Entity, Entity> onSpawned = null)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _aimOf = aimOf ?? ((_, _) => Vector2.UnitX);
            _onFire = onFire;
            _onSpawned = onSpawned;
        }

        /// <summary>Reports that <paramref name="entity"/> fired fire slot <paramref name="slot"/> (0-30) this step.</summary>
        public static void MarkFire(World world, Entity entity, int slot)
        {
            if (entity == null || !world.TryGetComponent<MotionRecorderComponent>(entity, out var recorder)) return;
            recorder.PendingFireMask |= 1 << slot;
            world.AddComponent(entity, recorder);
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            foreach (var entity in world.Query<MotionRecorderComponent, PositionComponent>().ToList())
            {
                var recorder = world.GetComponent<MotionRecorderComponent>(entity);
                Record(ref recorder, world.GetComponent<PositionComponent>(entity).Value, _aimOf(world, entity), deltaTime);
                world.AddComponent(entity, recorder);
            }
            foreach (var source in world.Query<EchoSpawnerComponent, MotionRecorderComponent>().ToList())
            {
                var spawner = world.GetComponent<EchoSpawnerComponent>(source);
                if (spawner.Interval > 0f)
                {
                    spawner.Timer += deltaTime;
                    if (spawner.Timer >= spawner.Interval - Epsilon)
                    {
                        spawner.Timer = Math.Max(0f, spawner.Timer - spawner.Interval);
                        var echo = Spawn(world, source, world.GetComponent<MotionRecorderComponent>(source), ref spawner);
                        if (echo != null) _onSpawned?.Invoke(world, echo, source);
                    }
                }
                if (world.TryGetComponent<EchoChargeComponent>(source, out var charge) && charge.Threshold > 0f &&
                    charge.Charge >= charge.Threshold - Epsilon && LiveCount(world, source.Id) < spawner.MaxEchoes)
                {
                    var echo = Spawn(world, source, world.GetComponent<MotionRecorderComponent>(source), ref spawner);
                    if (echo != null)
                    {
                        charge.Charge = 0f;
                        world.AddComponent(source, charge);
                        _onSpawned?.Invoke(world, echo, source);
                    }
                }
                world.AddComponent(source, spawner);
            }
            foreach (var echo in world.Query<EchoPlaybackComponent, PositionComponent>().ToList())
            {
                var playback = world.GetComponent<EchoPlaybackComponent>(echo);
                var fired = new List<RecordedFrame>();
                bool alive = Advance(ref playback, deltaTime, fired, out Vector2 position);
                if (!alive) { world.RemoveEntity(echo); continue; }
                world.AddComponent(echo, playback);
                var p = world.GetComponent<PositionComponent>(echo);
                p.Value = position;
                world.AddComponent(echo, p);
                if (!playback.Silent)
                    foreach (var frame in fired) _onFire?.Invoke(world, echo, frame, playback.DamageMultiplier);
            }
        }

        /// <summary>Accumulates time and writes one frame per elapsed sample interval (pure; tests drive it).</summary>
        public static void Record(ref MotionRecorderComponent recorder, Vector2 position, Vector2 aim, float deltaTime)
        {
            recorder.Frames ??= new List<RecordedFrame>();
            if (recorder.SampleInterval <= 0f) return;
            recorder.Accumulator += deltaTime;
            while (recorder.Accumulator >= recorder.SampleInterval - Epsilon)
            {
                recorder.Accumulator = Math.Max(0f, recorder.Accumulator - recorder.SampleInterval);
                recorder.Frames.Add(new RecordedFrame(position, aim, recorder.PendingFireMask));
                recorder.PendingFireMask = 0;
                if (recorder.Capacity > 0 && recorder.Frames.Count > recorder.Capacity) recorder.Frames.RemoveAt(0);
            }
        }

        /// <summary>
        /// Creates an echo of the last <see cref="EchoSpawnerComponent.ReplayLength"/> seconds of <paramref name="recorder"/>,
        /// retiring the oldest echo of this source if the cap is reached. Null when there is nothing to replay.
        /// </summary>
        public static Entity Spawn(World world, Entity source, MotionRecorderComponent recorder, ref EchoSpawnerComponent spawner)
        {
            if (recorder.Frames == null || recorder.Frames.Count < 2 || spawner.MaxEchoes <= 0) return null;
            int count = Math.Min(recorder.Frames.Count, (int)Math.Round(spawner.ReplayLength / recorder.SampleInterval));
            var frames = recorder.Frames.GetRange(recorder.Frames.Count - count, count).ToArray();
            var mine = world.Query<EchoPlaybackComponent>()
                .Where(e => world.GetComponent<EchoPlaybackComponent>(e).SourceId == source.Id)
                .OrderBy(e => world.GetComponent<EchoPlaybackComponent>(e).Sequence).ToList();
            for (int i = 0; i <= mine.Count - spawner.MaxEchoes; i++) world.RemoveEntity(mine[i]);
            var echo = world.CreateEntity();
            world.AddComponent(echo, new PositionComponent(frames[0].Position.X, frames[0].Position.Y));
            world.AddComponent(echo, new EchoPlaybackComponent
            {
                Frames = frames,
                SampleInterval = recorder.SampleInterval,
                LoopsLeft = spawner.Loops > 0 ? spawner.Loops : int.MaxValue,
                DamageMultiplier = spawner.DamageMultiplier,
                Silent = spawner.Silent,
                SourceId = source.Id,
                Sequence = spawner.Spawned++,
                Aim = frames[0].Aim
            });
            return echo;
        }

        /// <summary>
        /// One playback step: frames due at the current time are emitted (their fire masks go to <paramref name="fired"/>),
        /// the position is interpolated, then time moves on. At the end of the recording the echo loops or finishes
        /// (returns false). With the recording's own step size, playback emits exactly one frame per step.
        /// </summary>
        public static bool Advance(ref EchoPlaybackComponent playback, float deltaTime, List<RecordedFrame> fired, out Vector2 position)
        {
            position = Vector2.Zero;
            var frames = playback.Frames;
            if (frames == null || frames.Length == 0 || playback.SampleInterval <= 0f) return false;
            if (playback.NextFrame >= frames.Length)
            {
                playback.LoopsLeft--;
                if (playback.LoopsLeft <= 0) return false;
                playback.Time = Math.Max(0f, playback.Time - playback.Duration);
                playback.NextFrame = 0;
            }
            while (playback.NextFrame < frames.Length && playback.NextFrame * playback.SampleInterval <= playback.Time + Epsilon)
            {
                if (frames[playback.NextFrame].FireMask != 0) fired?.Add(frames[playback.NextFrame]);
                playback.NextFrame++;
            }
            float index = playback.Time / playback.SampleInterval;
            int a = Math.Clamp((int)MathF.Floor(index + Epsilon), 0, frames.Length - 1);
            int b = Math.Min(a + 1, frames.Length - 1);
            float t = Math.Clamp(index - a, 0f, 1f);
            if (t < Epsilon) t = 0f;
            position = Vector2.Lerp(frames[a].Position, frames[b].Position, t);
            playback.Aim = frames[a].Aim;
            playback.Time += deltaTime;
            return true;
        }

        /// <summary>Live echoes of <paramref name="sourceId"/>.</summary>
        public static int LiveCount(World world, int sourceId) =>
            world.Query<EchoPlaybackComponent>().Count(e => world.GetComponent<EchoPlaybackComponent>(e).SourceId == sourceId);

        /// <summary>
        /// Adds charge toward the next earned echo (capped at the threshold). Ignored while the source is at its echo cap,
        /// so charge cannot be banked behind a live echo. Returns the charge after the change.
        /// </summary>
        public static float AddCharge(World world, Entity source, float amount)
        {
            if (source == null || !world.TryGetComponent<EchoChargeComponent>(source, out var charge)) return 0f;
            int cap = world.TryGetComponent<EchoSpawnerComponent>(source, out var spawner) ? spawner.MaxEchoes : 1;
            if (LiveCount(world, source.Id) >= cap) return charge.Charge;
            charge.Charge = Math.Clamp(charge.Charge + amount, 0f, charge.Threshold);
            world.AddComponent(source, charge);
            return charge.Charge;
        }

        /// <summary>Removes the source's echoes and empties its charge (e.g. the source was hit). Returns the echoes removed.</summary>
        public static int Shatter(World world, Entity source)
        {
            if (source == null) return 0;
            if (world.TryGetComponent<EchoChargeComponent>(source, out var charge))
            {
                charge.Charge = 0f;
                world.AddComponent(source, charge);
            }
            return ClearEchoes(world, source.Id);
        }

        /// <summary>Removes every echo of <paramref name="sourceId"/> (or all echoes when negative).</summary>
        public static int ClearEchoes(World world, int sourceId = -1)
        {
            var echoes = world.Query<EchoPlaybackComponent>()
                .Where(e => sourceId < 0 || world.GetComponent<EchoPlaybackComponent>(e).SourceId == sourceId).ToList();
            foreach (var echo in echoes) world.RemoveEntity(echo);
            return echoes.Count;
        }
    }
}
