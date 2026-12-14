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
        /// <summary>Colour of the pieces (default: the ally cyan).</summary>
        public Color Tint;
        /// <summary>A refused rewrite (M11): a cross over the target instead of a ring (it steps out, never fades).</summary>
        public bool Cross;
        /// <summary>PRISM: a shot split through this ally (a triangle facing <see cref="Rotation"/>, the fan's heading).</summary>
        public bool Prism;
    }

    /// <summary>
    /// Story: a shape held out of the fight until it is rewritten (M1's damaged Chaser, M4's caged captives). It does not
    /// move or attack, it is neutral (enemies, allies and your shots ignore it) and cannot be hurt; REWRITE still takes it.
    /// <see cref="Caged"/> draws a cage round it, which shatters when it is freed.
    /// </summary>
    public struct ArenaHeldShapeComponent
    {
        public bool Caged;
        public Color CageColor;
        public ArenaHeldShapeComponent(bool caged, Color cageColor) { Caged = caged; CageColor = cageColor; }
    }
}

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>A rewritten egg cluster still hatching allied Seekers (ArenaObjectRewrites.TickHatcheries).</summary>
    public struct ArenaAlliedHatcheryComponent
    {
        public int Remaining;
        public float Timer;
        public ArenaAlliedHatcheryComponent(int remaining, float firstDelay) { Remaining = remaining; Timer = firstDelay; }
    }

    /// <summary>A captured unit that is a ship (Story): rewriting it unlocks <see cref="Ship"/> (NEEDLE M6).</summary>
    public struct ArenaShipUnitComponent
    {
        public Data.ArenaShip Ship;
        public ArenaShipUnitComponent(Data.ArenaShip ship) { Ship = ship; }
    }
}

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>What a rewritten piece does when it reaches its target (ArenaObjectRewrites.TickStrikes).</summary>
    public enum ArenaStrikeKind
    {
        /// <summary>M11: a False Mind clone dives into the real Mind (a share of its health, never the last hit).</summary>
        MindClone,
        /// <summary>M15 RING: a Chorus fragment turns and breaks another fragment of the ring.</summary>
        ChorusFragment
    }

    /// <summary>A rewritten piece flying at its old side (M11 clones, M15 ring fragments). Spent on contact.</summary>
    public struct ArenaRewriteStrikeComponent
    {
        public ArenaStrikeKind Kind;
        public int TargetId;
        public float Speed;
        /// <summary>Seconds left before it gives up and shatters (nothing to hit).</summary>
        public float Remaining;
        public ArenaRewriteStrikeComponent(ArenaStrikeKind kind, int targetId, float speed, float remaining = 4f) { Kind = kind; TargetId = targetId; Speed = speed; Remaining = remaining; }
    }

    /// <summary>M12: an allied Seeker hatched by a rewritten egg cluster (brief, free of the ally cap, capped on its own).</summary>
    public struct ArenaHatchlingComponent { }

    /// <summary>M14: one of the King's guards (rewriting it shoves the closing walls back once: <see cref="Pushed"/>).</summary>
    public struct ArenaThroneGuardComponent
    {
        public bool Pushed;
    }

    /// <summary>M12: the clusters' keeper, the TETHER unit (threads to each living cluster are drawn while it is theirs).</summary>
    public struct ArenaClusterKeeperComponent { }
}
