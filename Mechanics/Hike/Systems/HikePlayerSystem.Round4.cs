using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Round 4 hero rules: eating a snack, picking moonpetals at night, the "out of stamina" hints.</summary>
    public sealed partial class HikePlayerSystem
    {
        private static void Round4(World world, HikeGame game, Entity e)
        {
            if (game.Pressed(HikeControls.Snack)) EatSnack(world, game);
            Moonpetals(game, world.GetComponent<SideScrollerBodyComponent>(e));
            Checkpoints(world, game, e);
            if (world.TryGetComponent<SideMoveStaminaComponent>(e, out var cost) && cost.DashRefused && !game.Progress.Has("hint:dash"))
            {
                game.Progress.Set("hint:dash");
                game.Toast("NOT ENOUGH STAMINA TO DASH. LAND TO CATCH YOUR BREATH");
            }
        }

        /// <summary>Eats one snack: refills <see cref="HikeTuning.SnackSegments"/> segments, mid-climb too.</summary>
        public static bool EatSnack(World world, HikeGame game)
        {
            if (!game.HasPlayer) return false;
            var stamina = world.GetComponent<StaminaComponent>(game.Player);
            if (game.Progress.Snacks <= 0)
            {
                if (!game.Progress.Has("hint:snack")) { game.Progress.Set("hint:snack"); game.Toast("NO SNACKS. MARLA SELLS TRAIL MIX IN THE VILLAGE"); }
                return false;
            }
            if (stamina.CurrentStamina >= stamina.TotalMaxStamina - .01f) return false;
            game.Progress.Snacks--;
            stamina.CurrentStamina = Math.Min(stamina.TotalMaxStamina, stamina.CurrentStamina + HikeTuning.SnackSegments * stamina.StaminaPerSegment);
            stamina.RechargeDelayTimer = 0f;
            world.AddComponent(game.Player, stamina);
            var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            game.Burst(body.Center - new Vector2(0, 8), new Color(230, 190, 120), 8, 50f, .4f, 120f);
            game.Sounds.Play(HikeSound.Seed, .6f, .3f);
            game.Toast($"SNACK. STAMINA REFILLED ({game.Progress.Snacks} LEFT)");
            return true;
        }

        /// <summary>
        /// Summit trail checkpoint stones: touching one refills stamina, makes it the respawn point and names the next
        /// stage of the climb (first visit of each stone shows the toast).
        /// </summary>
        private static void Checkpoints(World world, HikeGame game, Entity e)
        {
            var body = world.GetComponent<SideScrollerBodyComponent>(e);
            var center = body.Center;
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.Checkpoint) continue;
                if (Math.Abs(spot.Center.X - center.X) > 20f || Math.Abs(spot.Center.Y - center.Y) > 24f) continue;
                var stamina = world.GetComponent<StaminaComponent>(e);
                if (stamina.CurrentStamina < stamina.TotalMaxStamina) { stamina.CurrentStamina = stamina.TotalMaxStamina; world.AddComponent(e, stamina); }
                if (world.TryGetComponent<SideSafeGroundComponent>(e, out var safe))
                {
                    safe.Pixel = new Point((int)spot.Foot.X - body.Box.Width / 2, (int)spot.Foot.Y - body.Box.Height);
                    safe.Valid = true;
                    world.AddComponent(e, safe);
                }
                if (game.Checkpoint == spot.Id) continue;
                game.Checkpoint = spot.Id;
                game.Progress.Collected.Add(spot.Id);
                game.Toast(HikeContent.CheckpointText(game.Terrain, spot));
                game.Sounds.Play(HikeSound.Seed, .5f, .2f);
                game.Burst(spot.Center, new Color(255, 210, 120), 10, 50f, .5f, -40f);
            }
        }

        /// <summary>Moonpetals only open at night: walk into one to pick it (saved by marker id).</summary>
        private static void Moonpetals(HikeGame game, SideScrollerBodyComponent body)
        {
            if (!game.IsNight) return;
            var center = body.Center;
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.Moonpetal) continue;
                if (Math.Abs(spot.Center.X - center.X) > 20f || Math.Abs(spot.Center.Y - center.Y) > 24f) continue;
                if (!game.Progress.Collected.Add(spot.Id)) continue;
                game.Toast($"PICKED A MOONPETAL ({HikeContent.Found(game.Progress, 'Z')} OF {HikeContent.MoonpetalsNeeded})");
                game.Sounds.Play(HikeSound.Seed, .7f, .5f);
                game.Burst(spot.Center, new Color(170, 200, 255), 14, 50f, .7f, -30f);
                game.Save();
            }
        }
    }

    /// <summary>Round 4: who is out right now (night-only NPCs by day are hidden).</summary>
    public sealed class HikeNightSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            bool night = game.IsNight;
            foreach (var e in world.Query<HikeNpcComponent>().ToList())
            {
                var npc = world.GetComponent<HikeNpcComponent>(e);
                bool hidden = HikeContent.Npc(npc.Id)?.NightOnly == true && !night;
                if (hidden == npc.Hidden) continue;
                npc.Hidden = hidden;
                world.AddComponent(e, npc);
            }
        }
    }
}
