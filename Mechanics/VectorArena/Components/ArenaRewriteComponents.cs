using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>
    /// PROTOTYPE REWRITE: an enemy switched to the player's side (the generic ConvertedComponent holds who and when).
    /// It is no longer an ArenaEnemyComponent/EnemyComponent (so waves, kill credit, player shots and contact damage
    /// ignore it); its role and look are kept here for drawing.
    /// </summary>
    public struct ArenaRewrittenComponent
    {
        public ArenaEnemyRole Role;
        /// <summary>Its colour as an enemy (the conversion flash fades from it).</summary>
        public Color EnemyColor;
        public float Age;
        public ArenaRewrittenComponent(ArenaEnemyRole role, Color enemyColor) { Role = role; EnemyColor = enemyColor; Age = 0f; }
    }

    /// <summary>
    /// A rewrite landing (rings out) or an ally breaking down (Expired: its outline shatters, so the burst keeps the
    /// shape it had). Presentation only.
    /// </summary>
    public struct ArenaRewriteBurstComponent
    {
        public Vector2 Center;
        public float Radius;
        public bool Expired;
        public float Time;
        public float Duration;
        public ArenaGlyphType Glyph;
        public Vector2 Size;
        public float Rotation;
    }
}
