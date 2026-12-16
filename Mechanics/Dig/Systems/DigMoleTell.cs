using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What a buried mole shows (the painter draws it; tests read it): cracks over its body, a bump on the
    /// nearest rock surface it is under, and while it sits at a breach the red breach tell with a "!".</summary>
    public struct DigMoleTellView
    {
        /// <summary>Anything to draw: buried and the miner within DigCritterAiRules.MoleTellRange (or breaching).</summary>
        public bool Visible;
        /// <summary>Its centre (cracks there).</summary>
        public Vector2 At;
        /// <summary>0..1: resting buried is fainter than digging.</summary>
        public float Strength;
        /// <summary>The nearest open cell within DigCritterAiRules.MoleBumpReach px (the bump), and the way out of the rock there.</summary>
        public bool HasBump;
        public Vector2 Bump;
        public Vector2 BumpNormal;
        /// <summary>Sitting at its breach: 0..1 of DigCritterAiRules.MoleBreachTell.</summary>
        public bool Breaching;
        public float Breach;
        public bool Moving;
    }

    public static class DigMoleTell
    {
        public static DigMoleTellView Of(in DigWorldComponent map, in DigMoleComponent mole, Vector2 center, Vector2? miner)
        {
            var view = new DigMoleTellView { At = center };
            if (!mole.IsBuried) return view;
            view.Breaching = mole.State == DigMoleState.Surfacing && mole.BreachTimer > 0f;
            bool near = miner.HasValue && Vector2.Distance(center, miner.Value) <= DigCritterAiRules.MoleTellRange;
            if (!near && !view.Breaching) return view;
            view.Visible = true;
            view.Moving = mole.State == DigMoleState.Burrowing || (mole.State == DigMoleState.Surfacing && !view.Breaching);
            view.Strength = mole.Digging ? 1f : 0.6f;
            if (view.Breaching)
            {
                view.Breach = Math.Clamp(mole.BreachTimer / DigCritterAiRules.MoleBreachTell, 0f, 1f);
                view.HasBump = true;
                view.Bump = mole.BreachAt;
                view.BumpNormal = mole.BreachDir.LengthSquared() > 0.01f ? Vector2.Normalize(mole.BreachDir) : -Vector2.UnitY;
                return view;
            }
            view.HasBump = NearestAir(map, center, DigCritterAiRules.MoleBumpReach, out view.Bump, out view.BumpNormal);
            return view;
        }

        /// <summary>The nearest open cell within <paramref name="reach"/> px along 16 headings, and the heading to it.</summary>
        public static bool NearestAir(in DigWorldComponent map, Vector2 from, int reach, out Vector2 at, out Vector2 normal)
        {
            at = from;
            normal = -Vector2.UnitY;
            int best = int.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.PI / 8f;
                var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                for (int k = 2; k <= reach && k < best; k++)
                {
                    var p = from + dir * k;
                    if (DigWorldUtils.IsSolid(map, (int)MathF.Round(p.X), (int)MathF.Round(p.Y))) continue;
                    // Its own narrow tunnel does not count: open cave only (a cell with air on both sides of the heading).
                    var side = new Vector2(-dir.Y, dir.X) * 3f;
                    var q = p + dir * 2f;
                    if (DigWorldUtils.IsSolid(map, (int)MathF.Round(q.X), (int)MathF.Round(q.Y))
                        || DigWorldUtils.IsSolid(map, (int)MathF.Round((q + side).X), (int)MathF.Round((q + side).Y))
                        || DigWorldUtils.IsSolid(map, (int)MathF.Round((q - side).X), (int)MathF.Round((q - side).Y))) continue;
                    best = k;
                    at = p;
                    normal = dir;
                    break;
                }
            }
            return best != int.MaxValue;
        }
    }
}
