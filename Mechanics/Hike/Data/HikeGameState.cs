namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeGameMode
    {
        MainMenu,
        HikeTestGym,
        UpwellMode,
        SilksongAdventureMode
    }

    public static class HikeGameState
    {
        public static HikeGameMode CurrentMode = HikeGameMode.MainMenu;
        public static int SelectedMenuIndex = 0;
    }
}
