using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>Small, reusable relationship label used by target selection and damage rules.</summary>
    public enum Faction { Neutral, Player, Enemy }

    public struct FactionComponent
    {
        public Faction Value;
        public FactionComponent(Faction value) { Value = value; }
    }

    /// <summary>Marks an entity as an eligible target. It does not prescribe who may target it.</summary>
    public struct TargetableComponent { }

    /// <summary>Continuously resolves the closest alive target from a faction.</summary>
    public struct SeekTargetComponent
    {
        public Faction DesiredFaction;
        public int TargetId;
        public float RetargetTimer;
        public float RetargetInterval;

        public SeekTargetComponent(Faction desiredFaction, float retargetInterval = .2f)
        { DesiredFaction = desiredFaction; TargetId = -1; RetargetTimer = 0f; RetargetInterval = retargetInterval; }
    }

    /// <summary>
    /// A target that seekers only turn to when it is close to them (within <see cref="NoticeRange"/>, centre to centre) or
    /// is hunting them (its own <see cref="SeekTargetComponent"/> points at the seeker); otherwise they keep to the
    /// ordinary targets of that faction, and fall back to it only when there are none. E.g. summoned or converted
    /// allies: without this every enemy in the arena turns on the nearest ally (it is closer than the player) and
    /// small allies are mobbed in seconds. Read by <see cref="Systems.TargetSelectionSystem"/>.
    /// </summary>
    public struct SecondaryTargetComponent
    {
        public float NoticeRange;
        public SecondaryTargetComponent(float noticeRange) { NoticeRange = noticeRange; }
    }

    /// <summary>Moves toward a resolved target until StopDistance is reached.</summary>
    public struct ChaseTargetComponent
    {
        public float Speed;
        public float StopDistance;
        public ChaseTargetComponent(float speed, float stopDistance = 0f) { Speed = speed; StopDistance = stopDistance; }
    }

    /// <summary>Maintains a preferred distance instead of always rushing the target.</summary>
    public struct MaintainRangeComponent
    {
        public float Speed;
        public float PreferredDistance;
        public float Tolerance;
        /// <summary>When inside the preferred band, circle sideways instead of standing still.</summary>
        public bool StrafeInRange;
        public MaintainRangeComponent(float speed, float preferredDistance, float tolerance = 18f, bool strafeInRange = false)
        { Speed = speed; PreferredDistance = preferredDistance; Tolerance = tolerance; StrafeInRange = strafeInRange; }
    }

    /// <summary>
    /// Replaces the SeekTarget target as the point that movement and leap/fuse/line attacks aim at
    /// (e.g. "attack the objective, not the player"). Written each frame by whoever owns the rule.
    /// </summary>
    public struct MoveTargetOverrideComponent
    {
        public Vector2 Point;
        public MoveTargetOverrideComponent(Vector2 point) { Point = point; }
    }

    /// <summary>Moves tangentially around a resolved target while lightly correcting inward/outward.</summary>
    public struct OrbitTargetComponent
    {
        public float Speed;
        public float PreferredDistance;
        public float Direction;
        public OrbitTargetComponent(float speed, float preferredDistance, float direction = 1f)
        { Speed = speed; PreferredDistance = preferredDistance; Direction = direction; }
    }

    /// <summary>Reusable acceleration phase for an entity that charges once it reaches a trigger range.</summary>
    public struct ChargeAtTargetComponent
    {
        public float CruiseSpeed;
        public float ChargeSpeed;
        public float TriggerDistance;
        public ChargeAtTargetComponent(float cruiseSpeed, float chargeSpeed, float triggerDistance)
        { CruiseSpeed = cruiseSpeed; ChargeSpeed = chargeSpeed; TriggerDistance = triggerDistance; }
    }

    /// <summary>Follows a specific entity while preserving a small separation, useful for chains and companions.</summary>
    public struct FollowEntityComponent
    {
        public int LeaderId;
        public float Speed;
        public float DesiredDistance;
        public bool DespawnWhenLeaderMissing;
        public FollowEntityComponent(int leaderId, float speed, float desiredDistance = 20f, bool despawnWhenLeaderMissing = true)
        { LeaderId = leaderId; Speed = speed; DesiredDistance = desiredDistance; DespawnWhenLeaderMissing = despawnWhenLeaderMissing; }
    }

    /// <summary>Keeps a visual or gameplay child orbiting a parent entity without prototype-specific update code.</summary>
    public struct OrbitEntityComponent
    {
        public int CenterEntityId;
        public float Radius;
        public float AngularSpeed;
        public float Angle;
        public Vector2 CenterOffset;
        public Vector2 LocalOffset;
        public OrbitEntityComponent(int centerEntityId, float radius, float angularSpeed, float angle = 0f, Vector2? centerOffset = null, Vector2? localOffset = null)
        { CenterEntityId = centerEntityId; Radius = radius; AngularSpeed = angularSpeed; Angle = angle; CenterOffset = centerOffset ?? Vector2.Zero; LocalOffset = localOffset ?? Vector2.Zero; }
    }

    /// <summary>Holds a steering direction for a fixed interval so seeking movement looks irregular rather than perfectly tracking.</summary>
    public struct SteeringCadenceComponent
    {
        public float Remaining;
        public float Interval;
        public Vector2 HeldDirection;
        public SteeringCadenceComponent(float interval, float initialOffset = 0f)
        { Remaining = initialOffset; Interval = interval; HeldDirection = Vector2.Zero; }
    }
}
