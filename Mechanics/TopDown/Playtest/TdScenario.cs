using System;
using System.Collections.Generic;
using System.Globalization;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Playtest
{
    /// <summary>
    /// Footage setup from <c>--scenario</c> (keys split by '/', values use '+' and '@' because cmd splits on ; , =):
    ///   title              stay on the title screen (the bot picks NEW GAME)
    ///   area:ow|d1|d2|...  start area          room:X@Y     room in it       at:X@Y   local tile in the room
    ///   items:seeds+boots+hook(+heft+swap+bind: dungeon tools, the first is equipped)   hearts:N   hp:N (half hearts)   glints:N   seeds:N   keys:N   greatkey   stones:N
    ///   tutorial           keep the first-minutes tutorial (off otherwise)
    ///   flag:name          set a save flag (repeatable, e.g. flag:talked:elder needs no '@')
    ///   tile:X@Y           global tile of the area (open overworld)     time:N   play time so far, in minutes
    ///   ending             open the ending screen
    ///   reveal[:N]         open map: uncover the fog (all, or the tiles left of column N)
    ///   bosshp:N           the room's boss starts at N% health (50 or less = its second phase)
    ///   gimmick:swap|heft|bind   turn a main-gimmick prototype on and start in its test area (unless area: is given)
    ///   gimmick:twovales|shrink|imprint (or power:...)   a world-scale power prototype and its lab (its combo tool too)
    ///   pitch:lamplighter|changeling|walkingtown   round 4: start a direction pitch (a fresh, never-saved adventure)
    ///   stage:NAME         where the pitch starts: lamplighter dungeon|dark|boss|lamp|ribbon, changeling lineup|village|islet,
    ///                      walkingtown scene|town|scout (default: the beginning)          design:a|b|c (fern|soot|burl)
    ///   plan:step+step...  what the bot does (see <see cref="TdPlaytestBot"/>)
    /// </summary>
    public sealed class TdScenario
    {
        public bool Title;
        public string Area;
        public Point? Room;
        public Point? At;
        public Point? Tile;
        public float Minutes = -1f;
        public readonly HashSet<string> Items = new HashSet<string>();
        public int Hearts = -1, Health = -1, Glints = -1, Seeds = -1, Keys = -1, Stones = -1;
        public bool GreatKey, Tutorial, Ending;
        public readonly List<string> Flags = new List<string>();
        public readonly List<string> Plan = new List<string>();
        public bool Applied;
        public Gimmicks.TdGimmick Gimmick;
        /// <summary>Round 3: a world-scale power prototype (gimmick:twovales|shrink|imprint).</summary>
        public Powers.TdPower Power;
        public int BossHealthPercent = -1;
        public int Reveal = -1;
        /// <summary>Round 4: a direction pitch, its footage stage and the changeling design.</summary>
        public Pitches.TdPitch Pitch;
        public string Stage = "";
        public Presentation.TdChangelingDesign Design;

        public static TdScenario Parse(string text)
        {
            var s = new TdScenario();
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var raw in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                string part = raw.Trim();
                int colon = part.IndexOf(':');
                string key = (colon < 0 ? part : part.Substring(0, colon)).ToLowerInvariant();
                string value = colon < 0 ? "" : part.Substring(colon + 1);
                switch (key)
                {
                    case "title": s.Title = true; break;
                    case "area": s.Area = value; break;
                    case "room": s.Room = ParsePoint(value); break;
                    case "at": s.At = ParsePoint(value); break;
                    case "tile": s.Tile = ParsePoint(value); break;
                    case "time": s.Minutes = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 0f; break;
                    case "items": foreach (var i in value.Split('+', StringSplitOptions.RemoveEmptyEntries)) s.Items.Add(i.ToLowerInvariant()); break;
                    case "hearts": s.Hearts = Int(value); break;
                    case "hp": s.Health = Int(value); break;
                    case "glints": s.Glints = Int(value); break;
                    case "seeds": s.Seeds = Int(value); break;
                    case "keys": s.Keys = Int(value); break;
                    case "stones": s.Stones = Int(value); break;
                    case "greatkey": s.GreatKey = true; break;
                    case "tutorial": s.Tutorial = true; break;
                    case "ending": s.Ending = true; break;
                    case "flag": s.Flags.Add(value); break;
                    case "reveal": s.Reveal = value == "" ? int.MaxValue : Int(value); break;
                    case "bosshp": s.BossHealthPercent = Int(value); break;
                    case "gimmick":
                    case "power":
                        var power = Powers.TdPowerInfo.Parse(value);
                        if (power != Powers.TdPower.None)
                        {
                            s.Power = power;
                            if (s.Area == null) s.Area = Powers.TdPowerInfo.Area(power);
                            break;
                        }
                        s.Gimmick = Gimmicks.TdGimmickInfo.Parse(value);
                        if (s.Area == null && s.Gimmick != Gimmicks.TdGimmick.None) s.Area = Gimmicks.TdGimmickInfo.Area(s.Gimmick);
                        break;
                    case "pitch": s.Pitch = Pitches.TdPitchInfo.Parse(value); break;
                    case "stage": s.Stage = value.ToLowerInvariant(); break;
                    case "design": s.Design = Presentation.TdChangelingArt.Parse(value); break;
                    case "plan": s.Plan.AddRange(value.Split('+', StringSplitOptions.RemoveEmptyEntries)); break;
                }
            }
            return s;
        }

        private static int Int(string v) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        private static Point? ParsePoint(string v)
        {
            var parts = v.Split('@');
            if (parts.Length != 2) return null;
            return new Point(Int(parts[0]), Int(parts[1]));
        }

        /// <summary>The save this scenario starts from.</summary>
        public TdSave BuildSave()
        {
            var save = TdSave.NewGame();
            save.TutorialDone = !Tutorial;
            if (Items.Contains("seeds")) { save.HasSeeds = true; save.Seeds = TdTuning.SeedsStart; }
            if (Items.Contains("boots")) save.HasBoots = true;
            if (Items.Contains("hook")) save.HasHook = true;
            foreach (var tool in new[] { "heft", "swap", "bind" })
                if (Items.Contains(tool)) { save.Tools.Add(tool); save.EquippedTool ??= tool; }
            if (Hearts > 0) save.Hearts = Hearts;
            save.Health = Health > 0 ? Math.Min(Health, save.MaxHealth) : save.MaxHealth;
            if (Glints >= 0) save.Glints = Glints;
            if (Seeds >= 0) save.Seeds = Seeds;
            if (Stones >= 0) save.Wardstones = Stones;
            foreach (var f in Flags) save.Flags.Add(f);
            string dungeon = Area != null && TdWorld.Areas.TryGetValue(Area, out var def) ? def.Dungeon : null;
            if (dungeon != null)
            {
                if (Keys > 0) save.SmallKeys[dungeon] = Keys;
                if (GreatKey) save.GreatKeys.Add(dungeon);
            }
            if (Minutes >= 0f) save.PlaySeconds = Minutes * 60f;
            if (Powers.TdPowerInfo.ComboItem(Power) == "seeds" && !save.HasSeeds) { save.HasSeeds = true; save.Seeds = Math.Max(save.Seeds, 5); }
            if (Area != null && Tile.HasValue)
            {
                save.Area = Area;
                save.TileX = Tile.Value.X;
                save.TileY = Tile.Value.Y;
            }
            else if (Area != null && Room == null && At == null && TdWorld.Areas.TryGetValue(Area, out var lab) && lab.Prototype)
            {
                save.Area = Area;
                var start = TdWorld.StartTileOf(lab);
                save.TileX = start.X;
                save.TileY = start.Y;
            }
            else if (Area != null)
            {
                save.Area = Area;
                var room = Room ?? new Point(0, 0);
                var local = At ?? new Point(TdTiles.RoomW / 2, TdTiles.RoomH / 2);
                save.TileX = room.X * TdTiles.RoomW + local.X;
                save.TileY = room.Y * TdTiles.RoomH + local.Y;
            }
            return save;
        }

        public bool HasSetup => Pitch != Pitches.TdPitch.None || Area != null || Gimmick != Gimmicks.TdGimmick.None || Power != Powers.TdPower.None || Items.Count > 0 || Ending || Hearts > 0 || Glints >= 0;
    }

    /// <summary>Applies the scenario once (autoplay only: no scenario outside playtests).</summary>
    public sealed class TdScenarioSystem
    {
        private readonly Func<TdScenario> _scenario;

        public TdScenarioSystem(Func<TdScenario> scenario) { _scenario = scenario; }

        public void Update(World world, float deltaTime)
        {
            var scenario = _scenario?.Invoke();
            if (scenario == null || scenario.Applied) return;
            var session = TdQuery.Session(world);
            if (session == null) return;
            scenario.Applied = true;
            if (scenario.Title) return;
            if (scenario.Pitch != Pitches.TdPitch.None)
            {
                Pitches.TdPitchRules.Start(world, session, scenario.Pitch, scenario.Stage, scenario.Design);
                if (scenario.BossHealthPercent > 0)
                    foreach (var boss in world.Query<Components.TdEnemyComponent, ECS_Base.Mechanics.Stats.Components.StatsComponent>())
                    {
                        if (!world.GetComponent<Components.TdEnemyComponent>(boss).Boss) continue;
                        var bs = world.GetComponent<ECS_Base.Mechanics.Stats.Components.StatsComponent>(boss);
                        bs.Health = Math.Max(1f, bs.MaxHealth * scenario.BossHealthPercent / 100f);
                        world.AddComponent(boss, bs);
                    }
                Console.WriteLine($"[thornvale] scenario applied: pitch={scenario.Pitch} stage={scenario.Stage}");
                return;
            }
            var save = scenario.BuildSave();
            TdFlowSystem.StartGame(world, session, save);
            if (scenario.Area != null)
            {
                // Put the hero on the nearest open tile of the requested spot.
                var player = TdQuery.Player(world);
                var spot = new Point(save.TileX, save.TileY);
                var center = TdRoomSystem.NearestFloor(session, TdSession.TileCenter(spot));
                var pos = world.GetComponent<PositionComponent>(player);
                pos.Value = center - new Vector2(TdTuning.PlayerBox / 2f);
                world.AddComponent(player, pos);
                session.RoomEntrySpot = pos.Value;
                session.AreaTitleTime = 0f;
                ECS_Base.Mechanics.Camera.Systems.FollowCameraSystem.SnapAll(world);
            }
            if (scenario.Reveal > 0 && session.Seen != null)
            {
                session.Seen.Reveal(0, 0, Math.Min(session.Width, scenario.Reveal) * TdTiles.Size, session.Height * TdTiles.Size);
                session.StoreSeen();
            }
            if (scenario.BossHealthPercent > 0)
                foreach (var boss in world.Query<Components.TdBossComponent, ECS_Base.Mechanics.Stats.Components.StatsComponent>())
                {
                    var stats = world.GetComponent<ECS_Base.Mechanics.Stats.Components.StatsComponent>(boss);
                    stats.Health = Math.Max(1f, stats.MaxHealth * scenario.BossHealthPercent / 100f);
                    world.AddComponent(boss, stats);
                }
            if (scenario.Gimmick != Gimmicks.TdGimmick.None) Gimmicks.TdGimmickSystem.Activate(world, session, scenario.Gimmick);
            if (scenario.Power != Powers.TdPower.None)
            {
                Powers.TdPowerSystem.Activate(world, session, scenario.Power);
                if (Powers.TdPowerInfo.ComboItem(scenario.Power) == "heft" && scenario.Gimmick == Gimmicks.TdGimmick.None) Gimmicks.TdGimmickSystem.Activate(world, session, Gimmicks.TdGimmick.Heft);
            }
            if (scenario.Ending) TdFlowSystem.BeginEnding(world, session);
            Console.WriteLine($"[thornvale] scenario applied: area={session.Area?.Id} room={session.Room}");
        }
    }
}
