using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Data
{
    /// <summary>How a small walker moves through pixel terrain (input to <see cref="PixelNavField"/>).</summary>
    public struct PixelNavRules
    {
        public int BodyWidth, BodyHeight;
        /// <summary>Lattice step in px (keep it at or under the smaller body side so a node-to-node move sweeps clear space).</summary>
        public int Node;
        /// <summary>Solid this close (px) under or beside the body counts as something to stand or cling on (keep it at <see cref="Node"/>).</summary>
        public int Reach;
        /// <summary>May move up (and across) while touching a wall: crawls up shafts and tunnel sides.</summary>
        public bool ClimbWalls;
        /// <summary>Half the searched window (px) around the agent: the route can only use space inside it.</summary>
        public int HalfWidth, HalfHeight;
        /// <summary>Straight-up leap from a floor (px, 0 = none): into a shaft that opens in the ceiling, onto something to cling to.</summary>
        public int JumpHeight;

        public static PixelNavRules For(int bodyWidth, int bodyHeight, bool climbWalls, int halfWidth = 160, int halfHeight = 112, int jumpHeight = 0) => new PixelNavRules
        {
            JumpHeight = jumpHeight,
            BodyWidth = bodyWidth,
            BodyHeight = bodyHeight,
            Node = Math.Max(1, Math.Min(3, Math.Min(bodyWidth, bodyHeight))),
            Reach = Math.Max(1, Math.Min(3, Math.Min(bodyWidth, bodyHeight))), // = Node: the lattice can sit up to Node-1 px off a wall
            ClimbWalls = climbWalls,
            HalfWidth = halfWidth,
            HalfHeight = halfHeight,
        };
    }

    /// <summary>
    /// Breadth-first route search for a small body over a <see cref="IPixelSolidGrid"/> (generic: no game types). The
    /// window around the agent is cut into a lattice of body positions (top-left corners, <see cref="PixelNavRules.Node"/>
    /// px apart); a node is open when the whole body fits there, and supported when there is solid within
    /// <see cref="PixelNavRules.Reach"/> px under it (or beside it, for climbers). Moves: from a supported node to any open
    /// neighbour (walk, step, climb, or off a ledge), up only into a supported node; from an unsupported node only down
    /// (falling). One <see cref="Build{TGrid}"/> answers routes to any point (<see cref="TryRouteTo"/>) and escape routes
    /// away from a threat (<see cref="TryFleeFrom"/>). Rebuild it every few tenths of a second, or when the terrain near
    /// the agent changes: it is cheap (a few thousand nodes, one box test each from a prefix sum).
    /// </summary>
    public sealed class PixelNavField
    {
        private PixelNavRules _rules;
        private int _cols, _rows;
        private Point _origin;
        private int[] _dist = Array.Empty<int>();
        private int[] _parent = Array.Empty<int>();
        private byte[] _flags = Array.Empty<byte>(); // 1 open, 2 supported, 4 avoided, 8 on a floor
        private int[] _sum = Array.Empty<int>();
        private int _sumW, _sumH;
        private Point _sumOrigin;
        private int _start = -1;
        private readonly Queue<int> _queue = new Queue<int>();

        public bool HasStart => _start >= 0;
        public PixelNavRules Rules => _rules;
        public Point Origin => _origin;
        public int Columns => _cols;
        public int Rows => _rows;

        /// <summary>
        /// Floods from the agent (body top-left <paramref name="agentTopLeft"/>). Nodes whose body centre lies within
        /// <paramref name="avoidRadius"/> of <paramref name="avoid"/> are not entered (a fleeing body routes around the
        /// threat, not through it). Returns false when the agent has no open node near it (buried).
        /// </summary>
        public bool Build<TGrid>(in TGrid grid, Point agentTopLeft, in PixelNavRules rules, Vector2? avoid = null, float avoidRadius = 0f) where TGrid : struct, IPixelSolidGrid
        {
            _rules = rules;
            int n = Math.Max(1, rules.Node);
            _cols = Math.Max(1, rules.HalfWidth * 2 / n + 1);
            _rows = Math.Max(1, rules.HalfHeight * 2 / n + 1);
            _origin = new Point(agentTopLeft.X - (_cols / 2) * n, agentTopLeft.Y - (_rows / 2) * n);
            int count = _cols * _rows;
            if (_dist.Length < count) { _dist = new int[count]; _parent = new int[count]; _flags = new byte[count]; }

            BuildSums(grid, n);
            float avoidSq = avoidRadius * avoidRadius;
            for (int r = 0; r < _rows; r++)
                for (int c = 0; c < _cols; c++)
                {
                    int i = r * _cols + c;
                    _dist[i] = -1;
                    _parent[i] = -1;
                    int x = _origin.X + c * n, y = _origin.Y + r * n;
                    byte f = 0;
                    if (Solid(x, y, rules.BodyWidth, rules.BodyHeight) == 0)
                    {
                        f = 1;
                        bool floor = Solid(x, y + rules.BodyHeight, rules.BodyWidth, rules.Reach) > 0;
                        bool wall = rules.ClimbWalls && (Solid(x - rules.Reach, y, rules.Reach, rules.BodyHeight) > 0 || Solid(x + rules.BodyWidth, y, rules.Reach, rules.BodyHeight) > 0);
                        if (floor || wall) f |= 2;
                        if (floor) f |= 8;
                        if (avoid.HasValue && avoidSq > 0f && Vector2.DistanceSquared(new Vector2(x + rules.BodyWidth / 2f, y + rules.BodyHeight / 2f), avoid.Value) < avoidSq) f |= 4;
                    }
                    _flags[i] = f;
                }

            // Start: the open node nearest the agent's real position (it is rarely exactly on the lattice).
            _start = -1;
            int sc = (agentTopLeft.X - _origin.X) / n, sr = (agentTopLeft.Y - _origin.Y) / n;
            float best = float.MaxValue;
            for (int dr = -1; dr <= 2; dr++)
                for (int dc = -1; dc <= 2; dc++)
                {
                    int c = sc + dc, r = sr + dr;
                    if (c < 0 || r < 0 || c >= _cols || r >= _rows || (_flags[r * _cols + c] & 1) == 0) continue;
                    float d = Vector2.DistanceSquared(new Vector2(_origin.X + c * n, _origin.Y + r * n), agentTopLeft.ToVector2());
                    if (d < best) { best = d; _start = r * _cols + c; }
                }
            if (_start < 0) return false;

            _queue.Clear();
            _dist[_start] = 0;
            _queue.Enqueue(_start);
            while (_queue.Count > 0)
            {
                int i = _queue.Dequeue();
                int c = i % _cols, r = i / _cols;
                bool supported = (_flags[i] & 2) != 0;
                Visit(i, c, r + 1); // down: walking off a ledge or falling
                if (!supported) continue;
                Visit(i, c - 1, r);
                Visit(i, c + 1, r);
                if (r > 0 && (_flags[i - _cols] & 2) != 0) Visit(i, c, r - 1); // up: only onto something to cling to
                // A leap straight up from a floor onto something to cling to (k nodes, all open on the way).
                if ((_flags[i] & 8) != 0 && _rules.JumpHeight > 0)
                {
                    int most = _rules.JumpHeight / Math.Max(1, _rules.Node);
                    for (int k = 1; k <= most && r - k >= 0; k++)
                    {
                        int j = i - k * _cols;
                        if ((_flags[j] & 1) == 0) break;
                        if (k >= 2 && (_flags[j] & 2) != 0) Visit(i, c, r - k, k);
                    }
                }
                // A step up and over (the lip of a ledge): the space straight above must be open too.
                if (r > 0 && (_flags[i - _cols] & 1) != 0)
                {
                    if (c > 0 && (_flags[i - _cols - 1] & 2) != 0) Visit(i, c - 1, r - 1);
                    if (c < _cols - 1 && (_flags[i - _cols + 1] & 2) != 0) Visit(i, c + 1, r - 1);
                }
            }
            return true;
        }

        private void Visit(int from, int c, int r, int cost = 1)
        {
            if (c < 0 || r < 0 || c >= _cols || r >= _rows) return;
            int i = r * _cols + c;
            if ((_flags[i] & 1) == 0 || (_flags[i] & 4) != 0) return;
            int d = _dist[from] + cost;
            if (_dist[i] >= 0 && _dist[i] <= d) return; // leaps cost more than one step: keep the shortest, re-queue if improved
            _dist[i] = d;
            _parent[i] = from;
            _queue.Enqueue(i);
        }

        /// <summary>Body top-left of a node.</summary>
        public Point NodePosition(int index) => new Point(_origin.X + (index % _cols) * _rules.Node, _origin.Y + (index / _cols) * _rules.Node);

        private Vector2 NodeCenter(int index)
        {
            var p = NodePosition(index);
            return new Vector2(p.X + _rules.BodyWidth / 2f, p.Y + _rules.BodyHeight / 2f);
        }

        /// <summary>True if the node is reachable and supported (somewhere the body can stop).</summary>
        public bool IsReachedStand(int index) => index >= 0 && index < _cols * _rows && _dist[index] >= 0 && (_flags[index] & 2) != 0;

        /// <summary>
        /// The route to the reached node whose body centre is nearest <paramref name="goalCenter"/> (within
        /// <paramref name="maxMiss"/> px), as body top-lefts after the agent's start node (empty = already there).
        /// Length in px = <c>route.Count * Rules.Node</c>.
        /// </summary>
        public bool TryRouteTo(Vector2 goalCenter, float maxMiss, List<Point> route)
        {
            route.Clear();
            if (_start < 0) return false;
            int goal = -1;
            float best = maxMiss * maxMiss;
            for (int i = 0; i < _cols * _rows; i++)
            {
                if (_dist[i] < 0) continue;
                float d = Vector2.DistanceSquared(NodeCenter(i), goalCenter);
                if (d < best || (goal >= 0 && d == best && _dist[i] < _dist[goal])) { best = d; goal = i; }
            }
            if (goal < 0) return false;
            Trace(goal, route);
            return true;
        }

        /// <summary>
        /// An escape route, routed around the avoided circle given to <see cref="Build{TGrid}"/>. Without
        /// <paramref name="threatField"/>: to the stand-able node farthest (straight line) from the threat, less a little
        /// for a long way round. With it (a field built from the threat's position with the threat's own rules): to the
        /// node the agent reaches soonest compared with the threat (its steps there minus ours; a node the threat cannot
        /// reach at all counts as <paramref name="unreachable"/> px; a spot up to <paramref name="threatReachUp"/> px above
        /// where the threat can stand counts as reached: it jumps and swings), so a wall the threat cannot climb or a loop
        /// beats a dead end. False when nothing is meaningfully safer than where the agent stands (cornered).
        /// </summary>
        public bool TryFleeFrom(Vector2 threatCenter, List<Point> route, PixelNavField threatField = null, float unreachable = 400f, int threatReachUp = 0)
        {
            route.Clear();
            if (_start < 0) return false;
            int goal = -1;
            float best;
            if (threatField == null)
            {
                best = Vector2.Distance(NodeCenter(_start), threatCenter) + _rules.Node * 4;
                for (int i = 0; i < _cols * _rows; i++)
                {
                    if (_dist[i] < 0 || (_flags[i] & 2) == 0) continue;
                    float score = Vector2.Distance(NodeCenter(i), threatCenter) - 0.15f * _dist[i] * _rules.Node;
                    if (score > best) { best = score; goal = i; }
                }
            }
            else
            {
                best = Safety(_start, threatField, threatCenter, unreachable, threatReachUp) + _rules.Node * 6;
                for (int i = 0; i < _cols * _rows; i++)
                {
                    if (_dist[i] < 0 || (_flags[i] & 2) == 0) continue;
                    float score = Safety(i, threatField, threatCenter, unreachable, threatReachUp);
                    if (score > best) { best = score; goal = i; }
                }
            }
            if (goal < 0) return false;
            Trace(goal, route);
            return true;
        }

        /// <summary>How much sooner (px) the agent gets to node <paramref name="i"/> than the threat, plus a little straight-line distance.</summary>
        private float Safety(int i, PixelNavField threatField, Vector2 threatCenter, float unreachable, int reachUp)
        {
            int theirs = threatField.StepsAtPosition(NodePosition(i), reachUp);
            float far = Vector2.Distance(NodeCenter(i), threatCenter);
            // Somewhere the threat cannot go at all: as far into it as is cheap (not just its doorstep).
            if (theirs < 0) return unreachable + far - 0.5f * _dist[i] * _rules.Node;
            return Math.Min(unreachable, theirs * threatField._rules.Node) - _dist[i] * _rules.Node + 0.25f * far;
        }

        /// <summary>Route steps from this field's start to the node nearest a body top-left (-1 = outside or not reached).
        /// <paramref name="reachUp"/>: also count nodes up to that many px lower (a body standing there can reach up to it).</summary>
        public int StepsAtPosition(Point topLeft, int reachUp = 0)
        {
            int n = Math.Max(1, _rules.Node);
            int c = (int)MathF.Round((topLeft.X - _origin.X) / (float)n), r = (int)MathF.Round((topLeft.Y - _origin.Y) / (float)n);
            int best = -1;
            int below = 1 + Math.Max(0, reachUp) / n;
            for (int dr = -1; dr <= below; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int cc = c + dc, rr = r + dr;
                    if (cc < 0 || rr < 0 || cc >= _cols || rr >= _rows) continue;
                    int d = _dist[rr * _cols + cc];
                    if (d >= 0 && (best < 0 || d < best)) best = d;
                }
            return best;
        }

        /// <summary>Route length in nodes from the agent to the reached node nearest <paramref name="point"/> (-1 = none within <paramref name="maxMiss"/>).</summary>
        public int StepsTo(Vector2 point, float maxMiss)
        {
            int best = -1;
            float bestD = maxMiss * maxMiss;
            for (int i = 0; i < _cols * _rows; i++)
            {
                if (_dist[i] < 0) continue;
                float d = Vector2.DistanceSquared(NodeCenter(i), point);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best < 0 ? -1 : _dist[best];
        }

        private void Trace(int goal, List<Point> route)
        {
            for (int i = goal; i >= 0 && i != _start; i = _parent[i]) route.Add(NodePosition(i));
            route.Reverse();
        }

        // ---------- solid counts ----------

        private void BuildSums<TGrid>(in TGrid grid, int n) where TGrid : struct, IPixelSolidGrid
        {
            int pad = _rules.Reach + 1;
            _sumOrigin = new Point(_origin.X - pad, _origin.Y - pad);
            _sumW = _cols * n + _rules.BodyWidth + pad * 2;
            _sumH = _rows * n + _rules.BodyHeight + pad * 2;
            int size = (_sumW + 1) * (_sumH + 1);
            if (_sum.Length < size) _sum = new int[size];
            int stride = _sumW + 1;
            for (int x = 0; x <= _sumW; x++) _sum[x] = 0;
            for (int y = 1; y <= _sumH; y++)
            {
                int row = 0;
                _sum[y * stride] = 0;
                for (int x = 1; x <= _sumW; x++)
                {
                    if (grid.IsSolid(_sumOrigin.X + x - 1, _sumOrigin.Y + y - 1)) row++;
                    _sum[y * stride + x] = _sum[(y - 1) * stride + x] + row;
                }
            }
        }

        /// <summary>Solid pixels in the w x h box at world (x, y); outside the summed area counts as solid.</summary>
        private int Solid(int x, int y, int w, int h)
        {
            int x0 = x - _sumOrigin.X, y0 = y - _sumOrigin.Y;
            if (w <= 0 || h <= 0) return 0;
            if (x0 < 0 || y0 < 0 || x0 + w > _sumW || y0 + h > _sumH) return w * h;
            int stride = _sumW + 1;
            return _sum[(y0 + h) * stride + x0 + w] - _sum[y0 * stride + x0 + w] - _sum[(y0 + h) * stride + x0] + _sum[y0 * stride + x0];
        }
    }
}
