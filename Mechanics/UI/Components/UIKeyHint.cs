namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// One on-screen prompt: a key drawn as a small keycap, then the action word ("[ENTER] SELECT").
    /// Key is the label printed on the cap ("ENTER", "Q", "RB"); the tokens in <see cref="Systems.UIKeyHints"/>
    /// (UpDown, LeftRight) are drawn as arrow glyphs instead of text.
    /// </summary>
    public readonly struct UIKeyHint
    {
        public string Key { get; }
        public string Action { get; }
        public UIKeyHint(string key, string action) { Key = key ?? string.Empty; Action = action ?? string.Empty; }
        public override string ToString() => string.IsNullOrEmpty(Key) ? Action : $"[{Key}] {Action}";
    }
}
