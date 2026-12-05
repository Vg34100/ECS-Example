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

    /// <summary>
    /// Prototype-neutral history for integer screen IDs. A content layer decides what an ID
    /// means; this component only provides predictable push/pop semantics for nested menus.
    /// </summary>
    public struct UIScreenStackComponent
    {
        public int Current;
        public int[] History;
        public int Count;

        public UIScreenStackComponent(int initialScreen = 0, int capacity = 8)
        {
            Current = initialScreen;
            History = new int[capacity < 1 ? 1 : capacity];
            Count = 0;
        }
    }

    /// <summary>Input intent emitted once per press by <c>UINavigationSystem</c>.</summary>
    public struct UISelectionCommandComponent
    {
        public bool Up;
        public bool Down;
        public bool Left;
        public bool Right;
        public bool Previous;
        public bool Next;
        public bool Confirm;
        public bool Cancel;
        /// <summary>Previous / next page or tab (Q / E, Tab, Page Up / Down, shoulder buttons).</summary>
        public bool PagePrevious;
        public bool PageNext;
        /// <summary>
        /// True while a modal UI has claimed this frame's input. Gameplay systems use
        /// this to avoid replaying a confirm press as a dash/fire action when a modal closes.
        /// </summary>
        public bool Consumed;
        public void Clear()
        {
            Up = false; Down = false; Left = false; Right = false;
            Previous = false; Next = false; Confirm = false; Cancel = false;
            PagePrevious = false; PageNext = false;
            Consumed = false;
        }
    }
}
