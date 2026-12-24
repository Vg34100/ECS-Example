using System;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>
    /// THE WALKING TOWN vignette (round 4). First a scene (side view of the beast crossing the vale with the town on its
    /// back, then top down over the real vale map, the camera pulling out to show scale). Then you walk the town on its
    /// back while it moves: the ground slides past below the rim, every footfall thumps. It slows and stops at a new region;
    /// the rope ladder drops on the south side; below, Vey shows you the obstacle it can't pass (a chasm where the land
    /// bridge was). Numbers in <see cref="TdTownTuning"/>.
    /// </summary>
    public static class TdWalkingTown
    {
        public static void Begin(World world, TdSession s, string stage)
        {
            var p = s.Pitch;
            p.Speed = stage == "scout" ? 0f : TdTownTuning.WalkSpeed;
            p.Beast = s.Has(TdPitchRules.Stopped) ? TdBeastPhase.Stopped : TdBeastPhase.Walking;
            if (string.IsNullOrEmpty(stage) || stage == "scene") { p.Scene = true; p.SceneTime = 0f; }
            else Intro(s);
        }

        public static void Intro(TdSession s)
        {
            if (s.Area?.Id == TdWorld.TownBack) s.ShowBanner(TdPitchInfo.Name(TdPitch.WalkingTown), "Home is on her back. Look around while she walks.", 4f);
        }

        public static void OnAreaLoaded(TdSession s)
        {
            if (!s.Has(TdPitchRules.Stopped)) return;
            OpenLadder(s);
        }

        private static void OpenLadder(TdSession s)
        {
            s.SetTile(TdWorld.TownLadder, TdTiles.Stairs);
            s.Warps[TdWorld.TownLadder] = new TdWarp(TdWorld.TownScout, new Point(TdWorld.ScoutLadder.X, TdWorld.ScoutLadder.Y + 1));
        }

        public static void Update(World world, TdSession s, float dt)
        {
            var p = s.Pitch;
            if (p.Scene)
            {
                p.SceneTime += dt;
                if (p.SceneTime >= TdTownTuning.SceneSeconds && p.Stage != "scene") { p.Scene = false; Intro(s); }
                return;
            }
            if (s.Area?.Id == TdWorld.TownScout && s.SetFlag(TdPitchRules.ScoutReached))
                s.ShowBanner("THE SPLIT", "A new region. Find out why she stopped.", 3.4f);
            if (s.Area?.Id != TdWorld.TownBack || TdQuery.Frozen(world, s)) return;
            p.BeastTime += dt;
            switch (p.Beast)
            {
                case TdBeastPhase.Walking:
                    p.Speed = MathHelper.Lerp(p.Speed, TdTownTuning.WalkSpeed, 1f - MathF.Exp(-dt));
                    if (p.BeastTime > TdTownTuning.WalkSeconds || (s.Has("wt:hob") && p.BeastTime > TdTownTuning.WalkSecondsAfterHob))
                    {
                        p.Beast = TdBeastPhase.Slowing; p.BeastTime = 0f;
                        s.ShowToast("SHE'S SLOWING DOWN...", 2f);
                    }
                    break;
                case TdBeastPhase.Slowing:
                    p.Speed = Math.Max(0f, p.Speed - TdTownTuning.WalkSpeed / TdTownTuning.SlowSeconds * dt);
                    if (p.Speed <= 0f)
                    {
                        p.Beast = TdBeastPhase.Stopped; p.BeastTime = 0f;
                        s.SetFlag(TdPitchRules.Stopped);
                        OpenLadder(s);
                        TdRoomSystem.RefreshNavigation(world, s);
                        s.ShowBanner("SHE STOPS", "The rope ladder is down on the south side.", 3.6f);
                        TdSounds.Play(TdSounds.Roar, 0.8f, -0.6f);
                        CameraShakeSystem.TriggerShake(world, 0.4f);
                        Console.WriteLine("[thornvale-pitch] beast stopped");
                    }
                    break;
            }
            float before = p.Travel;
            p.Travel += p.Speed * dt;
            // a footfall every stride: a thump you feel on her back
            if (p.Speed > 1f && (int)(before / TdTownTuning.Stride) != (int)(p.Travel / TdTownTuning.Stride))
            {
                CameraShakeSystem.TriggerShake(world, 0.08f);
                TdSounds.Play(TdSounds.Smash, 0.25f, -0.8f);
            }
        }

        public static bool Talk(World world, TdSession s, string id)
        {
            switch (id)
            {
                case TdWorld.HobId: s.SetFlag("wt:hob"); s.Converse(TdPitchText.Hob(s)); return true;
                case TdWorld.KitId: s.Converse(TdPitchText.Kit(s)); return true;
                case TdWorld.VeyId:
                {
                    bool ground = s.Area?.Id == TdWorld.TownScout;
                    bool finishing = ground && !s.Has(TdPitchRules.ScoutDone);
                    s.Converse(TdPitchText.Vey(s, ground), finishing ? () =>
                    {
                        s.SetFlag(TdPitchRules.ScoutDone);
                        s.ShowBanner("END OF THE VIGNETTE", "The town waits at the edge until you find a way across.", 5f);
                        s.Pitch.EndTimer = 0f;
                        Console.WriteLine("[thornvale-pitch] walking town: obstacle found");
                    } : null);
                    return true;
                }
            }
            return false;
        }

        public static string Objective(TdSession s)
        {
            if (s.Has(TdPitchRules.ScoutDone)) return "End of the vignette. Next: find a way across the Split.";
            if (s.Area?.Id == TdWorld.TownScout) return "Find Vey near the edge of the chasm.";
            if (s.Has(TdPitchRules.Stopped)) return "Climb down the rope ladder on the south side.";
            return "Walk the town while she walks. Old Hob is up at the front.";
        }
    }

    public static class TdTownTuning
    {
        /// <summary>Ground speed under the beast (px/s, scrolls the drop), how long she walks, slow-down time, stride (px).</summary>
        public const float WalkSpeed = 22f, WalkSeconds = 45f, WalkSecondsAfterHob = 12f, SlowSeconds = 3f, Stride = 36f;
        public const float SceneSeconds = 26f;
    }
}
