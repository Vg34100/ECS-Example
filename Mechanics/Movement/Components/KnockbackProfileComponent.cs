namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// How a body takes knockback (opt-in, on the receiver). Without it <see cref="KnockbackComponent"/> keeps the old
    /// behavior: its decaying velocity is added to the body's velocity every frame (right for bodies whose movement
    /// overwrites velocity each frame).
    /// <para><see cref="Impulse"/>: the knockback is one velocity change, applied once. Use it for bodies whose velocity
    /// carries over between frames (acceleration movement): adding a decaying push every frame stacks up there.</para>
    /// <para><see cref="MaxSpeed"/>: a knockback never raises the body's speed above this (0 = no cap). A body already
    /// faster (a dash) keeps its speed.</para>
    /// </summary>
    public struct KnockbackProfileComponent
    {
        public float MaxSpeed;
        public bool Impulse;

        public KnockbackProfileComponent(float maxSpeed, bool impulse)
        {
            MaxSpeed = maxSpeed;
            Impulse = impulse;
        }
    }
}
