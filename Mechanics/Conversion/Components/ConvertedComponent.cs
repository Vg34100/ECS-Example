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
        /// <summary>
        /// Rides along with its group without taking a place under the cap (the body segments of a unit converted whole:
        /// only its head counts), or a short-lived extra the game does not want to count.
        /// </summary>
        public bool Free;
        public ConvertedComponent(int converterId, int group, bool free = false) { ConverterId = converterId; Group = group; Age = 0f; Free = free; }
    }
}
