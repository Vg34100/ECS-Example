using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>
    /// Footage bot. "tour" (default) plays the trailer beats in order: title, beach + Odo, bonk, climb, shop, glide up the
    /// updraft, pound, dash, swim, fishing, map, the old watch (Tansy), the hive vents, the lake dive, a lost bee, the
    /// summit chimney, summit + ending; round 3 adds deep, fossil, vents, strait, lookout, daycycle, lighthouse before the
    /// chimney ("r3" plays only those). "beat-&lt;name&gt;" plays one beat; "shell" tours the
    /// menus. Each beat sets itself up (warp + gear) so a run never depends on the bot's platforming.
    /// Logs "[hike-beat] name" to stdout.
    /// </summary>
    public sealed partial class HikePlaytestBot : IPlaytestBot
    {
        private sealed class Beat
        {
            public string Name;
            public float Seconds;
            public Action<World, HikeGame> Setup;
            public Action<Ctx> Drive;
            /// <summary>False for beats that run on the title screen (no player needed).</summary>
            public bool NeedsPlay = true;
        }

        private sealed class Ctx
        {
            public World World;
            public HikeGame Game;
            public BotInput Input;
            public float T, Dt;
            public void Hold(string action, bool down = true) => Input.Hold(Game.Controls.Bindings, action, down);
            /// <summary>Pulses an action: down for <paramref name="on"/> s every <paramref name="period"/> s.</summary>
            public void Pulse(string action, float period, float on = .08f, float offset = 0f)
            {
                if (T < offset) return;
                if ((T - offset) % period < on) Hold(action);
            }
            public SideScrollerBodyComponent Body => Game.PlayerBody;
            public SideMoveStateComponent Motor => World.GetComponent<SideMoveStateComponent>(Game.Player);
        }

        private readonly List<Beat> _beats;
        private readonly HikeScenario _scenario;
        private int _index = -1;
        private float _beatStart;
        private World _world;
        private bool _waitingForPlay;

        public HikePlaytestBot(string name, HikeScenario scenario)
        {
            _scenario = scenario ?? new HikeScenario();
            var all = AllBeats();
            name = (name ?? "tour").ToLowerInvariant();
            if (name.StartsWith("beat-"))
            {
                string wanted = name.Substring(5);
                _beats = all.Where(b => b.Name == wanted).ToList();
                if (_beats.Count == 0) _beats = all;
            }
            else if (name == "r3")
            {
                // Round 3 beats only (the deep, the isle, the day clock).
                int from = all.FindIndex(b => b.Name == "deep"), to = all.FindIndex(b => b.Name == "lighthouse");
                _beats = all.GetRange(from, to - from + 1);
            }
            else if (name == "stills") _beats = StillBeats();
            else if (name == "times") _beats = TimeBeats();
            else if (name == "shell") _beats = ShellBeats();
            else if (name == "creatures") _beats = CreatureBeats();
            else if (name == "free") _beats = new List<Beat> { new Beat { Name = "free", Seconds = 9999f, Drive = c => { } } };
            else _beats = all;
            // A single beat (or a scenario) starts in play: skip the title.
            _waitingForPlay = _beats.Count > 0 && _beats[0].Name != "title";
        }

        public void Step(World world, float time, float dt, BotInput input)
        {
            input.ReleaseAll();
            var game = HikeGame.Of(world);
            if (game == null) return;
            bool newWorld = world != _world;
            _world = world;

            if (_index < 0 || (_index < _beats.Count && time - _beatStart >= _beats[_index].Seconds && !_waitingForPlay))
            {
                if (_index + 1 >= _beats.Count) { _index = _beats.Count; return; }
                _index++;
                _beatStart = time;
                _waitingForPlay = _beats[_index].NeedsPlay && _beats[_index].Name != "title" && !game.HasPlayer;
                if (!_waitingForPlay) Enter(world, game, time);
            }
            if (_index >= _beats.Count) return;

            if (_waitingForPlay)
            {
                // The world is rebuilding into play (title -> NEW GAME): set the beat up once the player exists.
                if (game.HasPlayer && game.Mode == HikeMode.Play) { _waitingForPlay = false; _beatStart = time; Enter(world, game, time); }
                else if (game.Mode == HikeMode.Title) TitleToNewGame(game, input, time);
                return;
            }
            _ = newWorld;
            var beat = _beats[_index];
            beat.Drive?.Invoke(new Ctx { World = world, Game = game, Input = input, T = time - _beatStart, Dt = dt });
        }

        private void Enter(World world, HikeGame game, float time)
        {
            var beat = _beats[_index];
            Console.WriteLine($"[hike-beat] {beat.Name} t={time:0.00}");
            if (beat.Name != "title" && game.HasPlayer)
            {
                if (game.Mode != HikeMode.Play) game.SetMode(HikeMode.Play);
                if (beat.Name != "beach") HikeCheats.SkipTutorial(world, game);
            }
            beat.Setup?.Invoke(world, game);
        }

        private static void TitleToNewGame(HikeGame game, BotInput input, float time)
        {
            if (game.ModeTime < 1f) return;
            var items = HikeFlowSystem.TitleItems(game);
            int target = items.IndexOf("NEW GAME");
            if ((int)(time * 10f) % 3 != 0) return;
            if (game.MenuIndex < target) input.Hold(Keys.S, true);
            else if (game.MenuIndex > target) input.Hold(Keys.W, true);
            else input.Hold(Keys.Enter, true);
        }

        // ------------------------------------------------------------------ beats

        private List<Beat> AllBeats() => new List<Beat>
        {
            new Beat
            {
                Name = "title", Seconds = 6.5f,
                Drive = c => { if (c.T > 5.6f) TitleToNewGame(c.Game, c.Input, c.T); },
            },
            new Beat
            {
                Name = "beach", Seconds = 12f,
                Drive = c =>
                {
                    // Walk to Odo with two hops, talk, read the lines.
                    var odo = HikeCheats.Spot(c.Game, "odo") ?? Vector2.Zero;
                    bool there = c.Body.Feet().X >= odo.X - 4f;
                    if (c.Game.Mode == HikeMode.Play && !there && c.T > .8f) c.Hold(HikeControls.Right);
                    if (c.T > 1.4f && c.T < 1.6f || c.T > 2.4f && c.T < 2.7f) c.Hold(HikeControls.Jump);
                    if (there || c.Game.Mode == HikeMode.Dialogue) c.Pulse(HikeControls.Talk, .9f, .08f);
                },
            },
            new Beat
            {
                Name = "bonk", Seconds = 5f,
                Setup = (w, g) =>
                {
                    // The village beetle by Nettle: make sure it is up, then stand a few steps from it.
                    var nettle = HikeCheats.Spot(g, "nettle") ?? Vector2.Zero;
                    Entity pick = null; float best = float.MaxValue;
                    foreach (var e in w.Query<HikeCritterComponent, SideScrollerBodyComponent>())
                    {
                        var k = w.GetComponent<HikeCritterComponent>(e);
                        if (k.Kind != HikeCritterKind.Beetle) continue;
                        float d = Vector2.Distance(new Vector2(k.Home.X, k.Home.Y), nettle);
                        if (d < best) { best = d; pick = e; }
                    }
                    if (pick == null) { HikeCheats.Warp(w, g, "nettle"); return; }
                    var critter = w.GetComponent<HikeCritterComponent>(pick);
                    var body = w.GetComponent<SideScrollerBodyComponent>(pick);
                    critter.Dead = false;
                    body.Pixel = critter.Home;
                    body.Velocity = Vector2.Zero;
                    w.AddComponent(pick, critter);
                    w.AddComponent(pick, body);
                    HikeCheats.Warp(w, g, HikeCheats.Ground(g.Terrain, new Vector2(critter.Home.X - 80, critter.Home.Y)));
                },
                Drive = c =>
                {
                    var beetle = NearestCritter(c, HikeCritterKind.Beetle);
                    if (beetle.HasValue)
                    {
                        float dx = beetle.Value.X - c.Body.Center.X;
                        if (Math.Abs(dx) > 18f) c.Hold(dx > 0 ? HikeControls.Right : HikeControls.Left);
                        else c.Pulse(HikeControls.Bonk, .35f, .08f);
                    }
                },
            },
            new Beat
            {
                Name = "climb", Seconds = 10f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Climb); HikeCheats.Warp(w, g, "face"); },
                Drive = c =>
                {
                    if (c.T < .4f) return;
                    // Like a player: catch your breath on each ledge, then hop onto the next wall and climb.
                    var stamina = c.World.GetComponent<ECS_Base.Mechanics.Stats.Components.StaminaComponent>(c.Game.Player);
                    bool onGround = c.Body.Grounded && c.Motor.Move == SideMove.None;
                    if (onGround && stamina.CurrentStamina < stamina.TotalMaxStamina - .05f) return;
                    c.Hold(HikeControls.Right);
                    c.Hold(HikeControls.Up);
                    if (onGround) c.Pulse(HikeControls.Jump, .5f, .12f);
                    else if (c.Motor.Move == SideMove.None && c.Body.Velocity.Y < 0f) c.Hold(HikeControls.Jump);
                },
            },
            new Beat
            {
                Name = "shop", Seconds = 6f,
                Setup = (w, g) => { g.Progress.Coins = Math.Max(g.Progress.Coins, 60); HikeCheats.Warp(w, g, "marla"); },
                Drive = c =>
                {
                    if (c.T > .6f && c.T < .7f) c.Hold(HikeControls.Talk);
                    if (c.Game.Mode == HikeMode.Dialogue) c.Pulse(HikeControls.Talk, .7f, .08f, 1f);
                    if (c.Game.Mode == HikeMode.Shop)
                    {
                        if (c.T % 1.2f < .08f) c.Input.Hold(Keys.S, true);
                        if (c.T > 4.4f && c.T < 4.5f) c.Input.Hold(Keys.Enter, true);
                        if (c.T > 5.5f) c.Input.Hold(Keys.Escape, true);
                    }
                },
            },
            new Beat
            {
                Name = "glide", Seconds = 10f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Glide); HikeCheats.Warp(w, g, "updraft"); },
                Drive = c =>
                {
                    if (c.T < .5f) return;
                    var b = c.Body;
                    // Jump into the updraft and glide (hold jump); drift right onto the terrace once above it.
                    float terrace = Tile("race-finish").Y * 32 + 32;
                    if (b.Feet().Y < terrace - 30) c.Hold(HikeControls.Right);
                    if (c.T > .9f) c.Hold(HikeControls.Jump);
                    if (b.Grounded && c.T > 2f && b.Feet().Y < terrace + 4) c.Input.ReleaseAll();
                },
            },
            new Beat
            {
                Name = "pound", Seconds = 4.5f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Pound); HikeCheats.Warp(w, g, "crack"); },
                Drive = c =>
                {
                    if (c.T > .6f && c.T < .8f) c.Hold(HikeControls.Jump);
                    if (c.T > 1.05f && c.T < 1.25f) { c.Hold(HikeControls.Down); }
                    if (c.T > 1.1f && c.T < 1.2f) c.Hold(HikeControls.Jump);
                },
            },
            new Beat
            {
                Name = "dash", Seconds = 4.5f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Dash); HikeCheats.Warp(w, g, "hollow"); },
                Drive = c =>
                {
                    if (c.T > .4f && c.T < 3.2f) c.Hold(HikeControls.Right);
                    c.Pulse(HikeControls.Dash, .8f, .08f, 1f);
                },
            },
            new Beat
            {
                Name = "swim", Seconds = 6f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Swim); HikeCheats.Warp(w, g, "sea", 1); },
                Drive = c =>
                {
                    // Into the sea cave under the shore.
                    c.Hold(HikeControls.Right);
                    if (c.T > 1.5f && c.T < 3f) c.Hold(HikeControls.Down);
                    if (c.T > 3.6f) c.Hold(HikeControls.Up);
                },
            },
            new Beat
            {
                Name = "fish", Seconds = 9f,
                Setup = (w, g) => { HikeCheats.Warp(w, g, "ferris", 1); HikeFlowSystem.StartFishing(g); },
                Drive = c =>
                {
                    // Press when the needle crosses the middle of the zone; reel in again after each result.
                    var n = c.Game.Needle;
                    if (c.Game.Mode != HikeMode.Fishing) return;
                    if (c.Game.FishPhase == 1 && Math.Abs(n.Position - n.ZoneCenter) < n.ZoneWidth * .2f) c.Hold(HikeControls.Jump);
                    if (c.Game.FishPhase == 2 && c.Game.ModeTime % 2f < .1f) c.Hold(HikeControls.Jump);
                    if (c.T > 8.6f) c.Input.Hold(Keys.Escape, true);
                },
            },
            new Beat
            {
                Name = "map", Seconds = 5f,
                Setup = (w, g) => { g.Discovery.RevealAll(); HikeCheats.Warp(w, g, "forest"); HikeCheats.Warp(w, g, HikeCheats.Spot(g, "forest").Value + new Vector2(60, 0)); g.Progress.Campfires.UnionWith(g.Terrain.Markers.Where(m => m.Kind == HikeMarker.Bench).Select(m => m.Id)); },
                Drive = c =>
                {
                    if (c.T > .5f && c.T < .6f) c.Hold(HikeControls.Map);
                    if (c.T > 4.6f && c.T < 4.7f) c.Hold(HikeControls.Map);
                },
            },
            new Beat
            {
                Name = "watch", Seconds = 8f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Climb | HikeGear.Glide); g.Progress.Set(HikeFlags.LetterCarried); HikeCheats.Warp(w, g, "tansy"); },
                Drive = c =>
                {
                    // Up on the old watch: hand Tansy Wren's letter, read her lines.
                    if (c.T > .8f) c.Pulse(HikeControls.Talk, 1.1f, .08f);
                },
            },
            new Beat
            {
                Name = "hive", Seconds = 9f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Climb | HikeGear.Glide); HikeCheats.Warp(w, g, "vent"); },
                Drive = c =>
                {
                    // Ride the hive hollow's middle vent, then glide left onto the high shelf.
                    if (c.T < .5f) return;
                    var b = c.Body;
                    float shelf = Tile("vent").Y * 32 - 9 * 32;
                    c.Hold(HikeControls.Jump);
                    if (b.Feet().Y < shelf + 40 || c.T > 5f) c.Hold(HikeControls.Left);
                },
            },
            new Beat
            {
                Name = "lake", Seconds = 8f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.Swim | HikeGear.Glide | HikeGear.Climb); HikeCheats.Warp(w, g, "lake"); },
                Drive = c =>
                {
                    // Dive from the lake into the shaft that drains to the deep spring.
                    var shaft = Tile("lake");
                    float target = (146.5f) * 32f;
                    var b = c.Body;
                    if (b.Center.X < target - 6f) c.Hold(HikeControls.Right);
                    else if (b.Center.X > target + 6f) c.Hold(HikeControls.Left);
                    if (c.T > .8f) c.Hold(HikeControls.Down);
                    _ = shaft;
                },
            },
            new Beat
            {
                Name = "bees", Seconds = 6f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); g.Progress.Set(HikeFlags.BeesAsked); HikeCheats.Warp(w, g, "bees"); },
                Drive = c =>
                {
                    // Walk over to the lost bee in the meadow (it follows you home).
                    Vector2? bee = null;
                    foreach (var e in c.World.Query<HikePickupComponent>())
                    {
                        var p = c.World.GetComponent<HikePickupComponent>(e);
                        if (p.Kind == HikeMarker.Bee && (bee == null || Vector2.Distance(p.Center, c.Body.Center) < Vector2.Distance(bee.Value, c.Body.Center))) bee = p.Center;
                    }
                    if (bee.HasValue && c.T > .6f)
                    {
                        float dx = bee.Value.X - c.Body.Center.X;
                        if (Math.Abs(dx) > 6f) c.Hold(dx > 0 ? HikeControls.Right : HikeControls.Left);
                        if (bee.Value.Y < c.Body.Center.Y - 24f) c.Pulse(HikeControls.Jump, .6f, .15f);
                    }
                },
            },
            // ---- round 3: the deep, the lantern isle, the day clock
            new Beat
            {
                Name = "deep", Seconds = 9f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); g.Progress.Set(HikeFlags.Met(16)); HikeCheats.Warp(w, g, "grotto", -1); },
                Drive = c =>
                {
                    // Down in the glowworm grotto: walk left to the dark lantern (it lights), then back to Glim.
                    if (c.T < .5f) return;
                    if (c.T < 3.2f) c.Hold(HikeControls.Left);
                    else if (c.T < 6.4f) c.Hold(HikeControls.Right);
                    else c.Pulse(HikeControls.Talk, 1.1f, .08f);
                },
            },
            new Beat
            {
                Name = "fossil", Seconds = 7f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); HikeCheats.Warp(w, g, "fossil", 1); },
                Drive = c =>
                {
                    // The fossil hall: walk past the great fossil to Rook, talk.
                    if (c.T < .4f) return;
                    var rook = HikeCheats.Spot(c.Game, "rook") ?? Vector2.Zero;
                    if (c.Body.Feet().X < rook.X - 30f) c.Hold(HikeControls.Right);
                    else c.Pulse(HikeControls.Talk, 1.2f, .08f);
                },
            },
            new Beat
            {
                Name = "vents", Seconds = 8f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); HikeCheats.Warp(w, g, "vents", 1); },
                Drive = c =>
                {
                    // Warm vents: glide up the big steam column, drift right.
                    if (c.T < .5f) return;
                    var vent = 256.5f * 32f;
                    var b = c.Body;
                    if (c.T < 3f) { if (b.Center.X < vent - 6f) c.Hold(HikeControls.Right); else if (b.Center.X > vent + 6f) c.Hold(HikeControls.Left); }
                    else c.Hold(HikeControls.Right);
                    if (c.T > 1.2f) c.Hold(HikeControls.Jump);
                },
            },
            new Beat
            {
                Name = "strait", Seconds = 8f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); g.SetTimeOfDay(.66f, false); HikeCheats.Warp(w, g, "sandbar", 1); },
                Drive = c =>
                {
                    // Across the strait to the lantern isle: swim east past the wreck.
                    if (c.T < .5f) return;
                    c.Hold(HikeControls.Right);
                    if (c.Body.Grounded) c.Pulse(HikeControls.Jump, .9f, .15f);
                },
            },
            new Beat
            {
                Name = "lookout", Seconds = 8f,
                Setup = (w, g) => { g.SetTimeOfDay(.73f, false); HikeCheats.Warp(w, g, "look-heath", -1); },
                Drive = c =>
                {
                    // Sit on the heath lookout at dusk: the camera pulls out over the isle.
                    if (c.T > .8f && c.T < .9f) c.Hold(HikeControls.Talk);
                },
            },
            new Beat
            {
                Name = "daycycle", Seconds = 14f,
                Setup = (w, g) => { g.SetTimeOfDay(.2f, false); g.DayLengthScale = HikeTuning.DayLengthSeconds / 18f; HikeCheats.Warp(w, g, "cove", 1); },
                Drive = c =>
                {
                    // A day in 18 s at driftwood cove: dawn, noon, dusk, night.
                    if (c.T > 13.8f) c.Game.DayLengthScale = 1f;
                    if (c.T > 1f && c.T < 2.5f) c.Hold(HikeControls.Right);
                },
            },
            new Beat
            {
                Name = "lighthouse", Seconds = 8f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); g.Progress.Set(HikeFlags.LensesDone); g.SetTimeOfDay(.9f, false); HikeCheats.Warp(w, g, "lumen", -1); },
                Drive = c =>
                {
                    // The lit lighthouse at night: talk to Lumen, then walk out under the beam.
                    if (c.T > .6f && c.T < 3.4f) c.Pulse(HikeControls.Talk, 1f, .08f);
                    if (c.T > 4.4f && c.Game.Mode == HikeMode.Play) c.Hold(HikeControls.Left);
                },
            },
            new Beat
            {
                Name = "chimney", Seconds = 9f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); HikeCheats.SetSeeds(w, g, HikeTuning.SummitSegments - HikeTuning.StartSegments); g.SetTimeOfDay(.45f, false); HikeCheats.Warp(w, g, "chimney"); },
                Drive = c =>
                {
                    // The best way up: jump straight up beside the wall and grab it at the top of the jump.
                    if (c.T < .5f) return;
                    var b = c.Body;
                    bool climbing = c.Motor.Move == SideMove.Climb;
                    bool rising = c.Motor.Move == SideMove.None && b.Velocity.Y < -15f;
                    if (b.Grounded && !climbing && c.T < 1.5f) { c.Hold(HikeControls.Right); if (c.T > .9f) c.Hold(HikeControls.Jump); return; }
                    if (rising) { c.Hold(HikeControls.Jump); return; }
                    c.Hold(HikeControls.Right);
                    c.Hold(HikeControls.Up);
                },
            },
            new Beat
            {
                Name = "summit", Seconds = 22f,
                Setup = (w, g) => { HikeCheats.GiveGear(w, g, HikeGear.All); HikeCheats.SetSeeds(w, g, 4); g.SetTimeOfDay(.5f, false); HikeCheats.Warp(w, g, "summit-approach", -1); },
                Drive = c =>
                {
                    if (c.Game.Mode != HikeMode.Play) return;
                    var b = c.Body;
                    var summit = HikeCheats.Spot(c.Game, "summit") ?? Vector2.Zero;
                    if (c.T < .6f) return;
                    // Climb the last rock step on the left, then walk up to the cairn.
                    c.Hold(b.Feet().X > summit.X + 20 ? HikeControls.Left : HikeControls.Right);
                    c.Hold(HikeControls.Up);
                    bool onGround = b.Grounded && c.Motor.Move == SideMove.None;
                    if (onGround) c.Pulse(HikeControls.Jump, .7f, .15f);
                    else if (c.Motor.Move == SideMove.None && b.Velocity.Y < 0f) c.Hold(HikeControls.Jump);
                },
            },
        };

        /// <summary>Spots for terrain before/after stills (2.5 s each, noon, clock stopped; add detail:off for "before").</summary>
        public static readonly string[] StillSpots = { "village-fire", "forest", "watch", "orchard", "grotto", "fossil", "cliffs", "heath" };

        private List<Beat> StillBeats() => StillSpots.Select(spot => new Beat
        {
            Name = "still-" + spot, Seconds = 2.5f,
            Setup = (w, g) => { g.SetTimeOfDay(.5f, false); g.FreezeTimeOfDay(true); HikeCheats.Warp(w, g, spot); },
        }).ToList();

        /// <summary>The same spot at dawn, day, dusk and night (3 s each, clock stopped).</summary>
        private List<Beat> TimeBeats() => new[] { .27f, .5f, .745f, .9f }.Select(t => new Beat
        {
            Name = $"time-{t:0.00}", Seconds = 3f,
            Setup = (w, g) => { g.SetTimeOfDay(t, false); g.FreezeTimeOfDay(true); HikeCheats.Warp(w, g, _scenario.Warp ?? "village-fire"); },
        }).ToList();

        private static Point Tile(string spot) => HikeWorldMap.Spots.First(s => s.Name == spot).Tile;

        private List<Beat> ShellBeats() => new List<Beat>
        {
            new Beat { Name = "title", Seconds = 3f },
            new Beat
            {
                Name = "settings", Seconds = 5f, NeedsPlay = false,
                Setup = (w, g) => { g.SettingsReturn = HikeMode.Title; g.SetMode(HikeMode.Settings); },
                Drive = c =>
                {
                    if (c.T % 1f < .08f && c.T < 3f) c.Input.Hold(Keys.S, true);
                    if (c.T > 2.2f && c.T < 2.3f) c.Input.Hold(Keys.A, true);
                    if (c.T > 4.7f) c.Input.Hold(Keys.Escape, true);
                },
            },
            new Beat { Name = "title2", Seconds = 4f, NeedsPlay = false, Drive = c => TitleToNewGame(c.Game, c.Input, c.T) },
            new Beat
            {
                Name = "pause", Seconds = 4f,
                Drive = c => { if (c.T > 1f && c.T < 1.1f) c.Hold(HikeControls.Pause); if (c.T > 2f && c.T % .6f < .08f) c.Input.Hold(Keys.S, true); },
            },
            new Beat
            {
                Name = "controls", Seconds = 5f,
                Setup = (w, g) => { g.SettingsReturn = HikeMode.Pause; g.SetMode(HikeMode.Controls); },
                Drive = c => { if (c.T % .7f < .08f && c.T < 4f) c.Input.Hold(Keys.S, true); },
            },
        };

        private static Vector2? NearestCritter(Ctx c, HikeCritterKind kind)
        {
            Vector2? best = null;
            float bestD = 400f;
            foreach (var e in c.World.Query<HikeCritterComponent, SideScrollerBodyComponent>())
            {
                var critter = c.World.GetComponent<HikeCritterComponent>(e);
                if (critter.Dead || critter.Kind != kind) continue;
                var p = c.World.GetComponent<SideScrollerBodyComponent>(e).Center;
                float d = Vector2.Distance(p, c.Body.Center);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }
    }
}
