using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Minigames.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;

using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// The hero's input: keys/pad -> the shared side-scroller intents (base + move add-ons). Runs before
    /// <see cref="SideMovesSystem"/>. No input during the race countdown or the respawn fade.
    /// </summary>
    public sealed class HikeInputSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null || !game.HasPlayer) return;
            var e = game.Player;
            var intent = new SideScrollerIntentComponent();
            var moves = new SideMoveIntentComponent();
            var hero = world.GetComponent<HikePlayerComponent>(e);
            if (game.IsPlaying && dt > 0f && !hero.Respawning)
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                var state = world.GetComponent<SideMoveStateComponent>(e);
                float moveX = (game.Down(HikeControls.Right) ? 1f : 0f) - (game.Down(HikeControls.Left) ? 1f : 0f);
                float moveY = (game.Down(HikeControls.Down) ? 1f : 0f) - (game.Down(HikeControls.Up) ? 1f : 0f);
                if (game.Now.Pad.IsConnected)
                {
                    var stick = game.Now.Pad.ThumbSticks.Left;
                    if (Math.Abs(stick.X) > HikeControls.StickDeadzone) moveX = Math.Clamp(stick.X * 1.3f, -1f, 1f);
                    if (Math.Abs(stick.Y) > .5f) moveY = -Math.Sign(stick.Y);
                }
                if (game.Lookout.Active)
                {
                    // Sitting at a lookout: any move, jump or dash stands you up (that press does nothing else).
                    game.Lookout.Time += dt;
                    if (moveX != 0f || moveY != 0f || game.Pressed(HikeControls.Jump) || game.Pressed(HikeControls.Dash) || game.Pressed(HikeControls.Bonk))
                        game.Lookout.Active = false;
                    hero.XBefore = body.Pixel.X;
                    world.AddComponent(e, hero);
                    world.AddComponent(e, intent);
                    world.AddComponent(e, moves);
                    return;
                }
                bool countdown = game.Race.State == RaceClock.Phase.Countdown;
                intent.MoveX = countdown ? 0f : moveX;
                intent.JumpHeld = game.Down(HikeControls.Jump);
                intent.JumpPressed = !countdown && game.Pressed(HikeControls.Jump);
                intent.DownHeld = moveY > .5f;
                moves.MoveY = moveY;
                moves.DashPressed = !countdown && game.Pressed(HikeControls.Dash);
                // Slam: in the air, hold down + jump (instead of a jump press).
                if (intent.JumpPressed && moveY > .5f && !body.Grounded && state.Move is SideMove.None or SideMove.Glide && world.HasComponent<SideSlamComponent>(e))
                {
                    moves.SlamPressed = true;
                    intent.JumpPressed = false;
                }
                hero.XBefore = body.Pixel.X;
            }
            world.AddComponent(e, hero);
            world.AddComponent(e, intent);
            world.AddComponent(e, moves);
        }
    }

    /// <summary>
    /// The hero's rules after the shared move step: feedback for the move events, cracked floors/walls, cold water and
    /// brambles (back to safe ground), the bonk, pickups, campfires, talking, the race finish, the summit, region
    /// banners and map discovery.
    /// </summary>
    public sealed partial class HikePlayerSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null || !game.HasPlayer) return;
            var e = game.Player;
            var body = world.GetComponent<SideScrollerBodyComponent>(e);
            var state = world.GetComponent<SideMoveStateComponent>(e);
            var stamina = world.GetComponent<StaminaComponent>(e);
            var safe = world.GetComponent<SideSafeGroundComponent>(e);
            var hero = world.GetComponent<HikePlayerComponent>(e);

            game.Race.Update(game.IsPlaying ? dt : 0f);
            if (!game.IsPlaying || dt <= 0f) return;

            // ---------------------------------------------------------------- respawn fade
            if (hero.Respawning)
            {
                hero.RespawnTimer += dt;
                if (hero.RespawnTimer >= .25f && hero.RespawnTimer - dt < .25f)
                {
                    body.Pixel = safe.Valid ? safe.Pixel : body.Pixel;
                    body.Velocity = Vector2.Zero;
                    body.Remainder = Vector2.Zero;
                    state.Move = SideMove.None;
                    stamina.CurrentStamina = stamina.TotalMaxStamina;
                    game.CameraSnap = true;
                }
                if (hero.RespawnTimer < .25f) { body.Velocity = Vector2.Zero; body.Pixel = hero.FreezeAt; }
                if (hero.RespawnTimer >= .5f) { hero.Respawning = false; hero.Invulnerable = .8f; }
                Write(world, e, body, state, stamina, hero);
                return;
            }

            game.WalkedDistance += Math.Abs(body.Pixel.X - hero.XBefore);
            var feet = body.Feet();

            if (body.Has(SideScrollerEvents.Jumped)) { game.Jumps++; game.Sounds.Play(HikeSound.Jump); game.Dust(feet, 4); hero.Squash = -.18f; }
            if (body.Has(SideScrollerEvents.Landed))
            {
                float hard = Math.Clamp(body.LandingSpeed / 340f, 0f, 1f);
                if (body.LandingSpeed > 120f) { game.Dust(feet, 4 + (int)(hard * 8f), 50f + hard * 40f); game.Sounds.Play(HikeSound.Land, .4f + hard * .6f); }
                hero.Squash = .1f + hard * .22f;
            }
            if (state.Happened(SideMoveEvents.ClimbStart)) game.Sounds.Play(HikeSound.Climb);
            if (state.Happened(SideMoveEvents.ClimbJump)) { game.Sounds.Play(HikeSound.Jump, .8f); hero.Squash = -.15f; }
            if (state.Happened(SideMoveEvents.Vaulted)) game.Sounds.Play(HikeSound.Vault);
            if (state.Happened(SideMoveEvents.GlideStart)) game.Sounds.Play(HikeSound.Glide, .7f);
            if (state.Happened(SideMoveEvents.StaminaEmpty)) game.Sounds.Play(HikeSound.Lose, .4f);
            if (state.Happened(SideMoveEvents.DashStart)) { game.Sounds.Play(HikeSound.Dash); game.Burst(body.Center, new Color(200, 240, 255), 8, 60f, .3f, 0f); }
            if (state.Happened(SideMoveEvents.SlamStart)) game.Sounds.Play(HikeSound.Glide, .5f, -.5f);
            if (state.Happened(SideMoveEvents.SwimEnter) || state.Happened(SideMoveEvents.SwimExit))
            { game.Sounds.Play(HikeSound.Splash, .6f); game.Burst(new Vector2(body.Center.X, body.Pixel.Y + 4), new Color(170, 220, 255), 10, 90f, .45f, 400f); }
            if (state.Move == SideMove.Climb && Math.Abs(body.Velocity.Y) > 1f)
            {
                hero.StepDust += dt;
                if (hero.StepDust > .22f) { hero.StepDust = 0f; game.Sounds.Play(HikeSound.Climb, .5f); }
            }
            if (body.Grounded && Math.Abs(body.Velocity.X) > 60f)
            {
                hero.StepDust += dt;
                if (hero.StepDust > .26f) { hero.StepDust = 0f; game.Dust(feet, 1, 20f); game.Sounds.Play(HikeSound.Step, .5f); }
            }
            if (state.Happened(SideMoveEvents.Updraft) && WorldRandom.Get(world).NextDouble() < .3) game.Burst(body.Center + new Vector2(0, 10), new Color(220, 240, 255, 160), 1, 20f, .5f, -200f);

            if (state.Happened(SideMoveEvents.DashHitWall)) BreakAt(world, game, state.DashWallPoint, HikeTile.CrackWall);
            if (state.Happened(SideMoveEvents.SlamLand))
            {
                game.Shake = Math.Max(game.Shake, 4f);
                game.Sounds.Play(HikeSound.Pound);
                game.Dust(feet, 12, 90f);
                var p = state.SlamPoint;
                bool broke = BreakAt(world, game, new Point(p.X, p.Y + 2), HikeTile.CrackFloor)
                    | BreakAt(world, game, new Point(p.X - 5, p.Y + 2), HikeTile.CrackFloor)
                    | BreakAt(world, game, new Point(p.X + 5, p.Y + 2), HikeTile.CrackFloor);
                if (broke) body.Grounded = false;
                HikeCritterSystem.PoundShock(world, game, body.Feet());
            }

            // ---------------------------------------------------------------- hazards: back to safe ground
            if (state.Happened(SideMoveEvents.ColdWater))
            {
                if (!game.Progress.Has("hint:water")) { game.Progress.Set("hint:water"); game.Toast("THE WATER IS TOO COLD. YOU NEED GOGGLES TO SWIM."); }
                game.Sounds.Play(HikeSound.Splash);
                game.Burst(body.Center, new Color(170, 220, 255), 14, 120f, .5f, 400f);
                StartRespawn(game, ref hero, body);
            }
            else if (world.TryGetComponent<SideMoveStaminaComponent>(e, out var breath) && breath.OutOfBreath)
            {
                // Round 4: out of breath under water = you wash up on the last safe shore (no fail screen).
                game.Toast("OUT OF BREATH. YOU WASH UP ON THE SHORE");
                game.Sounds.Play(HikeSound.Splash);
                game.Burst(body.Center, new Color(170, 220, 255), 14, 90f, .5f, -60f);
                StartRespawn(game, ref hero, body);
            }
            else if (state.Happened(SideMoveEvents.Hazard) || body.Pixel.Y > game.Terrain.Height + 40)
            {
                game.Sounds.Play(HikeSound.Hurt);
                game.Burst(body.Center, new Color(200, 80, 80), 10, 90f);
                StartRespawn(game, ref hero, body);
            }

            // ---------------------------------------------------------------- bonk
            hero.BonkCooldown = Math.Max(0f, hero.BonkCooldown - dt);
            hero.BonkTimer = Math.Max(0f, hero.BonkTimer - dt);
            hero.Invulnerable = Math.Max(0f, hero.Invulnerable - dt);
            hero.Squash = MathHelper.Lerp(hero.Squash, 0f, Math.Min(1f, dt * 12f));
            if (game.Pressed(HikeControls.Bonk) && hero.BonkCooldown <= 0f && state.Move is SideMove.None or SideMove.Glide or SideMove.Swim)
            {
                hero.BonkTimer = HikeTuning.BonkTime;
                hero.BonkCooldown = HikeTuning.BonkCooldown;
                hero.BonkDirection = body.Facing;
                game.Sounds.Play(HikeSound.Glide, .5f, .4f);
            }

            Write(world, e, body, state, stamina, hero);

            Pickups(world, game, body);
            Touch(game, body);
            Round4(world, game, e);
            Interact(world, game, body);
            RaceAndSummit(world, game, body);
            Explore(game, body);
        }

        private static void Write(World world, Entity e, SideScrollerBodyComponent body, SideMoveStateComponent state, StaminaComponent stamina, HikePlayerComponent hero)
        {
            world.AddComponent(e, body);
            world.AddComponent(e, state);
            world.AddComponent(e, stamina);
            world.AddComponent(e, hero);
        }

        private static void StartRespawn(HikeGame game, ref HikePlayerComponent hero, in SideScrollerBodyComponent body)
        {
            hero.Respawning = true;
            hero.FreezeAt = body.Pixel;
            hero.RespawnTimer = 0f;
            game.Fade = 0f;
            game.Sounds.Play(HikeSound.Respawn, .6f);
        }

        /// <summary>Breaks the cracked group of <paramref name="kind"/> at a pixel (and saves it).</summary>
        public static bool BreakAt(World world, HikeGame game, Point pixel, HikeTile kind)
        {
            int tx = (int)Math.Floor(pixel.X / (float)HikeTerrain.TileSize), ty = (int)Math.Floor(pixel.Y / (float)HikeTerrain.TileSize);
            if (game.Terrain.TileAt(tx, ty) != kind) return false;
            var group = game.Terrain.CrackGroup(tx, ty);
            foreach (var t in group)
            {
                game.Terrain.Break(t.X, t.Y);
                game.Progress.Broken.Add($"{t.X},{t.Y}");
                var c = new Vector2(t.X * HikeTerrain.TileSize + 16, t.Y * HikeTerrain.TileSize + 16);
                game.Burst(c, new Color(150, 130, 110), 14, 140f, .7f, 500f, 3f);
            }
            game.Shake = Math.Max(game.Shake, 6f);
            game.Sounds.Play(HikeSound.Break);
            HitStop.Trigger(world, .07f, .2f);
            game.Save();
            return group.Count > 0;
        }

        private static void Pickups(World world, HikeGame game, SideScrollerBodyComponent body)
        {
            var center = body.Center;
            foreach (var e in world.Query<HikePickupComponent>().ToList())
            {
                var pickup = world.GetComponent<HikePickupComponent>(e);
                float reach = pickup.Kind == HikeMarker.Coin ? HikeTuning.PickupRange : HikeTuning.PickupRange + 6f;
                if (Vector2.Distance(pickup.Center, center) > reach + 8f) continue;
                world.RemoveEntity(e);
                if (!string.IsNullOrEmpty(pickup.Id)) game.Progress.Collected.Add(pickup.Id);
                switch (pickup.Kind)
                {
                    case HikeMarker.Coin:
                        game.Progress.Coins++;
                        game.Sounds.Play(HikeSound.Coin, .7f);
                        game.Burst(pickup.Center, new Color(255, 220, 90), 6, 60f, .35f, 0f);
                        break;
                    case HikeMarker.Seed:
                        game.Progress.Seeds++;
                        HikeWorldBuilder.SyncPlayerToProgress(world, game);
                        game.Toast("GOT A SUNSEED. STAMINA +1");
                        game.Sounds.Play(HikeSound.Seed);
                        game.Burst(pickup.Center, new Color(255, 190, 70), 16, 90f, .6f, 0f);
                        game.Save();
                        break;
                    case HikeMarker.Spool:
                        game.Progress.Set(HikeFlags.SpoolCarried);
                        game.Toast("FOUND JUNIPER'S SPOOL");
                        game.Sounds.Play(HikeSound.Seed);
                        game.Save();
                        break;
                    case HikeMarker.Kite:
                        game.Progress.Set(HikeFlags.KiteCarried);
                        game.Toast("FOUND PEBBLE'S KITE");
                        game.Sounds.Play(HikeSound.Seed);
                        game.Save();
                        break;
                    case HikeMarker.Bell:
                        game.Progress.Set(HikeFlags.BellCarried);
                        game.Toast("FOUND TANSY'S BELL");
                        game.Sounds.Play(HikeSound.Seed);
                        game.Save();
                        break;
                    case HikeMarker.Bee:
                        game.Toast($"A LOST BEE FOLLOWS YOU ({HikeContent.BeesFound(game.Progress)} OF {HikeContent.BeesNeeded})");
                        game.Sounds.Play(HikeSound.Coin);
                        game.Burst(pickup.Center, new Color(250, 210, 70), 10, 50f, .5f, 0f);
                        game.Save();
                        break;
                    case HikeMarker.Cache:
                        game.Progress.Coins += HikeContent.CacheCoins;
                        game.Toast($"FOUND A CACHE. {HikeContent.CacheCoins} COINS");
                        game.Sounds.Play(HikeSound.Seed, .8f);
                        game.Burst(pickup.Center, new Color(255, 220, 90), 16, 80f, .5f, 0f);
                        game.Save();
                        break;
                    case HikeMarker.Fossil:
                        game.Toast($"FOUND A FOSSIL PIECE ({HikeContent.Found(game.Progress, 'f')} OF {HikeContent.FossilsNeeded})");
                        game.Sounds.Play(HikeSound.Seed, .8f);
                        game.Burst(pickup.Center, new Color(236, 222, 190), 12, 60f, .5f, 0f);
                        game.Save();
                        break;
                    case HikeMarker.Lens:
                        game.Toast($"FOUND A LAMP LENS ({HikeContent.Found(game.Progress, 'p')} OF {HikeContent.LensesNeeded})");
                        game.Sounds.Play(HikeSound.Seed, .8f);
                        game.Burst(pickup.Center, new Color(200, 240, 255), 14, 70f, .5f, 0f);
                        game.Save();
                        break;
                    case HikeMarker.Charm:
                        game.Progress.GiveGear(HikeGear.Dash);
                        HikeWorldBuilder.SyncPlayerToProgress(world, game);
                        game.Toast("GOT THE GUST CHARM");
                        game.Toast(game.Keys(HikeContent.GearHelp(HikeGearItem.Charm)));
                        game.Sounds.Play(HikeSound.Gear);
                        game.Burst(pickup.Center, new Color(160, 240, 255), 20, 110f, .7f, 0f);
                        game.Save();
                        break;
                }
            }
        }

        /// <summary>Cairns and deep lanterns stay where they are: touching one tops it / lights it (saved by marker id).</summary>
        private static void Touch(HikeGame game, SideScrollerBodyComponent body)
        {
            var center = body.Center;
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.Cairn && spot.Kind != HikeMarker.Lantern) continue;
                if (Math.Abs(spot.Center.X - center.X) > 22f || Math.Abs(spot.Center.Y - center.Y) > 26f) continue;
                if (!game.Progress.Collected.Add(spot.Id)) continue;
                if (spot.Kind == HikeMarker.Cairn)
                {
                    game.Progress.Coins += HikeContent.CairnCoins;
                    int n = HikeContent.Found(game.Progress, 'j');
                    game.Toast($"TOPPED A CAIRN ({n} OF {HikeContent.CountOnMap(game.Terrain, HikeMarker.Cairn)}). {HikeContent.CairnCoins} COINS");
                    game.Sounds.Play(HikeSound.Win, .6f);
                    game.Burst(spot.Foot - new Vector2(0, 18), new Color(240, 230, 200), 14, 70f, .6f, 0f);
                }
                else
                {
                    game.Toast($"LIT A DEEP LANTERN ({HikeContent.Found(game.Progress, 'l')} OF {HikeContent.LanternsNeeded})");
                    game.Sounds.Play(HikeSound.Campfire, .7f);
                    game.Burst(spot.Center, new Color(170, 255, 210), 16, 60f, .7f, -40f);
                }
                game.Save();
            }
        }

        /// <summary>What [TALK] would do right now (for the prompt and the press).</summary>
        public enum TargetKind { None, Npc, Campfire, Sign, Lookout, Fish }

        public static (TargetKind kind, int npc, HikeMarkerSpot spot, Vector2 at) FindTarget(World world, HikeGame game, Vector2 center)
        {
            float best = float.MaxValue;
            (TargetKind, int, HikeMarkerSpot, Vector2) result = (TargetKind.None, 0, default, Vector2.Zero);
            foreach (var e in world.Query<HikeNpcComponent>())
            {
                var npc = world.GetComponent<HikeNpcComponent>(e);
                if (npc.Racing || npc.Hidden) continue;
                float d = Vector2.Distance(npc.Foot - new Vector2(0, 10), center);
                if (d < HikeTuning.TalkRange && d < best) { best = d; result = (TargetKind.Npc, npc.Id, default, npc.Foot); }
            }
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.Bench && spot.Kind != HikeMarker.Sign && spot.Kind != HikeMarker.Lookout && spot.Kind != HikeMarker.FishingSpot) continue;
                float d = Vector2.Distance(spot.Foot - new Vector2(0, 10), center);
                if (d < HikeTuning.CampfireRange && d < best)
                {
                    best = d;
                    var kind = spot.Kind switch { HikeMarker.Bench => TargetKind.Campfire, HikeMarker.Lookout => TargetKind.Lookout, HikeMarker.FishingSpot => TargetKind.Fish, _ => TargetKind.Sign };
                    result = (kind, 0, spot, spot.Foot);
                }
            }
            return result;
        }

        private static void Interact(World world, HikeGame game, SideScrollerBodyComponent body)
        {
            if (!body.Grounded && !game.Pressed(HikeControls.Talk)) return;
            if (!game.Pressed(HikeControls.Talk)) return;
            var target = FindTarget(world, game, body.Center);
            switch (target.kind)
            {
                case TargetKind.Npc:
                    foreach (var e in world.Query<HikeNpcComponent>().ToList())
                    {
                        var npc = world.GetComponent<HikeNpcComponent>(e);
                        if (npc.Id != target.npc) continue;
                        npc.Facing = body.Center.X < npc.Foot.X ? -1 : 1;
                        world.AddComponent(e, npc);
                    }
                    HikeFlowSystem.OpenTalk(world, game, target.npc);
                    break;
                case TargetKind.Campfire:
                    Rest(world, game, target.spot);
                    HikeFlowSystem.OpenCampfire(game, target.spot);
                    break;
                case TargetKind.Sign:
                    HikeFlowSystem.OpenSign(game, HikeContent.Sign(target.spot));
                    break;
                case TargetKind.Lookout:
                    SitAtLookout(world, game, target.spot);
                    break;
                case TargetKind.Fish:
                    TryFishAt(world, game, target.spot);
                    break;
            }
        }

        /// <summary>
        /// Sit on a lookout bench: the camera eases out and looks over the open side for a while (any move key stands
        /// you up). The first visit counts for Aster.
        /// </summary>
        public static void SitAtLookout(World world, HikeGame game, HikeMarkerSpot spot)
        {
            var t = game.Terrain;
            int open(int dir)
            {
                int n = 0;
                for (int dx = 1; dx <= 14; dx++)
                    for (int dy = -4; dy <= 8; dy++)
                        if (!HikeLegend.IsSolidTile(t.TileAt(spot.Tile.X + dir * dx, spot.Tile.Y + dy))) n++;
                return n;
            }
            int side = open(1) >= open(-1) ? 1 : -1;
            game.Lookout = new HikeLookoutView { Active = true, Spot = spot, Side = side, Time = 0f };
            if (game.HasPlayer)
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                body.Velocity = Vector2.Zero;
                body.Facing = side;
                world.AddComponent(game.Player, body);
            }
            if (game.Progress.Collected.Add(spot.Id))
            {
                int n = HikeContent.Found(game.Progress, 'w');
                game.Toast($"A NEW VIEW ({n} OF {HikeContent.CountOnMap(t, HikeMarker.Lookout)} LOOKOUTS)");
                game.Save();
            }
            game.Sounds.Play(HikeSound.Campfire, .5f, .3f);
        }

        public static void Rest(World world, HikeGame game, HikeMarkerSpot fire)
        {
            bool first = game.Progress.Campfires.Add(fire.Id);
            game.Progress.LastCampfire = fire.Id;
            var stamina = world.GetComponent<StaminaComponent>(game.Player);
            stamina.CurrentStamina = stamina.TotalMaxStamina;
            world.AddComponent(game.Player, stamina);
            // Round 4: resting never skips the night by itself; the campfire menu offers sleeping till morning or night.
            game.Save();
            game.Sounds.Play(HikeSound.Campfire);
            game.Burst(fire.Foot - new Vector2(0, 8), new Color(255, 170, 60), 18, 70f, .8f, -60f);
            game.Toast((first ? "NEW CAMPFIRE. " : "") + "SAVED AT " + HikeContent.CampfireName(fire));
            if (first && game.Progress.Campfires.Count == 2) game.Toast("OPEN THE MAP AT A CAMPFIRE TO TRAVEL");
        }

        private static void RaceAndSummit(World world, HikeGame game, SideScrollerBodyComponent body)
        {
            var center = body.Center;
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind == HikeMarker.RaceFinish && game.Race.State == RaceClock.Phase.Running && Vector2.Distance(spot.Foot - new Vector2(0, 12), center) < 26f)
                {
                    game.Race.Finish();
                    float time = game.Race.Elapsed;
                    bool first = !game.Progress.Has(HikeFlags.RaceWon);
                    if (game.Progress.BestRace <= 0f || time < game.Progress.BestRace) game.Progress.BestRace = time;
                    game.Sounds.Play(HikeSound.Win);
                    game.Toast($"YOU WON. {time:0.0} S");
                    if (first)
                    {
                        game.Progress.Set(HikeFlags.RaceWon);
                        game.Progress.Seeds++;
                        HikeWorldBuilder.SyncPlayerToProgress(world, game);
                        game.Toast("KIP GAVE YOU A SUNSEED");
                    }
                    game.Save();
                }
                if (spot.Kind == HikeMarker.Summit && game.Mode == HikeMode.Play && !game.Progress.Has(HikeFlags.Summit)
                    && Vector2.Distance(spot.Foot - new Vector2(0, 12), center) < 30f)
                {
                    game.Progress.Set(HikeFlags.Summit);
                    game.Save();
                    game.EndingTime = 0f;
                    game.SetMode(HikeMode.Ending);
                    game.Sounds.Play(HikeSound.Win);
                }
            }
            if (game.Race.State == RaceClock.Phase.Lost && game.Race.ResultTime == 0f)
            {
                game.Toast("OUT OF TIME. TALK TO KIP TO RACE AGAIN");
                game.Sounds.Play(HikeSound.Lose);
                game.Race.Cancel();
            }
        }

        private static void Explore(HikeGame game, SideScrollerBodyComponent body)
        {
            var c = body.Center;
            var region = HikeContent.RegionAt((int)(c.X / HikeTerrain.TileSize), (int)(c.Y / HikeTerrain.TileSize));
            if (region.Name != game.RegionName)
            {
                game.RegionName = region.Name;
                game.RegionBanner = 3f;
            }
            float w = 1280f / game.Zoom, h = 720f / game.Zoom;
            game.Discovery.Reveal(game.Camera.X - w * .4f, game.Camera.Y - h * .4f, w * .8f, h * .8f);
        }
    }
}
