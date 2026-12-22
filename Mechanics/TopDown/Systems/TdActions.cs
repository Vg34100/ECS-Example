using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>Shared gameplay actions with feedback: rewards (item pose / toast), player damage, effects.</summary>
    public static class TdActions
    {
        /// <summary>Gives a reward: big items pose with a banner, small ones pop a toast.</summary>
        public static void Reward(World world, TdSession session, string id)
        {
            if (!TdRules.Give(session, id)) return;
            var (title, sub) = TdText.ItemBanner(id);
            SyncPlayerHealth(world, session);
            var player = TdQuery.Player(world);
            if (TdRules.IsBigItem(id) && player != null)
            {
                var pc = world.GetComponent<TdPlayerComponent>(player);
                pc.Action = TdPlayerAction.ItemGet;
                pc.ActionTime = 0f;
                pc.HeldItem = TdText.Parse(id).kind;
                world.AddComponent(player, pc);
                var v = world.GetComponent<VelocityComponent>(player); v.Value = Vector2.Zero; world.AddComponent(player, v);
                session.ShowBanner(title, sub, 3.6f);
                TdSounds.Play(TdSounds.Item);
                Burst(world, TdQuery.Center(world, player) + new Vector2(0, -12), TdFxKind.Sparkle, new Color(255, 240, 160), 10, 50f);
            }
            else
            {
                session.ShowToast(title);
                TdSounds.Play(id.StartsWith("key") ? TdSounds.Key : TdSounds.Glint);
            }
            TdSaveStore.Save(session.Save);
        }

        /// <summary>Copies the save's health into the player's StatsComponent (targeting and i-frames read it).</summary>
        public static void SyncPlayerHealth(World world, TdSession session)
        {
            var player = TdQuery.Player(world);
            if (player == null || !world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            stats.MaxHealth = session.Save.MaxHealth;
            stats.Health = session.Save.Health;
            stats.IsDead = session.Save.Health <= 0;
            world.AddComponent(player, stats);
        }

        /// <summary>Hurts the player (half hearts) with knockback from <paramref name="from"/>. False if i-frames or already dying.</summary>
        public static bool HurtPlayer(World world, TdSession session, int damage, Vector2 from)
        {
            var player = TdQuery.Player(world);
            if (player == null) return false;
            var stats = world.GetComponent<StatsComponent>(player);
            var pc = world.GetComponent<TdPlayerComponent>(player);
            if (stats.IsProtected || pc.Action == TdPlayerAction.Dead || pc.Action == TdPlayerAction.Falling || pc.Action == TdPlayerAction.ItemGet) return false;
            bool fatal = TdRules.Hurt(session.Save, damage);
            SyncPlayerHealth(world, session);
            InvulnerabilitySystem.Grant(world, player, TdTuning.HurtInvulnerable);
            Vector2 center = TdQuery.Center(world, player);
            Vector2 away = center - from;
            if (away.LengthSquared() < 0.01f) away = -pc.Facing;
            away.Normalize();
            world.AddComponent(player, new KnockbackComponent(away * TdTuning.HurtKnockback, decay: 11f));
            pc.HurtFlash = 0.2f;
            if (pc.Action == TdPlayerAction.Sword || pc.Action == TdPlayerAction.HookOut) pc.Action = TdPlayerAction.Free;
            if (fatal)
            {
                pc.Action = TdPlayerAction.Dead;
                pc.ActionTime = 0f;
                session.Save.Deaths++;
                TdSounds.Play(TdSounds.Fall);
            }
            world.AddComponent(player, pc);
            TdSounds.Play(TdSounds.Hurt);
            CameraShakeSystem.TriggerShake(world, fatal ? 0.6f : 0.35f);
            HitStop.Trigger(world, 0.07f, 0.2f);
            Burst(world, center, TdFxKind.Spark, new Color(255, 120, 120), 6, 70f);
            return true;
        }

        public static void Burst(World world, Vector2 at, TdFxKind kind, Color color, int count, float speed, float life = 0.4f, float size = 2f)
        {
            var random = WorldRandom.Get(world);
            for (int i = 0; i < count; i++)
            {
                float a = (float)(random.NextDouble() * MathHelper.TwoPi);
                float s = speed * (0.4f + (float)random.NextDouble() * 0.6f);
                var e = world.CreateEntity();
                world.AddComponent(e, new TdFxComponent
                {
                    Kind = kind, Position = at, Velocity = new Vector2(MathF.Cos(a), MathF.Sin(a)) * s, Life = life * (0.7f + (float)random.NextDouble() * 0.6f),
                    Size = size, Color = color,
                });
            }
        }

        public static void Ring(World world, Vector2 at, Color color, float radius, float life = 0.35f)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new TdFxComponent { Kind = TdFxKind.Ring, Position = at, Life = life, Size = radius, Color = color });
        }

        public static void FloatText(World world, Vector2 at, string text, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new TdFxComponent { Kind = TdFxKind.Text, Position = at, Velocity = new Vector2(0, -18f), Life = 0.9f, Text = text, Color = color });
        }
    }
}
