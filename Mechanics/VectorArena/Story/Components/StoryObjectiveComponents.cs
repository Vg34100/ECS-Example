using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Components
{
    public struct UplinkZoneComponent
    {
        public string Name;
        public float Radius;
        public float Progress;      // 0 to 100
        public float ChargeRate;    // Progress added per second while player inside
        public float DecayRate;     // Progress lost per second while player outside
        public bool IsCaptured;
        public bool IsActive;
        public float PulseTimer;

        public UplinkZoneComponent(string name, float radius = 95f, float chargeRate = 18f, float decayRate = 6f)
        {
            Name = name;
            Radius = radius;
            Progress = 0f;
            ChargeRate = chargeRate;
            DecayRate = decayRate;
            IsCaptured = false;
            IsActive = true;
            PulseTimer = 0f;
        }
    }

    public struct HazardLaserComponent
    {
        public Vector2 Start;
        public Vector2 End;
        public float Damage;
        public float Thickness;
        public bool IsActive;
        public float SweepAngle;
        public float SweepSpeed;
        public float CycleTimer;
        public float CycleDuration;

        public HazardLaserComponent(Vector2 start, Vector2 end, float damage = 1f, float thickness = 3f, float sweepSpeed = 0f, float cycleDuration = 0f)
        {
            Start = start;
            End = end;
            Damage = damage;
            Thickness = thickness;
            IsActive = true;
            SweepAngle = 0f;
            SweepSpeed = sweepSpeed;
            CycleTimer = 0f;
            CycleDuration = cycleDuration;
        }
    }

    public struct StoryPlayerStateComponent
    {
        public int Lives;
        public int MaxLives;
        public Vector2 CheckpointPosition;
        public float RespawnInvulnerabilityRemaining;
        public int DataPods;

        public StoryPlayerStateComponent(int initialLives = 3, Vector2 checkpoint = default)
        {
            Lives = initialLives;
            MaxLives = initialLives;
            CheckpointPosition = checkpoint;
            RespawnInvulnerabilityRemaining = 0f;
            DataPods = 0;
        }
    }

    public struct ArenaStoryDestructibleNodeComponent
    {
        public int NodeKind; // 0 = Gate Generator, 1 = Carrier Pod, 2 = Sub-Core, 3 = Watcher Shield Pylon
        public int Index;
        public ArenaStoryDestructibleNodeComponent(int kind, int index)
        {
            NodeKind = kind;
            Index = index;
        }
    }

    public struct ArenaStoryCarrierComponent
    {
        public int Index;
        public float SpawnCooldown;
        public ArenaStoryCarrierComponent(int index, float initialCooldown = 3.5f)
        {
            Index = index;
            SpawnCooldown = initialCooldown;
        }
    }

    public struct ArenaStoryBlastGateComponent
    {
        public int GateId;
        public ArenaStoryBlastGateComponent(int gateId)
        {
            GateId = gateId;
        }
    }
}
