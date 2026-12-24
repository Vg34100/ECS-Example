using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Presentation;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>
    /// Runs before the hero: while a pitch shows a full-screen card (the changeling lineup, the walking-town scene) it reads
    /// the menu input itself and blanks gameplay input so the hero stands still underneath.
    /// </summary>
    public class TdPitchInputSystem
    {
        public void Update(World world, float deltaTime)
        {
            var s = TdQuery.Session(world);
            if (s == null || s.Pitch.Active == TdPitch.None || s.Screen != TdScreen.Play) return;
            var p = s.Pitch;
            var input = s.Input;
            if (p.Lineup)
            {
                p.LineupTime += deltaTime;
                int count = TdChangelingArt.All.Length;
                if (input.Left) { p.Design = (TdChangelingDesign)(((int)p.Design + count - 1) % count); TdSounds.Play(TdSounds.Menu); }
                if (input.Right) { p.Design = (TdChangelingDesign)(((int)p.Design + 1) % count); TdSounds.Play(TdSounds.Menu); }
                if (input.Confirm && p.LineupTime > 0.4f && p.Stage != "lineup")
                {
                    p.Lineup = false;
                    TdSounds.Play(TdSounds.Confirm);
                    TdChangeling.Intro(s);
                }
                Blank(input);
            }
            else if (p.Scene)
            {
                if (input.Confirm && p.SceneTime > 1f && p.Stage != "scene") p.SceneTime = TdTownTuning.SceneSeconds;
                Blank(input);
            }
        }

        private static void Blank(TdInput input)
        {
            input.Move = Vector2.Zero;
            input.SwordPressed = input.InteractPressed = input.DashPressed = input.SeedsPressed = input.HookPressed = false;
            input.MapPressed = input.PausePressed = input.GimmickPressed = input.PowerPressed = input.NextToolPressed = false;
            input.Confirm = input.Back = false;
        }
    }

    /// <summary>
    /// The pitches' per-frame logic (after the bosses, so it can set the boss bar for THE HUSH WARDEN) and the hooks the
    /// main systems call: talking to a pitch person, using a lamp or a sign in a pitch area, opening a memory chest.
    /// </summary>
    public class TdPitchSystem
    {
        public void Update(World world, float deltaTime)
        {
            var s = TdQuery.Session(world);
            if (s == null) return;
            TdWarden.Update(world, s, deltaTime); // the boss lives in its area whatever started it
            if (s.Pitch.Active == TdPitch.None || s.Screen != TdScreen.Play) return;
            s.Pitch.Clock += deltaTime;
            if (s.Pitch.EndTimer >= 0f) s.Pitch.EndTimer += deltaTime;
            switch (s.Pitch.Active)
            {
                case TdPitch.Lamplighter: TdLamplighter.Update(world, s, deltaTime); break;
                case TdPitch.Changeling: TdChangeling.Update(world, s, deltaTime); break;
                case TdPitch.WalkingTown: TdWalkingTown.Update(world, s, deltaTime); break;
            }
        }

        /// <summary>A pitch person? Then the pitch says what they say.</summary>
        public static bool TryTalk(World world, TdSession s, string id)
        {
            if (!TdPitchRules.IsPitchArea(s)) return false;
            bool handled = s.Area.Id switch
            {
                TdWorld.LampVale or TdWorld.LampHouse => TdLamplighter.Talk(world, s, id),
                TdWorld.ChangeVale => TdChangeling.Talk(world, s, id),
                _ => TdWalkingTown.Talk(world, s, id),
            };
            if (handled) TdSounds.Play(TdSounds.Text);
            return handled;
        }

        /// <summary>Lamps, and signs whose words the Hush erased (they come back once it lifts).</summary>
        public static bool TryInteract(World world, TdSession s, Point tile, char c)
        {
            if (c is TdTiles.Lamp or TdTiles.LampLit) return TdLamplighter.UseLamp(world, s);
            if (c == TdTiles.Sign && TdPitchRules.IsPitchArea(s) && s.Signs.TryGetValue(tile, out var text))
            {
                if (s.Area.Id == TdWorld.LampVale && s.Has(TdPitchRules.Restored)) text = TdPitchRules.Unerase(text);
                s.Say("SIGN", new[] { text });
                s.Dialogue.Portrait = "sign";
                TdSounds.Play(TdSounds.Text);
                return true;
            }
            return false;
        }

        /// <summary>Chest contents "memory:name" belong to a pitch.</summary>
        public static bool TryReward(World world, TdSession s, string contents)
        {
            if (contents == null || !contents.StartsWith("memory:")) return false;
            return TdLamplighter.Reward(world, s, contents.Substring("memory:".Length));
        }

        /// <summary>The item-get pose (the hero holds it up) with an optional banner.</summary>
        public static void Pose(World world, TdSession s, string item, string title, string sub)
        {
            var player = TdQuery.Player(world);
            if (player == null) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            pc.Action = TdPlayerAction.ItemGet;
            pc.ActionTime = 0f;
            pc.HeldItem = item;
            world.AddComponent(player, pc);
            var v = world.GetComponent<VelocityComponent>(player); v.Value = Vector2.Zero; world.AddComponent(player, v);
            if (title != null) s.ShowBanner(title, sub, 3.8f);
            TdSounds.Play(TdSounds.Item);
            TdActions.Burst(world, TdQuery.Center(world, player) + new Vector2(0, -12), TdFxKind.Sparkle, new Color(255, 240, 160), 10, 50f);
        }

        /// <summary>The line the pitch HUD shows (what to do next), and an optional side-quest line.</summary>
        public static (string main, string side) Objective(World world, TdSession s) => s.Pitch.Active switch
        {
            TdPitch.Lamplighter => (TdLamplighter.Objective(s), TdLamplighter.SideObjective(s)),
            TdPitch.Changeling => (TdChangeling.Objective(world, s), null),
            TdPitch.WalkingTown => (TdWalkingTown.Objective(s), null),
            _ => (null, null),
        };
    }
}
