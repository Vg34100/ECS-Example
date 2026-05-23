namespace ECS_Base.Mechanics.UI.Components
{
    public struct UIModalStateComponent
    {
        public bool IsOpen;
        public bool BlocksGameplay;
        public string ScreenId;

        public UIModalStateComponent(string screenId, bool isOpen = false, bool blocksGameplay = true)
        {
            ScreenId = screenId;
            IsOpen = isOpen;
            BlocksGameplay = blocksGameplay;
        }
    }
}
