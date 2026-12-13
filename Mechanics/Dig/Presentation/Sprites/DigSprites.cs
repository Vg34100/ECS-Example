namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>
    /// Original pixel art for Dig, as masks (one char per world pixel, '.' empty). Facing right; feet on the bottom row.
    /// Miner legend: H helmet, h helmet shade, L lamp, V visor, v visor glint, S suit, s suit shade, O hazard band,
    /// P air pack, p pack shade, B boots, G glove. Colours come from the style (DigSpritePalettes).
    /// </summary>
    public static class DigSprites
    {
        // ---------------- miner (9 wide, 11 tall) ----------------
        public static readonly string[] MinerIdle =
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSSG.",
            ".PpOOOOG.",
            "..psSSs..",
            "...S..S..",
            "...S..S..",
            "..BB..BB.",
        };

        public static readonly string[] MinerIdleBreath = DigMask.ShiftTop(MinerIdle, 7);

        public static readonly string[] MinerRun0 =
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSSSG",
            ".PpOOOO..",
            "..psSSs..",
            "..S...S..",
            ".S.....S.",
            "BB.....BB",
        };

        public static readonly string[] MinerRun1 = DigMask.ShiftTop(new[]
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSSG.",
            ".PpOOOOG.",
            "..psSSs..",
            "...SS....",
            "...S.S...",
            "..BB.BB..",
        }, 7);

        public static readonly string[] MinerRun2 =
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSSG.",
            ".PpOOOO.G",
            "..psSSs..",
            "...S.S...",
            "..S...S..",
            ".BB...BB.",
        };

        public static readonly string[] MinerRun3 = DigMask.ShiftTop(new[]
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSSG.",
            ".PpOOOOG.",
            "..psSSs..",
            "....SS...",
            "...S.S...",
            "...BBBB..",
        }, 7);

        public static readonly string[] MinerJump =
        {
            "...HHHH.G",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSSS.",
            ".PPSSSS..",
            ".PpOOOO..",
            "..psSSs..",
            "..SS.SS..",
            "..B...SB.",
            ".........",
        };

        public static readonly string[] MinerFall =
        {
            "G..HHHH.G",
            "S.HHHHHHL",
            "S.hHVVVvS",
            ".PhhVVVVS",
            ".PPSSSSS.",
            ".PPSSSS..",
            ".PpOOOO..",
            "..psSSs..",
            "..S...S..",
            "..S...S..",
            "..B...B..",
        };

        public static readonly string[] MinerLand =
        {
            ".........",
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..PhVVVV.",
            ".PPSSSSSG",
            ".PpOOOOO.",
            "..psSSSs.",
            "..SS..SS.",
            ".BBB..BBB",
            ".........",
        };

        public static readonly string[] MinerSwingWindup =
        {
            "..GHHHH..",
            "..SHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSS..",
            ".PPSSSS..",
            ".PpOOOO..",
            "..psSSs..",
            "..S...S..",
            "..S...S..",
            ".BB...BB.",
        };

        public static readonly string[] MinerSwingStrike =
        {
            "....HHHH.",
            "...HHHHHL",
            "...hHVVVv",
            "..PhhVVV.",
            ".PPSSSSS.",
            ".PpSSSSSG",
            "..pOOOOG.",
            "..psSSs..",
            "..S...S..",
            ".S....S..",
            "BB....BB.",
        };

        public static readonly string[] MinerDrill =
        {
            "...HHHH..",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            "..PSSSSS.",
            ".PPSSSSGG",
            ".PpOOOO..",
            "..psSSs..",
            "..S...S..",
            ".S....S..",
            "BB....BB.",
        };

        public static readonly string[] MinerGrapple =
        {
            "......G..",
            "...HHHHS.",
            "..HHHHHHL",
            "..hHVVVv.",
            "..hhVVVV.",
            ".PPSSSS..",
            ".PpOOOO..",
            "..psSSs..",
            "..S..S...",
            "..S...S..",
            "..B...B..",
        };

        public static readonly string[] MinerHurt =
        {
            "..HHHH...",
            ".HHHHHHL.",
            ".hHVVVv..",
            ".hhVVVV.G",
            ".PSSSS.S.",
            "PPSSSSS..",
            "PpOOOO...",
            ".psSSs...",
            ".S...S...",
            "S.....S..",
            "B......B.",
        };

        public static readonly string[] MinerDead0 =
        {
            ".........",
            ".........",
            "....HHHH.",
            "...HHHHHL",
            "...hHVVVv",
            "..PhhVVV.",
            ".PPSSSSG.",
            ".PpOOOO..",
            "..psSSs..",
            "..SS.SS..",
            ".BBB.BBB.",
        };

        public static readonly string[] MinerDead1 =
        {
            "...........",
            "...........",
            "...........",
            "...........",
            "...........",
            "......HHH..",
            "..PP.HHHHL.",
            ".PpSShVVVv.",
            ".SOOOShVV..",
            "SSs..SSG...",
            "BB.........",
        };

        public static readonly string[] MinerDead2 =
        {
            "...........",
            "...........",
            "...........",
            "...........",
            "...........",
            "...........",
            "...........",
            "..PPpp.HHH.",
            "BSSOOOSHVVL",
            "BSsSSSShVV.",
            "....G..hh..",
        };

        // ---------------- enemies ----------------
        // Bat (7x5): W wing, w wing shade, b body, E eye.
        public static readonly string[] BatUp = { "W.....W", "Ww...wW", ".wEbEw.", "..bbb..", "...b..." };
        public static readonly string[] BatMid = { ".......", "WWwbwWW", "W.EbE.W", "..bbb..", "...b..." };
        public static readonly string[] BatDown = { ".......", "..b.b..", ".wEbEw.", "WwbbbwW", "W..b..W" };

        // Crawler (8x5): C carapace, c shade, l legs, E eye, m mandible.
        public static readonly string[] Crawler0 = { "..cCCc..", ".cCCCCC.", "cCcCCCCE", "cCCCCCCm", ".l.l.l.." };
        public static readonly string[] Crawler1 = { "..cCCc..", ".cCCCCC.", "cCcCCCCE", "cCCCCCCm", "l.l.l.l." };

        // Burrower (7x7, heading right): R body, r ring shade, T teeth, E eye.
        public static readonly string[] Burrower0 = { ".rRRr..", "rRRRRT.", "RRERRTT", "rRRRR..", "RRERRTT", "rRRRRT.", ".rRRr.." };
        public static readonly string[] Burrower1 = { ".rRRr..", "rRRRR.T", "RRERRT.", "rRRRRTT", "RRERRT.", "rRRRR.T", ".rRRr.." };

        // ---------------- items / objects ----------------
        // Bomb (5x6): F fuse, B body, b shine, X band.
        public static readonly string[] Bomb = { "...F.", "..F..", ".BBB.", "BbBBB", "XXXXX", ".BBB." };

        // Relic (5x7): K crystal, k crystal shade, W core, g gold mount.
        public static readonly string[] Relic = { "..K..", ".KkK.", "KkWkK", "KkWkK", ".KkK.", "..K..", ".ggg." };

        // Relay terminal (8x10): F frame, f frame shade, D screen, d screen line, A antenna, Y light, B base.
        public static readonly string[] Relay =
        {
            "...Y....",
            "...A....",
            ".FFFFFF.",
            "FfDDDDfF",
            "FfDddDfF",
            "FfDDDDfF",
            "FffffffF",
            ".FYfFYF.",
            ".FFFFFF.",
            "BBBBBBBB",
        };

        // Shopkeeper (7x10): K hood, k hood shade, G goggles, F face shadow, C coat, c coat shade, H hands.
        public static readonly string[] Keeper0 = { "..KKK..", ".KKKKK.", ".KGFGk.", ".KFFFk.", "KCCCCCk", "KCcCcCk", "HCcCcCH", ".CcCcC.", ".CC.CC.", ".kk.kk." };
        public static readonly string[] Keeper1 = { "..KKK..", ".KKKKK.", ".KFFFk.", ".KFFFk.", "KCCCCCk", "KCcCcCk", "HCcCcCH", ".CcCcC.", ".CC.CC.", ".kk.kk." };

        // Supply crate under shop wares (9x4): W wood, w shade, M metal band.
        public static readonly string[] Crate = { "MWWWWWWWM", "WwWwWwWwW", "MWWWWWWWM", "wwwwwwwww" };

        // Lantern (3x4): M metal, Y flame.
        public static readonly string[] Lantern = { ".M.", "MYM", "MYM", "MMM" };

        // Shop wares (5x5 each): I ink (dark), A main, a shade, W highlight.
        public static readonly string[] WareDrill = { "..AA.", ".AWAa", "IAAa.", "IIa..", "I...." };
        public static readonly string[] WareBombs = { "..W..", ".AAA.", "AAWAA", "AAAAA", ".aaa." };
        public static readonly string[] WareSuit = { "A...A", "AAWAA", "AAAAA", ".AaA.", ".AaA." };
        public static readonly string[] WarePatch = { ".WWW.", "WWAWW", "WAAAW", "WWAWW", ".WWW." };
        public static readonly string[] WareOil = { "..I..", ".AAA.", "AWAAA", "AAAAa", ".aaa." };
        public static readonly string[] WareStrap = { ".I.I.", "AAAAA", "AWAaA", "AAAAA", ".aaa." };

        // ---------------- HUD icons (8x8): I ink, A main, a shade, W highlight ----------------
        public static readonly string[] IconPick = { "..AAAA..", ".AWa..A.", "A..I...A", "...I....", "...I....", "...I....", "...I....", "........" };
        public static readonly string[] IconDrill = { "........", "AAAAa...", "AWAAaW..", "AAAAaWWW", "AAAAaW..", "aaaaa...", ".II.....", ".II....." };
        public static readonly string[] IconGrapple = { "...W....", "..WAW...", ".W.A.W..", "...A....", "...I....", "...I....", "..I.....", ".I......" };
        public static readonly string[] IconBomb = { ".....W..", "....I...", "..AAA...", ".AWAAA..", "AAAAAAa.", "AAAAAAa.", ".aaaaa..", "........" };
        public static readonly string[] IconProp = { "AAAAAAA.", "...I....", "...A....", "...I....", "...A....", "...I....", "aaaaaaa.", "........" };
        public static readonly string[] IconGold = { "........", "..WAA...", ".WAAAA..", "AAAAAAa.", "AAAAAaa.", ".aaaaa..", "........", "........" };
        public static readonly string[] IconIron = { "........", "...WA...", "..WAAA..", ".AAAAAa.", "AAAAAAaa", ".aaaaaa.", "........", "........" };
        public static readonly string[] IconSuit = { ".AA.AA..", "AWAAAAa.", "AAAAAAa.", "AAAAAAa.", ".AAAAa..", "..AAa...", "...a....", "........" };
        public static readonly string[] IconDepth = { "...A....", "...A....", "...A....", ".A.A.A..", "..AAA...", "...A....", "IIIIIII.", "........" };
    }
}
