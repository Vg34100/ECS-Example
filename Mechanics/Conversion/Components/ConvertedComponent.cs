namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// This entity was won over by <see cref="ConverterId"/>. Entities converted together (e.g. the two ends of a linked
    /// pair) share a <see cref="Group"/>; groups count in conversion order for caps (ConversionRoster).
    /// </summary>
    public struct ConvertedComponent
    {
        public int ConverterId;
        public int Group;
        public float Age;
        public ConvertedComponent(int converterId, int group) { ConverterId = converterId; Group = group; Age = 0f; }
    }
}
