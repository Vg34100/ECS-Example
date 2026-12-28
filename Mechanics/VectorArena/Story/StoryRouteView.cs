using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Data;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    public enum RouteNodeState { Hidden, Hinted, Locked, Open, Completed }
    public enum RouteEdgeState { Hidden, Hinted, Locked, Open, Played }

    /// <summary>One node as the ROUTE MAP shows it.</summary>
    public readonly struct RouteMapNode
    {
        public readonly string Id;
        public readonly int Index, Column, Row;
        public readonly bool Secret;
        public readonly RouteNodeState State;
        public RouteMapNode(string id, int index, int column, int row, bool secret, RouteNodeState state) { Id = id; Index = index; Column = column; Row = row; Secret = secret; State = state; }
        public bool Visible => State != RouteNodeState.Hidden;
        /// <summary>Flyable from the map (open or cleared).</summary>
        public bool Launchable => State == RouteNodeState.Open || State == RouteNodeState.Completed;
    }

    public readonly struct RouteMapEdge
    {
        public readonly string From, To;
        public readonly bool Secret;
        public readonly RouteEdgeState State;
        public RouteMapEdge(string from, string to, bool secret, RouteEdgeState state) { From = from; To = to; Secret = secret; State = state; }
    }

    /// <summary>
    /// The ROUTE MAP's model for one act (screen 27): what each node and line looks like from the save. Main-line nodes
    /// are always on the map (locked ones show no name); a secret node is hidden until its trigger has been seen
    /// (then a faint dotted line and a "?"), and shown in full once it is open. Pure: tests read it without a GPU.
    /// </summary>
    public static class StoryRouteView
    {
        public static RouteMapNode[] Nodes(VectorStorySaveData save, StoryCampaign campaign, int act)
        {
            var graph = campaign.Graph;
            return graph.InGroup(act).Select(n =>
            {
                int index = campaign.IndexOf(n.Id);
                return new RouteMapNode(n.Id, index, n.Column, n.Row, n.Secret, NodeState(save, campaign, n, index));
            }).OrderBy(n => n.Column).ThenBy(n => n.Row).ToArray();
        }

        public static RouteNodeState NodeState(VectorStorySaveData save, StoryCampaign campaign, RouteNode node, int index)
        {
            if (index < 0) return RouteNodeState.Hidden;
            if (StoryProgress.IsCompleted(save, campaign, index)) return RouteNodeState.Completed;
            if (StoryProgress.IsUnlocked(save, campaign, index)) return RouteNodeState.Open;
            if (!node.Secret) return RouteNodeState.Locked;
            // A secret node shows as a "?" once any trigger leading to it has been seen.
            return campaign.Graph.Incoming(node.Id).Any(e => e.IsSecret && StoryProgress.IsSeenNear(save, e.Key)) ? RouteNodeState.Hinted : RouteNodeState.Hidden;
        }

        /// <summary>Lines starting in this act (cross-act lines are left out: each act is its own page).</summary>
        public static RouteMapEdge[] Edges(VectorStorySaveData save, StoryCampaign campaign, int act)
        {
            var graph = campaign.Graph;
            var nodes = Nodes(save, campaign, act).ToDictionary(n => n.Id);
            var edges = new List<RouteMapEdge>();
            foreach (var node in nodes.Values)
                foreach (var edge in graph.Outgoing(node.Id))
                {
                    if (!nodes.TryGetValue(edge.To, out var to)) continue;
                    edges.Add(new RouteMapEdge(edge.From, edge.To, edge.IsSecret, EdgeState(save, campaign, edge, node, to)));
                }
            return edges.ToArray();
        }

        public static RouteEdgeState EdgeState(VectorStorySaveData save, StoryCampaign campaign, RouteEdge edge, RouteMapNode from, RouteMapNode to)
        {
            if (!from.Visible || !to.Visible) return RouteEdgeState.Hidden;
            bool open = RouteGraph.IsOpen(edge, k => StoryProgress.IsDiscovered(save, k));
            if (edge.IsSecret && !open) return StoryProgress.IsSeenNear(save, edge.Key) ? RouteEdgeState.Hinted : RouteEdgeState.Hidden;
            if (from.State != RouteNodeState.Completed) return RouteEdgeState.Locked;
            // Played: flown both ends, and this was the way taken (or no way was recorded, e.g. very old saves).
            var record = StoryProgress.Find(save, edge.From);
            if (to.State == RouteNodeState.Completed && (string.IsNullOrEmpty(record?.NextTaken) || record.NextTaken == edge.To)) return RouteEdgeState.Played;
            return to.Launchable ? RouteEdgeState.Open : RouteEdgeState.Locked;
        }

        /// <summary>
        /// Cursor move on the map: left/right step along the columns (picking the closest row), up/down switch rows in
        /// the same column. Returns the new node id, or null when there is nothing that way (the caller may then change act).
        /// </summary>
        public static string Move(RouteMapNode[] nodes, string current, int dx, int dy)
        {
            var visible = nodes.Where(n => n.Visible).ToArray();
            if (visible.Length == 0) return null;
            var at = visible.FirstOrDefault(n => n.Id == current);
            if (at.Id == null) return visible[0].Id;
            if (dy != 0)
            {
                var sameColumn = visible.Where(n => n.Column == at.Column && Math.Sign(n.Row - at.Row) == Math.Sign(dy)).OrderBy(n => Math.Abs(n.Row - at.Row)).ToArray();
                if (sameColumn.Length > 0) return sameColumn[0].Id;
                // No node straight above/below: the closest node in that direction in a neighboring column.
                var near = visible.Where(n => Math.Sign(n.Row - at.Row) == Math.Sign(dy)).OrderBy(n => Math.Abs(n.Column - at.Column)).ThenBy(n => Math.Abs(n.Row - at.Row)).ToArray();
                return near.Length > 0 ? near[0].Id : null;
            }
            if (dx != 0)
            {
                var ahead = visible.Where(n => Math.Sign(n.Column - at.Column) == Math.Sign(dx)).ToArray();
                if (ahead.Length == 0) return null;
                int column = dx > 0 ? ahead.Min(n => n.Column) : ahead.Max(n => n.Column);
                return ahead.Where(n => n.Column == column).OrderBy(n => Math.Abs(n.Row - at.Row)).ThenBy(n => n.Row).First().Id;
            }
            return current;
        }

        // ---------------- layout (1280x720 menu space) ----------------

        public static readonly Rectangle MapArea = new(70, 150, 1140, 300);
        public const int NodeHalf = 30;

        public static int MaxColumn(RouteMapNode[] nodes) => nodes.Length == 0 ? 0 : nodes.Max(n => n.Column);

        public static Vector2 NodeCenter(RouteMapNode node, int maxColumn)
        {
            float step = (MapArea.Width - 2 * 70f) / Math.Max(1, maxColumn);
            return new Vector2(MapArea.X + 70f + node.Column * step, MapArea.Y + 90f + node.Row * 150f);
        }

        public static Rectangle NodeRect(RouteMapNode node, int maxColumn)
        {
            var c = NodeCenter(node, maxColumn);
            return new Rectangle((int)c.X - NodeHalf, (int)c.Y - NodeHalf, NodeHalf * 2, NodeHalf * 2);
        }

        /// <summary>Visible node under a menu-space point (null if none).</summary>
        public static string NodeAt(RouteMapNode[] nodes, Point point)
        {
            int max = MaxColumn(nodes);
            foreach (var node in nodes)
                if (node.Visible && NodeRect(node, max).Contains(point)) return node.Id;
            return null;
        }

        public static readonly Rectangle DetailPanel = new(70, 486, 1140, 150);
        public static Rectangle ActArrow(int direction) => new(640 + direction * 330 - 22, 70, 44, 40);
        /// <summary>Corner button that opens the plain mission list (screen 20).</summary>
        public static readonly Rectangle ListButton = new(1050, 74, 160, 34);
    }
}
