using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Content-neutral boss action event. A prototype adapter decides how an action ID is presented or spawned.</summary>
    public struct BossActionRequestComponent
    {
        public string ActionId;
        public Vector2 Position;
        public Vector2 Direction;
        public float Magnitude;
        public BossActionRequestComponent(string actionId, Vector2 position, Vector2 direction, float magnitude = 0f)
        { ActionId = actionId; Position = position; Direction = direction; Magnitude = magnitude; }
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
