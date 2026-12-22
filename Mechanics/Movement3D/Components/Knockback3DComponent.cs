using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement3D.Components
{
    /// <summary>A shove on the ground plane that fades out over <see cref="Time"/> seconds.</summary>
    public struct Knockback3DComponent
    {
        public Vector3 Velocity;
        public float Time;
        public Knockback3DComponent(Vector3 velocity, float time) { Velocity = velocity; Time = time; }
    }
}
