using System.Collections.Generic;
using ECS_Base.Mechanics.Dialogue.Data;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// Mote's (and the NPCs') short lines in levels and on the map. Plain and warm; each has a key so it is said once per
    /// level or once per save (see <see cref="BarkQueue"/>). Priority: 3 = something just happened to Pip, 2 = a place,
    /// 1 = a hint nearby.
    /// </summary>
    public static class PipBarks
    {
        public const string Mote = "MOTE";

        private static Bark L(string key, string text, int priority = 2, BarkRepeat repeat = BarkRepeat.OncePerRun, string speaker = Mote) =>
            new Bark(key, speaker, text, priority, repeat);

        /// <summary>Said when a level starts (first visit), by level id.</summary>
        public static readonly Dictionary<string, Bark> LevelStart = new Dictionary<string, Bark>
        {
            ["1-1"] = L("start-1-1", "Smells like spring out here. Let's go!", 2, BarkRepeat.OncePerSave),
            ["1-2"] = L("start-1-2", "Clouds you can stand on. Don't look down.", 2, BarkRepeat.OncePerSave),
            ["1-3"] = L("start-1-3", "Hold on to your ears, it's windy.", 2, BarkRepeat.OncePerSave),
            ["1-4"] = L("start-1-4", "Red, blue, red, blue. I'll keep count.", 2, BarkRepeat.OncePerSave),
            ["1-5"] = L("start-1-5", "All the way up? Okay. Up we go.", 2, BarkRepeat.OncePerSave),
            ["1-6"] = L("start-1-6", "I'll glow as bright as I can.", 2, BarkRepeat.OncePerSave),
            ["1-7"] = L("start-1-7", "Thornback's den is close. I can feel it.", 2, BarkRepeat.OncePerSave),
            ["1-B"] = L("start-1-B", "That's him. Watch his back, Pip.", 2, BarkRepeat.OncePerRun),
            ["S-1"] = L("start-S-1", "A secret garden in the sky!", 2, BarkRepeat.OncePerSave),
            ["S-2"] = L("start-S-2", "It goes down a long way.", 2, BarkRepeat.OncePerSave),
            ["S-3"] = L("start-S-3", "No stopping on this one!", 2, BarkRepeat.OncePerSave),
            ["S-4"] = L("start-S-4", "Nobody's been here in ages.", 2, BarkRepeat.OncePerSave),
            ["C-1"] = L("start-C-1", "Just dives and catches. You've got this.", 2),
            ["C-2"] = L("start-C-2", "Float, Pip. Nice and slow.", 2),
            ["C-3"] = L("start-C-3", "Grab every wall you see.", 2),
            ["C-4"] = L("start-C-4", "Pound it all!", 2),
            ["X-1"] = L("start-X-1", "Seeds everywhere! Quick, grab them!", 2),
            ["X-2"] = L("start-X-2", "No flags on this one. Careful.", 2),
        };

        /// <summary>Said when the level's second half starts (its midpoint flag), by level id: the twist.</summary>
        public static readonly Dictionary<string, Bark> Midpoint = new Dictionary<string, Bark>
        {
            ["1-1"] = L("mid-1-1", "The sun's going down. Look at all those nut blocks.", 2),
            ["1-2"] = L("mid-1-2", "These clouds sink when you stand on them. Keep moving!", 2),
            ["1-3"] = L("mid-1-3", "The wind turned around. Now it's on our side.", 2),
            ["1-4"] = L("mid-1-4", "Nut walls! Something hard could break those.", 2),
            ["1-5"] = L("mid-1-5", "The trunk goes on forever. Those burrs stick to anything.", 2),
            ["1-6"] = L("mid-1-6", "Mushrooms! They only light up for a firefly.", 2),
            ["1-7"] = L("mid-1-7", "Pick a power. Any of them will get us through.", 2),
        };

        public static readonly Bark Dropped = L("dropped", "You dropped it! Grab it back!", 3, BarkRepeat.Always);
        public static readonly Bark FlagFirst = L("flag-first", "A flag. If we trip, we come back here.", 2, BarkRepeat.OncePerSave);
        public static readonly Bark Boss = L("boss", "When his spikes fold down, jump on him!", 3, BarkRepeat.OncePerRun);
        public static readonly Bark BossOpen = L("boss-open", "Now! He's stuck!", 3, BarkRepeat.Always);

        public static readonly Bark[] Faint =
        {
            L("faint-1", "Ow. Let's try that again.", 3, BarkRepeat.Always),
            L("faint-2", "Almost! Same way, a bit slower?", 3, BarkRepeat.Always),
            L("faint-3", "Third time's the one.", 3, BarkRepeat.Always),
        };

        /// <summary>After a power-up is picked up (first time this level).</summary>
        public static Bark Power(PipPower p) => p switch
        {
            PipPower.Cape => L("power-cape", "A thistle cape! Hold jump in the air and float.", 3),
            PipPower.Burr => L("power-burr", "Burrs stick to anything. Jump at a wall and hold on.", 3),
            PipPower.Helm => L("power-helm", "An acorn helm! Bonk those nut blocks from below.", 3),
            PipPower.Firefly => L("power-firefly", "Now we both glow! Mushrooms love that.", 3),
            _ => null,
        };

        // Hints near things (priority 1, once per level).
        public static readonly Bark NearSunstone = L("near-stone", "I can feel a sunstone. It's close.", 1);
        public static readonly Bark NearCracked = L("near-crack", "That rock is cracked. Throw me at it!", 1);
        public static readonly Bark NearPod = L("near-pod", "A seed pod! Throw me at it and see what drops.", 1);
        public static readonly Bark NearNut = L("near-nut", "Nut blocks. Too hard for me. A helm would do it.", 1);
        public static readonly Bark NearGlowcap = L("near-glow", "Those mushrooms are dark. They need a glow.", 1);
        public static readonly Bark NearSoil = L("near-soil", "Soft soil. A good pound goes right through.", 1);
        public static readonly Bark NearSecretGate = L("near-secret", "A purple gate? Where does that go?", 1);

        // World map (spoken near places; once per visit to the map).
        public static readonly Dictionary<string, Bark> MapPlace = new Dictionary<string, Bark>
        {
            ["home"] = L("map-home", "Wren's house. She always has a hint.", 1),
            ["shop"] = L("map-shop", "Burr's badges. Shiny.", 1),
            ["inn"] = L("map-inn", "The inn! We can take a power-up with us.", 1),
            ["C-1"] = L("map-C-1", "A trial! Finish it and they give you a badge.", 1),
            ["X-1"] = L("map-X-1", "The seed cellar. Thirty seconds of seeds.", 1),
            ["X-2"] = L("map-X-2", "The Bramble Run. No flags at all.", 1),
            ["bridge"] = L("map-bridge", "A bridge would save us the long way round.", 1),
            ["falls"] = L("map-falls", "Is there something behind the waterfall?", 1),
        };
    }
}
