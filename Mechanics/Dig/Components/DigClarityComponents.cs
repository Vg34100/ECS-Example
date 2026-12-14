using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigPopupKind { Gold, Gem, Crystal, Iron, Loss }

    /// <summary>A callout waiting or showing: which table entry, the thing it names and the text.</summary>
    public struct DigCalloutEntry
    {
        public string Key;
        public int TargetId;
        public Vector2 At;
        public string Name;
        public string Job;
        public Color Color;
        public float Age;
    }

    /// <summary>
    /// The clarity pass's per-run state (one entity, DigClaritySystem): callout keys already shown this run (a shift
    /// hands the same set from level to level through DigShiftState), the callout on screen and the ones waiting, the
    /// haul plate's ticking BANK number and how long the lift panel has been open (its haul count-up).
    /// </summary>
    public struct DigClarityComponent
    {
        public HashSet<string> Seen;
        public List<DigCalloutEntry> Queue;
        /// <summary>The BANK number as drawn (ticks toward the real value); NaN until the first frame.</summary>
        public float ShownBank;
        /// <summary>Seconds of "it just went up" glow left on the BANK number.</summary>
        public float BankGlow;
        public int LastBank;
        public float PanelOpenFor;
        public bool PanelWasOpen;
    }

    /// <summary>A rising "+12" over a pickup (or "-24" when a pilferer steals), in the ore's colour.</summary>
    public struct DigPopupComponent
    {
        public Vector2 At;
        public int Amount;
        public DigPopupKind Kind;
        public float Age;
    }
}
