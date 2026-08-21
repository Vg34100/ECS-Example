namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Temporarily prevents movement and active attacks; useful for freezes, stuns, and scripted pauses.</summary>
    public struct ActionLockComponent
    {
        public float Remaining;
        public ActionLockComponent(float remaining) { Remaining = remaining; }
    }
}
