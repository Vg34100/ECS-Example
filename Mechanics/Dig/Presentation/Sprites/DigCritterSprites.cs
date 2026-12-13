namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>
    /// Masks for the reasons-to-dig enemies (family <see cref="DigSpriteFamily.Mob"/>; the variant is the enemy's main
    /// colour). Facing right, feet on the bottom row. Legend: A main, a shade, W highlight, E eye, K dark (mouth),
    /// T teeth / claws, R hot (fire), O gold, o gold shade, G glow (spitter green), P gem pink. Each row of a mask is the
    /// same width; the tests check it.
    /// </summary>
    public static class DigCritterSprites
    {
        // TOPSOIL
        public static readonly string[] GrubSleep = { "........", "..aAAa..", ".aAWAAa.", "aAAaAAAa", ".aaaaaa." };
        public static readonly string[] Grub0 = { "..AAAA..", ".AWAaAA.", "AAaAAaAE", "aAAaAAKT", ".a.a.a.." };
        public static readonly string[] Grub1 = { "........", "..AAAA..", ".AWAaAAE", "AAaAAaKT", "aa.a.aa." };
        public static readonly string[] Thief0 = { "...AA..", "..AAAE.", ".AWAAAK", "AAAAAa.", "AAAAa..", ".a.a...", "a...a.." };
        public static readonly string[] Thief1 = { "...AA..", "..AAAE.", ".AWAAAK", "AAAAAa.", "AAAAa..", "..a.a..", "..a..a." };
        public static readonly string[] Sack = { ".oO.", "OOWO", "OOOO", "oOOo" };
        public static readonly string[] TickHang = { "a.a.a", "AAAAA", "AWAEA", ".AAA." };
        public static readonly string[] TickWalk = { ".AAA.", "AWAEA", "AAAAA", "a.a.a" };

        // CAVERNS
        public static readonly string[] MimicSleep = { "...Oo...", ".OOWOo..", "OoOOOOo.", "OOoOOOOo", "aOOoOOoa", "aaaaaaaa" };
        public static readonly string[] MimicAwake = { ".T.T.T..", "OOWOOOO.", "KKKKKKKE", "TKTKTKTK", "OOoOOOOo", "a.a..a.a" };
        public static readonly string[] Spitter0 = { "..GGG..", ".GAAAG.", "AAWAAAE", "AAAAAAA", ".AaAaA.", "AAaAaAA", "a.a.a.a" };
        public static readonly string[] SpitterRear = { "..G.G..", ".GGKGG.", ".AWAAE.", "AAAAAAA", "AAaAaAA", ".AaAaA.", "a.a.a.a" };
        public static readonly string[] Mole0 = { ".aAAa..", "aAAAAaT", "AAWAAET", "AAAAAAT", "aAAAAa.", "T.a.aT." };
        public static readonly string[] Mole1 = { ".aAAa..", "aAAAAa.", "AAWAAET", "AAAAAAT", "aAAAAa.", ".Ta.aT." };

        // DEEP
        public static readonly string[] FireBat0 = { "R.......R", "RA.....AR", ".AAEAEAA.", "..AAAAA..", "...RAR..." };
        public static readonly string[] FireBat1 = { ".........", "RRAAAAARR", "R.AEAEA.R", "..AAAAA..", "...RAR..." };
        public static readonly string[] FireBatDive = { "...AAA...", "..AEAEA..", ".RAAAAAR.", "R..RAR..R", "....R...." };
        public static readonly string[] WormHead = { ".aAAAa.", "aAAAAAa", "AAKKKAA", "AKTKTKA", "AAKKKAA", "aAAAAAa", ".aAAAa." };
        public static readonly string[] Slug0 = { "..E.E....", ".AAAAAA..", "AAWAAAAAA", "RRRRRRRRR" };
        public static readonly string[] Slug1 = { "...E.E...", "..AAAAAA.", "AAAWAAAAA", "RRRRRRRRR" };

        public static readonly string[][] All =
        {
            GrubSleep, Grub0, Grub1, Thief0, Thief1, Sack, TickHang, TickWalk, MimicSleep, MimicAwake, Spitter0, SpitterRear,
            Mole0, Mole1, FireBat0, FireBat1, FireBatDive, WormHead, Slug0, Slug1,
        };
    }
}
