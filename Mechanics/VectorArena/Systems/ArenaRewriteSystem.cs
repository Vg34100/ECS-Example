using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE REWRITE, per frame (before movement and the generic ChannelSystem): gives the player a channel while
    /// REWRITE is on and feeds it the held input (REWRITE binding, pad X); keeps enemies targetable so allies can hunt them;
    /// ages allies and removes the ones that died or wore out (no kill credit). Switching REWRITE off removes its allies.
    /// </summary>
    public class ArenaRewriteSystem
    {
        public void Update(World world, float deltaTime)
        {
            bool held = false;
            if (ArenaRewrite.IsOn(world))
            {
                var gamePad = InputDevices.GamePad();
                held = VectorControls.Map.IsDown(VectorControls.Rewrite, InputDevices.Keyboard(), InputDevices.Mouse()) ||
                       (gamePad.IsConnected && gamePad.Buttons.X == ButtonState.Pressed);
            }
            Tick(world, deltaTime, held);
        }

        /// <summary>The frame's work with the input already read (tests and the bot path call this).</summary>
        internal static void Tick(World world, float deltaTime, bool held)
        {
            bool on = ArenaRewrite.IsOn(world);
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                if (on)
                {
                    var channel = world.TryGetComponent<ChannelComponent>(player, out var existing)
                        ? existing : new ChannelComponent(ArenaRewriteTuning.Range, ArenaRewriteTuning.BreakRange, ArenaRewriteTuning.MoveMultiplier);
                    channel.Held = held;
                    world.AddComponent(player, channel);
                }
                else if (world.HasComponent<ChannelComponent>(player))
                {
                    world.RemoveComponent<ChannelComponent>(player);
                    world.RemoveComponent<MoveSpeedMultiplierComponent>(player);
                }
            }

            Story.StoryRewrite.HoldShapes(world); // Story cages / the damaged Chaser stay still and harmless
            if (!on)
            {
                foreach (var ally in ArenaRewrite.Allies(world)) ArenaRewrite.Release(world, ally, "switched off", quiet: true);
                return;
            }

            // Allies hunt with SeekTarget, which only sees Targetable entities: make every hostile body a target.
            foreach (var enemy in world.Query<ArenaEnemyComponent, FactionComponent>().ToList())
                if (!world.HasComponent<TargetableComponent>(enemy) && world.GetComponent<FactionComponent>(enemy).Value == Faction.Enemy)
                    world.AddComponent(enemy, new TargetableComponent());

            bool live = !ArenaRewrite.IsSuspended(world) && !GameplayPause.IsActive(world);
            if (live) Conversion.Data.ObjectRewrite.Age(world, deltaTime);
            if (live) ArenaObjectRewrites.TickStrikes(world, deltaTime); // M11 clones, M15 ring fragments
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                if (live) ArenaObjectRewrites.TickHatcheries(world, player, deltaTime);
                // ECHO ship: an echo takes a slot, so a new echo over a full roster breaks the oldest rewrite down.
                foreach (var group in Conversion.Data.ConversionRoster.OverCap(world, player.Id, ArenaRewrite.MaxAllies(world), 0))
                    foreach (var ally in group) ArenaRewrite.Release(world, ally, "made room for an echo");
                break;
            }
            foreach (var ally in ArenaRewrite.Allies(world))
            {
                if (!world.GetEntities().Contains(ally)) continue; // went with its group this frame
                if (world.TryGetComponent<StatsComponent>(ally, out var stats) && stats.IsDead)
                {
                    // Units rewritten together go together (a Sweeper end is useless without its partner).
                    if (world.TryGetComponent<ConvertedComponent>(ally, out var lost))
                        foreach (var member in world.Query<ConvertedComponent>().ToList())
                            if (member != ally && world.GetComponent<ConvertedComponent>(member).Group == lost.Group) ArenaRewrite.Release(world, member, "lost its partner", quiet: true);
                    float age = world.TryGetComponent<ArenaRewrittenComponent>(ally, out var gone) ? gone.Age : 0f;
                    ArenaRewrite.Release(world, ally, age >= ArenaRewrite.AllySeconds(world) - .5f ? "wore out" : "killed");
                    continue;
                }
                if (!live) continue;
                var rewritten = world.GetComponent<ArenaRewrittenComponent>(ally);
                bool flashing = rewritten.Age <= ArenaRewriteTuning.FlashSettleSeconds;
                rewritten.Age += deltaTime;
                world.AddComponent(ally, rewritten);
                if (flashing && world.TryGetComponent<ArenaVisualComponent>(ally, out var visual))
                {
                    visual.FillColor = FlashColor(rewritten.Age);
                    world.AddComponent(ally, visual);
                }
                if (world.TryGetComponent<ConvertedComponent>(ally, out var converted)) { converted.Age += deltaTime; world.AddComponent(ally, converted); }
            }
        }

        /// <summary>The body fill after a rewrite: white, then the player's cyan, then the dark ally core (by ally age).</summary>
        internal static Color FlashColor(float age)
        {
            if (age <= ArenaRewriteTuning.FlashWhiteSeconds) return Color.White;
            if (age <= ArenaRewriteTuning.FlashCyanSeconds)
                return Color.Lerp(Color.White, ArenaRewriteTuning.AllyColor, (age - ArenaRewriteTuning.FlashWhiteSeconds) / (ArenaRewriteTuning.FlashCyanSeconds - ArenaRewriteTuning.FlashWhiteSeconds));
            if (age <= ArenaRewriteTuning.FlashSettleSeconds)
                return Color.Lerp(ArenaRewriteTuning.AllyColor, ArenaRewriteTuning.AllyCore, (age - ArenaRewriteTuning.FlashCyanSeconds) / (ArenaRewriteTuning.FlashSettleSeconds - ArenaRewriteTuning.FlashCyanSeconds));
            return ArenaRewriteTuning.AllyCore;
        }
    }

    /// <summary>
    /// PROTOTYPE REWRITE: enemy shots hit allies too (ArenaCombatSystem only checks the player). Runs before StatsSystem /
    /// ArenaDeathSystem; the shot is used up on the first ally it touches.
    /// </summary>
    public class ArenaRewriteShotSystem
    {
        private readonly StatsSystem _stats;
        public ArenaRewriteShotSystem(StatsSystem stats) { _stats = stats; }

        public void Update(World world, float deltaTime)
        {
            if (ArenaRewrite.IsSuspended(world) || GameplayPause.IsActive(world)) return;
            var allies = world.Query<ArenaRewrittenComponent, PositionComponent, ColliderComponent>()
                .Where(a => !(world.TryGetComponent<StatsComponent>(a, out var s) && s.IsDead)).ToList();
            if (allies.Count == 0) return;
            var used = new List<Entity>();
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
                if (projectile.IsPlayerOwned) continue;
                Rectangle bounds = Swept(world, shot, projectile.PreviousPosition);
                foreach (var ally in allies)
                {
                    if (!bounds.Intersects(Bounds(world, ally))) continue;
                    if (_stats != null) _stats.ApplyDamage(world, ally, projectile.Damage, shot);
                    else if (world.TryGetComponent<StatsComponent>(ally, out var stats)) { stats.TakeDamage(projectile.Damage); world.AddComponent(ally, stats); }
                    used.Add(shot);
                    break;
                }
            }
            foreach (var shot in used) world.RemoveEntity(shot);
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var position = world.GetComponent<PositionComponent>(entity).Value;
            var collider = world.GetComponent<ColliderComponent>(entity).Bounds;
            return new Rectangle((int)position.X + collider.X, (int)position.Y + collider.Y, collider.Width, collider.Height);
        }

        private static Rectangle Swept(World world, Entity entity, Vector2 previous)
        {
            var current = Bounds(world, entity);
            if (previous == Vector2.Zero) return current;
            var collider = world.GetComponent<ColliderComponent>(entity).Bounds;
            return Rectangle.Union(current, new Rectangle((int)previous.X + collider.X, (int)previous.Y + collider.Y, collider.Width, collider.Height));
        }
    }
}
