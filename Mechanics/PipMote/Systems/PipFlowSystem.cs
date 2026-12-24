using System;
using System.Linq;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// The game's flow, first in every world: reads input once, then runs whatever owns it this frame: key rebinding,
    /// dialogue, an overlay menu (pause, settings, controls, shop, confirm, results), the title menu, or the level phases
    /// (intro card, playing, clearing, results) and NPC talk. Runs in real time so menus work during a hit stop.
    /// </summary>
    public sealed class PipFlowSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        private readonly PipContext _ctx;
        public const float IntroCard = 1.8f, ClearDelay = 1.6f;

        public PipFlowSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var ctx = _ctx;
            ctx.Audio.Played.Clear();
            ctx.Input.Update();
            ctx.Clock += deltaTime;
            ctx.ScreenTime += deltaTime;
            var input = ctx.Input;
            UpdateMusic(world);
            if (ctx.ScreenTime < 0.2f) input.Swallow(); // a confirm held over a screen change does not fire twice

            if (ctx.Rebinding) { UpdateRebind(); return; }
            if (ctx.DialogueOpen) { UpdateDialogue(deltaTime); return; }

            if (ctx.Overlay != PipOverlay.None)
            {
                if (ctx.Overlay == PipOverlay.Results) { UpdateResults(); return; }
                if (ctx.Overlay == PipOverlay.Credits) return;
                var items = PipMenus.For(ctx, ctx.Overlay);
                if (input.PausePressed && ctx.Overlay == PipOverlay.Pause) { PipMenus.Close(ctx); ctx.Audio.Play(PipSound.MenuBack); return; }
                if (input.BackPressed) { PipMenus.Back(ctx); ctx.Audio.Play(PipSound.MenuBack); return; }
                Navigate(items, ref ctx.SubIndex);
                return;
            }

            switch (ctx.Screen)
            {
                case PipScreen.Title:
                    Navigate(PipMenus.Title(ctx), ref ctx.MenuIndex);
                    break;
                case PipScreen.Map:
                    if (input.PausePressed) { PipMenus.Open(ctx, PipOverlay.Pause); ctx.Audio.Play(PipSound.MenuConfirm); }
                    break;
                case PipScreen.Level:
                    UpdateLevel(world, deltaTime);
                    break;
                case PipScreen.Ending:
                    if (ctx.ScreenTime > 3f && (input.ConfirmPressed || input.PausePressed)) ctx.Host.Go(new PipRequest(PipScreen.Map));
                    break;
            }
        }

        private void Navigate(System.Collections.Generic.List<PipMenuItem> items, ref int index)
        {
            var input = _ctx.Input;
            if (items.Count == 0) return;
            index = Math.Clamp(index, 0, items.Count - 1);
            if (input.UpPressed) { index = (index + items.Count - 1) % items.Count; _ctx.Audio.Play(PipSound.MenuMove); }
            if (input.DownPressed) { index = (index + 1) % items.Count; _ctx.Audio.Play(PipSound.MenuMove); }
            var item = items[index];
            if (item.Adjust != null && (input.LeftPressed || input.RightPressed)) { item.Adjust(input.RightPressed ? 1 : -1); _ctx.Audio.Play(PipSound.MenuMove); }
            else if (input.ConfirmPressed && item.Enabled && item.Confirm != null) { _ctx.Audio.Play(PipSound.MenuConfirm); item.Confirm(); }
        }

        private void UpdateRebind()
        {
            var input = _ctx.Input;
            var items = PipControls.Rebindable;
            int row = Math.Clamp(_ctx.SubIndex, 0, items.Length - 1);
            var pressed = input.Now.FirstNewPress(input.Previous);
            if (pressed.IsNone) return;
            _ctx.Input.Map.Assign(items[row], _ctx.RebindSlot, pressed);
            _ctx.Rebinding = false;
            _ctx.Persist();
            _ctx.Audio.Play(PipSound.MenuConfirm);
        }

        private void UpdateDialogue(float dt)
        {
            var ctx = _ctx;
            var line = ctx.Dialogue[ctx.DialogueIndex];
            float before = ctx.DialogueChars;
            ctx.DialogueChars += dt * 60f;
            if ((int)ctx.DialogueChars / 3 != (int)before / 3 && ctx.DialogueChars < line.Text.Length) ctx.Audio.Play(PipSound.Talk, 0.4f);
            if (!ctx.Input.ConfirmPressed && !ctx.Input.ThrowPressed) return;
            if (ctx.DialogueChars < line.Text.Length) { ctx.DialogueChars = line.Text.Length; return; }
            ctx.DialogueIndex++;
            ctx.DialogueChars = 0f;
            ctx.Audio.Play(PipSound.MenuMove);
            if (!ctx.DialogueOpen)
            {
                var done = ctx.OnDialogueDone;
                ctx.OnDialogueDone = null;
                done?.Invoke();
            }
        }

        private void UpdateLevel(World world, float dt)
        {
            var ctx = _ctx;
            var level = ctx.Level;
            if (level == null) return;
            level.PhaseTime += dt;
            var input = ctx.Input;
            switch (level.Phase)
            {
                case PipLevelPhase.Intro:
                    if (level.PhaseTime >= IntroCard || (level.PhaseTime > 0.4f && input.ConfirmPressed) || ctx.Scenario.SkipIntro)
                    {
                        level.Phase = PipLevelPhase.Playing;
                        level.PhaseTime = 0f;
                        if (level.Def.Intro.Length > 0 && !ctx.Scenario.SkipIntro) ctx.SayOnce("intro-" + level.Def.Id, level.Def.Intro);
                        ctx.Barks?.LevelStart(level.Def.Id);
                        input.Swallow();
                    }
                    break;
                case PipLevelPhase.Playing:
                    if (input.PausePressed) { PipMenus.Open(ctx, PipOverlay.Pause); ctx.Audio.Play(PipSound.MenuConfirm); return; }
                    if (input.UpPressed) TryTalk(world);
                    break;
                case PipLevelPhase.Clearing:
                    if (level.PhaseTime >= ClearDelay)
                    {
                        level.Phase = PipLevelPhase.Done;
                        Commit(ctx);
                        ctx.Overlay = PipOverlay.Results;
                        ctx.ScreenTime = 0f;
                    }
                    break;
            }
        }

        private void TryTalk(World world)
        {
            if (!PipWorld.TryHero(world, out _, out var body)) return;
            foreach (var e in world.Query<PipNpcComponent>().ToList())
            {
                var npc = world.GetComponent<PipNpcComponent>(e);
                var center = new Microsoft.Xna.Framework.Vector2(npc.Tile.X * 16 + 8, npc.Tile.Y * 16 + 8);
                if (Microsoft.Xna.Framework.Vector2.Distance(center, body.Center) > 28f) continue;
                var talks = _ctx.Level.Def.Talks;
                if (npc.TalkIndex < talks.Count) _ctx.Say(talks[npc.TalkIndex]);
                return;
            }
        }

        /// <summary>Writes a cleared level into the save (sunstones, best time, seeds).</summary>
        public static void Commit(PipContext ctx)
        {
            var level = ctx.Level;
            var record = ctx.Save.Record(level.Def.Id);
            bool first = !record.Cleared;
            record.Cleared = true;
            record.Sunstones |= level.SunstonesThisRun;
            bool newSecret = level.SecretExit && !record.SecretExit;
            if (level.SecretExit) record.SecretExit = true;
            if (record.BestTime <= 0f || level.Time < record.BestTime) record.BestTime = level.Time;
            ctx.Save.Seeds += level.Seeds;
            ctx.Save.MapNode = level.Def.Id;
            // Trials pay a badge the first time.
            level.BadgeEarned = -1;
            int badge = level.Def.RewardBadge;
            if (badge >= 0 && badge < PipBadges.All.Length && (ctx.Save.BadgesOwned & (1 << badge)) == 0)
            {
                ctx.Save.BadgesOwned |= 1 << badge;
                if (PipBadges.CanWear(ctx.Save.BadgesEquipped, badge)) ctx.Save.BadgesEquipped |= 1 << badge;
                level.BadgeEarned = badge;
                Console.WriteLine($"[pip] badge earned {PipBadges.All[badge].Name} in {level.Def.Id}");
            }
            ctx.Persist();
            Console.WriteLine($"[pip] cleared {level.Def.Id} in {level.Time:0.0}s seeds {level.Seeds} sunstones {PipPickupSystem.CountBits(record.Sunstones)}/3 deaths {level.Deaths}{(first ? " (first clear)" : "")}{(level.SecretExit ? " via the SECRET exit" : "")}{(newSecret ? " (new path)" : "")}");
        }

        private void UpdateResults()
        {
            var ctx = _ctx;
            if (ctx.ScreenTime < 0.6f || !(ctx.Input.ConfirmPressed || ctx.Input.PausePressed)) return;
            ctx.Audio.Play(PipSound.MenuConfirm);
            if (ctx.Level != null && ctx.Level.Def.Boss && !ctx.Save.EndingSeen)
            {
                ctx.Save.EndingSeen = true;
                ctx.Persist();
                ctx.Host.Go(new PipRequest(PipScreen.Ending));
            }
            else ctx.Host.Go(new PipRequest(PipScreen.Map));
        }

        private void UpdateMusic(World world)
        {
            string track = _ctx.Screen switch
            {
                PipScreen.Level => _ctx.Level?.Def.Music ?? PipMusic.Level,
                _ => PipMusic.Map,
            };
            float duck = _ctx.Overlay == PipOverlay.Pause || _ctx.Overlay == PipOverlay.Settings || _ctx.Overlay == PipOverlay.Controls ? 0.45f : 1f;
            Entity holder = null;
            foreach (var e in world.Query<MusicCueComponent>()) { holder = e; break; }
            if (holder == null) { holder = world.CreateEntity(); }
            world.AddComponent(holder, new MusicCueComponent(track, 0.5f, duck));
        }
    }
}
