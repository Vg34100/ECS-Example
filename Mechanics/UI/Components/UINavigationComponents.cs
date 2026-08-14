namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>Reusable screen identity/visibility state; prototypes own their screen IDs and content.</summary>
    public struct UIScreenComponent
    {
        public string Id;
        public bool Visible;
        public bool BlocksGameplay;
        public UIScreenComponent(string id, bool visible = false, bool blocksGameplay = true)
        { Id = id; Visible = visible; BlocksGameplay = blocksGameplay; }
    }

    /// <summary>Selection cursor shared by lists, inventories, and card grids.</summary>
    public struct UISelectionCursorComponent
    {
        public int Index;
        public int Count;
        public UISelectionCursorComponent(int count, int index = 0) { Count = count; Index = index; }
    }

    /// <summary>Input intent emitted once per press by <c>UINavigationSystem</c>.</summary>
    public struct UISelectionCommandComponent
    {
        public bool Previous;
        public bool Next;
        public bool Confirm;
        public bool Cancel;
        public void Clear() { Previous = false; Next = false; Confirm = false; Cancel = false; }
    }
}
