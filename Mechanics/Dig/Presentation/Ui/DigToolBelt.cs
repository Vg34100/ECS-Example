using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>One slot of the HUD tool belt: which tool, its icon, name and colour, and an optional counter / empty
    /// state (bomb charges, an empty fuel tank).</summary>
    public sealed class DigBeltTool
    {
        /// <summary>The tool Q/E selects (null = not selectable, e.g. PROP, placed with its own key).</summary>
        public DigToolType? Type { get; init; }
        /// <summary>Own key drawn in the slot corner (tools placed directly, not selected).</summary>
        public string KeyHint { get; init; }
        public string Name { get; init; }
        public string[] Icon { get; init; }
        public Color Main { get; init; }
        /// <summary>Small count in the slot corner (null = none).</summary>
        public Func<DigPlayerComponent, string> Count { get; init; }
        /// <summary>The tool cannot be used right now (no charges, no fuel): drawn dimmed, its count in red.</summary>
        public Func<DigPlayerComponent, bool> Empty { get; init; }
    }

    /// <summary>
    /// The tool belt's slots, in Q/E cycle order. Adding a tool = one entry here (the belt rectangle in
    /// <see cref="DigHudLayout"/> widens with <see cref="Count"/>, and DigLookTests keeps it fitting the frame).
    /// </summary>
    public static class DigToolBelt
    {
        public static readonly DigBeltTool[] Tools =
        {
            new DigBeltTool { Type = DigToolType.Pickaxe, Name = "PICKAXE", Icon = DigSprites.IconPick, Main = new Color(200, 204, 216) },
            new DigBeltTool { Type = DigToolType.Drill, Name = "DRILL", Icon = DigSprites.IconDrill, Main = new Color(238, 188, 60),
                Empty = p => p.FuelMax > 0f && p.Fuel <= 0f },
            new DigBeltTool { Type = DigToolType.Grapple, Name = "GRAPPLE", Icon = DigSprites.IconGrapple, Main = new Color(200, 196, 180) },
            new DigBeltTool { Type = DigToolType.Bomb, Name = "BOMB", Icon = DigSprites.IconBomb, Main = new Color(255, 140, 70),
                Count = p => p.Bombs.ToString(), Empty = p => p.Bombs <= 0 },
            new DigBeltTool { Type = null, Name = "PROP", Icon = DigSprites.IconProp, Main = new Color(236, 196, 64), KeyHint = "R",
                Count = p => p.Supports.ToString(), Empty = p => p.Supports <= 0 },
        };

        public static int Count => Tools.Length;

        /// <summary>The slot's tool needs a license the player doesn't hold (drawn as a locked slot; Q/E skips it).</summary>
        public static bool Locked(DigBeltTool tool, DigPlayerComponent player) =>
            tool.Type is DigToolType type && !ECS_Base.Mechanics.Dig.Data.DigLicenses.Allows(player.Licenses, type);

        public static int IndexOf(DigToolType type)
        {
            for (int i = 0; i < Tools.Length; i++) if (Tools[i].Type == type) return i;
            return 0;
        }

        /// <summary>Longest tool name (the belt's name tag must leave room for the fuel gauge).</summary>
        public static string LongestName()
        {
            string longest = string.Empty;
            foreach (var t in Tools) if (t.Name.Length > longest.Length) longest = t.Name;
            return longest;
        }
    }
}
