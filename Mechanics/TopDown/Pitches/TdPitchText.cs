using System.Collections.Generic;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Presentation;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>
    /// The pitches' words (round 4). Markup: {shake} {wave} {c:name} {erase} {p} (see Dialogue.Data.RichText).
    /// Plain and warm, each person with their own way of talking: Ansel short and dry, Moll chatty and losing her thread,
    /// Tamsin quick and excited; Reeve clipped, Dilly all questions, Gran slow; Hob worried, Kit loud, Vey matter-of-fact.
    /// </summary>
    public static class TdPitchText
    {
        private static TdLine L(string who, string name, string face, string text) => new TdLine(who, name, face, text);

        // ================================================================== THE LAST LAMPLIGHTER

        private static string F(TdSession s, string face) => TdLamplighter.Faded(s) ? face + "-faded" : face;
        private static string MollN(TdSession s) => TdLamplighter.NameKnown(s, TdWorld.MollId) ? "MOLL" : "???";
        private static string Tam(TdSession s) => TdLamplighter.NameKnown(s, TdWorld.TamsinId) ? "TAMSIN" : "???";
        private const string An = "ANSEL";

        public static TdLine[] AnselFirst() => new[]
        {
            L(TdWorld.AnselId, An, "tired-faded", "You found the road in. Most turn back once the fog starts taking the fences."),
            L(TdWorld.AnselId, An, "neutral-faded", "I lit the lamps here for forty years. Now I can't tell you which of these houses is mine."),
            L(TdWorld.AnselId, An, "sad-faded", "The {c:hush}Hush{/} came down off the moor in the autumn. Our lamp went out the same night."),
            L(TdWorld.AnselId, An, "neutral-faded", "Take my lantern. It won't light the big lamp, but it keeps the fog off your boots."),
            L(TdWorld.AnselId, An, "neutral-faded", "Up the east path is the lamp house. It keeps the {c:lamp}first flame{/}, the one our lamp was lit from. Bring it down."),
        };

        public static TdLine[] Ansel(TdSession s)
        {
            if (s.Has(TdPitchRules.Restored)) return new[]
            {
                L(TdWorld.AnselId, An, "happy", "Forty-one years. That's how long I lit them. I remember now.{p} Thank you."),
                L(TdWorld.AnselId, An, "neutral", "The house with the blue door is mine. Of course it is."),
                L(TdWorld.AnselId, An, "neutral", "There are other lamps in this vale. Other places the {c:hush}Hush{/} sat down in. You've got the hands for it."),
            };
            if (s.Has(TdPitchRules.Flame)) return new[]
            {
                L(TdWorld.AnselId, An, "surprised-faded", "{c:lamp}That's it.{/} I'd know that light anywhere."),
                L(TdWorld.AnselId, An, "neutral-faded", "The lamp's in the square. Go on, before my hands start shaking."),
            };
            return new[]
            {
                L(TdWorld.AnselId, An, "neutral-faded", "East path, past the fog. The lamp house door sticks. Put your shoulder into it."),
                L(TdWorld.AnselId, An, "scared-faded", "If you hear someone talking up there and nobody's there, {shake}don't answer it.{/}"),
            };
        }

        public static TdLine[] AnselMusicBox(TdSession s) => new[]
        {
            L(TdWorld.AnselId, An, F(s, "surprised"), "Where did you... that's mine. My wife gave me that, the winter we married."),
            L(TdWorld.AnselId, An, F(s, "sad"), "{wave}Da, da-da, dum.{/}{p} I'd lost how the rest of it went."),
            L(TdWorld.AnselId, An, F(s, "happy"), "{wave}Da, da-da, dum, da-dee.{/} There. Here, take this. It's no use to an old man."),
        };

        public static TdLine[] Moll(TdSession s)
        {
            if (s.Has(TdPitchRules.Restored)) return new[]
            {
                L(TdWorld.MollId, MollN(s), "happy", "The whole village smells of bread again. That's how it should be."),
                L(TdWorld.MollId, MollN(s), "neutral", "Come by in the morning. First roll out of the oven is yours, every day this year."),
            };
            if (s.Has(TdPitchRules.RibbonGiven)) return new[]
            {
                L(TdWorld.MollId, MollN(s), F(s, "happy"), "{c:green}Tamsin.{/} I keep saying it so it can't get away again."),
                L(TdWorld.MollId, MollN(s), F(s, "neutral"), "You go on and get that lamp lit. I'll keep a roll warm for you."),
            };
            return new[]
            {
                L(TdWorld.MollId, MollN(s), F(s, "neutral"), "Oh, hello! Would you like a roll? I keep baking two of everything."),
                L(TdWorld.MollId, MollN(s), F(s, "sad"), "Two bowls, two cups, a little stool by the oven. I can't think who they're {erase}for{/}..."),
                L(TdWorld.MollId, MollN(s), F(s, "tired"), "Silly.{p} It'll come to me."),
            };
        }

        public static TdLine[] MollRibbon(TdSession s) => new[]
        {
            L(TdWorld.MollId, "???", "surprised-faded", "Where did you find that?"),
            L(TdWorld.MollId, "???", "sad-faded", "A green ribbon. I tied it every morning, on someone with braids who never sat still..."),
            L(TdWorld.MollId, "MOLL", F(s, "happy"), "{wave}Tamsin.{/} My girl's name is Tamsin.{p} How could I lose my own girl's name?"),
            L(TdWorld.MollId, "MOLL", F(s, "happy"), "And I'm Moll. Moll the baker. {c:warm}Moll!{/} Oh, that's better."),
        };

        public static TdLine[] Tamsin(TdSession s)
        {
            if (s.Has(TdPitchRules.Restored)) return new[]
            {
                L(TdWorld.TamsinId, Tam(s), "happy", "The lamp! Everything's got its colors back. {c:blue}The blue door's blue!{/}"),
                L(TdWorld.TamsinId, Tam(s), "happy", "Mum says you can have rolls forever. I'm going to make sure she means it."),
            };
            if (s.Has(TdPitchRules.RibbonGiven)) return new[]
            {
                L(TdWorld.TamsinId, Tam(s), F(s, "happy"), "{wave}Tamsin!{/} It's Tamsin! Mum shouted it right across the square."),
                L(TdWorld.TamsinId, Tam(s), F(s, "neutral"), "You can keep looking at me like that, I don't mind. I'm just glad it's back."),
            };
            s.SetFlag("ll:ribbon-hint");
            return new[]
            {
                L(TdWorld.TamsinId, Tam(s), F(s, "scared"), "Do you know my name? I had one this morning. I'm {shake}almost{/} sure."),
                L(TdWorld.TamsinId, Tam(s), F(s, "sad"), "The fog takes the little things first. Names. Ribbons. I lost my ribbon in the {c:gold}west field{/}, by the willows."),
                L(TdWorld.TamsinId, Tam(s), F(s, "neutral"), "If you find it, don't give it to me. Give it to the lady at the bakery. She'll know what it's for."),
            };
        }

        public static TdLine[] WardenIntro() => new[]
        {
            L("warden", "THE HUSH WARDEN", "neutral", "{wave}Another one with a lamp.{/}"),
            L("warden", "THE HUSH WARDEN", "neutral", "{wave}Put it down. Nobody down there wants to remember. Remembering hurts.{/}"),
            L("warden", "THE HUSH WARDEN", "angry", "{shake}Then I'll take your name first.{/}"),
        };

        public static TdLine[] WardenFalls() => new[]
        {
            L("warden", "THE HUSH WARDEN", "neutral", "{wave}It was quiet.{p} It was so quiet...{/}"),
        };

        // ================================================================== CHANGELING

        private static string Me(TdChangelingDesign d) => TdChangelingArt.Id(d);

        public static string ReeveName => "REEVE HOLT";
        public static string DillyName => "DILLY";
        public static string GranName => "GRAN ODA";

        public static TdLine[] Gran(TdSession s, string trait)
        {
            s.SetFlag(TdPitchRules.GranTalked);
            if (s.Has(TdPitchRules.BeaconLit)) return new[]
            {
                L(TdWorld.GranId, GranName, "happy", "There. You see? They only needed to watch you do one good thing."),
                L(TdWorld.GranId, GranName, "neutral", "Now go on in. Dilly has a hundred questions and she's been saving them."),
            };
            if (trait != null) return new[]
            {
                L(TdWorld.GranId, GranName, "happy", "Ha! Look at you. A {c:green}mossling{/}, near enough."),
                L(TdWorld.GranId, GranName, "neutral", "Reeve won't look twice at a mossling. They get in through the {c:gold}ditch under the wall{/} all the time."),
            };
            return new[]
            {
                L(TdWorld.GranId, GranName, "neutral", "Well. You're a long way from wherever changelings come from."),
                L(TdWorld.GranId, GranName, "sad", "They'll not open the gate for you. My grandmother's stories have done that much harm."),
                L(TdWorld.GranId, GranName, "neutral", "But you can be what you touch, can't you? Mosslings wander in and out of Hollin all day. {c:gold}Touch one.{/}"),
                L(TdWorld.GranId, GranName, "tired", "The beacon on the pond went out three nights ago. Nobody's been able to reach it. Something to think about."),
            };
        }

        public static TdLine[] Reeve(TdSession s, string trait)
        {
            if (s.Has(TdPitchRules.BeaconLit)) return new[]
            {
                L(TdWorld.ReeveId, ReeveName, "neutral", "I saw what you did with the beacon."),
                L(TdWorld.ReeveId, ReeveName, "tired", "I don't like it. But the gate's open. Mind yourself in there."),
            };
            if (trait == TdPowerInfoNames.Hop) return new[]
            {
                L(TdWorld.ReeveId, ReeveName, "tired", "Shoo. Go on, little mossling. Nothing for you here."),
            };
            if (trait == TdPowerInfoNames.Spark) return new[]
            {
                L(TdWorld.ReeveId, ReeveName, "surprised", "A wisp, out in daylight? Keep off the thatch, you."),
            };
            return new[]
            {
                L(TdWorld.ReeveId, ReeveName, "angry", "{shake}Changeling!{/} Stay where you are."),
                L(TdWorld.ReeveId, ReeveName, "angry", "Hollin's gate stays shut to things wearing borrowed faces. Off with you."),
            };
        }

        public static TdLine[] Dilly(TdSession s, string trait)
        {
            if (s.Has(TdPitchRules.BeaconLit)) return new[]
            {
                L(TdWorld.DillyId, DillyName, "happy", "It WAS you! I knew it! Gran said and I said and nobody listened!"),
                L(TdWorld.DillyId, DillyName, "surprised", "What do you look like really? Do you have a real face? Can I see it? Does it hurt to change?"),
            };
            if (trait == TdPowerInfoNames.Hop) return new[]
            {
                L(TdWorld.DillyId, DillyName, "happy", "Aww, a mossling! Are you lost? You've got funny eyes for a mossling."),
                L(TdWorld.DillyId, DillyName, "surprised", "{shake}Wait.{/} Mosslings don't look at people like that..."),
            };
            if (trait == TdPowerInfoNames.Spark) return new[]
            {
                L(TdWorld.DillyId, DillyName, "surprised", "A wisp! Are you going to the beacon? Can wisps even light things?"),
            };
            return new[]
            {
                L(TdWorld.DillyId, DillyName, "scared", "You're the changeling! Reeve says you eat shoes."),
                L(TdWorld.DillyId, DillyName, "neutral", "...Do you eat shoes?"),
            };
        }

        public static TdLine[] Mother(TdSession s, string trait)
        {
            if (trait != TdPowerInfoNames.Hop) return new[]
            {
                L(TdWorld.MotherId, "MOSSLING", "sad", "{wave}Mi. Mi-mi. Mii.{/}"),
            };
            s.SetFlag(TdPitchRules.HookHeard);
            return new[]
            {
                L(TdWorld.MotherId, "MOSSLING", "sad", "{wave}Mi!{/} You smell like one of us but you talk like a person. Never mind. Listen."),
                L(TdWorld.MotherId, "MOSSLING", "sad", "My sprout wandered into the {c:red}thorn garden{/} behind the old mill and won't come out. The thorns close behind it."),
                L(TdWorld.MotherId, "MOSSLING", "neutral", "People can't hear us. You can. Will you bring my sprout home?"),
            };
        }

        public static TdLine[] BeaconReaction(TdChangelingDesign d) => new[]
        {
            L(TdWorld.DillyId, DillyName, "surprised", "The beacon! Somebody lit the beacon!"),
            L(TdWorld.ReeveId, ReeveName, "surprised", "Who's out there? Nobody can get to that islet."),
            L(TdWorld.GranId, GranName, "happy", "{wave}The changeling did.{/} I watched it."),
            L(TdWorld.ReeveId, ReeveName, "tired", "...{p}Then I suppose it can come in. Lay a plank to the islet. And open the gate."),
        };

        public static string[] VillagerBarks(string trait) => trait switch
        {
            TdPowerInfoNames.Hop => new[] { "Shoo!", "Mosslings again.", "Aww.", "Out of the flour!" },
            TdPowerInfoNames.Spark => new[] { "Keep off the thatch!", "A wisp?", "Odd light." },
            _ => new[] { "Changeling!", "Mind the children!", "Don't look at it.", "Borrowed face!" },
        };

        public static string[] FriendlyBarks => new[] { "Hello!", "Thank you!", "Welcome to Hollin.", "That's the one." };

        // ================================================================== THE WALKING TOWN

        public const string HobName = "OLD HOB", KitName = "KIT", VeyName = "VEY";

        public static TdLine[] Hob(TdSession s)
        {
            if (s.Has(TdPitchRules.ScoutDone)) return new[]
            {
                L(TdWorld.HobId, HobName, "sad", "A whole chasm. She'd have walked straight off the edge if Vey hadn't gone ahead."),
                L(TdWorld.HobId, HobName, "neutral", "We'll find her a way across. We always have. She's carried us long enough."),
            };
            if (s.Has(TdPitchRules.Stopped)) return new[]
            {
                L(TdWorld.HobId, HobName, "tired", "She's stopped. She does that when something's wrong up ahead. She can smell it."),
                L(TdWorld.HobId, HobName, "neutral", "Ladder's down on the south side. Go with Vey. See what's spooked her."),
            };
            return new[]
            {
                L(TdWorld.HobId, HobName, "neutral", "Feel that sway? That's her left side. She's been favoring it since the cold snap."),
                L(TdWorld.HobId, HobName, "sad", "Ninety years she's walked the vale with a town on her back. I don't know how many more she's got."),
                L(TdWorld.HobId, HobName, "neutral", "That's why we scout. Every stop, someone goes down first and finds the safe way on. Today that's you."),
            };
        }

        public static TdLine[] Kit(TdSession s)
        {
            if (s.Has(TdPitchRules.Stopped)) return new[]
            {
                L(TdWorld.KitId, KitName, "surprised", "We stopped! Are we there? Where's there? Can I come?"),
                L(TdWorld.KitId, KitName, "tired", "Hob says no. Hob always says no."),
            };
            return new[]
            {
                L(TdWorld.KitId, KitName, "happy", "Look over the rim! The ground's going past! {shake}Don't lean too far{/} though, Mum says."),
                L(TdWorld.KitId, KitName, "neutral", "I've lived up here my whole life. I've only been on the ground four times. It doesn't move. It's weird."),
            };
        }

        public static TdLine[] Vey(TdSession s, bool onGround)
        {
            if (onGround && s.Has(TdPitchRules.ScoutDone)) return new[]
            {
                L(TdWorld.VeyId, VeyName, "neutral", "Go back up and tell Hob. I'll walk the rim of it and look for a way round."),
            };
            if (onGround) return new[]
            {
                L(TdWorld.VeyId, VeyName, "neutral", "There's the trouble. The old land bridge is gone. Spring flood took it."),
                L(TdWorld.VeyId, VeyName, "sad", "We can cross on a rope. She can't. Three hundred tons of beast doesn't do ropes."),
                L(TdWorld.VeyId, VeyName, "neutral", "So: we find another way across, or we build one. Either way, the town waits here until we do."),
                L(TdWorld.VeyId, VeyName, "tired", "That's the job. Every stop has a problem like this. Ready for a long one?"),
            };
            if (s.Has(TdPitchRules.Stopped)) return new[]
            {
                L(TdWorld.VeyId, VeyName, "neutral", "Ladder's down. I'll meet you at the bottom."),
            };
            return new[]
            {
                L(TdWorld.VeyId, VeyName, "neutral", "Scout's job is simple. She stops, we climb down, we find out why."),
                L(TdWorld.VeyId, VeyName, "neutral", "Have a look round town while she's walking. She'll stop soon enough. She always does."),
            };
        }
    }

    /// <summary>The IMPRINT trait names, for the text (same strings as the power prototype).</summary>
    public static class TdPowerInfoNames
    {
        public const string Hop = Powers.TdPowerInfo.Hop, Spark = Powers.TdPowerInfo.Spark;
    }
}
