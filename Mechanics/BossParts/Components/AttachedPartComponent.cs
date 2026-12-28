using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BossParts.Components
{
    /// <summary>
    /// A separately targetable piece of a bigger body (a hand, an eye, a turret on a wall). While <see cref="Held"/> the
    /// part's center eases toward its owner's center + <see cref="Offset"/> (plus an optional bob); while not held, the
    /// game moves it (a slam, a sweep) and the system leaves it alone. When the owner is gone, the part is removed.
    /// </summary>
    public struct AttachedPartComponent
    {
        public int OwnerId;
        /// <summary>Where the part rests, from the owner's center.</summary>
        public Vector2 Offset;
        /// <summary>Follow the rest spot (true) or let the game drive the part (false).</summary>
        public bool Held;
        /// <summary>How fast a held part closes on its rest spot (share of the gap per second; 0 = snap).</summary>
        public float Follow;
        /// <summary>Bob around the rest spot: amplitude (px) and frequency (Hz); a per-part phase keeps parts out of step.</summary>
        public Vector2 BobAmplitude;
        public float BobFrequency, BobPhase;
        /// <summary>Remove the part when the owner leaves the world (default) or keep it as loose debris.</summary>
        public bool RemoveWithOwner;
        /// <summary>Seconds the part has existed (drives the bob).</summary>
        public float Age;

        public AttachedPartComponent(int ownerId, Vector2 offset, float follow = 8f, bool removeWithOwner = true)
        {
            OwnerId = ownerId; Offset = offset; Held = true; Follow = follow; BobAmplitude = Vector2.Zero; BobFrequency = 0f; BobPhase = 0f;
            RemoveWithOwner = removeWithOwner; Age = 0f;
        }

        /// <summary>The rest spot for an owner centered at <paramref name="ownerCenter"/>, bob included.</summary>
        public readonly Vector2 RestPoint(Vector2 ownerCenter) =>
            ownerCenter + Offset + BobAmplitude * (float)System.Math.Sin((Age * BobFrequency + BobPhase) * System.Math.PI * 2.0);
    }
}
