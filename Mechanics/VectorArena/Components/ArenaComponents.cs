using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    public enum ArenaEnemyRole
    {
        Chaser,
        Shooter,
        Tank
    }

    public enum ArenaEnergyType
    {
        Chaser,
        Shooter,
        Tank
    }

    public enum ArenaGlyphType
    {
        Square,
        Triangle,
        Diamond,
        Octagon,
        Pickup
    }

    public struct ArenaAimComponent
    {
        public Vector2 Direction;
        public bool HasAim;

        public ArenaAimComponent(Vector2 direction)
        {
            Direction = direction;
            HasAim = direction.LengthSquared() > 0.001f;
        }
    }

    public struct ArenaWeaponComponent
    {
        public float FireCooldown;
        public float FireInterval;
        public float ProjectileSpeed;
        public float ProjectileDamage;
        public int FireRateLevel;
        public int SpreadLevel;
        public int PierceLevel;

        public ArenaWeaponComponent()
        {
            FireCooldown = 0f;
            FireInterval = 0.22f;
            ProjectileSpeed = 330f;
            ProjectileDamage = 2f;
            FireRateLevel = 0;
            SpreadLevel = 0;
            PierceLevel = 0;
        }
    }

    public struct ArenaEnemyComponent
    {
        public ArenaEnemyRole Role;
        public float Speed;
        public float ContactCooldown;
        public float ShotCooldown;
        public float PreferredRange;
        public bool IsResolved;

        public ArenaEnemyComponent(ArenaEnemyRole role, float speed, float preferredRange = 0f)
        {
            Role = role;
            Speed = speed;
            ContactCooldown = 0f;
            ShotCooldown = role == ArenaEnemyRole.Shooter ? 1.15f : 0f;
            PreferredRange = preferredRange;
            IsResolved = false;
        }
    }

    public struct ArenaProjectileComponent
    {
        public bool IsPlayerOwned;
        public float Damage;
        public float Lifetime;
        public int RemainingPierces;
        public Vector2 Direction;
        public Vector2 PreviousPosition;
        public float StationaryTime;

        public ArenaProjectileComponent(bool isPlayerOwned, float damage, float lifetime, int remainingPierces, Vector2 direction)
        {
            IsPlayerOwned = isPlayerOwned;
            Damage = damage;
            Lifetime = lifetime;
            RemainingPierces = remainingPierces;
            Direction = direction;
            PreviousPosition = Vector2.Zero;
            StationaryTime = 0f;
        }
    }

    public struct ArenaPickupComponent
    {
        public ArenaEnergyType Type;
        public float MagnetRange;
        public float MagnetSpeed;

        public ArenaPickupComponent(ArenaEnergyType type)
        {
            Type = type;
            MagnetRange = 88f;
            MagnetSpeed = 180f;
        }
    }

    public struct ArenaEvolutionComponent
    {
        public int ChaserEnergy;
        public int ShooterEnergy;
        public int TankEnergy;
        public int ChaserLevel;
        public int ShooterLevel;
        public int TankLevel;

        public ArenaEvolutionComponent()
        {
            ChaserEnergy = 0;
            ShooterEnergy = 0;
            TankEnergy = 0;
            ChaserLevel = 0;
            ShooterLevel = 0;
            TankLevel = 0;
        }
    }

    public struct ArenaDashComponent
    {
        public float Cooldown;
        public float ActiveTime;
        public float TrailTimer;
        public Vector2 Direction;

        public ArenaDashComponent()
        {
            Cooldown = 0f;
            ActiveTime = 0f;
            TrailTimer = 0f;
            Direction = Vector2.UnitX;
        }

        public bool IsDashing => ActiveTime > 0f;
    }

    public struct ArenaTrailComponent
    {
        public Vector2[] Points;
        public int Head;
        public int Count;
        public float WavePhase;

        public ArenaTrailComponent(int capacity)
        {
            Points = new Vector2[Math.Max(8, capacity)];
            Head = 0;
            Count = 0;
            WavePhase = 0f;
        }

        public void Record(Vector2 point)
        {
            Points[Head] = point;
            Head = (Head + 1) % Points.Length;
            Count = Math.Min(Count + 1, Points.Length);
        }

        public Vector2 GetNewest(int age)
        {
            int index = (Head - 1 - age + Points.Length) % Points.Length;
            return Points[index];
        }
    }

    public struct ArenaRunComponent
    {
        public float ElapsedTime;
        public float SpawnTimer;
        public int Kills;
        public int Score;
        public bool IsGameOver;

        public ArenaRunComponent()
        {
            ElapsedTime = 0f;
            SpawnTimer = 0.8f;
            Kills = 0;
            Score = 0;
            IsGameOver = false;
        }
    }

    public struct ArenaVisualComponent
    {
        public Vector2 BaseSize;
        public Vector2 DisplaySize;
        public Color FillColor;
        public Color OutlineColor;
        public float OutlineThickness;
        public float RecoilTimer;
        public ArenaGlyphType Glyph;

        public ArenaVisualComponent(Vector2 baseSize, Color fillColor, Color outlineColor, float outlineThickness = 2f, ArenaGlyphType glyph = ArenaGlyphType.Square)
        {
            BaseSize = baseSize;
            DisplaySize = baseSize;
            FillColor = fillColor;
            OutlineColor = outlineColor;
            OutlineThickness = outlineThickness;
            RecoilTimer = 0f;
            Glyph = glyph;
        }
    }
}
