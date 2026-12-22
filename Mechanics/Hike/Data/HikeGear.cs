using System;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>Highpine's movement gear. The bit values are saved (<see cref="HikeProgress.Gear"/>): never change them.</summary>
    [Flags]
    public enum HikeGear
    {
        None = 0,
        Climb = 1,
        Glide = 2,
        Dash = 4,
        Pound = 8,
        Swim = 16,
        All = Climb | Glide | Dash | Pound | Swim,
    }
}
