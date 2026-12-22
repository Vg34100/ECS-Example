using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>Drops and pickups: glints, hearts, seeds, keys, heart pieces, containers, wardstones (position = center).</summary>
    public class TdPickupSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null || TdQuery.Frozen(world, session)) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            var pb = TdQuery.Bounds(world, player);
            pb.Inflate(3, 3);
            foreach (var e in world.Query<TdPickupComponent, PositionComponent>().ToList())
            {
                var pickup = world.GetComponent<TdPickupComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                pickup.Age += deltaTime;
                if (pickup.Lifetime > 0f && pickup.Age >= pickup.Lifetime) { world.RemoveEntity(e); continue; }
                world.AddComponent(e, pickup);
                if (pc.Action == TdPlayerAction.Dead || pc.Action == TdPlayerAction.Falling) continue;
                if (pickup.Age < 0.25f && !pickup.Hooked) continue; // let drops pop before they can be taken
                if (!pb.Contains(pos)) continue;
                Collect(world, session, e, pickup, pos);
            }
        }

        private static void Collect(World world, TdSession session, Entity e, TdPickupComponent pickup, Vector2 at)
        {
            world.RemoveEntity(e);
            if (!string.IsNullOrEmpty(pickup.Flag)) session.SetFlag(pickup.Flag);
            switch (pickup.Kind)
            {
                case TdPickupKind.Glint: TdRules.Give(session, "glints:1"); TdSounds.Play(TdSounds.Glint, 0.6f); TdActions.FloatText(world, at, "+1", new Color(140, 240, 255)); break;
                case TdPickupKind.GlintFive: TdRules.Give(session, "glints:5"); TdSounds.Play(TdSounds.Glint, 0.8f, 0.2f); TdActions.FloatText(world, at, "+5", new Color(255, 220, 120)); break;
                case TdPickupKind.Heart: TdRules.Give(session, "heart:2"); TdActions.SyncPlayerHealth(world, session); TdSounds.Play(TdSounds.Heart); break;
                case TdPickupKind.Seeds: TdRules.Give(session, "seedrefill:3"); TdSounds.Play(TdSounds.Glint, 0.6f, -0.2f); TdActions.FloatText(world, at, "+3 SEEDS", new Color(255, 200, 140)); break;
                case TdPickupKind.SmallKey: TdActions.Reward(world, session, "key"); break;
                case TdPickupKind.HeartPiece: TdActions.Reward(world, session, "piece"); break;
                case TdPickupKind.HeartContainer: TdActions.Reward(world, session, "container"); break;
                case TdPickupKind.Wardstone: TdActions.Reward(world, session, "stone"); break;
            }
            TdActions.Burst(world, at, TdFxKind.Sparkle, new Color(255, 255, 220), 4, 30f, 0.3f);
        }

        public static Entity Spawn(World world, TdSession session, Vector2 center, TdPickupKind kind, float lifetime, string flag = null)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(center.X, center.Y));
            world.AddComponent(e, new TdPickupComponent { Kind = kind, Lifetime = lifetime, Flag = flag });
            world.AddComponent(e, new TdRoomEntityComponent { Room = session.Room });
            return e;
        }

        /// <summary>One roll on a drop table (chances 0..1, checked in order; nothing when all miss).</summary>
        public static void RollDrop(World world, TdSession session, Vector2 at, float glint, float glintFive, float heart, float seeds)
        {
            var random = WorldRandom.Get(world);
            double r = random.NextDouble();
            TdPickupKind? kind = null;
            bool hurt = session.Save.Health < session.Save.MaxHealth;
            if ((r -= glintFive) < 0) kind = TdPickupKind.GlintFive;
            else if (hurt && (r -= heart) < 0) kind = TdPickupKind.Heart;
            else if (session.Save.HasSeeds && session.Save.Seeds < session.Save.SeedsMax && (r -= seeds) < 0) kind = TdPickupKind.Seeds;
            else if ((r -= glint) < 0) kind = TdPickupKind.Glint;
            if (kind.HasValue) Spawn(world, session, at, kind.Value, TdTuning.PickupLifetime);
        }
    }
}
