using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Particles, popups, toast timer, switch flash, wind-gust whoosh, lantern flicker, flag waving.</summary>
    public sealed class PipFxSystem
    {
        private readonly PipContext _ctx;
        private bool _gustWasOn;
        public PipFxSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            _ctx.ToastTime = Math.Max(0f, _ctx.ToastTime - deltaTime);
            if (_ctx.Level != null) _ctx.Level.SwitchFlash = Math.Max(0f, _ctx.Level.SwitchFlash - deltaTime);
            foreach (var e in world.Query<PipParticleComponent>().ToList())
            {
                var p = world.GetComponent<PipParticleComponent>(e);
                p.Life -= deltaTime;
                if (p.Life <= 0f) { world.RemoveEntity(e); continue; }
                p.Velocity.Y += p.Gravity * deltaTime;
                p.Velocity *= MathF.Max(0f, 1f - 1.5f * deltaTime);
                p.Position += p.Velocity * deltaTime;
                world.AddComponent(e, p);
            }
            foreach (var e in world.Query<PipPopupComponent>().ToList())
            {
                var p = world.GetComponent<PipPopupComponent>(e);
                p.Life -= deltaTime;
                if (p.Life <= 0f) { world.RemoveEntity(e); continue; }
                p.Position.Y -= 22f * deltaTime;
                world.AddComponent(e, p);
            }
            foreach (var e in world.Query<PipFlagComponent>().ToList())
            {
                var f = world.GetComponent<PipFlagComponent>(e);
                f.Wave += deltaTime * (f.Reached ? 6f : 2f);
                world.AddComponent(e, f);
            }
            bool gust = false;
            foreach (var e in world.Query<ForceZoneComponent>())
            {
                var z = world.GetComponent<ForceZoneComponent>(e);
                if (z.Period > 0f && z.IsOn) gust = true;
            }
            if (gust && !_gustWasOn && deltaTime > 0f) _ctx.Audio.Play(PipSound.Gust, 0.5f);
            _gustWasOn = gust;
        }
    }
}
