using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Content-neutral boss action event. A prototype adapter decides how an action ID is presented or spawned.</summary>
    public struct BossActionRequestComponent
    {
        public int SourceId;
        public string ActionId;
        public Vector2 Position;
        public Vector2 Direction;
        public float Magnitude;
        public BossActionRequestComponent(int sourceId, string actionId, Vector2 position, Vector2 direction, float magnitude = 0f)
        { SourceId = sourceId; ActionId = actionId; Position = position; Direction = direction; Magnitude = magnitude; }
    }

    /// <summary>Data-driven repeating action clock for a boss. Action IDs are resolved by prototype adapters.</summary>
    public struct BossPhaseSequenceComponent
    {
        public string[] ActionIds;
        public float[] Durations;
        public int NextIndex;
        public BossPhaseSequenceComponent(string[] actionIds, float[] durations)
        { ActionIds = actionIds; Durations = durations; NextIndex = 0; }
    }
    /// <summary>Generic phase clock for multi-stage combat entities. Prototype recipes define what each phase does.</summary>
    public struct BossPhaseComponent
    {
        public int Phase;
        public float Timer;
        public BossPhaseComponent(int phase = 0, float timer = 0f) { Phase = phase; Timer = timer; }
    }

    /// <summary>Generic named-boss presentation binding; UI systems may display it when the entity is alive.</summary>
    public struct BossPresentationComponent
    {
        public string Name;
        public BossPresentationComponent(string name) { Name = name; }
    }
}
