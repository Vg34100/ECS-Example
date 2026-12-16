using System;

namespace ECS_Base.Mechanics.Combat.Data
{
    /// <summary>
    /// Extra uses of something that already has its own cooldown (an ability, a dash). The base use keeps its cooldown
    /// where it lives; this holds up to <see cref="MaxExtra"/> more charges, each recharging on its own timer at the same
    /// time as the others (independent recharges), plus an optional temporary bonus charge that builds while every charge
    /// is full (<see cref="OverflowSeconds"/>). Plain value type: copy, change, write back with its component.
    /// </summary>
    public struct ChargeBank
    {
        public const int MaxExtra = 3;

        /// <summary>Extra charges on top of the base one (0 = none, the bank does nothing).</summary>
        public int Extra;
        /// <summary>Seconds until extra charge i is back (0 = ready).</summary>
        public float Timer0, Timer1, Timer2;
        /// <summary>Seconds every charge must sit full before a bonus charge appears (0 = no overflow).</summary>
        public float OverflowSeconds;
        /// <summary>Seconds spent full towards the bonus charge.</summary>
        public float OverflowProgress;
        /// <summary>A temporary bonus charge is held (spent after the normal charges; <see cref="LoseBonus"/> drops it).</summary>
        public bool Bonus;
        /// <summary>Charges taken from this bank (extra and bonus), for counters that watch uses.</summary>
        public int Uses;

        public ChargeBank(int extra, float overflowSeconds = 0f)
        {
            Extra = Math.Clamp(extra, 0, MaxExtra);
            Timer0 = Timer1 = Timer2 = 0f;
            OverflowSeconds = Math.Max(0f, overflowSeconds);
            OverflowProgress = 0f;
            Bonus = false;
            Uses = 0;
        }

        public bool IsActive => Extra > 0 || OverflowSeconds > 0f;

        public float TimerAt(int index) => index switch { 0 => Timer0, 1 => Timer1, 2 => Timer2, _ => 0f };

        private void SetTimer(int index, float value)
        {
            switch (index) { case 0: Timer0 = value; break; case 1: Timer1 = value; break; case 2: Timer2 = value; break; }
        }

        /// <summary>Extra charges ready now.</summary>
        public int ExtraReady
        {
            get
            {
                int ready = 0;
                for (int i = 0; i < Math.Min(Extra, MaxExtra); i++) if (TimerAt(i) <= 0f) ready++;
                return ready;
            }
        }

        /// <summary>All charges (base, extra and bonus) ready now, given whether the base use is ready.</summary>
        public int Ready(bool baseReady) => (baseReady ? 1 : 0) + ExtraReady + (Bonus ? 1 : 0);

        /// <summary>Normal charges (base + extra), the bonus not counted.</summary>
        public int Max => 1 + Math.Min(Extra, MaxExtra);

        /// <summary>Seconds until the next extra charge is back (0 when one is ready or there are none).</summary>
        public float NextExtraIn
        {
            get
            {
                float next = float.MaxValue;
                for (int i = 0; i < Math.Min(Extra, MaxExtra); i++) { float t = TimerAt(i); if (t <= 0f) return 0f; next = Math.Min(next, t); }
                return next == float.MaxValue ? 0f : next;
            }
        }

        /// <summary>
        /// Runs the recharge timers and the overflow: while the base and every extra charge are ready (and no bonus is held),
        /// time builds towards a bonus charge; any spent charge resets that build-up.
        /// </summary>
        public void Tick(float deltaTime, bool baseReady)
        {
            for (int i = 0; i < Math.Min(Extra, MaxExtra); i++) SetTimer(i, Math.Max(0f, TimerAt(i) - deltaTime));
            if (OverflowSeconds <= 0f || Bonus) { OverflowProgress = 0f; return; }
            if (baseReady && ExtraReady == Math.Min(Extra, MaxExtra))
            {
                OverflowProgress += deltaTime;
                if (OverflowProgress >= OverflowSeconds) { Bonus = true; OverflowProgress = 0f; }
            }
            else OverflowProgress = 0f;
        }

        /// <summary>Takes a ready extra charge (its timer starts at <paramref name="recharge"/>), else the bonus. False when none is left.</summary>
        public bool TryUse(float recharge)
        {
            for (int i = 0; i < Math.Min(Extra, MaxExtra); i++)
            {
                if (TimerAt(i) > 0f) continue;
                SetTimer(i, Math.Max(0f, recharge));
                Uses++;
                return true;
            }
            if (!Bonus) return false;
            Bonus = false;
            OverflowProgress = 0f;
            Uses++;
            return true;
        }

        /// <summary>Every extra charge back at once (the base use is the caller's to reset).</summary>
        public void Refill() { Timer0 = Timer1 = Timer2 = 0f; }

        /// <summary>Drops the bonus charge and its build-up (e.g. between waves).</summary>
        public void LoseBonus() { Bonus = false; OverflowProgress = 0f; }

        /// <summary>
        /// One use: the base use when its cooldown is over (it restarts at <paramref name="recharge"/>), otherwise a charge
        /// from <paramref name="bank"/>. False when nothing is ready.
        /// </summary>
        public static bool TryConsume(ref float baseCooldown, ref ChargeBank bank, float recharge)
        {
            if (baseCooldown <= 0f) { baseCooldown = Math.Max(0f, recharge); return true; }
            return bank.TryUse(recharge);
        }

        /// <summary>Seconds until something can be used again (0 = something is ready now).</summary>
        public static float WaitFor(float baseCooldown, in ChargeBank bank)
        {
            if (baseCooldown <= 0f || bank.Bonus || bank.ExtraReady > 0) return 0f;
            return bank.Extra > 0 ? Math.Min(baseCooldown, bank.NextExtraIn) : baseCooldown;
        }
    }
}
