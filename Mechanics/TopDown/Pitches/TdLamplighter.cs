using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Powers;
using ECS_Base.Mechanics.TopDown.Systems;
using ECS_Base.Mechanics.WorldPhase.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>
    /// THE LAST LAMPLIGHTER slice. MERRYWICK loads faded (the other layer: fog walls, the orchard bridge erased, hush
    /// creatures, grey ground, names and words erased). Old Ansel gives you his lantern; the first flame waits in the lamp
    /// house behind THE HUSH WARDEN; the flame relights the village lamp, and the region comes back in a wave that spreads
    /// from the lamp (tiles, colors, names, the creatures dissolve). Side quest: the green ribbon brings back the baker's
    /// memory of her daughter (and both their names). Numbers in <see cref="TdLampTuning"/>.
    /// </summary>
    public static class TdLamplighter
    {
        public static void Begin(World world, TdSession s, string stage)
        {
            if (string.IsNullOrEmpty(stage))
                s.ShowBanner(TdPitchInfo.Name(TdPitch.Lamplighter), "The Hush came down off the moor. Find the old lamplighter.", 4.5f);
        }

        /// <summary>MERRYWICK loads in the faded layer until the lamp has been relit.</summary>
        public static void OnAreaLoaded(TdSession s)
        {
            if (s.Has(TdPitchRules.Lit)) s.SetTile(TdWorld.LampSpot, TdTiles.LampLit);
            if (s.Has(TdPitchRules.Restored) || s.Pow.Layers.Count == 0) return;
            TdPowerRules.Flip(s); // to the faded layer (phase 1): tiles, spawn lists
            s.Pow.FlipFlash = 0f;
            RebuildOpenSpawns(s);
        }

        private static void RebuildOpenSpawns(TdSession s)
        {
            s.OpenSpawns.Clear();
            s.Spawner.Clear();
            foreach (var list in s.Spawns.Values)
                foreach (var spawn in list)
                {
                    s.OpenSpawns.Add(spawn);
                    s.Spawner.Add(TdSession.TileCenter(spawn.Tile), s.OpenSpawns.Count - 1);
                }
        }

        /// <summary>How restored a tile of MERRYWICK looks (0 faded .. 1 restored).</summary>
        public static float RestoreAmount(TdSession s, Point tile)
        {
            if (s.Area?.Id != TdWorld.LampVale) return 1f;
            if (s.Has(TdPitchRules.Restored)) return 1f;
            if (!s.Pitch.Restoring) return 0f;
            return Wave.Amount(tile, s.Pitch.RestoreTime);
        }

        public static PhaseWave Wave => new PhaseWave(new Vector2(TdWorld.LampSpot.X, TdWorld.LampSpot.Y), TdLampTuning.WaveSpeed, TdLampTuning.WaveEdge);

        public static float LanternRadius(TdSession s) => !s.Has(TdPitchRules.Lantern) ? 0f : s.Has(TdPitchRules.Oil) ? TdLampTuning.LanternRadiusOil : TdLampTuning.LanternRadius;

        public static bool IsDarkRoom(TdSession s) => s.Area?.Id == TdWorld.LampHouse && s.Room == new Point(0, 1);

        public static void Update(World world, TdSession s, float dt)
        {
            if (s.Area?.Id == TdWorld.LampVale && !s.Has(TdPitchRules.Restored) && s.AreaTitleTime > 0f && s.AreaTitle == "MERRYWICK")
                s.AreaTitle = "M _ _ _ _ W _ C K";
            if (s.Pitch.Restoring) UpdateWave(world, s, dt);
            // The warden speaks once, the first time you step into the lamp room.
            if (s.Area?.Id == TdWorld.LampHouse && s.Room == new Point(1, 0) && s.BossAlive && !s.Has(TdPitchRules.WardenMet) && s.Transition == TdTransition.None && s.Dialogue == null)
            {
                s.SetFlag(TdPitchRules.WardenMet);
                s.Converse(TdPitchText.WardenIntro());
            }
        }

        // ------------------------------------------------------------------ the lamp and the wave

        public static bool UseLamp(World world, TdSession s)
        {
            if (s.Has(TdPitchRules.Lit)) { s.Converse(new[] { new TdLine("lamp", "THE LAMP", "neutral", "It burns steady. {c:lamp}The lamp that never goes out.{/}") }); return true; }
            if (!s.Has(TdPitchRules.Flame))
            {
                s.Converse(new[] { new TdLine("lamp", "THE LAMP", "neutral", "{c:hush}Cold.{/} The glass is grey with fog. A match won't do it. It wants a real flame.") });
                return true;
            }
            StartRestore(world, s);
            return true;
        }

        public static void StartRestore(World world, TdSession s)
        {
            s.SetFlag(TdPitchRules.Lit);
            s.SetTile(TdWorld.LampSpot, TdTiles.LampLit);
            var p = s.Pitch;
            p.Restoring = true;
            p.RestoreTime = 0f;
            var origin = TdWorld.LampSpot.ToVector2();
            p.WaveCells = s.Pow.Layers.Cells.OrderBy(c => Vector2.DistanceSquared(c.ToVector2(), origin)).ToList();
            p.WaveNext = 0;
            TdPitchSystem.Pose(world, s, "flame", null, null);
            var at = TdSession.TileCenter(TdWorld.LampSpot);
            TdActions.Ring(world, at, new Color(255, 220, 130), 30f, 0.6f);
            TdActions.Burst(world, at, TdFxKind.Sparkle, new Color(255, 230, 150), 24, 70f, 0.9f);
            TdSounds.Play(TdSounds.Item);
            CameraShakeSystem.TriggerShake(world, 0.25f);
            Console.WriteLine("[thornvale-pitch] lamp relit: restore wave");
        }

        private static void UpdateWave(World world, TdSession s, float dt)
        {
            var p = s.Pitch;
            p.RestoreTime += dt;
            var wave = Wave;
            int changed = 0;
            while (p.WaveNext < p.WaveCells.Count && wave.Reached(p.WaveCells[p.WaveNext], p.RestoreTime))
            {
                var cell = p.WaveCells[p.WaveNext++];
                if (s.Pow.Layers.TryGet(cell, 0, out char restored)) s.SetTile(cell, restored);
                if (changed++ % 6 == 0) TdActions.Burst(world, TdSession.TileCenter(cell), TdFxKind.Sparkle, new Color(255, 236, 170), 1, 20f, 0.6f);
            }
            float reach = p.RestoreTime * TdLampTuning.WaveSpeed * TdTiles.Size;
            var lamp = TdSession.TileCenter(TdWorld.LampSpot);
            foreach (var e in TdPitchRules.Enemies(world))
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                if (en.Boss) continue;
                var c = TdQuery.Center(world, e);
                if (Vector2.Distance(c, lamp) > reach) continue;
                TdActions.Burst(world, c, TdFxKind.Sparkle, new Color(255, 240, 190), 10, 50f, 0.6f);
                TdActions.FloatText(world, c + new Vector2(0, -10), "GONE", new Color(255, 236, 170));
                world.RemoveEntity(e);
            }
            if (changed > 0) TdRoomSystem.RefreshNavigation(world, s);
            if (p.WaveNext < p.WaveCells.Count || p.RestoreTime < wave.SecondsToCover(TdLampTuning.WaveRadius)) return;
            // Done: the layers' phase follows the tiles, the restored spawn lists (nothing hostile) take over.
            p.Restoring = false;
            s.Pow.Layers.Flip();
            foreach (var kv in s.Pow.SpawnsA) s.Spawns[kv.Key] = kv.Value;
            RebuildOpenSpawns(s);
            s.SetFlag(TdPitchRules.Restored);
            TdRoomSystem.RefreshNavigation(world, s);
            s.ShowBanner("MERRYWICK REMEMBERS", "Talk to the people you met. They know you now.", 4.5f);
            TdSounds.Play(TdSounds.Secret);
            Console.WriteLine("[thornvale-pitch] region restored");
        }

        // ------------------------------------------------------------------ people

        public static bool Talk(World world, TdSession s, string id)
        {
            switch (id)
            {
                case TdWorld.AnselId:
                    if (!s.Has(TdPitchRules.Lantern))
                    {
                        s.Converse(TdPitchText.AnselFirst(), () =>
                        {
                            s.SetFlag(TdPitchRules.Lantern);
                            TdPitchSystem.Pose(world, s, "lantern", "OLD LANTERN", "Keeps the Hush off your boots and lights dark rooms. It won't light the big lamp.");
                        });
                    }
                    else if (s.Has(TdPitchRules.MusicBox) && !s.Has(TdPitchRules.MusicBoxGiven))
                        s.Converse(TdPitchText.AnselMusicBox(s), () => { s.SetFlag(TdPitchRules.MusicBoxGiven); TdActions.Reward(world, s, "piece"); });
                    else s.Converse(TdPitchText.Ansel(s));
                    return true;
                case TdWorld.MollId:
                    if (s.Has(TdPitchRules.Ribbon) && !s.Has(TdPitchRules.RibbonGiven))
                        s.Converse(TdPitchText.MollRibbon(s), () =>
                        {
                            s.SetFlag(TdPitchRules.RibbonGiven);
                            s.ShowBanner("A NAME CAME BACK", "TAMSIN", 3.4f);
                            TdSounds.Play(TdSounds.Secret);
                            Console.WriteLine("[thornvale-pitch] side quest: ribbon returned");
                        });
                    else s.Converse(TdPitchText.Moll(s));
                    return true;
                case TdWorld.TamsinId:
                    s.Converse(TdPitchText.Tamsin(s));
                    return true;
            }
            return false;
        }

        public static bool Reward(World world, TdSession s, string memory)
        {
            switch (memory)
            {
                case "ribbon":
                    s.SetFlag(TdPitchRules.Ribbon);
                    TdPitchSystem.Pose(world, s, "ribbon", "GREEN RIBBON", "Someone tied this every morning. Whose was it?");
                    return true;
                case "musicbox":
                    s.SetFlag(TdPitchRules.MusicBox);
                    TdPitchSystem.Pose(world, s, "musicbox", "MUSIC BOX", "It plays four notes and stops. Someone in the village will know the rest.");
                    return true;
                case "oil":
                    s.SetFlag(TdPitchRules.Oil);
                    TdPitchSystem.Pose(world, s, "oil", "LAMP OIL", "Your lantern burns brighter. Dark rooms show more.");
                    return true;
            }
            return false;
        }

        /// <summary>What to do next (the pitch HUD shows it).</summary>
        public static string Objective(TdSession s)
        {
            if (s.Has(TdPitchRules.Restored)) return "Merrywick remembers. Talk to everyone.";
            if (s.Pitch.Restoring) return "";
            if (s.Has(TdPitchRules.Flame)) return "Light the lamp in the village square.";
            if (s.Has(TdPitchRules.Lantern)) return "Bring down the first flame from the lamp house, up the east path.";
            return "Find the old lamplighter in the village.";
        }

        public static string SideObjective(TdSession s)
        {
            if (s.Has(TdPitchRules.RibbonGiven)) return null;
            if (s.Has(TdPitchRules.Ribbon)) return "SIDE: the green ribbon. Someone in the village tied it every morning.";
            if (s.Has("ll:ribbon-hint")) return "SIDE: a girl lost her ribbon in the west field.";
            return null;
        }

        public static bool NameKnown(TdSession s, string id) => id switch
        {
            TdWorld.MollId or TdWorld.TamsinId => s.Has(TdPitchRules.RibbonGiven) || s.Has(TdPitchRules.Restored),
            _ => true,
        };

        public static bool Faded(TdSession s) => !s.Has(TdPitchRules.Restored);
    }

    public static class TdLampTuning
    {
        /// <summary>The restore wave: tiles per second, soft edge (tiles), radius it must cover (tiles, lamp to the far corner).</summary>
        public const float WaveSpeed = 9f, WaveEdge = 4f, WaveRadius = 36f;
        public const float LanternRadius = 40f, LanternRadiusOil = 58f;
    }
}
