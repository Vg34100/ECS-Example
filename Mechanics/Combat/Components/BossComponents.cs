namespace ECS_Base.Mechanics.Combat.Components
{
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
