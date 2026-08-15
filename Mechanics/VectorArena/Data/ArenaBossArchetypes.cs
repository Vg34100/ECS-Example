using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Vector Arena content recipes. Generic boss systems consume metadata, never these names or visuals.</summary>
    public readonly struct ArenaBossDefinition
    {
        public readonly Vector2 Size;
        public readonly float Health, Speed;
        public readonly string Name;
        public readonly Color Color;
        public ArenaBossDefinition(Vector2 size, float health, float speed, string name, Color color)
        { Size = size; Health = health; Speed = speed; Name = name; Color = color; }
    }

    public static class ArenaBossArchetypes
    {
        public static ArenaBossDefinition Boss(ArenaBossKind kind) => kind switch
        {
            ArenaBossKind.Eye => new(new Vector2(104, 104), 420f, 58f, "THE WATCHER", new Color(220, 72, 92)),
            ArenaBossKind.Worm => new(new Vector2(42, 42), 300f, 40f, "THE DIVIDER", new Color(101, 190, 111)),
            _ => new(new Vector2(52, 52), 280f, 40f, "THE FALSE MIND", new Color(164, 92, 220))
        };
    }
}
