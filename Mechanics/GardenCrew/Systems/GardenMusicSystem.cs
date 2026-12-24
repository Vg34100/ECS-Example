using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.DayCycle.Systems;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Squad.Components;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>Picks the music cue (shared ProceduralMusicSystem plays it): title, the day (busier in fights), dusk.</summary>
    public class GardenMusicSystem : IAlwaysUpdateSystem
    {
        private static ProceduralMusicPlayer _player;

        /// <summary>The game's music player (null under autoplay / tests: nothing is rendered or played).</summary>
        public static ProceduralMusicPlayer Player
        {
            get
            {
                if (_player == null && !AudioOutput.Silent)
                {
                    _player = new ProceduralMusicPlayer { CrossfadeSeconds = 2.5f, StemFadeSeconds = 2f };
                    _player.LoadAsync(GardenMusic.All);
                }
                return _player;
            }
        }

        public void Update(World world, float deltaTime)
        {
            var screen = GardenFlow.Screen(world);
            string track = GardenMusic.Day;
            float intensity = 0f, duck = 1f;
            if (screen == GardenScreen.Title || screen == GardenScreen.Win) track = GardenMusic.Title;
            else
            {
                if (DayClockSystem.TryGet(world, out var clock))
                {
                    if (clock.IsDusk || clock.Ended) track = GardenMusic.Dusk;
                    else if (clock.Fraction >= .5f) track = GardenMusic.Afternoon;
                }
                // IRONHORN awake and hunting (not dead) takes over with its own track.
                foreach (var e in world.Query<GardenCreatureComponent>())
                {
                    var gc = world.GetComponent<GardenCreatureComponent>(e);
                    if (gc.Kind != CreatureKind.Ironhorn || gc.Dead) continue;
                    if (world.TryGetComponent<CreatureComponent>(e, out var brain) && brain.Mode is CreatureMode.Chase or CreatureMode.Windup or CreatureMode.Charge)
                        track = GardenMusic.Boss;
                }
                int fighting = 0;
                foreach (var e in world.Query<SwarmTargetComponent>()) fighting += world.GetComponent<SwarmTargetComponent>(e).Latched;
                int hunting = 0;
                foreach (var e in world.Query<CreatureComponent>())
                {
                    var m = world.GetComponent<CreatureComponent>(e).Mode;
                    if (m == CreatureMode.Chase || m == CreatureMode.Windup || m == CreatureMode.Charge) hunting++;
                }
                int carrying = 0;
                foreach (var e in world.Query<CarryableComponent>()) if (world.GetComponent<CarryableComponent>(e).Moving) carrying++;
                intensity = Math.Clamp(fighting * .05f + hunting * .25f + carrying * .12f, 0f, 1f);
                if (screen != GardenScreen.Playing) duck = .45f;
            }
            var cue = new MusicCueComponent(track, intensity, duck);
            foreach (var e in world.Query<MusicCueComponent>().ToList()) { world.AddComponent(e, cue); return; }
            world.AddComponent(world.CreateEntity(), cue);
        }
    }
}
