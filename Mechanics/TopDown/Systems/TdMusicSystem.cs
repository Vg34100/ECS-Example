using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Data;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>Picks THORNVALE's music cue (the shared ProceduralMusicSystem plays it): area track, boss, ending.</summary>
    public class TdMusicSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            string track = Pick(session);
            float intensity = session.BossAlive ? 1f - session.BossHealthFraction * 0.5f : session.RoomHadEnemies ? 0.8f : 0.3f;
            float duck = session.Screen == TdScreen.Pause || session.Screen == TdScreen.Settings || session.Screen == TdScreen.Controls || session.Screen == TdScreen.Map ? 0.45f : 1f;
            Entity holder = null;
            foreach (var e in world.Query<MusicCueComponent>()) { holder = e; break; }
            if (holder == null) holder = world.CreateEntity();
            world.AddComponent(holder, new MusicCueComponent(track, intensity, duck));
        }

        public static string Pick(TdSession session)
        {
            switch (session.Screen)
            {
                case TdScreen.Title: return TdMusicTracks.Vale;
                case TdScreen.Ending: return TdMusicTracks.Ending;
                case TdScreen.Dead: return null;
            }
            if (session.BossAlive) return TdMusicTracks.Boss;
            return session.Area?.Music ?? TdMusicTracks.Vale;
        }
    }
}
