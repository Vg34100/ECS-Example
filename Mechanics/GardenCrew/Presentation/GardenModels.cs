using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Rendering3D.Data;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>What a model part does when the character moves.</summary>
    public enum GardenPartRole { Body, Leg, Arm, Foot, Wing, Antenna, Flag, Lantern, Head, Mandible, Jaw, Stem, Segment, Mouth, Limb, Hand, Tool, Puff }

    /// <summary>One drawable part of a character with its animation role and pivot (model space, meters).</summary>
    public sealed class GardenRigPart
    {
        public GpuModelPart Gpu;
        public GardenPartRole Role;
        /// <summary>-1 left (-X), +1 right.</summary>
        public int Side;
        /// <summary>Leg pair index (bug: 0 front .. 2 back).</summary>
        public int Index;
        public Vector3 Pivot;
    }

    /// <summary>Per-frame animation inputs for a character.</summary>
    public struct GardenPose
    {
        /// <summary>Walk cycle phase (radians) and how much of a stride is shown (0 = standing).</summary>
        public float Walk, Stride;
        /// <summary>Wing beat phase (radians) and amplitude.</summary>
        public float Flap, FlapAmount;
        public float Time;
        /// <summary>Keeper: right arm raised (whistle) / swung forward (throw), 0..1.</summary>
        public float ArmUp, Throw;
        /// <summary>Creatures: wind-up tell 0..1 (jaws gape, head drops) and the snap bulb's lean (radians, + = forward).</summary>
        public float Windup, Lean;
        /// <summary>Round-4 helpers: the job action 0..1 (ranger strike, scout dig, cotton soak) and carrying (arms up).</summary>
        public float Act, Carry;
    }

    /// <summary>
    /// The four GARDEN CREW characters from the bundled N64-style OBJ (<see cref="GardenAtlas.ModelFile"/>): which group
    /// each one uses, its scale in the world, and a rig (part roles + pivots) for procedural animation: legs and arms swing
    /// from hips and shoulders, bug legs scuttle, golem feet stomp, fairy wings beat, antennae and the pennant sway.
    /// </summary>
    public static class GardenModels
    {
        public const string Keeper = "keeper", Golem = "rock_golem", Carrier = "carrier_bug", Fairy = "leaf_fairy";

        /// <summary>World scale of each character (model meters to garden meters).</summary>
        public const float KeeperScale = 1.3f, CarrierScale = 1.05f, GolemScale = .95f, FairyScale = 1.1f;

        public static string GroupOf(HelperKind kind) => kind switch
        {
            HelperKind.Golem => Golem,
            HelperKind.Fairy => Fairy,
            _ => Carrier,
        };

        public static float ScaleOf(HelperKind kind) => kind switch
        {
            HelperKind.Golem => GolemScale,
            HelperKind.Fairy => FairyScale,
            _ => CarrierScale,
        };

        /// <summary>Height of the model's feet above its own origin (the fairy floats in the file).</summary>
        public static float FootLift(ObjModelGroup group) => group?.Bounds.Min.Y ?? 0f;

        /// <summary>Builds the rig of a group (null when the model or group is missing).</summary>
        public static List<GardenRigPart> BuildRig(GpuModel model, string groupName)
        {
            var group = model?.Data?.Group(groupName);
            if (group == null) return null;
            var rig = new List<GardenRigPart>();
            foreach (var part in group.Parts)
            {
                var gpu = model.Part(part);
                if (gpu == null) continue;
                var rp = new GardenRigPart { Gpu = gpu, Pivot = part.Center };
                Assign(group, part, rp, groupName);
                rig.Add(rp);
            }
            return rig;
        }

        private static void Assign(ObjModelGroup group, ObjModelPart part, GardenRigPart rp, string groupName)
        {
            string n = part.Name;
            string last = n.Substring(n.LastIndexOf('_') + 1);
            bool Is(char c) => last.Length >= 1 && last[0] == c && (last.Length == 1 || char.IsDigit(last[1]));
            int side = Is('l') ? -1 : Is('r') ? 1 : 0;
            rp.Side = side;
            ObjModelPart Anchor(string name) => group.Part(name) ?? part;
            switch (groupName)
            {
                case Keeper:
                    if (n.StartsWith("leg_") || n.StartsWith("boot_")) { rp.Role = GardenPartRole.Leg; rp.Pivot = Anchor(side < 0 ? "leg_l" : "leg_r").TopCenter; }
                    else if (n.StartsWith("arm_") || n.StartsWith("hand_")) { rp.Role = GardenPartRole.Arm; rp.Pivot = Anchor(side < 0 ? "arm_l" : "arm_r").TopCenter - new Vector3(0f, .03f, 0f); }
                    else if (n == "pennant") { rp.Role = GardenPartRole.Flag; var pole = Anchor("pole"); rp.Pivot = pole.TopCenter; }
                    else if (n == "scarf_tail") { rp.Role = GardenPartRole.Flag; rp.Pivot = part.TopCenter; }
                    break;
                case Carrier:
                    if (n.StartsWith("leg_") || n.StartsWith("foot_"))
                    {
                        rp.Role = GardenPartRole.Leg;
                        rp.Index = n[n.Length - 1] - '0';
                        var leg = Anchor("leg_" + (side < 0 ? "l" : "r") + rp.Index);
                        float inner = side < 0 ? leg.Bounds.Max.X : leg.Bounds.Min.X;
                        rp.Pivot = new Vector3(inner, leg.Bounds.Max.Y, (leg.Bounds.Min.Z + leg.Bounds.Max.Z) * .5f);
                    }
                    else if (n.StartsWith("antenna") || n.StartsWith("antip"))
                    {
                        rp.Role = GardenPartRole.Antenna;
                        var a = Anchor(side < 0 ? "antenna_l" : "antenna_r");
                        rp.Pivot = new Vector3(a.Center.X, a.Bounds.Min.Y, a.Center.Z);
                    }
                    break;
                case Golem:
                    if (n.StartsWith("foot_")) { rp.Role = GardenPartRole.Foot; rp.Pivot = part.Center; }
                    else if (n.StartsWith("shoulder_") || n.StartsWith("arm_") || n.StartsWith("fist_")) { rp.Role = GardenPartRole.Arm; rp.Pivot = Anchor(side < 0 ? "shoulder_l" : "shoulder_r").Center; }
                    break;
                case Fairy:
                    if (n.StartsWith("wing_"))
                    {
                        rp.Role = GardenPartRole.Wing;
                        var w = Anchor(side < 0 ? "wing_up_l" : "wing_up_r");
                        float inner = side < 0 ? w.Bounds.Max.X : w.Bounds.Min.X;
                        rp.Pivot = new Vector3(inner, w.Bounds.Min.Y, w.Center.Z);
                    }
                    else if (n.StartsWith("lantern")) { rp.Role = GardenPartRole.Lantern; var s = Anchor("lantern_stalk"); rp.Pivot = new Vector3(s.Center.X, s.Bounds.Min.Y, s.Center.Z); }
                    break;
            }
        }

        /// <summary>Local transform of one part for a pose (model space; applied before the character's world matrix).</summary>
        public static Matrix PartMatrix(GardenRigPart p, in GardenPose pose, string groupName)
        {
            float s = MathF.Sin(pose.Walk) * pose.Stride;
            Matrix About(Matrix r) => Matrix.CreateTranslation(-p.Pivot) * r * Matrix.CreateTranslation(p.Pivot);
            switch (p.Role)
            {
                case GardenPartRole.Leg when groupName == Carrier:
                {
                    // Tripod gait: alternate legs swing forward/back round the hip and lift a little.
                    float phase = pose.Walk + (p.Index % 2 == 0 ? 0f : MathF.PI) + (p.Side < 0 ? 0f : MathF.PI);
                    float swing = MathF.Sin(phase) * .45f * pose.Stride;
                    float lift = MathF.Max(0f, MathF.Cos(phase)) * .35f * pose.Stride;
                    return About(Matrix.CreateRotationZ(-lift * p.Side) * Matrix.CreateRotationY(swing));
                }
                case GardenPartRole.Leg:
                    return About(Matrix.CreateRotationX(s * .7f * p.Side));
                case GardenPartRole.Arm when groupName == Golem:
                    return About(Matrix.CreateRotationX(-s * .5f * p.Side + MathF.Sin(pose.Time * 1.3f) * .04f));
                case GardenPartRole.Arm:
                {
                    float a = -s * .6f * p.Side;
                    if (p.Side > 0) a = MathHelper.Lerp(a, 2.5f, pose.ArmUp) + pose.Throw * 1.6f;
                    else a = MathHelper.Lerp(a, .4f, pose.ArmUp);
                    return About(Matrix.CreateRotationX(a) * Matrix.CreateRotationZ(-.08f * p.Side));
                }
                case GardenPartRole.Foot:
                {
                    float phase = pose.Walk + (p.Side < 0 ? 0f : MathF.PI);
                    float fwd = MathF.Sin(phase) * .14f * pose.Stride;
                    float up = MathF.Max(0f, MathF.Cos(phase)) * .1f * pose.Stride;
                    return Matrix.CreateTranslation(0f, up, -fwd);
                }
                case GardenPartRole.Wing:
                {
                    float beat = MathF.Sin(pose.Flap) * pose.FlapAmount;
                    return About(Matrix.CreateRotationZ(beat * -p.Side + .2f * -p.Side) * Matrix.CreateRotationY(MathF.Sin(pose.Flap * .5f) * .15f * p.Side));
                }
                case GardenPartRole.Antenna:
                    return About(Matrix.CreateRotationX(MathF.Sin(pose.Time * 6f + p.Side) * .18f + s * .1f));
                case GardenPartRole.Flag:
                    return About(Matrix.CreateRotationY(MathF.Sin(pose.Time * 4f) * .3f) * Matrix.CreateRotationX(s * .08f));
                case GardenPartRole.Lantern:
                    return About(Matrix.CreateRotationZ(MathF.Sin(pose.Time * 2.4f) * .15f) * Matrix.CreateRotationX(MathF.Cos(pose.Time * 1.9f) * .12f));
                default:
                    return Matrix.Identity;
            }
        }
    }
}
