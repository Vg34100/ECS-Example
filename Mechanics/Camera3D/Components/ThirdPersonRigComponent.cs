using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera3D.Components
{
    /// <summary>
    /// Third-person rig on a <see cref="Camera3DComponent"/>: three zoom stops (distance + pitch each), eased yaw toward
    /// <see cref="YawTarget"/>, recenter behind the target, a lock-on that frames a second entity, and ground clearance.
    /// The game writes the requests (<see cref="YawTarget"/>, <see cref="Zoom"/>, <see cref="RecenterRequested"/>,
    /// <see cref="LockTargetId"/>); <see cref="Systems.ThirdPersonCameraSystem"/> eases and places the camera.
    /// </summary>
    public struct ThirdPersonRigComponent
    {
        public float ZoomNear, ZoomMid, ZoomFar;
        public float PitchNear, PitchMid, PitchFar;
        /// <summary>0 near, 1 mid, 2 far.</summary>
        public int Zoom;
        public float YawTarget;
        /// <summary>Easing rates (per second) of yaw, zoom/pitch and the lock-on blend.</summary>
        public float YawSharpness, ZoomSharpness, LockSharpness;
        /// <summary>Set by the game: swing behind the target's facing (cleared by the system).</summary>
        public bool RecenterRequested;
        /// <summary>Entity framed by the lock-on (-1 = none).</summary>
        public int LockTargetId;
        /// <summary>How far the look point leans from the target toward the locked entity (0..1).</summary>
        public float LockFraming;
        /// <summary>How fast the yaw swings to keep the locked entity ahead (per second, 0 = never).</summary>
        public float LockYawFollow;
        /// <summary>Locked targets closer than this (m) don't swing the camera round (0 = always swing).</summary>
        public float LockYawMinDistance;
        /// <summary>Extra distance per meter between the target and the locked entity (keeps both in view).</summary>
        public float LockZoomPerMeter;
        /// <summary>Minimum height of the camera (and its view line) above the ground.</summary>
        public float GroundClearance;
        /// <summary>
        /// Auto-follow: while the target walks, the yaw slowly swings behind its motion. Rate = fraction of the gap closed
        /// per second (0 = off); it waits <see cref="AutoFollowDelay"/> seconds of walking above
        /// <see cref="AutoFollowMinSpeed"/>, holds off for <see cref="AutoFollowManualHold"/> seconds after a manual turn
        /// (<see cref="NoteManualTurn"/>), never while locked on, and ignores motion more than <see cref="AutoFollowMaxAngle"/>
        /// radians from the camera's facing (walking toward the camera does not spin it round).
        /// </summary>
        public float AutoFollowRate, AutoFollowDelay, AutoFollowMinSpeed, AutoFollowManualHold, AutoFollowMaxAngle;
        /// <summary>Auto-follow state (written by the system; <see cref="ManualTurnTimer"/> by <see cref="NoteManualTurn"/>).</summary>
        public float AutoFollowWalk, ManualTurnTimer;
        public Vector3 LastTargetPosition;
        public bool HasLastTarget;

        /// <summary>The game calls this when the player turns the camera by hand (pauses auto-follow).</summary>
        public void NoteManualTurn() => ManualTurnTimer = AutoFollowManualHold;

        /// <summary>Eased state (written by the system).</summary>
        public float CurrentDistance, CurrentPitch, LockBlend;
        public bool Initialized;

        public static ThirdPersonRigComponent Create(float near, float mid, float far, float pitchNear, float pitchMid, float pitchFar) => new ThirdPersonRigComponent
        {
            ZoomNear = near, ZoomMid = mid, ZoomFar = far,
            PitchNear = pitchNear, PitchMid = pitchMid, PitchFar = pitchFar,
            Zoom = 1,
            YawSharpness = 8f, ZoomSharpness = 5f, LockSharpness = 4f,
            LockTargetId = -1,
            LockFraming = .4f,
            LockYawFollow = 2.5f,
            LockZoomPerMeter = .35f,
            GroundClearance = .8f,
            AutoFollowDelay = .6f,
            AutoFollowMinSpeed = 1.2f,
            AutoFollowManualHold = 1.5f,
            AutoFollowMaxAngle = 2.3f,
        };

        public readonly float ZoomDistance => Zoom <= 0 ? ZoomNear : Zoom == 1 ? ZoomMid : ZoomFar;
        public readonly float ZoomPitch => Zoom <= 0 ? PitchNear : Zoom == 1 ? PitchMid : PitchFar;
    }
}
