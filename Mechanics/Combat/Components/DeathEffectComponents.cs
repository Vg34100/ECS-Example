using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Declarative recipe for spawning simple child combatants when an entity dies.</summary>
    public struct SplitOnDeathComponent
    {
        public int Count;
        public Vector2 ChildSize;
        public float ChildHealth;
        public float ChildSpeed;
        public SplitOnDeathComponent(int count, Vector2 childSize, float childHealth, float childSpeed)
        { Count = count; ChildSize = childSize; ChildHealth = childHealth; ChildSpeed = childSpeed; }
    }
}
