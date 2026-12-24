using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Fishing.Data
{
    /// <summary>The player's input for one fishing step (the game maps its buttons onto this).</summary>
    public struct FishingInput
    {
        /// <summary>The one fishing button is held (charge, reel).</summary>
        public bool Held;
        /// <summary>The fishing button went down this step (strike).</summary>
        public bool Pressed;
        /// <summary>-1 aim lower, 1 aim higher.</summary>
        public float Aim;
    }

    /// <summary>
    /// A side-view fishing minigame, pure logic (no drawing, no input devices, no statics; dt-driven, seeded by the
    /// caller's Random). One button:
    ///   AIM with up/down, HOLD to charge the power meter (it swings up and down), RELEASE to cast: the lure flies an
    ///   arc and lands in the water (or not). Fish shadows wander; one that notices the lure swims up, NIBBLES 1-3 times
    ///   (the bobber dips), then BITES (a deep dip): PRESS within the hook window. Pressing on a nibble is too early and
    ///   scares it off; pressing with nothing biting twitches the lure toward you (fish nearby notice it; twitch it all
    ///   the way in to cast again).
    ///   REEL FIGHT: HOLD to reel the fish in. Reeling raises the line tension; the fish pulls in bursts, each warned by
    ///   a tell. Tension over the limit for a moment = the line snaps; too slack for too long = it gets away; reeled all
    ///   the way in = caught.
    /// </summary>
    public sealed class FishingSession
    {
        public FishingWater Water { get; }
        public FishingTuning Tuning { get; }
        public Vector2 RodTip { get; private set; }
        public int Facing { get; private set; }
        public IReadOnlyList<FishPoolEntry> Pool { get; }
        private readonly Random _rng;

        public FishingState State { get; private set; } = FishingState.Aiming;
        public FishingLoss Loss { get; private set; }
        public FishingEvents Events { get; private set; }
        public float StateTime { get; private set; }

        public float AimDegrees { get; private set; }
        /// <summary>0..1 power while charging (swings), the cast power after release.</summary>
        public float Power { get; private set; }
        private float _charge;

        public Vector2 Lure { get; private set; }
        private Vector2 _lureVelocity;
        /// <summary>0..1 how far the bobber is pulled under (nibbles, bites, the fight).</summary>
        public float Dip { get; private set; }

        public List<FishShadow> Fish { get; } = new List<FishShadow>();
        public FishShadow Hooked { get; private set; }
        private float _respawn;
        private int _missing;

        public float Tension { get; private set; }
        public FightPhase Fight { get; private set; }
        public float FightTimer { get; private set; }
        /// <summary>0..1 how close the line is to snapping (time over the limit).</summary>
        public float Snap01 => Tuning.SnapSeconds <= 0f ? 0f : Math.Clamp(_over / Tuning.SnapSeconds, 0f, 1f);
        /// <summary>0..1 how close a slack line is to losing the fish.</summary>
        public float Slack01 => Tuning.SlackSeconds <= 0f ? 0f : Math.Clamp(_slack / Tuning.SlackSeconds, 0f, 1f);
        private float _over, _slack;
        /// <summary>Distance at the hook (0..1 of where the fight started) for meters.</summary>
        public float Distance01 { get; private set; }
        private float _fightStart = 1f;

        public FishSpecies CaughtSpecies { get; private set; }
        public float CaughtSize { get; private set; }

        public FishingSession(FishingWater water, Vector2 rodTip, int facing, FishingTuning tuning, IReadOnlyList<FishPoolEntry> pool, Random rng)
        {
            Water = water ?? throw new ArgumentNullException(nameof(water));
            Tuning = tuning ?? new FishingTuning();
            Pool = pool ?? Array.Empty<FishPoolEntry>();
            _rng = rng ?? new Random(1);
            RodTip = rodTip;
            Facing = facing < 0 ? -1 : 1;
            AimDegrees = Tuning.AimStartDegrees;
            for (int i = 0; i < Tuning.FishCount; i++) SpawnFish();
        }

        /// <summary>The rod moved (the angler stands somewhere else).</summary>
        public void SetRod(Vector2 rodTip, int facing) { RodTip = rodTip; Facing = facing < 0 ? -1 : 1; }

        /// <summary>The point at the water's edge fish are reeled toward.</summary>
        public Vector2 ReelPoint => new Vector2(Math.Clamp(RodTip.X, Water.Left + 2f, Water.Right - 2f), Water.Surface + 4f);

        public bool LureOut => State is FishingState.Flying or FishingState.Waiting or FishingState.Hooked;

        /// <summary>Back to aiming after a result (or to cancel a cast).</summary>
        public void Reset()
        {
            if (Hooked != null) { Hooked.Mood = FishMood.Gone; Hooked = null; }
            State = FishingState.Aiming;
            Loss = FishingLoss.None;
            StateTime = 0f;
            Power = 0f;
            Dip = 0f;
            Tension = 0f;
            _over = _slack = 0f;
            CaughtSpecies = null;
            foreach (var f in Fish) if (f.Mood is FishMood.Approach or FishMood.Nibble or FishMood.Bite) StartFlee(f);
        }

        // ------------------------------------------------------------------ step

        public void Step(float dt, FishingInput input)
        {
            Events = FishingEvents.None;
            if (dt <= 0f) return;
            StateTime += dt;
            switch (State)
            {
                case FishingState.Aiming:
                    AimDegrees = Math.Clamp(AimDegrees + input.Aim * Tuning.AimDegreesPerSecond * dt, Tuning.AimMinDegrees, Tuning.AimMaxDegrees);
                    if (input.Pressed) { SetState(FishingState.Charging); _charge = 0f; Power = 0f; }
                    break;
                case FishingState.Charging:
                    AimDegrees = Math.Clamp(AimDegrees + input.Aim * Tuning.AimDegreesPerSecond * dt, Tuning.AimMinDegrees, Tuning.AimMaxDegrees);
                    _charge += dt / Math.Max(.05f, Tuning.ChargeSeconds);
                    Power = PingPong(_charge);
                    if (!input.Held) Cast();
                    break;
                case FishingState.Flying: Fly(dt); break;
                case FishingState.Waiting: Wait(dt, input); break;
                case FishingState.Hooked: FightStep(dt, input); break;
            }
            Dip = State == FishingState.Hooked ? .6f + Tension * .4f : Math.Max(0f, Dip - dt * 2.5f);
            if (State == FishingState.Waiting && Hooked == null)
                foreach (var f in Fish) if (f.Mood == FishMood.Bite) Dip = 1f;
            StepFish(dt);
        }

        private void SetState(FishingState s) { State = s; StateTime = 0f; }

        private static float PingPong(float t)
        {
            t %= 2f;
            return t <= 1f ? t : 2f - t;
        }

        /// <summary>Launch velocity for an aim and power (also used for the aim preview).</summary>
        public Vector2 LaunchVelocity(float power)
        {
            float speed = MathHelper.Lerp(Tuning.CastMinSpeed, Tuning.CastMaxSpeed, Math.Clamp(power, 0f, 1f));
            float a = MathHelper.ToRadians(AimDegrees);
            return new Vector2(Facing * MathF.Cos(a), -MathF.Sin(a)) * speed;
        }

        /// <summary>Points along the arc a cast at <paramref name="power"/> would fly (stops at the surface or a wall).</summary>
        public List<Vector2> Trajectory(float power, int count, float stepSeconds)
        {
            var points = new List<Vector2>(count);
            var p = RodTip;
            var v = LaunchVelocity(power);
            for (int i = 0; i < count; i++)
            {
                v.Y += Tuning.Gravity * stepSeconds;
                p += v * stepSeconds;
                points.Add(p);
                if (p.Y >= Water.Surface || Water.IsBlocked(p)) break;
            }
            return points;
        }

        private void Cast()
        {
            Lure = RodTip;
            _lureVelocity = LaunchVelocity(Power);
            SetState(FishingState.Flying);
            Events |= FishingEvents.Cast;
        }

        private void Fly(float dt)
        {
            // Small sub-steps so a fast lure can't skip through a thin wall.
            int steps = Math.Max(1, (int)MathF.Ceiling(_lureVelocity.Length() * dt / 4f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _lureVelocity.Y += Tuning.Gravity * h;
                var next = Lure + _lureVelocity * h;
                if (next.Y >= Water.Surface)
                {
                    var landing = new Vector2(next.X, Water.Surface);
                    if (Water.IsWater(landing + new Vector2(0, 3f)) && !Water.IsBlocked(landing - new Vector2(0, 2f)))
                    {
                        Lure = landing;
                        SetState(FishingState.Waiting);
                        Dip = .5f;
                        Events |= FishingEvents.Splash;
                    }
                    else Miss(landing);
                    return;
                }
                if (Water.IsBlocked(next)) { Miss(Lure); return; }
                Lure = next;
            }
            if (StateTime > Tuning.MaxFlightSeconds) Miss(Lure);
        }

        private void Miss(Vector2 at)
        {
            Lure = at;
            Loss = FishingLoss.MissedWater;
            SetState(FishingState.Lost);
            Events |= FishingEvents.MissedWater;
        }

        private FishShadow Engaged()
        {
            foreach (var f in Fish) if (f.Mood is FishMood.Approach or FishMood.Nibble or FishMood.Bite) return f;
            return null;
        }

        private void Wait(float dt, FishingInput input)
        {
            var engaged = Engaged();
            if (input.Pressed)
            {
                if (engaged != null && engaged.Mood == FishMood.Bite) { HookFish(engaged); return; }
                if (engaged != null && engaged.Mood == FishMood.Nibble)
                {
                    StartFlee(engaged);
                    Events |= FishingEvents.TooEarly;
                    return;
                }
                // Nothing biting: twitch the lure toward you; fish around it notice.
                var reel = ReelPoint;
                float dx = reel.X - Lure.X;
                float step = Math.Min(Math.Abs(dx), Tuning.TwitchDistance) * Math.Sign(dx);
                Lure = new Vector2(Lure.X + step, Water.Surface);
                Dip = Math.Max(Dip, .35f);
                Events |= FishingEvents.Twitch;
                if (Math.Abs(reel.X - Lure.X) < 6f || !Water.IsWater(Lure + new Vector2(0, 3f)))
                {
                    if (engaged != null) StartFlee(engaged);
                    Events |= FishingEvents.ReeledIn;
                    SetState(FishingState.Aiming);
                    return;
                }
                foreach (var f in Fish)
                    if (f.Mood == FishMood.Wander && f.Ignore <= 0f && Vector2.Distance(f.Position, Lure) < NoticeRadius(f) * Tuning.TwitchNoticeScale)
                    {
                        if (Engaged() == null) StartApproach(f);
                    }
                return;
            }
            if (engaged != null) return;
            foreach (var f in Fish)
            {
                if (f.Mood != FishMood.Wander || f.Ignore > 0f) continue;
                if (Vector2.Distance(f.Position, Lure) > NoticeRadius(f)) continue;
                if (_rng.NextDouble() < Tuning.NoticePerSecond * dt) { StartApproach(f); break; }
            }
        }

        private float NoticeRadius(FishShadow f) => Tuning.NoticeRadius * (1f - f.Species.Wariness * .5f);

        private void StartApproach(FishShadow f)
        {
            f.Mood = FishMood.Approach;
            f.Timer = 0f;
        }

        private void StartFlee(FishShadow f)
        {
            f.Mood = FishMood.Flee;
            f.Timer = 1.4f;
            f.Ignore = Tuning.FleeIgnoreSeconds;
            var away = f.Position - Lure;
            if (away.LengthSquared() < 1f) away = new Vector2(-Facing, 0f);
            away.Normalize();
            f.Target = ClampToWater(f.Position + away * 90f + new Vector2(0, 10f));
        }

        private void HookFish(FishShadow f)
        {
            Hooked = f;
            f.Mood = FishMood.Hooked;
            Tension = Tuning.StartTension;
            _over = _slack = 0f;
            Fight = FightPhase.Calm;
            FightTimer = NextCalm(f.Species);
            _fightStart = Math.Max(Tuning.CatchDistance + 1f, Vector2.Distance(f.Position, ReelPoint));
            Distance01 = 1f;
            SetState(FishingState.Hooked);
            Events |= FishingEvents.Hooked;
        }

        private float NextCalm(FishSpecies s)
        {
            float mean = 1f / Math.Max(.05f, s.BurstsPerSecond);
            return mean * (.5f + (float)_rng.NextDouble());
        }

        private void FightStep(float dt, FishingInput input)
        {
            var f = Hooked;
            var s = f.Species;
            bool reeling = input.Held;
            FightTimer -= dt;
            if (FightTimer <= 0f)
            {
                switch (Fight)
                {
                    case FightPhase.Calm: Fight = FightPhase.Tell; FightTimer = Tuning.BurstTellSeconds; Events |= FishingEvents.BurstTell; break;
                    case FightPhase.Tell: Fight = FightPhase.Burst; FightTimer = s.BurstSeconds * (.8f + (float)_rng.NextDouble() * .4f); Events |= FishingEvents.Burst; break;
                    default: Fight = FightPhase.Calm; FightTimer = NextCalm(s); break;
                }
            }
            bool burst = Fight == FightPhase.Burst;
            float line = Math.Max(.1f, Tuning.LineStrength);
            float rise = 0f;
            if (reeling) rise += Tuning.TensionReel;
            if (burst) rise += (reeling ? Tuning.TensionBurstReeling : Tuning.TensionBurstIdle) * (.4f + s.Strength);
            if (rise > 0f) Tension += rise / line * dt;
            if (!reeling && !burst) Tension -= Tuning.TensionDecay * dt;
            Tension = Math.Clamp(Tension, 0f, 1.25f);

            // Where the fish goes: reeled toward the edge, pulled away in bursts, otherwise drifting a little.
            var reel = ReelPoint;
            var toReel = reel - f.Position;
            float d = toReel.Length();
            var dir = d > .01f ? toReel / d : Vector2.Zero;
            if (reeling && !burst) f.Position += dir * Tuning.ReelSpeed * dt;
            else if (reeling) f.Position += dir * Tuning.ReelSpeed * .25f * dt;
            if (burst) f.Position -= dir * Tuning.BurstPull * s.Strength * dt;
            f.Position = ClampToWater(f.Position);
            if (Math.Abs(dir.X) > .1f) f.Facing = burst ? (dir.X > 0 ? -1 : 1) : (dir.X > 0 ? 1 : -1);
            Lure = new Vector2(f.Position.X, Water.Surface);
            d = Vector2.Distance(f.Position, reel);
            Distance01 = Math.Clamp((d - Tuning.CatchDistance) / Math.Max(1f, _fightStart - Tuning.CatchDistance), 0f, 1f);

            if (Tension >= 1f) _over += dt; else _over = Math.Max(0f, _over - dt * 2f);
            if (Tension < Tuning.SlackLevel) _slack += dt; else _slack = 0f;

            if (_over >= Tuning.SnapSeconds) { LoseFish(FishingLoss.Snapped, FishingEvents.Snapped); return; }
            if (_slack >= Tuning.SlackSeconds) { LoseFish(FishingLoss.Escaped, FishingEvents.Escaped); return; }
            if (d <= Tuning.CatchDistance)
            {
                CaughtSpecies = s;
                CaughtSize = f.Size;
                f.Mood = FishMood.Gone;
                Hooked = null;
                _missing++;
                SetState(FishingState.Caught);
                Events |= FishingEvents.Caught;
            }
        }

        private void LoseFish(FishingLoss loss, FishingEvents e)
        {
            var f = Hooked;
            Hooked = null;
            StartFlee(f);
            f.Ignore = 9999f; // that one won't bite again this session
            Loss = loss;
            SetState(FishingState.Lost);
            Events |= e;
        }

        // ------------------------------------------------------------------ fish

        private void StepFish(float dt)
        {
            for (int i = Fish.Count - 1; i >= 0; i--)
            {
                var f = Fish[i];
                if (f.Mood == FishMood.Gone) { Fish.RemoveAt(i); continue; }
                if (f.Ignore > 0f && f.Ignore < 9000f) f.Ignore -= dt;
                switch (f.Mood)
                {
                    case FishMood.Wander:
                        f.Timer -= dt;
                        if (f.Timer <= 0f || Vector2.Distance(f.Position, f.Target) < 3f)
                        {
                            f.Target = RandomWaterPoint();
                            f.Timer = 2f + (float)_rng.NextDouble() * 3f;
                        }
                        MoveToward(f, f.Target, f.Species.Speed * .35f, dt);
                        break;
                    case FishMood.Approach:
                    {
                        if (State != FishingState.Waiting) { StartFlee(f); break; }
                        var bait = Lure + new Vector2(0, 6f);
                        MoveToward(f, bait, f.Species.Speed * .9f, dt);
                        if (Vector2.Distance(f.Position, bait) <= Tuning.BiteDistance)
                        {
                            f.Mood = FishMood.Nibble;
                            f.NibblesLeft = _rng.Next(Tuning.MinNibbles, Tuning.MaxNibbles + 1);
                            f.Timer = NibbleGap();
                        }
                        break;
                    }
                    case FishMood.Nibble:
                        if (State != FishingState.Waiting) { StartFlee(f); break; }
                        f.Timer -= dt;
                        if (f.Timer > 0f) break;
                        if (f.NibblesLeft > 0)
                        {
                            f.NibblesLeft--;
                            Dip = Math.Max(Dip, .45f);
                            Events |= FishingEvents.Nibble;
                            f.Timer = NibbleGap();
                        }
                        else
                        {
                            f.Mood = FishMood.Bite;
                            f.Timer = f.Species.HookWindow;
                            Events |= FishingEvents.Bite;
                        }
                        break;
                    case FishMood.Bite:
                        if (State != FishingState.Waiting) { StartFlee(f); break; }
                        f.Timer -= dt;
                        if (f.Timer <= 0f) { StartFlee(f); Events |= FishingEvents.TooLate; }
                        break;
                    case FishMood.Flee:
                        f.Timer -= dt;
                        MoveToward(f, f.Target, f.Species.Speed * 1.5f, dt);
                        if (f.Timer <= 0f)
                        {
                            if (f.Ignore >= 9000f) { f.Mood = FishMood.Gone; _missing++; }
                            else { f.Mood = FishMood.Wander; f.Timer = 0f; }
                        }
                        break;
                }
            }
            if (_missing > 0)
            {
                _respawn += dt;
                if (_respawn >= Tuning.RespawnSeconds) { _respawn = 0f; _missing--; SpawnFish(); }
            }
        }

        private float NibbleGap() => MathHelper.Lerp(Tuning.NibbleGapMin, Tuning.NibbleGapMax, (float)_rng.NextDouble());

        private void MoveToward(FishShadow f, Vector2 target, float speed, float dt)
        {
            var d = target - f.Position;
            float len = d.Length();
            if (len < .01f) return;
            float step = Math.Min(len, speed * dt);
            var next = f.Position + d / len * step;
            if (Water.IsWater(next)) f.Position = next;
            else if (f.Mood == FishMood.Wander) f.Timer = 0f; // blocked: pick another spot
            else f.Position = ClampToWater(next);
            if (Math.Abs(d.X) > .5f) f.Facing = d.X > 0 ? 1 : -1;
        }

        private Vector2 ClampToWater(Vector2 p)
        {
            var c = new Vector2(Math.Clamp(p.X, Water.Left + 3f, Water.Right - 3f), Math.Clamp(p.Y, Water.Surface + 6f, Math.Max(Water.Surface + 6f, Water.Bottom - 3f)));
            return c;
        }

        private Vector2 RandomWaterPoint()
        {
            for (int i = 0; i < 24; i++)
            {
                float x = MathHelper.Lerp(Water.Left + 4f, Water.Right - 4f, (float)_rng.NextDouble());
                float y = MathHelper.Lerp(Water.Surface + 10f, Math.Max(Water.Surface + 10f, Math.Min(Water.Bottom - 4f, Water.Surface + Tuning.MaxDepth)), (float)_rng.NextDouble());
                var p = new Vector2(x, y);
                if (Water.IsWater(p)) return p;
            }
            return new Vector2((Water.Left + Water.Right) * .5f, Water.Surface + 10f);
        }

        /// <summary>Picks a species from the pool by weight (null for an empty pool).</summary>
        public FishSpecies PickSpecies()
        {
            float total = 0f;
            foreach (var e in Pool) total += Math.Max(0f, e.Weight);
            if (total <= 0f) return null;
            float r = (float)_rng.NextDouble() * total;
            foreach (var e in Pool)
            {
                r -= Math.Max(0f, e.Weight);
                if (r <= 0f) return e.Species;
            }
            return Pool[Pool.Count - 1].Species;
        }

        private void SpawnFish()
        {
            var s = PickSpecies();
            if (s == null) return;
            float t = (float)_rng.NextDouble();
            var p = RandomWaterPoint();
            Fish.Add(new FishShadow
            {
                Species = s, Position = p, Target = p, SizeT = t, Size = MathHelper.Lerp(s.MinSize, s.MaxSize, t),
                Mood = FishMood.Wander, Facing = _rng.Next(2) == 0 ? -1 : 1, Timer = (float)_rng.NextDouble(),
            });
        }
    }
}
