using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Imprint.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Powers;
using ECS_Base.Mechanics.TopDown.Presentation;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>
    /// CHANGELING vignette (round 4, built on the IMPRINT prototype). You are not human: one of three designs (lineup
    /// screen first). HOLLIN keeps its gate shut to you; a mossling's shape (HOP) gets you over the ditch under the wall,
    /// a wisp's (SPARK) lights the beacon on the pond islet. The village watches, changes its mind, opens the gate, and in
    /// mossling shape you can understand a mossling mother's plea (the side-quest hook). Villagers react to whatever shape
    /// you wear (barks over their heads, different lines). NEXT TOOL drops the shape.
    /// </summary>
    public static class TdChangeling
    {
        public static readonly Point GateA = new Point(14, 9), GateB = new Point(14, 10);

        public static void Begin(World world, TdSession s, string stage)
        {
            TdPowerSystem.Activate(world, s, TdPower.Imprint);
            var p = s.Pitch;
            if (stage == "lineup" || string.IsNullOrEmpty(stage)) { p.Lineup = true; p.LineupTime = 0f; }
            var player = TdQuery.Player(world);
            if (player != null && (stage == "village" || stage == "islet"))
            {
                var carrier = world.GetComponent<ImprintCarrierComponent>(player);
                Imprint.Data.ImprintRules.Take(ref carrier, TdPowerInfo.Hop);
                world.AddComponent(player, carrier);
                s.SetFlag(TdPitchRules.GranTalked);
            }
            if (stage != "lineup" && !string.IsNullOrEmpty(stage)) Intro(s);
        }

        /// <summary>The banner when play starts (after the lineup).</summary>
        public static void Intro(TdSession s) =>
            s.ShowBanner(TdPitchInfo.Name(TdPitch.Changeling), $"You are {TdChangelingArt.Name(s.Pitch.Design)}, {TdChangelingArt.Kind(s.Pitch.Design)}. Hollin is afraid of you.", 4.5f);

        public static void OnAreaLoaded(TdSession s)
        {
            if (!s.Has(TdPitchRules.BeaconLit)) return;
            OpenVillage(s);
        }

        private static void OpenVillage(TdSession s)
        {
            s.SetTile(GateA, TdTiles.GateOpen);
            s.SetTile(GateB, TdTiles.GateOpen);
            for (int x = 24; x <= 27; x++) s.SetTile(new Point(x, 7), TdTiles.Bridge);
            s.SetTile(TdWorld.BeaconSpot, TdTiles.BrazierLit);
        }

        public static string Trait(World world)
        {
            var player = TdQuery.Player(world);
            return player != null && world.TryGetComponent<ImprintCarrierComponent>(player, out var c) && c.Has ? c.Trait : null;
        }

        public static void Update(World world, TdSession s, float dt)
        {
            var p = s.Pitch;
            var player = TdQuery.Player(world);
            if (player == null || s.Area?.Id != TdWorld.ChangeVale) return;
            bool frozen = TdQuery.Frozen(world, s);
            string trait = Trait(world);
            // NEXT TOOL: drop the borrowed shape.
            if (!frozen && !p.Lineup && s.Input.NextToolPressed && trait != null)
            {
                var carrier = world.GetComponent<ImprintCarrierComponent>(player);
                carrier.Trait = null;
                world.AddComponent(player, carrier);
                var c = TdQuery.Center(world, player);
                TdActions.Burst(world, c, TdFxKind.Sparkle, TdChangelingArt.Accent(p.Design), 10, 40f, 0.4f);
                TdActions.FloatText(world, c + new Vector2(0, -14), TdChangelingArt.Name(p.Design), new Color(240, 236, 220));
                TdSounds.Play(TdSounds.Secret, 0.5f, 0.2f);
                trait = null;
            }
            // Barks: the village reacts to the shape you wear.
            for (int i = p.Barks.Count - 1; i >= 0; i--)
            {
                var b = p.Barks[i]; b.Age += dt; p.Barks[i] = b;
                if (b.Age > TdChangelingTuning.BarkLife) p.Barks.RemoveAt(i);
            }
            if (!frozen && !p.Lineup)
            {
                p.BarkTimer -= dt;
                var me = TdQuery.Center(world, player);
                if (p.BarkTimer <= 0f)
                    foreach (var kv in s.Npcs)
                    {
                        if (kv.Value == TdWorld.MotherId) continue;
                        var at = TdSession.TileCenter(kv.Key);
                        if (Vector2.Distance(at, me) > TdChangelingTuning.BarkRange) continue;
                        bool friendly = s.Has(TdPitchRules.BeaconLit) || kv.Value == TdWorld.GranId;
                        var lines = friendly ? TdPitchText.FriendlyBarks : TdPitchText.VillagerBarks(trait);
                        string text = lines[(int)(p.Clock * 7f) % lines.Length];
                        p.Barks.Add(new TdBark { At = at + new Vector2(0, -16), Text = text, Color = friendly ? new Color(190, 240, 170) : trait == null ? new Color(255, 150, 130) : new Color(240, 230, 190) });
                        p.BarkTimer = TdChangelingTuning.BarkEvery;
                        break;
                    }
            }
            // The beacon: lit by a SPARK (the power system lights braziers). The village watches, then opens up.
            if (!s.Has(TdPitchRules.BeaconLit) && s.Tile(TdWorld.BeaconSpot) == TdTiles.BrazierLit)
            {
                if (p.BeaconTimer < 0f) { p.BeaconTimer = TdChangelingTuning.BeaconPause; TdSounds.Play(TdSounds.Item); Console.WriteLine("[thornvale-pitch] beacon lit"); }
                p.BeaconTimer -= dt;
                if (p.BeaconTimer <= 0f && s.Dialogue == null)
                {
                    s.SetFlag(TdPitchRules.BeaconLit);
                    s.Converse(TdPitchText.BeaconReaction(p.Design), () =>
                    {
                        OpenVillage(s);
                        TdRoomSystem.RefreshNavigation(world, s);
                        TdSounds.Play(TdSounds.Shutter);
                        s.ShowBanner("HOLLIN OPENS ITS GATE", "A plank to the islet, and the gate swings open.", 3.6f);
                    });
                }
            }
        }

        public static bool Talk(World world, TdSession s, string id)
        {
            string trait = Trait(world);
            bool hook = id == TdWorld.MotherId && trait == TdPowerInfo.Hop && !s.Has(TdPitchRules.HookHeard);
            TdLine[] lines = id switch
            {
                TdWorld.GranId => TdPitchText.Gran(s, trait),
                TdWorld.ReeveId => TdPitchText.Reeve(s, trait),
                TdWorld.DillyId => TdPitchText.Dilly(s, trait),
                TdWorld.MotherId => TdPitchText.Mother(s, trait),
                _ => null,
            };
            if (lines == null) return false;
            s.Converse(lines, hook ? () =>
            {
                s.ShowBanner("SIDE QUEST: THE LOST SPROUT", "Only you can hear the creatures. End of the CHANGELING vignette.", 5f);
                TdSounds.Play(TdSounds.Secret);
                s.Pitch.EndTimer = 0f;
                Console.WriteLine("[thornvale-pitch] changeling side-quest hook");
            } : null);
            return true;
        }

        public static string Objective(World world, TdSession s)
        {
            string trait = Trait(world);
            bool inside = TdQuery.Player(world) is { } pl && TdQuery.Center(world, pl).X > 15 * TdTiles.Size;
            if (s.Has(TdPitchRules.HookHeard)) return "End of the vignette. A whole vale of creatures with their own troubles.";
            if (s.Has(TdPitchRules.BeaconLit)) return "Something is crying in the thorn garden. Only a mossling would understand it.";
            if (inside) return trait == TdPowerInfo.Spark ? "Spark the beacon on the islet." : "Light the beacon on the pond islet. A wisp's spark would do it.";
            if (trait == TdPowerInfo.Hop) return "Hop the ditch under the south wall.";
            if (!s.Has(TdPitchRules.GranTalked)) return "Hollin's gate is shut to you. Talk to the old woman by the hut.";
            return "Touch a mossling to take its shape.";
        }
    }

    public static class TdChangelingTuning
    {
        public const float BarkRange = 44f, BarkEvery = 2.2f, BarkLife = 1.8f, BeaconPause = 1.2f;
    }
}
