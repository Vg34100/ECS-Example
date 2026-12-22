using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Data
{
    /// <summary>An axis-aligned blocker on the ground plane, in meters (X/Z centre and half sizes).</summary>
    public readonly struct GroundBox
    {
        public readonly Vector2 Center;
        public readonly Vector2 Half;
        public GroundBox(Vector2 center, Vector2 half) { Center = center; Half = half; }
        public float MinX => Center.X - Half.X;
        public float MaxX => Center.X + Half.X;
        public float MinZ => Center.Y - Half.Y;
        public float MaxZ => Center.Y + Half.Y;
    }

    /// <summary>
    /// <see cref="NavigationField"/> for 3D walkers on a flat ground: X/Z meters are mapped onto the field's pixel plane
    /// (<see cref="PixelsPerMeter"/>), so followers route round walls with the same corner graph the 2D games use.
    /// Also resolves body overlap with the boxes (agents that are not physics bodies). One per world.
    /// </summary>
    public sealed class GroundNavigation
    {
        public readonly float PixelsPerMeter;
        private readonly NavigationField _field = new NavigationField();
        private readonly List<GroundBox> _boxes = new List<GroundBox>();

        // Uneven ground (optional): a walkability rule turns the routing into a grid (see GroundWalkGrid).
        private Func<int, int, bool> _walkable;
        private Vector2 _gridOrigin;
        private float _gridCell;
        private int _gridColumns, _gridRows, _walkVersion = -1, _builtWalkVersion = -2, _builtBoxVersion = -1;
        private GroundWalkGrid _grid;

        public GroundNavigation(float pixelsPerMeter = 32f) { PixelsPerMeter = pixelsPerMeter; }

        /// <summary>The walk grid when the ground has a walkability rule (terrain), else null (flat box routing).</summary>
        public GroundWalkGrid Grid => _grid;

        /// <summary>
        /// Gives the navigation a walkability rule per cell (cliffs, water): routing switches to a grid of
        /// <paramref name="cellSize"/> cells from <paramref name="origin"/>, with the blocker boxes rasterized into it.
        /// The grid rebuilds when <paramref name="version"/> or the boxes change. Pass null to go back to flat routing.
        /// </summary>
        public void SetWalkability(Vector2 origin, float cellSize, int columns, int rows, Func<int, int, bool> walkable, int version)
        {
            _walkable = walkable;
            _gridOrigin = origin;
            _gridCell = cellSize;
            _gridColumns = columns;
            _gridRows = rows;
            _walkVersion = version;
            if (walkable == null) _grid = null;
            RebuildGridIfNeeded();
        }

        private void RebuildGridIfNeeded()
        {
            if (_walkable == null) return;
            if (_grid != null && _builtWalkVersion == _walkVersion && _builtBoxVersion == Version) return;
            var grid = new GroundWalkGrid(_gridOrigin, _gridCell, _gridColumns, _gridRows);
            _groundBlocked = new bool[_gridColumns * _gridRows];
            for (int j = 0; j < _gridRows; j++)
                for (int i = 0; i < _gridColumns; i++)
                    if (!_walkable(i, j)) { grid.SetBlocked(i, j, true); _groundBlocked[j * _gridColumns + i] = true; }
            foreach (var b in _boxes) grid.BlockBox(b);
            _grid = grid;
            _builtWalkVersion = _walkVersion;
            _builtBoxVersion = Version;
            Version++;
            _builtBoxVersion = Version;
        }

        private bool[] _groundBlocked;

        /// <summary>True when the ground itself can't be stood on in cell (i, j) (cliff, deep water, outside the grid).
        /// Boxes are tested exactly instead (their cells only shape routes).</summary>
        private bool GroundBlocked(int i, int j) =>
            _groundBlocked == null || i < 0 || j < 0 || i >= _gridColumns || j >= _gridRows || _groundBlocked[j * _gridColumns + i];

        private bool GroundBlockedAt(float x, float z)
        {
            var (i, j) = _grid.Cell(x, z);
            return GroundBlocked(i, j);
        }

        public IReadOnlyList<GroundBox> Boxes => _boxes;
        public NavigationField Field => _field;
        /// <summary>Bounds in meters (min X, min Z, max X, max Z).</summary>
        public Vector4 Bounds { get; private set; }
        /// <summary>Bumped every time the layout changes (agents can drop cached waypoints).</summary>
        public int Version { get; private set; }

        /// <summary>Replaces the blockers; the route graph rebuilds only when the layout really changed.</summary>
        public void SetLayout(IEnumerable<GroundBox> boxes, Vector2 boundsMin, Vector2 boundsMax)
        {
            var next = new List<GroundBox>(boxes);
            bool same = next.Count == _boxes.Count && Bounds == new Vector4(boundsMin.X, boundsMin.Y, boundsMax.X, boundsMax.Y);
            for (int i = 0; same && i < next.Count; i++)
                same = next[i].Center == _boxes[i].Center && next[i].Half == _boxes[i].Half;
            if (same && Version > 0) return;
            _boxes.Clear();
            _boxes.AddRange(next);
            Bounds = new Vector4(boundsMin.X, boundsMin.Y, boundsMax.X, boundsMax.Y);
            var rects = new List<Rectangle>(_boxes.Count);
            foreach (var b in _boxes)
                rects.Add(new Rectangle((int)MathF.Floor(b.MinX * PixelsPerMeter), (int)MathF.Floor(b.MinZ * PixelsPerMeter),
                    (int)MathF.Ceiling(b.Half.X * 2f * PixelsPerMeter), (int)MathF.Ceiling(b.Half.Y * 2f * PixelsPerMeter)));
            var bounds = new Rectangle((int)(boundsMin.X * PixelsPerMeter), (int)(boundsMin.Y * PixelsPerMeter),
                (int)((boundsMax.X - boundsMin.X) * PixelsPerMeter), (int)((boundsMax.Y - boundsMin.Y) * PixelsPerMeter));
            if (_walkable == null) _field.SetLayout(rects, bounds); // the corner graph is only used for flat routing
            Version++;
            RebuildGridIfNeeded();
        }

        private Vector2 ToField(Vector3 p) => new Vector2(p.X, p.Z) * PixelsPerMeter;
        private Vector3 ToGround(Vector2 p, float y) => new Vector3(p.X / PixelsPerMeter, y, p.Y / PixelsPerMeter);

        public bool HasLineOfSight(Vector3 from, Vector3 to) =>
            _grid != null ? _grid.HasLineOfSight(new Vector2(from.X, from.Z), new Vector2(to.X, to.Z)) : _field.HasLineOfSight(ToField(from), ToField(to));

        /// <summary>True when a walker may stand at <paramref name="p"/> (no box, no blocked cell).</summary>
        public bool IsWalkable(Vector3 p) => !OverlapsBoxes(p, .01f) && (_grid == null || !GroundBlockedAt(p.X, p.Z));

        /// <summary>Next point to walk to on the way to <paramref name="target"/> (the target itself when in sight).
        /// A target inside a blocker (a nest, a lantern, a wall to break) is first moved out along the line toward
        /// <paramref name="position"/>, so routes end at its near face instead of somewhere around it.</summary>
        public Vector3 NextWaypoint(Vector3 position, Vector3 target, Vector3 velocity)
        {
            target = ReachablePoint(position, target);
            if (_grid != null)
            {
                var w = _grid.NextWaypoint(new Vector2(position.X, position.Z), new Vector2(target.X, target.Z));
                return new Vector3(w.X, target.Y, w.Y);
            }
            return ToGround(_field.NextWaypoint(ToField(position), ToField(target), ToField(velocity)), target.Y);
        }

        /// <summary><paramref name="target"/>, or the nearest free point on the line from it toward <paramref name="from"/>.</summary>
        public Vector3 ReachablePoint(Vector3 from, Vector3 target)
        {
            if (!Overlaps(target, .05f)) return target;
            Vector3 dir = new Vector3(from.X - target.X, 0f, from.Z - target.Z);
            if (dir.LengthSquared() < 1e-6f) return target;
            dir.Normalize();
            for (int k = 1; k <= 40; k++)
            {
                Vector3 candidate = target + dir * (k * .25f);
                if (!Overlaps(candidate, .1f)) return candidate;
            }
            return target;
        }

        /// <summary>Unit ground direction toward <paramref name="waypoint"/>, bent along walls the body touches.</summary>
        public Vector3 SteerAlongWalls(Vector3 position, Vector3 waypoint, float bodyRadius, Vector3 finalTarget)
        {
            Vector2 d = new Vector2(waypoint.X - position.X, waypoint.Z - position.Z);
            if (d.LengthSquared() < 1e-6f) return Vector3.Zero;
            d.Normalize();
            if (_grid != null) return GridSlide(position, d, bodyRadius);
            Vector2 r = _field.AvoidWalls(ToField(position), d, bodyRadius * PixelsPerMeter, ToField(finalTarget));
            return new Vector3(r.X, 0f, r.Y);
        }

        /// <summary>Routed unit direction in one call (plans every call: cache <see cref="NextWaypoint"/> for crowds).</summary>
        public Vector3 SteerToward(Vector3 position, Vector3 target, Vector3 velocity, float bodyRadius) =>
            SteerAlongWalls(position, NextWaypoint(position, target, velocity), bodyRadius, target);

        /// <summary>Grid steering: keeps the heading unless the step ahead is blocked, then turns to the nearest free heading.</summary>
        private Vector3 GridSlide(Vector3 position, Vector2 d, float bodyRadius)
        {
            float look = MathF.Max(bodyRadius + .15f, _grid.CellSize * .45f);
            bool Free(Vector2 dir) => !_grid.IsBlockedAt(position.X + dir.X * look, position.Z + dir.Y * look);
            if (Free(d)) return new Vector3(d.X, 0f, d.Y);
            foreach (float a in new[] { .6f, -.6f, 1.15f, -1.15f, 1.57f, -1.57f })
            {
                float c = MathF.Cos(a), s = MathF.Sin(a);
                var r = new Vector2(d.X * c - d.Y * s, d.X * s + d.Y * c);
                if (Free(r)) return new Vector3(r.X, 0f, r.Y);
            }
            return new Vector3(d.X, 0f, d.Y);
        }

        /// <summary>True when a circle of <paramref name="radius"/> at <paramref name="p"/> overlaps a box or ground that can't be stood on.</summary>
        public bool Overlaps(Vector3 p, float radius)
        {
            if (OverlapsBoxes(p, radius)) return true;
            if (_grid == null) return false;
            var (i0, j0) = _grid.Cell(p.X - radius, p.Z - radius);
            var (i1, j1) = _grid.Cell(p.X + radius, p.Z + radius);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (!GroundBlocked(i, j)) continue;
                    Vector2 min = _grid.Origin + new Vector2(i * _grid.CellSize, j * _grid.CellSize);
                    float nx = MathHelper.Clamp(p.X, min.X, min.X + _grid.CellSize), nz = MathHelper.Clamp(p.Z, min.Y, min.Y + _grid.CellSize);
                    float dx = p.X - nx, dz = p.Z - nz;
                    if (dx * dx + dz * dz < radius * radius) return true;
                }
            return false;
        }

        /// <summary>True when the circle overlaps one of the blocker boxes (walls with a height; ignores the terrain grid).</summary>
        public bool OverlapsBoxes(Vector3 p, float radius)
        {
            foreach (var b in _boxes)
            {
                float nx = MathHelper.Clamp(p.X, b.MinX, b.MaxX), nz = MathHelper.Clamp(p.Z, b.MinZ, b.MaxZ);
                float dx = p.X - nx, dz = p.Z - nz;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>Moves a circle out of every box it overlaps (and back inside the bounds). Y is kept.</summary>
        public Vector3 PushOut(Vector3 p, float radius)
        {
            for (int pass = 0; pass < 2; pass++)
                foreach (var b in _boxes)
                {
                    float nx = MathHelper.Clamp(p.X, b.MinX, b.MaxX), nz = MathHelper.Clamp(p.Z, b.MinZ, b.MaxZ);
                    float dx = p.X - nx, dz = p.Z - nz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= radius * radius) continue;
                    if (d2 > 1e-8f)
                    {
                        float d = MathF.Sqrt(d2);
                        p.X = nx + dx / d * radius;
                        p.Z = nz + dz / d * radius;
                    }
                    else
                    {
                        // Centre inside the box: leave by the nearest face.
                        float l = p.X - b.MinX, r = b.MaxX - p.X, t = p.Z - b.MinZ, bt = b.MaxZ - p.Z;
                        float m = MathF.Min(MathF.Min(l, r), MathF.Min(t, bt));
                        if (m == l) p.X = b.MinX - radius;
                        else if (m == r) p.X = b.MaxX + radius;
                        else if (m == t) p.Z = b.MinZ - radius;
                        else p.Z = b.MaxZ + radius;
                    }
                }
            if (_grid != null) p = PushOutOfCells(p, radius);
            if (Bounds.Z > Bounds.X)
            {
                p.X = MathHelper.Clamp(p.X, Bounds.X + radius, Bounds.Z - radius);
                p.Z = MathHelper.Clamp(p.Z, Bounds.Y + radius, Bounds.W - radius);
            }
            return p;
        }

        /// <summary>Moves a circle out of blocked grid cells; a center inside one goes to the nearest free cell.</summary>
        private Vector3 PushOutOfCells(Vector3 p, float radius)
        {
            var (ci, cj) = _grid.Cell(p.X, p.Z);
            if (GroundBlocked(ci, cj))
            {
                var (fi, fj) = _grid.NearestFree(ci, cj, 6);
                if (fi == ci && fj == cj) return p;
                // Nearest point of the free cell (not its center): small corrections stay small.
                Vector2 min = _grid.Origin + new Vector2(fi * _grid.CellSize, fj * _grid.CellSize);
                float inset = MathF.Min(radius, _grid.CellSize * .45f);
                p.X = MathHelper.Clamp(p.X, min.X + inset, min.X + _grid.CellSize - inset);
                p.Z = MathHelper.Clamp(p.Z, min.Y + inset, min.Y + _grid.CellSize - inset);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                (ci, cj) = _grid.Cell(p.X, p.Z);
                for (int j = cj - 1; j <= cj + 1; j++)
                    for (int i = ci - 1; i <= ci + 1; i++)
                    {
                        if ((i == ci && j == cj) || !GroundBlocked(i, j)) continue;
                        Vector2 min = _grid.Origin + new Vector2(i * _grid.CellSize, j * _grid.CellSize);
                        float nx = MathHelper.Clamp(p.X, min.X, min.X + _grid.CellSize), nz = MathHelper.Clamp(p.Z, min.Y, min.Y + _grid.CellSize);
                        float dx = p.X - nx, dz = p.Z - nz;
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= radius * radius || d2 < 1e-10f) continue;
                        float d = MathF.Sqrt(d2);
                        p.X = nx + dx / d * radius;
                        p.Z = nz + dz / d * radius;
                    }
            }
            return p;
        }

        /// <summary>The world's ground navigation (created on first use).</summary>
        public static GroundNavigation For(World world)
        {
            foreach (var entity in world.Query<GroundNavigationComponent>())
            {
                var nav = world.GetComponent<GroundNavigationComponent>(entity).Navigation;
                if (nav != null) return nav;
            }
            var created = new GroundNavigation();
            var holder = world.CreateEntity();
            world.AddComponent(holder, new GroundNavigationComponent { Navigation = created });
            return created;
        }
    }

    /// <summary>Singleton holding the world's <see cref="GroundNavigation"/>.</summary>
    public struct GroundNavigationComponent
    {
        public GroundNavigation Navigation;
    }
}
