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
        public readonly ArenaGlyphType Glyph;
        public ArenaBossDefinition(Vector2 size, float health, float speed, string name, Color color, ArenaGlyphType glyph = ArenaGlyphType.Octagon)
        { Size = size; Health = health; Speed = speed; Name = name; Color = color; Glyph = glyph; }
    }

    public static class ArenaBossArchetypes
    {
        public static ArenaBossDefinition Boss(ArenaBossKind kind) => kind switch
        {
            ArenaBossKind.Eye => new(new Vector2(104, 104), 420f, 58f, "THE WATCHER", new Color(220, 72, 92)),
            ArenaBossKind.Worm => new(new Vector2(1, 1), 420f, 112f, "THE DIVIDER", new Color(113, 205, 123)),
            ArenaBossKind.King => new(new Vector2(150, 150), 520f, 0f, "THE KING", new Color(244, 196, 82), ArenaGlyphType.Pentagon),
            ArenaBossKind.Insect => new(new Vector2(78, 78), 460f, 0f, "THE INSECT", new Color(96, 214, 226), ArenaGlyphType.Diamond),
            // Story final boss (Act III); also reachable from the sandbox / dev warp, never in the Arcade rotation.
            ArenaBossKind.Chorus => new(new Vector2(92, 92), 900f, 0f, "THE CHORUS", new Color(246, 244, 255), ArenaGlyphType.Octagon),
            // vr2: the Arcade ECHO (Story's rival unit, beaten by damage alone here).
            ArenaBossKind.Echo => new(new Vector2(40, 40), 420f, 175f, "ECHO", new Color(236, 92, 214), ArenaGlyphType.Square),
            // Arcade final bosses (ArenaFinaleRules): health is the sum of their parts (ArenaFinaleTuning), Size is the core body.
            ArenaBossKind.Architect => new(new Vector2(70, 70), ArenaFinaleTuning.ArchitectTotalHealth, 0f, "THE ARCHITECT", new Color(120, 196, 255), ArenaGlyphType.Hexagon),
            ArenaBossKind.Firewall => new(new Vector2(64, 64), ArenaFinaleTuning.FirewallTotalHealth, 0f, "THE FIREWALL", new Color(255, 116, 64), ArenaGlyphType.Octagon),
            ArenaBossKind.PrismQueen => new(new Vector2(66, 66), ArenaFinaleTuning.PrismHealth, 190f, "THE PRISM QUEEN", new Color(255, 238, 252), ArenaGlyphType.Diamond),
            _ => new(new Vector2(92, 92), 420f, 40f, "THE FALSE MIND", new Color(164, 92, 220))
        };
    }
}
