using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.GameShell.Data
{
    public enum ShellRowKind { Button, Slider, Toggle, Choice, Label }

    /// <summary>One menu row. Sliders hold 0..1 in steps of <see cref="Step"/>; choices index into <see cref="Options"/>.</summary>
    public sealed class ShellRow
    {
        public string Id = string.Empty;
        public string Label = string.Empty;
        public ShellRowKind Kind;
        public float Value;
        public float Step = .1f;
        public int Selected;
        public string[] Options = Array.Empty<string>();
        public bool Enabled = true;
        /// <summary>Right-hand text for buttons (a key binding, a count...).</summary>
        public string Detail = string.Empty;

        public bool Selectable => Enabled && Kind != ShellRowKind.Label;

        public string ValueText => Kind switch
        {
            ShellRowKind.Slider => $"{(int)MathF.Round(Value * 100f)}%",
            ShellRowKind.Toggle => Value >= .5f ? "ON" : "OFF",
            ShellRowKind.Choice => Options.Length == 0 ? string.Empty : Options[Math.Clamp(Selected, 0, Options.Length - 1)],
            _ => Detail,
        };

        public static ShellRow Button(string id, string label, string detail = "") => new ShellRow { Id = id, Label = label, Kind = ShellRowKind.Button, Detail = detail };
        public static ShellRow Slider(string id, string label, float value, float step = .1f) => new ShellRow { Id = id, Label = label, Kind = ShellRowKind.Slider, Value = value, Step = step };
        public static ShellRow Toggle(string id, string label, bool on) => new ShellRow { Id = id, Label = label, Kind = ShellRowKind.Toggle, Value = on ? 1f : 0f };
        public static ShellRow Choice(string id, string label, int choice, params string[] options) => new ShellRow { Id = id, Label = label, Kind = ShellRowKind.Choice, Selected = choice, Options = options };
        public static ShellRow Header(string label) => new ShellRow { Label = label, Kind = ShellRowKind.Label };
    }

    /// <summary>What a menu input did this frame.</summary>
    public enum ShellMenuResult { None, Moved, Changed, Activated, Back }

    /// <summary>Directional menu input for one frame (from keyboard or pad edges).</summary>
    public struct ShellMenuInput
    {
        public bool Up, Down, Left, Right, Confirm, Back;
    }

    /// <summary>
    /// A vertical list menu as data: rows, a cursor that skips labels and disabled rows, sliders / toggles / choices
    /// changed with left-right, buttons activated with confirm. Games draw it their own way.
    /// </summary>
    public sealed class ShellMenu
    {
        public string Title = string.Empty;
        public readonly List<ShellRow> Rows = new List<ShellRow>();
        public int Index;

        public ShellMenu(string title, params ShellRow[] rows)
        {
            Title = title;
            Rows.AddRange(rows);
            Index = FirstSelectable();
        }

        public ShellRow Current => Index >= 0 && Index < Rows.Count ? Rows[Index] : null;

        public ShellRow Find(string id) => Rows.Find(r => r.Id == id);

        public int FirstSelectable()
        {
            for (int i = 0; i < Rows.Count; i++) if (Rows[i].Selectable) return i;
            return -1;
        }

        public void Select(string id)
        {
            int i = Rows.FindIndex(r => r.Id == id && r.Selectable);
            if (i >= 0) Index = i;
        }

        public void Move(int direction)
        {
            if (Rows.Count == 0) return;
            int i = Index;
            for (int n = 0; n < Rows.Count; n++)
            {
                i = ((i + direction) % Rows.Count + Rows.Count) % Rows.Count;
                if (Rows[i].Selectable) { Index = i; return; }
            }
        }

        /// <summary>Applies one frame of input. Returns what happened; <paramref name="row"/> is the affected row.</summary>
        public ShellMenuResult Handle(ShellMenuInput input, out ShellRow row)
        {
            row = Current;
            if (input.Back) return ShellMenuResult.Back;
            if (input.Up) { Move(-1); row = Current; return ShellMenuResult.Moved; }
            if (input.Down) { Move(1); row = Current; return ShellMenuResult.Moved; }
            if (row == null) return ShellMenuResult.None;
            int dir = input.Left ? -1 : input.Right ? 1 : 0;
            if (dir != 0)
            {
                switch (row.Kind)
                {
                    case ShellRowKind.Slider:
                        row.Value = MathF.Round(Math.Clamp(row.Value + dir * row.Step, 0f, 1f) * 100f) / 100f;
                        return ShellMenuResult.Changed;
                    case ShellRowKind.Toggle:
                        row.Value = row.Value >= .5f ? 0f : 1f;
                        return ShellMenuResult.Changed;
                    case ShellRowKind.Choice when row.Options.Length > 0:
                        row.Selected = ((row.Selected + dir) % row.Options.Length + row.Options.Length) % row.Options.Length;
                        return ShellMenuResult.Changed;
                }
            }
            if (input.Confirm)
            {
                if (row.Kind == ShellRowKind.Toggle) { row.Value = row.Value >= .5f ? 0f : 1f; return ShellMenuResult.Changed; }
                if (row.Kind == ShellRowKind.Choice && row.Options.Length > 0) { row.Selected = (row.Selected + 1) % row.Options.Length; return ShellMenuResult.Changed; }
                if (row.Kind == ShellRowKind.Button) return ShellMenuResult.Activated;
            }
            return ShellMenuResult.None;
        }
    }
}
