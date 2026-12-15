using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>One cell of the HUD tool strip: the action (its key prompt), the tool's icon, name and colour, and its
    /// state (count, empty, cooldown, in use).</summary>
    public sealed class DigBeltTool
    {
        /// <summary>The tool's license (null = needs none: DIG, PROP).</summary>
        public DigToolType? Type { get; init; }
        /// <summary>The DigControls action that uses it (key prompt).</summary>
        public string Action { get; init; }
        public string Name { get; init; }
        public string[] Icon { get; init; }
        public Color Main { get; init; }
        /// <summary>Count shown beside the icon (null = none).</summary>
        public Func<DigPlayerComponent, string> Count { get; init; }
        /// <summary>The tool cannot be used right now (no charges, no fuel): drawn dimmed, its count in red.</summary>
        public Func<DigPlayerComponent, bool> Empty { get; init; }
        /// <summary>0..1 of a gauge along the cell's bottom (fuel left), null = none.</summary>
        public Func<DigPlayerComponent, float?> Gauge { get; init; }
        /// <summary>0..1 of the cooldown still to run (0 = ready), null = never cools down.</summary>
        public Func<DigPlayerComponent, float> Cooldown { get; init; }
        /// <summary>In use right now (on the rope, drilling, ping showing): framed.</summary>
        public Func<DigPlayerComponent, bool> Active { get; init; }
    }

    /// <summary>
    /// The tool strip (2026-12-15, replaces the Q/E belt): every tool on its own key, so the HUD shows each tool's state
    /// with its key prompt instead of a selection. Order = drawing order (3 columns x 2 rows in <see cref="DigHudLayoutC.Tools"/>).
    /// Adding a tool = one entry here + its action in DigControls.
    /// </summary>
    public static class DigToolBelt
    {
        private static float Frac(float left, float total) => total <= 0f ? 0f : Math.Clamp(left / total, 0f, 1f);

        public static readonly DigBeltTool[] Tools =
        {
            new DigBeltTool { Type = null, Action = DigControls.Dig, Name = "DIG", Icon = DigSprites.IconPick, Main = new Color(200, 204, 216) },
            new DigBeltTool { Type = DigToolType.Drill, Action = DigControls.Drill, Name = "DRILL", Icon = DigSprites.IconDrill, Main = new Color(238, 188, 60),
                Empty = p => p.FuelMax > 0f && p.Fuel <= 0f,
                Gauge = p => p.FuelMax > 0f ? Frac(p.Fuel, p.FuelMax) : null,
                Active = p => p.SelectedTool == DigToolType.Drill },
            new DigBeltTool { Type = DigToolType.Grapple, Action = DigControls.Grapple, Name = "GRAPPLE", Icon = DigSprites.IconGrapple, Main = new Color(200, 196, 180),
                Cooldown = p => p.GrappleAttached ? 0f : Frac(p.GrappleCooldown, Math.Max(p.GrappleCooldownTime, Data.DigToolTuning.GrappleMissCooldown)),
                Active = p => p.GrappleAttached },
            new DigBeltTool { Type = DigToolType.Bomb, Action = DigControls.Bomb, Name = "BOMB", Icon = DigSprites.IconBomb, Main = new Color(255, 140, 70),
                Count = p => p.Bombs.ToString(), Empty = p => p.Bombs <= 0 },
            new DigBeltTool { Type = null, Action = DigControls.Prop, Name = "PROP", Icon = DigSprites.IconProp, Main = new Color(236, 196, 64),
                Count = p => p.Supports.ToString(), Empty = p => p.Supports <= 0 },
            // Needs art: the scanner borrows the depth arrow icon for now.
            new DigBeltTool { Type = DigToolType.Scanner, Action = DigControls.Scan, Name = "SCAN", Icon = DigSprites.IconDepth, Main = new Color(120, 230, 255),
                Cooldown = p => p.ScanTimer > 0f ? 0f : Frac(p.ScanCooldown, p.ScanCooldownTime),
                Active = p => p.ScanTimer > 0f },
        };

        public static int Count => Tools.Length;

        /// <summary>The tool needs a license the player doesn't hold (drawn as a locked cell; its key says why).</summary>
        public static bool Locked(DigBeltTool tool, DigPlayerComponent player) =>
            tool.Type is DigToolType type && !DigLicenses.Allows(player.Licenses, type);

        public static int IndexOf(DigToolType type)
        {
            for (int i = 0; i < Tools.Length; i++) if (Tools[i].Type == type) return i;
            return 0;
        }

        /// <summary>The tool's state in words (tests, logs): LOCKED / IN USE / EMPTY / COOLDOWN / READY, with its count.</summary>
        public static string State(DigBeltTool tool, DigPlayerComponent p)
        {
            if (Locked(tool, p)) return "LOCKED";
            string count = tool.Count?.Invoke(p);
            string state = (tool.Active?.Invoke(p) ?? false) ? "IN USE"
                : (tool.Empty?.Invoke(p) ?? false) ? "EMPTY"
                : (tool.Cooldown?.Invoke(p) ?? 0f) > 0f ? "COOLDOWN"
                : "READY";
            return count != null ? state + " " + count : state;
        }
    }
}
