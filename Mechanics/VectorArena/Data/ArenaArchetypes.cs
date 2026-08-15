using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Prototype-owned recipe data. Shared systems never need to know these names or values.</summary>
    public readonly struct ArenaEnemyDefinition
    {
        public readonly Vector2 Size;
        public readonly Color Color;
        public readonly float Speed;
        public readonly float Health;
        public readonly float PreferredRange;
        public readonly ArenaGlyphType Glyph;

        public ArenaEnemyDefinition(Vector2 size, Color color, float speed, float health, float preferredRange, ArenaGlyphType glyph)
        { Size = size; Color = color; Speed = speed; Health = health; PreferredRange = preferredRange; Glyph = glyph; }
    }

    public static class ArenaArchetypes
    {
        public static ArenaEnemyDefinition Enemy(ArenaEnemyRole role) => role switch
        {
            ArenaEnemyRole.Chaser => new(new Vector2(24, 24), new Color(225, 92, 109), 62f, 2f, 0f, ArenaGlyphType.Triangle),
            ArenaEnemyRole.Shooter => new(new Vector2(26, 26), new Color(205, 104, 187), 48f, 3f, 185f, ArenaGlyphType.Diamond),
            ArenaEnemyRole.Seeker => new(new Vector2(23, 23), new Color(245, 156, 89), 82f, 2f, 0f, ArenaGlyphType.Triangle),
            ArenaEnemyRole.Hunter => new(new Vector2(20, 20), new Color(245, 116, 128), 110f, 2f, 0f, ArenaGlyphType.Triangle),
            ArenaEnemyRole.Splitter => new(new Vector2(38, 38), new Color(181, 116, 226), 44f, 7f, 0f, ArenaGlyphType.Circle),
            ArenaEnemyRole.Gunner => new(new Vector2(24, 24), new Color(80, 190, 184), 55f, 3f, 180f, ArenaGlyphType.Diamond),
            ArenaEnemyRole.Turret => new(new Vector2(30, 30), new Color(239, 184, 73), 0f, 5f, 280f, ArenaGlyphType.Diamond),
            ArenaEnemyRole.Charger => new(new Vector2(32, 32), new Color(255, 104, 65), 96f, 6f, 0f, ArenaGlyphType.Circle),
            ArenaEnemyRole.Bomber => new(new Vector2(32, 32), new Color(239, 196, 78), 42f, 5f, 0f, ArenaGlyphType.Circle),
            ArenaEnemyRole.Spikes => new(new Vector2(28, 28), new Color(180, 72, 118), 0f, 4f, 0f, ArenaGlyphType.Plus),
            ArenaEnemyRole.Shielder => new(new Vector2(27, 27), new Color(91, 146, 246), 38f, 5f, 145f, ArenaGlyphType.Pentagon),
            ArenaEnemyRole.Sweeper => new(new Vector2(33, 33), new Color(185, 90, 230), 28f, 8f, 260f, ArenaGlyphType.Hexagon),
            ArenaEnemyRole.Orbiter => new(new Vector2(24, 24), new Color(73, 214, 174), 74f, 3f, 115f, ArenaGlyphType.Pentagon),
            ArenaEnemyRole.Tank => new(new Vector2(33, 33), new Color(183, 132, 99), 27f, 15f, 0f, ArenaGlyphType.Octagon),
            _ => new(new Vector2(24, 24), new Color(225, 92, 109), 62f, 2f, 0f, ArenaGlyphType.Triangle)
        };
    }
}
