using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.Creatures3D.Systems;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>Particles, sounds, shake and hit stop for GARDEN CREW moments (presentation only).</summary>
    public static class GardenFeedback
    {
        public static void Pulled(World world, Vector3 at, HelperKind kind)
        {
            Particle3DSystem.Burst(world, at + new Vector3(0f, .2f, 0f), new Color(120, 90, 60), 10, 3f, .5f, .1f);
            Particle3DSystem.Burst(world, at + new Vector3(0f, .4f, 0f), GardenKinds.Of(kind).Color, 6, 2f, .5f, .09f);
            GardenSounds.Play(GardenSfx.Pull, .8f, kind == HelperKind.Golem ? -.3f : kind == HelperKind.Fairy ? .3f : 0f);
        }

        public static void WallBroken(World world, Vector3 at, Vector3 size)
        {
            Particle3DSystem.Burst(world, at + new Vector3(0f, 1f, 0f), new Color(160, 128, 104), 40, 6f, .9f, .25f);
            Camera3DSystem.Shake(world, .35f, .35f);
            HitStop.Trigger(world, .06f);
            GardenSounds.Play(GardenSfx.WallBreak);
        }

        public static void Delivered(World world, Vector3 at, bool treasure)
        {
            Particle3DSystem.Burst(world, at + new Vector3(0f, .8f, 0f), treasure ? new Color(255, 226, 120) : new Color(255, 250, 220), treasure ? 30 : 12, treasure ? 5f : 3f, .8f, .12f, 6f, 1.4f, .6f);
            GardenSounds.Play(treasure ? GardenSfx.Treasure : GardenSfx.Deliver);
        }

        public static void CreatureDied(World world, Vector3 at, CreatureKind kind)
        {
            Particle3DSystem.Burst(world, at + new Vector3(0f, .6f, 0f), new Color(200, 70, 90), kind == CreatureKind.Ironhorn ? 60 : 22, kind == CreatureKind.Ironhorn ? 8f : 5f, .8f, .16f);
            HitStop.Trigger(world, kind == CreatureKind.Ironhorn ? .2f : .07f, .1f);
            Camera3DSystem.Shake(world, kind == CreatureKind.Ironhorn ? .8f : .2f, kind == CreatureKind.Ironhorn ? .7f : .18f);
            GardenSounds.Play(GardenSfx.CreatureDie, 1f, kind == CreatureKind.Ironhorn ? -.5f : 0f);
        }
    }

    /// <summary>Reacts to the shared squad / creature events with feedback (runs after the gameplay systems).</summary>
    public class GardenFeedbackSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var ev in SquadRules.Events(world).ToList())
            {
                switch (ev.Type)
                {
                    case SquadEventType.Thrown:
                        GardenSounds.Play(GardenSfx.Throw, .5f, ev.Kind == (int)HelperKind.Golem ? -.4f : ev.Kind == (int)HelperKind.Fairy ? .4f : 0f);
                        break;
                    case SquadEventType.Landed:
                        Particle3DSystem.Burst(world, ev.Position, new Color(130, 110, 80), 3, 1.5f, .3f, .07f);
                        GardenSounds.Play(GardenSfx.Land, .3f);
                        break;
                    case SquadEventType.Whistled:
                        GardenSounds.Play(GardenSfx.Whistle, .6f);
                        break;
                    case SquadEventType.Lifted:
                        GardenSounds.Play(GardenSfx.Lift, .5f);
                        break;
                    case SquadEventType.Latched:
                        GardenSounds.Play(GardenSfx.CreatureHit, .4f);
                        break;
                    case SquadEventType.ShakenOff:
                        Particle3DSystem.Burst(world, ev.Position + new Vector3(0f, .8f, 0f), new Color(240, 240, 220), 10, 4f, .4f, .08f);
                        GardenSounds.Play(GardenSfx.Splash, .5f, -.3f);
                        break;
                    case SquadEventType.Lost:
                        Particle3DSystem.Burst(world, ev.Position + new Vector3(0f, .3f, 0f), GardenKinds.ColorOf(Math.Max(0, ev.Kind)), 8, 3f, .6f, .09f);
                        break;
                    case SquadEventType.Swapped:
                        GardenSounds.Play(GardenSfx.Swap, .5f);
                        break;
                    case SquadEventType.Dismissed:
                        GardenSounds.Play(GardenSfx.UiBack, .5f);
                        break;
                    case SquadEventType.RangedHit:
                        // A pebble lands: a puff of grit where it hit.
                        Particle3DSystem.Burst(world, ev.Position, new Color(150, 140, 126), 5, 2.5f, .3f, .07f);
                        GardenSounds.Play(GardenSfx.CreatureHit, .35f, .4f);
                        break;
                }
            }

            foreach (var ev in CreatureBrainSystem.Events(world).ToList())
            {
                switch (ev.Type)
                {
                    case CreatureEventType.Bite:
                        GardenSounds.Play(GardenSfx.Chomp, .8f);
                        Particle3DSystem.Burst(world, ev.Position + new Vector3(0f, .4f, 0f), new Color(250, 250, 240), 6, 2.5f, .3f, .08f);
                        if (ev.Count > 0) Camera3DSystem.Shake(world, .15f, .12f);
                        break;
                    case CreatureEventType.Spit:
                        GardenSounds.Play(GardenSfx.Splash, .5f, .4f);
                        break;
                    case CreatureEventType.Splash:
                        Particle3DSystem.Burst(world, ev.Position + new Vector3(0f, .1f, 0f), new Color(170, 210, 80), 16, 3.5f, .6f, .12f);
                        GardenSounds.Play(GardenSfx.Splash, .7f);
                        break;
                    case CreatureEventType.ChargeStart:
                        GardenSounds.Play(GardenSfx.Charge, .8f);
                        break;
                    case CreatureEventType.ChargeHitWall:
                        Particle3DSystem.Burst(world, ev.Position + new Vector3(0f, 1f, 0f), new Color(200, 190, 170), 30, 6f, .8f, .2f);
                        Camera3DSystem.Shake(world, .5f, .55f);
                        HitStop.Trigger(world, .1f);
                        GardenSounds.Play(GardenSfx.WallBreak, .8f, -.3f);
                        break;
                    case CreatureEventType.HurtPrey:
                        GardenSounds.Play(GardenSfx.Hurt, .8f);
                        break;
                }
            }
        }
    }
}
