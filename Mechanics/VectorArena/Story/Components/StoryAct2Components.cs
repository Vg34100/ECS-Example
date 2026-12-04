namespace ECS_Base.Mechanics.VectorArena.Story.Components
{
    /// <summary>DARK SECTOR beacon (also an UplinkZone + ArenaStoryPylon): its light grows once lit.</summary>
    public struct ArenaStoryBeaconComponent { }

    /// <summary>COURIER: the escorted data courier (EscortPayload + Stats). The bot and HUD look for it.</summary>
    public struct ArenaStoryCourierComponent { }

    /// <summary>COURIER: an enemy that goes for the courier instead of the player (its MoveTargetOverride follows the courier).</summary>
    public struct ArenaStoryCourierHunterComponent { }

    /// <summary>COLLAPSE anchor node order (only the lowest living one is exposed).</summary>
    public struct ArenaStoryAnchorComponent
    {
        public int Order;
        public ArenaStoryAnchorComponent(int order) { Order = order; }
    }

    /// <summary>Draws a small health bar with a label above the entity (uses its StatsComponent).</summary>
    public struct ArenaHealthBarComponent
    {
        public string Label;
        public ArenaHealthBarComponent(string label) { Label = label; }
    }
}
