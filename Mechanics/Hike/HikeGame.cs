using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Exploration.Data;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Minigames.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike
{
    public enum HikeMode : byte { Title, Play, Dialogue, Shop, Fishing, Map, Pause, Settings, Controls, Ending, Credits, Campfire }

    /// <summary>What the config should do with the world (it owns Game1.RequestRestart / Exit).</summary>
    public enum HikeRequest : byte { None, NewGame, Continue, ToTitle, Quit }

    public struct HikeParticle
    {
        public Vector2 Position, Velocity;
        public float Life, MaxLife, Size, Gravity;
        public Color Color;
    }

    /// <summary>Sitting at a lookout bench: the camera pulls out over the open side (<see cref="Side"/>).</summary>
    public struct HikeLookoutView
    {
        public bool Active;
        public HikeMarkerSpot Spot;
        public int Side;
        public float Time;
    }

    public struct HikeToast
    {
        public string Text;
        public float Time;
    }

    /// <summary>
    /// The running game for one world (held by <see cref="HikeGameComponent"/>): terrain, save, settings, controls,
    /// current mode and menu state, dialogue, minigames, camera, feedback. Systems read and write it; nothing static.
    /// </summary>
    public sealed partial class HikeGame
    {
        public HikeTerrain Terrain { get; }
        public HikeProgress Progress { get; set; }
        public IHikeStore Store { get; }
        public HikeSettings Settings { get; }
        public HikeControls Controls { get; } = new HikeControls();
        public DiscoveryGrid Discovery { get; }
        public HikeSounds Sounds { get; } = new HikeSounds();
        public World World { get; }

        public HikeMode Mode { get; private set; } = HikeMode.Title;
        public float ModeTime { get; private set; }
        public HikeMode SettingsReturn = HikeMode.Pause;
        public HikeRequest Request = HikeRequest.None;
        public bool Autoplay;
        public float Time;

        public Entity Player;
        public bool HasPlayer => Player != null;

        // Input (one snapshot per frame, taken by the flow system).
        public HikeInputFrame Now, Previous;

        // Camera.
        public Vector2 Camera;
        public float Zoom = HikeTuning.Zoom;
        /// <summary>Post-process look on (chunky pixels, grade, vignette, glows). Off for before/after footage (scenario look:off).</summary>
        public bool PostLook = true;
        /// <summary>Round 3 terrain surface detail (off = the round 2 look, for before/after footage).</summary>
        public bool TerrainDetail = true;
        /// <summary>Footage: the clock runs this many times faster (scenario key timescale:N).</summary>
        public float DayLengthScale = 1f;
        /// <summary>Footage: hold the camera at this zoom (scenario key zoom:N; 0 = normal).</summary>
        public float ZoomHold;
        public float Shake;
        /// <summary>Sitting at a lookout (camera pull-out); cleared by any move input.</summary>
        public HikeLookoutView Lookout;
        public bool CameraSnap = true;

        // Menus.
        public int MenuIndex;
        public bool Rebinding;
        public string RebindAction;
        public int RebindSlot;

        // Dialogue.
        public int TalkNpc;
        public HikeTalk Talk;
        public int TalkLine;
        public float TalkReveal;
        public string SignText;

        // Minigames.
        public readonly RaceClock Race = new RaceClock();
        public readonly TimingNeedle Needle = new TimingNeedle();
        public int FishPhase; // 0 waiting for a bite, 1 needle, 2 result
        public float FishTimer;
        public string FishResult;
        public int FishThisSession;

        // Feedback.
        public readonly List<HikeParticle> Particles = new List<HikeParticle>();
        public readonly List<HikeToast> Toasts = new List<HikeToast>();
        public string RegionName = string.Empty;
        public float RegionBanner;
        public float Fade;
        public float EndingTime;

        // Tutorial counters (read by the tutorial steps).
        public float WalkedDistance;
        public int Jumps, Bonks;
        public bool TalkedOnce;

        /// <summary>Campfires and markers by id, filled when the world is built.</summary>
        public readonly Dictionary<string, HikeMarkerSpot> Spots = new Dictionary<string, HikeMarkerSpot>();

        public HikeGame(World world, HikeTerrain terrain, HikeProgress progress, IHikeStore store, HikeSettings settings)
        {
            World = world;
            Terrain = terrain;
            Progress = progress ?? new HikeProgress();
            Store = store;
            Settings = settings ?? new HikeSettings();
            Controls.Load(Settings);
            Discovery = new DiscoveryGrid(terrain.Width, terrain.Height, HikeTerrain.TileSize * 5, HikeTerrain.TileSize * 4);
            Discovery.Load(Progress.Discovery);
            foreach (var spot in terrain.Markers) Spots[spot.Id] = spot;
            Camera = new Vector2(terrain.Width * .5f, terrain.Height * .5f);
        }

        public static HikeGame Of(World world)
        {
            foreach (var e in world.Query<HikeGameComponent>()) return world.GetComponent<HikeGameComponent>(e).Game;
            return null;
        }

        public void SetMode(HikeMode mode)
        {
            if (mode == Mode) return;
            Mode = mode;
            ModeTime = 0f;
            MenuIndex = 0;
            Rebinding = false;
        }

        public void Tick(float dt) => ModeTime += dt;

        /// <summary>Gameplay runs (player, critters, physics).</summary>
        public bool IsPlaying => Mode == HikeMode.Play;

        // ------------------------------------------------------------------ input

        public bool Down(string action) => Controls.IsDown(action, Now);
        public bool Pressed(string action) => Controls.IsDown(action, Now) && !Controls.IsDown(action, Previous);

        public bool KeyPressed(Microsoft.Xna.Framework.Input.Keys key) => Now.Keyboard.IsKeyDown(key) && !Previous.Keyboard.IsKeyDown(key);
        public bool PadPressed(Microsoft.Xna.Framework.Input.Buttons b) => Now.Pad.IsConnected && Now.Pad.IsButtonDown(b) && !Previous.Pad.IsButtonDown(b);

        public bool MenuUp => Pressed(HikeControls.Up) || PadPressed(Microsoft.Xna.Framework.Input.Buttons.DPadUp);
        public bool MenuDown => Pressed(HikeControls.Down) || PadPressed(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
        public bool MenuLeft => Pressed(HikeControls.Left);
        public bool MenuRight => Pressed(HikeControls.Right);
        public bool MenuConfirm => KeyPressed(Microsoft.Xna.Framework.Input.Keys.Enter) || KeyPressed(Microsoft.Xna.Framework.Input.Keys.Space)
            || Pressed(HikeControls.Talk) || Pressed(HikeControls.Jump) || PadPressed(Microsoft.Xna.Framework.Input.Buttons.A);
        public bool MenuBack => KeyPressed(Microsoft.Xna.Framework.Input.Keys.Escape) || KeyPressed(Microsoft.Xna.Framework.Input.Keys.Back)
            || PadPressed(Microsoft.Xna.Framework.Input.Buttons.B);

        /// <summary>"{Jump}" style tokens in content text become the key cap for the device in use.</summary>
        public string Keys(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            foreach (var action in HikeControls.Actions) text = text.Replace("{" + action + "}", Controls.Prompt(action));
            return text;
        }

        // ------------------------------------------------------------------ feedback

        public void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Toasts.Add(new HikeToast { Text = text, Time = 0f });
            if (Toasts.Count > 3) Toasts.RemoveAt(0);
        }

        public void Burst(Vector2 at, Color color, int count, float speed, float life = .5f, float gravity = 300f, float size = 2f, Random random = null)
        {
            var rng = random ?? WorldRandom.Get(World);
            for (int i = 0; i < count && Particles.Count < 600; i++)
            {
                float a = (float)(rng.NextDouble() * Math.PI * 2);
                float s = speed * (.4f + (float)rng.NextDouble() * .6f);
                Particles.Add(new HikeParticle
                {
                    Position = at, Velocity = new Vector2(MathF.Cos(a) * s, MathF.Sin(a) * s - speed * .3f),
                    Life = life * (.6f + (float)rng.NextDouble() * .4f), MaxLife = life, Size = size, Gravity = gravity, Color = color,
                });
            }
        }

        public void Dust(Vector2 feet, int count, float spread = 40f)
        {
            var rng = WorldRandom.Get(World);
            for (int i = 0; i < count && Particles.Count < 600; i++)
                Particles.Add(new HikeParticle
                {
                    Position = feet + new Vector2((float)(rng.NextDouble() - .5) * 8f, -1f),
                    Velocity = new Vector2((float)(rng.NextDouble() - .5) * spread * 2f, -(float)rng.NextDouble() * spread * .6f),
                    Life = .35f, MaxLife = .35f, Size = 2f, Gravity = 40f, Color = new Color(230, 220, 200),
                });
        }

        // ------------------------------------------------------------------ save

        /// <summary>Writes the save (positions are not saved: you wake at the last campfire).</summary>
        /// <summary>The day clock (0 = midnight, .25 sunrise, .5 noon, .75 sunset); noon when the world has none.</summary>
        public float TimeOfDay
        {
            get
            {
                foreach (var e in World.Query<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>())
                    return World.GetComponent<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>(e).Time01;
                return .5f;
            }
        }

        /// <summary>The time of day the screen shows: late morning on the title, noon for the ending, else the clock.</summary>
        public float DisplayTimeOfDay => Mode == HikeMode.Title ? HikeTuning.TitleTimeOfDay
            : Mode == HikeMode.Ending || Mode == HikeMode.Credits ? .5f : TimeOfDay;

        /// <summary>Days passed on the clock (0 on the first day).</summary>
        public int DaysPassed
        {
            get
            {
                foreach (var e in World.Query<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>())
                    return World.GetComponent<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>(e).Day;
                return 0;
            }
        }

        /// <summary>Sets or skips the day clock (resting till morning, scenario keys).</summary>
        public void SetTimeOfDay(float time01, bool skipForward)
        {
            foreach (var e in World.Query<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>().ToList())
            {
                var clock = World.GetComponent<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>(e);
                if (skipForward) ECS_Base.Mechanics.DayCycle.Data.TimeOfDay.SkipTo(ref clock, time01);
                else clock.Time01 = ECS_Base.Mechanics.DayCycle.Data.TimeOfDay.Wrap(time01);
                World.AddComponent(e, clock);
            }
        }

        /// <summary>Stops or restarts the day clock (footage at a fixed time).</summary>
        public void FreezeTimeOfDay(bool frozen)
        {
            foreach (var e in World.Query<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>().ToList())
            {
                var clock = World.GetComponent<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>(e);
                clock.Frozen = frozen;
                World.AddComponent(e, clock);
            }
        }

        public void Save()
        {
            foreach (var e in World.Query<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>())
            {
                var clock = World.GetComponent<ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent>(e);
                Progress.TimeOfDay = Math.Max(.0001f, clock.Time01);
                Progress.Days = clock.Day;
            }
            Progress.Discovery = Discovery.Save();
            Store?.SaveProgress(Progress);
        }

        public void SaveSettings()
        {
            Controls.Store(Settings);
            Store?.SaveSettings(Settings);
        }

        public SideScrollerBodyComponent PlayerBody => HasPlayer && World.TryGetComponent<SideScrollerBodyComponent>(Player, out var b) ? b : default;
    }
}
