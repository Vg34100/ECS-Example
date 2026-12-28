namespace ECS_Base.Mechanics.Elites.Components
{
    /// <summary>An elite's extra trait (<see cref="Data.EliteTraitDefinition.Id"/>) and how much more its kill is worth.</summary>
    public struct EliteTraitComponent
    {
        public int Trait;
        public float RewardScale;
        public EliteTraitComponent(int trait, float rewardScale) { Trait = trait; RewardScale = rewardScale; }
    }
}
