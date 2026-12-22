using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Exploration.Data
{
    /// <summary>
    /// Spawn points for an open map that only live near the view. A point spawns once it is inside the near margin but
    /// still off screen (so nothing pops in where the player can see it; a fresh start spawns everything near at once),
    /// is forgotten when its thing goes far away, and when defeated stays empty until the player has been far from it
    /// (hysteresis between the near and far margins). No entities here: the game spawns and removes them and reports back.
    /// </summary>
    public sealed class ProximitySpawner
    {
        public enum State : byte { Idle, Live, Spent }

        public sealed class SpawnPoint
        {
            public Vector2 Position;
            /// <summary>Game data (e.g. an index into the game's own spawn list).</summary>
            public int Tag;
            public State State;
            /// <summary>Game handle of the live thing (entity id), -1 when none.</summary>
            public int Handle = -1;
        }

        public readonly List<SpawnPoint> Points = new List<SpawnPoint>();
        private readonly Dictionary<int, int> _byHandle = new Dictionary<int, int>();

        public int Add(Vector2 position, int tag)
        {
            Points.Add(new SpawnPoint { Position = position, Tag = tag });
            return Points.Count - 1;
        }

        public void Clear() { Points.Clear(); _byHandle.Clear(); }

        /// <summary>Everything back to idle (e.g. the area was left): no handles kept.</summary>
        public void Reset()
        {
            foreach (var p in Points) { p.State = State.Idle; p.Handle = -1; }
            _byHandle.Clear();
        }

        /// <summary>
        /// Points to spawn now: idle points inside <paramref name="near"/> and outside <paramref name="visible"/>
        /// (<paramref name="initial"/>: visible ones too). Spent points outside <paramref name="far"/> re-arm.
        /// Call <see cref="Bind"/> for each one actually spawned.
        /// </summary>
        public List<int> Update(Rectangle visible, Rectangle near, Rectangle far, bool initial = false)
        {
            var spawn = new List<int>();
            for (int i = 0; i < Points.Count; i++)
            {
                var p = Points[i];
                var at = p.Position.ToPoint();
                switch (p.State)
                {
                    case State.Spent:
                        if (!far.Contains(at)) p.State = State.Idle;
                        break;
                    case State.Idle:
                        if (near.Contains(at) && (initial || !visible.Contains(at))) spawn.Add(i);
                        break;
                }
            }
            return spawn;
        }

        /// <summary>The thing for point <paramref name="index"/> now exists with this handle.</summary>
        public void Bind(int index, int handle)
        {
            var p = Points[index];
            p.State = State.Live;
            p.Handle = handle;
            if (handle >= 0) _byHandle[handle] = index;
        }

        /// <summary>The point's thing was removed for being far away: the point may spawn again.</summary>
        public void MarkGone(int index) => Release(index, State.Idle);

        /// <summary>The point's thing was beaten / picked up: empty until the player has been far from it.</summary>
        public void MarkDefeated(int index) => Release(index, State.Spent);

        public bool TryPointOf(int handle, out int index) => _byHandle.TryGetValue(handle, out index);

        private void Release(int index, State state)
        {
            if (index < 0 || index >= Points.Count) return;
            var p = Points[index];
            if (p.Handle >= 0) _byHandle.Remove(p.Handle);
            p.Handle = -1;
            p.State = state;
        }

        /// <summary>Live points (index, handle) - the game checks whether each handle still exists.</summary>
        public IEnumerable<(int index, int handle)> Live()
        {
            for (int i = 0; i < Points.Count; i++)
                if (Points[i].State == State.Live) yield return (i, Points[i].Handle);
        }
    }
}
