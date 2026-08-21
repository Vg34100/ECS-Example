using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>After an outbound delay, steer a projectile back toward its owner.</summary>
    public struct ReturnToOwnerComponent
    {
        public int OwnerId;
        public float OutboundRemaining;
        public float ReturnSpeed;
        public ReturnToOwnerComponent(int ownerId, float outboundTime = .55f, float returnSpeed = 360f)
        { OwnerId = ownerId; OutboundRemaining = outboundTime; ReturnSpeed = returnSpeed; }
    }

    /// <summary>Maintain an orbit around an owner while retaining ordinary collision and lifetime components.</summary>
    public struct OrbitOwnerComponent
    {
        public int OwnerId;
        public float Angle, Radius, AngularSpeed;
        public OrbitOwnerComponent(int ownerId, float angle, float radius = 54f, float angularSpeed = 5f)
        { OwnerId = ownerId; Angle = angle; Radius = radius; AngularSpeed = angularSpeed; }
    }
}
