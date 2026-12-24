using System;
using System.Linq;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Companion.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Before the shared CompanionSystem: points Mote at Pip (anchor, facing).</summary>
    public sealed class PipMoteAnchorSystem
    {
        private readonly PipContext _ctx;
        public PipMoteAnchorSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            if (!PipWorld.TryHero(world, out _, out var body) || !PipWorld.TryMote(world, out var mote, out var c)) return;
            c.OwnerAnchor = body.Center + new Vector2(0f, -3f);
            c.OwnerFacing = body.Facing;
            world.AddComponent(mote, c);
            _ctx.MoteBefore = c.State;
        }
    }

    /// <summary>
    /// After the shared CompanionSystem: what a thrown Mote touches. Blocks (cracked, switch, prize), lanterns, enemies
    /// (dazed), pickups (collected from afar). Also keeps Mote's light and position in sync.
    /// </summary>
    public sealed class PipMoteSystem
    {
        private readonly PipContext _ctx;
        private float _trail;
        public PipMoteSystem(PipContext ctx) { _ctx = ctx; }

        /// <summary>Lights a lantern (Mote flew into it, or a FIREFLY Pip touched it).</summary>
        public static void Light(World world, PipContext ctx, Entity e)
        {
            var lantern = world.GetComponent<PipLanternComponent>(e);
            if (lantern.Lit) return;
            lantern.Lit = true;
            world.AddComponent(e, lantern);
            world.AddComponent(e, new LightSourceComponent(PipTuning.LanternLight, 1f, 0.55f));
            ctx.Audio.Play(PipSound.Lantern);
            PipWorld.Burst(world, new Vector2(lantern.Tile.X * 16 + 8, lantern.Tile.Y * 16 + 8), new Color(255, 210, 120), 14, 90f, 0.6f, -40f);
        }

        /// <summary>Solid test for the companion: tiles that block Mote (one-ways do not).</summary>
        public static Func<Vector2, bool> SolidTest(PipContext ctx) => p =>
        {
            var level = ctx.Level;
            if (level == null) return false;
            return new SideScrollerGrid(level.Map, int.MaxValue, true).IsSolid((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y));
        };

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || !PipWorld.TryMote(world, out var mote, out var c)) return;
            world.AddComponent(mote, new PositionComponent { Value = c.Position });
            if (world.TryGetComponent<LightSourceComponent>(mote, out var light))
            {
                light.Radius = c.IsThrown ? PipTuning.MoteLightThrown : PipTuning.MoteLight;
                world.AddComponent(mote, light);
            }
            if (_ctx.Suspended(world) || deltaTime <= 0f) return;

            if (_ctx.MoteBefore == CompanionState.Aiming && c.State == CompanionState.Outbound)
            {
                _ctx.Audio.Play(PipSound.Throw);
                _ctx.StatThrows++;
                if (PipWorld.TryHero(world, out var hero, out _))
                {
                    var h = world.GetComponent<PipHeroComponent>(hero);
                    h.ThrowAnim = 0.2f;
                    world.AddComponent(hero, h);
                }
            }

            // It just bounced off terrain: hit whatever block is there.
            if (_ctx.MoteBefore == CompanionState.Outbound && c.State == CompanionState.Returning && c.Travelled < c.Range - 1f)
            {
                var grid = _ctx.Level.Map.Grid();
                var tile = PipMoves.HitTile(c.Position, c.AimDirection, (x, y) => grid.IsSolid(x, y));
                if (PipBlocks.Bump(world, _ctx, tile, fromMote: true)) PipWorld.Burst(world, c.Position, new Color(250, 250, 170), 6, 70f, 0.3f, 0f);
                else _ctx.Audio.Play(PipSound.MoteHit, 0.5f);
            }

            // Dive catch: a diving Pip grabs the thrown Mote, gets the dive back and pops up.
            if (c.IsThrown && PipWorld.TryHero(world, out var catcher, out var cbody) &&
                world.TryGetComponent<SideMoveStateComponent>(catcher, out var cmoves) &&
                world.TryGetComponent<SideDashComponent>(catcher, out var cdive) &&
                PipMoves.TryCatch(ref cbody, ref cmoves, ref c, cdive))
            {
                world.AddComponent(catcher, cbody);
                world.AddComponent(catcher, cmoves);
                world.AddComponent(mote, c);
                _ctx.StatCatches++;
                _ctx.Audio.Play(PipSound.Catch);
                PipWorld.Burst(world, cbody.Center, new Color(255, 250, 170), 10, 90f, 0.4f, 0f);
                PipWorld.Popup(world, cbody.Center - new Vector2(0, 16), "CATCH!", new Color(255, 250, 170));
                return;
            }

            if (!c.IsThrown) return;
            _trail -= deltaTime;
            if (_trail <= 0f)
            {
                _trail = PipJuice.MoteTrailEvery;
                var pe = world.CreateEntity();
                world.AddComponent(pe, new PipParticleComponent
                {
                    Position = c.Position + new Vector2(PipWorld.Rand(world, -2f, 2f), PipWorld.Rand(world, -2f, 2f)),
                    Velocity = new Vector2(PipWorld.Rand(world, -12f, 12f), PipWorld.Rand(world, -12f, 12f)),
                    Life = 0.35f, MaxLife = 0.35f, Color = new Color(235, 255, 160), Size = 2f, Gravity = -10f,
                });
            }
            var hit = new Rectangle((int)c.Position.X - 5, (int)c.Position.Y - 5, 10, 10);

            foreach (var e in world.Query<PipLanternComponent>().ToList())
            {
                var lantern = world.GetComponent<PipLanternComponent>(e);
                if (lantern.Lit) continue;
                var r = new Rectangle(lantern.Tile.X * 16 + 2, lantern.Tile.Y * 16 + 2, 12, 12);
                if (!r.Intersects(hit)) continue;
                Light(world, _ctx, e);
            }

            if (c.State == CompanionState.Outbound)
            {
                foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>().ToList())
                {
                    var enemy = world.GetComponent<PipEnemyComponent>(e);
                    var body = world.GetComponent<SideScrollerBodyComponent>(e);
                    if (!body.Bounds.Intersects(hit)) continue;
                    if (enemy.Kind == PipEnemyKind.Boss) PipBoss.MoteHit(world, _ctx, e);
                    else if (enemy.Flipped <= 0f) PipEnemySystem.Daze(world, _ctx, e);
                    else continue;
                    CompanionSystem.Recall(ref c);
                    world.AddComponent(mote, c);
                    break;
                }
            }

            // Mote grabs seeds and sunstones it flies through.
            foreach (var e in world.Query<PipPickupComponent>().ToList())
            {
                var p = world.GetComponent<PipPickupComponent>(e);
                if (p.Life > 0f || (p.Kind != PipPickupKind.Seed && p.Kind != PipPickupKind.Sunstone)) continue;
                if (Vector2.Distance(p.Position, c.Position) > 11f) continue;
                PipPickupSystem.Collect(world, _ctx, e, p);
            }
        }
    }
}
