namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// THORNVALE tile legend (one char per 16 px tile in the text maps, see <see cref="TdWorld"/>).
    /// Entity letters (enemies, keys, the player start) are replaced by floor when an area loads.
    /// </summary>
    public static class TdTiles
    {
        public const int Size = 16;
        public const int RoomW = 20, RoomH = 10;

        public const char Floor = '.', Path = ':', Flowers = 'F', Wall = '#', Tree = 'T', Water = '~', Pit = '^',
            Bush = 'o', BushStairs = 'O', Grass = ',', Cracked = '%', Brittle = 'B', Post = 'P', Bridge = '=',
            Locked = 'D', GreatDoor = 'E', Shutter = 'S', ShutterOpen = '|', Switch = 'x', SwitchOn = 'X', Stairs = '>',
            Sign = 's', HouseWall = 'H', Roof = 'R', Pedestal = 'W', Statue = '*', Chest = 'C', ChestOpen = 'c',
            Npc = 'N', Ware = '$',
            /// <summary>One-way ledge (open maps): solid, but walking south onto it hops you down over it.</summary>
            Ledge = 'v';

        // Gimmick prototypes (round 2): props are entities that also write their letter into the grid while they sit there.
        public const char Totem = 't', Crate = 'q', Boulder = 'Q', Plate = '_', HeavyPlate = 'Y', Gate = 'I', GateOpen = 'i',
            Crumble = '&', VineBridge = '+';

        public static bool IsProp(char c) => c == Totem || c == Crate || c == Boulder;

        // World-scale power prototypes (round 3): TWO VALES rift stones, SHRINK burrows and root cracks, IMPRINT braziers.
        public const char Rift = '0', Burrow = 'j', Crack = 'n', Brazier = 'y', BrazierLit = 'z';

        // Round 4 direction pitches: a lamp (lit with a real flame), Hush fog (only in the faded vale), the beast's rim and
        // the drop beside it (THE WALKING TOWN), lantern posts.
        public const char Lamp = 'L', LampLit = 'J', Fog = '-', Rim = 'U', Drop = '!', Post2 = 'l';

        // Entity letters
        public const char PlayerStart = '@', SmallKey = 'K', HeartPiece = 'h', Boss = 'Z';

        /// <summary>Enemy letters (see <see cref="TdEnemyRecipes"/>).</summary>
        public static bool IsEnemyLetter(char c) => c == 'm' || c == 'b' || c == 'p' || c == 'k' || c == 'f' || c == 'u' || c == 'w' || c == 'g' || c == Boss;

        public static bool IsEntityLetter(char c) => IsEnemyLetter(c) || c == PlayerStart || c == SmallKey || c == HeartPiece;

        /// <summary>Blocks the player (pits and water are handled apart: water blocks, pits are a hazard).</summary>
        public static bool BlocksPlayer(char c) => c switch
        {
            Wall or Tree or Water or Bush or BushStairs or Cracked or Brittle or Post or Locked or GreatDoor or Shutter or
            Switch or SwitchOn or Sign or HouseWall or Roof or Pedestal or Statue or Chest or ChestOpen or Npc or Ware or Ledge or
            Totem or Crate or Boulder or Gate or Rift or Crack or Brazier or BrazierLit or Lamp or LampLit or Fog or Rim or Drop or Post2 => true,
            _ => false,
        };

        /// <summary>Walking enemies also keep out of pits.</summary>
        public static bool BlocksWalker(char c) => BlocksPlayer(c) || c == Pit;

        /// <summary>Flyers cross water and pits, nothing else.</summary>
        public static bool BlocksFlyer(char c) => BlocksPlayer(c) && c != Water && c != Fog;

        /// <summary>The hook flies over floor, water and pits; anything else stops it.</summary>
        public static bool StopsHook(char c) => BlocksFlyer(c);

        public static bool IsHookAnchor(char c) => c == Post;

        /// <summary>What a tile turns into when it is cut / blown / smashed / opened.</summary>
        public static char Opened(char c) => c switch
        {
            BushStairs => Stairs,
            Shutter => ShutterOpen,
            Chest => ChestOpen,
            Switch => SwitchOn,
            _ => Floor,
        };

        public static bool IsCuttable(char c) => c == Bush || c == BushStairs || c == Grass;
    }
}
