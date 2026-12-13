using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.CollapsingFloor.Components
{
    public enum FloorTileState { Solid, Warning, Fallen }

    /// <summary>
    /// A floor section that warns at <see cref="WarnAt"/> and falls away at <see cref="FallAt"/> (seconds on the floor clock).
    /// <see cref="WarnAt"/> &lt; 0 = never falls. <see cref="Bounds"/> are world pixels.
    /// </summary>
    public struct CollapsingFloorTileComponent
    {
        public Rectangle Bounds;
        public float WarnAt;
        public float FallAt;
        /// <summary>Which wave it belongs to (presentation / radio); -1 = stable.</summary>
        public int Wave;
        public FloorTileState State;
        /// <summary>Made stable during play (CollapsingFloorSystem.Hold): it will never fall now. Presentation may mark it.</summary>
        public bool Held;

        public CollapsingFloorTileComponent(Rectangle bounds, float warnAt, float fallAt, int wave)
        {
            Bounds = bounds; WarnAt = warnAt; FallAt = fallAt; Wave = wave; State = FloorTileState.Solid; Held = false;
        }

        public bool Falls => WarnAt >= 0f;
        /// <summary>0..1 through the warning (presentation: blink faster as it nears the fall).</summary>
        public float WarningProgress(float clock) => !Falls || FallAt <= WarnAt ? 0f : MathHelper.Clamp((clock - WarnAt) / (FallAt - WarnAt), 0f, 1f);
    }

    /// <summary>The floor's clock (one per world). Tiles read it; <see cref="Running"/> false freezes the collapse.</summary>
    public struct CollapsingFloorClockComponent
    {
        public float Elapsed;
        public bool Running;
        public CollapsingFloorClockComponent(bool running = true) { Elapsed = 0f; Running = running; }
    }

    /// <summary>
    /// Something that can fall through fallen floor (the player). Remembers the last solid spot it stood on, so the
    /// owner's fall rule can put it back somewhere safe.
    /// </summary>
    public struct FloorWalkerComponent
    {
        public Vector2 LastSafe;
        public bool HasSafe;
        /// <summary>Seconds before another fall can register (set after each fall).</summary>
        public float FallCooldown;
    }
}
