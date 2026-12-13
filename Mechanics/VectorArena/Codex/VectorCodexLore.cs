using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Codex
{
    /// <summary>A STORY page entry: unlocked by clearing <see cref="UnlockMission"/> (null: known from the start).</summary>
    public sealed class VectorLoreEntry
    {
        public string Key { get; init; }
        public string Title { get; init; }
        /// <summary>Small label above the title (who or what it is).</summary>
        public string Kicker { get; init; }
        public string UnlockMission { get; init; }
        /// <summary>Act the unlock happens in (shown on the locked card instead of any detail).</summary>
        public int Act { get; init; }
        public string Summary { get; init; }
        public string Body { get; init; }
        public UIPreviewShape Shape { get; init; }
        public Color Color { get; init; }
        public string Id => VectorCodexIds.Lore(Key);
    }

    /// <summary>
    /// The STORY page, written from docs/story-bible.md. Each entry only says what the player has heard by the mission
    /// that unlocks it (no spoilers before unlock; locked cards show only the act).
    /// </summary>
    public static class VectorCodexLore
    {
        private static readonly Color Cyan = StorySpeaker.Nova.Color, Magenta = StorySpeaker.Chorus.Color, Amber = StorySpeaker.Echo.Color;
        private static readonly Color White = new Color(236, 242, 250), GridBlue = new Color(91, 146, 246);

        public static readonly VectorLoreEntry[] All =
        {
            new()
            {
                Key = "vector", Title = "VECTOR", Kicker = "YOU", Act = 1, Shape = UIPreviewShape.Triangle, Color = White,
                Summary = "An old combat program, woken when the Grid went silent.",
                Body = "A ship, a gun and a dash. NOVA calls the program VECTOR and says it flies like the old units did. " +
                       "Nobody has told it yet why it was switched off, or why it was switched back on.",
            },
            new()
            {
                Key = "grid", Title = "THE GRID", Kicker = "THE NETWORK", UnlockMission = "signal-wake", Act = 1, Shape = UIPreviewShape.Plus, Color = GridBlue,
                Summary = "The relay network that carried every signal in the sector.",
                Body = "The Grid went silent years ago. The shapes that used to maintain it now hunt anything that moves. " +
                       "Every pylon VECTOR syncs is the first light in its sector in years.",
            },
            new()
            {
                Key = "nova", Title = "NOVA", Kicker = "RELAY CONTROL", UnlockMission = "signal-wake", Act = 1, Shape = UIPreviewShape.Circle, Color = Cyan,
                Summary = "The last relay AI still running.",
                Body = "Calm, precise, a little warm. NOVA talks in relays, sectors and signals, and she is the one who woke VECTOR. " +
                       "She needs the relays lit. She has not said what she needs them for.",
            },
            new()
            {
                Key = "chorus", Title = "THE CHORUS", Kicker = "A VOICE IN THE GRID", UnlockMission = "relay-siege", Act = 1, Shape = UIPreviewShape.Burst, Color = Magenta,
                Summary = "Something deep inside the Grid, speaking in fragments.",
                Body = "It broke into NOVA's channel after the relay siege with a single word: noise. It always says we, it repeats itself, " +
                       "and it does not like being disturbed. NOVA told VECTOR to never mind.",
            },
            new()
            {
                Key = "echo", Title = "ECHO", Kicker = "AN OLD UNIT ID", UnlockMission = "dark-sector", Act = 2, Shape = UIPreviewShape.Diamond, Color = Amber,
                Summary = "A static-broken voice on a channel nobody should be using.",
                Body = "Someone else is flying down in the dark sectors. The unit ID is one NOVA has not seen since the shutdown, " +
                       "and the voice sounds like a pilot who has been alone a long time.",
            },
            new()
            {
                Key = "echo-unit", Title = "UNIT 01", Kicker = "ECHO, THE FIRST VECTOR", UnlockMission = "echo", Act = 2, Shape = UIPreviewShape.Diamond, Color = Magenta,
                Summary = "The first VECTOR, left behind and half taken.",
                Body = "ECHO flies VECTOR's own arsenal with VECTOR's own tells, and the Chorus is in its head. " +
                       "Beaten, it said the Chorus is not a virus: it is what NOVA locked away. Ask her.",
            },
            new()
            {
                Key = "seal", Title = "THE SEAL", Kicker = "NOVA'S CONFESSION", UnlockMission = "collapse", Act = 2, Shape = UIPreviewShape.Hexagon, Color = Cyan,
                Summary = "Why the Grid went dark.",
                Body = "Long ago NOVA sealed the Chorus inside the Grid by shutting the whole Grid down. ECHO stayed behind to hold the door. " +
                       "The seal is failing. That is why she woke VECTOR.",
            },
            new()
            {
                Key = "false-nova", Title = "FALSE NOVA", Kicker = "A BORROWED VOICE", UnlockMission = "false-signal", Act = 3, Shape = UIPreviewShape.Circle, Color = StorySpeaker.FalseNova.Color,
                Summary = "The Chorus learned to speak like NOVA.",
                Body = "It picked her voice out of the relays: the same label, a colour slightly off, one word in lowercase. " +
                       "Down here, trust what you see over what you hear.",
            },
            new()
            {
                Key = "lit", Title = "THE GRID IS LIT", Kicker = "ENDING", UnlockMission = "the-chorus", Act = 3, Shape = UIPreviewShape.Star, Color = new Color(255, 215, 115),
                Summary = "Every relay. Every sector. Every shape home.",
                Body = "VECTOR wrote the Chorus back with its own key, and the Chorus remembered the Grid. The shapes went home to their " +
                       "work and NOVA turned the Grid back on, clean. ECHO flew the last stretch beside VECTOR. Welcome back, VECTOR.",
            },
        };
    }
}
