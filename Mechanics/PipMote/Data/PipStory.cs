namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Chapter 1's lines. Plain and short.</summary>
    public static class PipStory
    {
        public const string Wren = "ELDER WREN", Burr = "BURR", Thornback = "THORNBACK", Pip = "PIP";

        public static readonly PipLine[] MapIntro =
        {
            new PipLine(Wren, "Pip, the sunstones are gone from Mossy Vale. Without them the meadow will not wake up for spring."),
            new PipLine(Wren, "Thornback carried them off to his den. Some fell along the way, hidden all over the vale."),
            new PipLine(Wren, "Take Mote with you. Throw Mote to break cracked rock and reach what you cannot."),
            new PipLine(Wren, "Walk the path with the arrow keys or the stick. Press jump to enter a place."),
        };

        public static readonly PipLine[] ShopIntro =
        {
            new PipLine(Burr, "Badges! Seeds in, badges out. Each badge uses badge points, and you have three."),
            new PipLine(Burr, "Wear what you like. You can swap them any time you come by."),
        };

        public static PipLine[] WrenHint(PipSaveData save)
        {
            int stones = save.TotalSunstones();
            if (save.IsCleared("1-7")) return new[] { new PipLine(Wren, $"The meadow is waking up. You have found {stones} of 21 sunstones. The rest are still out there.") };
            if (save.IsCleared("1-3")) return new[] { new PipLine(Wren, "Switch blocks swap when you hit the switch. Mote can hit a switch from far away.") };
            if (save.IsCleared("1-1")) return new[] { new PipLine(Wren, "Cracked rock often hides a sunstone. If you see one, throw Mote at it.") };
            return new[] { new PipLine(Wren, "Meadow Path is just ahead. Follow the signs.") };
        }

        public static readonly PipLine[] BossIntro =
        {
            new PipLine(Thornback, "Little mouse. These stones keep my den warm. Go home."),
            new PipLine(Pip, "..."),
            new PipLine(Thornback, "Then I will roll you home myself!"),
        };

        public static readonly string[] Credits =
        {
            "PIP & MOTE",
            "CHAPTER 1: MOSSY VALE",
            "",
            "Made with the ECS-Base engine",
            "Design, code, music and sound: generated in code",
            "Programmer art throughout",
            "",
            "Thanks for playing",
        };
    }
}
