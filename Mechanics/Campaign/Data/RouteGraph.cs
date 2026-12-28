using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Campaign.Data
{
    /// <summary>A node of a <see cref="RouteGraph"/>: a mission (or level) id, its group (act) and where it sits on a map.</summary>
    public sealed class RouteNode
    {
        public string Id { get; init; }
        /// <summary>Group the node belongs to (an act); a route map shows one group per page.</summary>
        public int Group { get; init; }
        /// <summary>Map position: column left to right, row top to bottom (row 0 = the main line).</summary>
        public int Column { get; init; }
        public int Row { get; init; }
        /// <summary>Off the main line: reached only through a secret edge (or an explicit unlock).</summary>
        public bool Secret { get; init; }
        public override string ToString() => Id;
    }

    /// <summary>
    /// A path between two nodes. A plain edge is always open; a secret edge opens once its <see cref="Key"/> is
    /// discovered. <see cref="Replaces"/> names the plain successor this edge takes the place of (for maps and pacing).
    /// </summary>
    public sealed class RouteEdge
    {
        public string From { get; init; }
        public string To { get; init; }
        /// <summary>Discovery key that opens this edge; null or empty = always open.</summary>
        public string Key { get; init; }
        /// <summary>The node the secret edge replaces on this path (null = an extra stop).</summary>
        public string Replaces { get; init; }
        public bool IsSecret => !string.IsNullOrEmpty(Key);
        public override string ToString() => IsSecret ? $"{From} -[{Key}]-> {To}" : $"{From} -> {To}";
    }

    /// <summary>
    /// A campaign as a small directed graph (Star Fox style route map): plain edges form the main line, secret edges open
    /// when a key is discovered. Pure data and queries; no game references. The first node is the start.
    /// </summary>
    public sealed class RouteGraph
    {
        public IReadOnlyList<RouteNode> Nodes { get; }
        public IReadOnlyList<RouteEdge> Edges { get; }
        public string Start => Nodes.Count > 0 ? Nodes[0].Id : null;

        public RouteGraph(IEnumerable<RouteNode> nodes, IEnumerable<RouteEdge> edges)
        {
            Nodes = (nodes ?? Enumerable.Empty<RouteNode>()).ToList();
            Edges = (edges ?? Enumerable.Empty<RouteEdge>()).ToList();
        }

        public RouteNode Node(string id) => Nodes.FirstOrDefault(n => n.Id == id);
        public bool Contains(string id) => Node(id) != null;
        public IEnumerable<RouteEdge> Outgoing(string id) => Edges.Where(e => e.From == id);
        public IEnumerable<RouteEdge> Incoming(string id) => Edges.Where(e => e.To == id);
        public IEnumerable<RouteNode> InGroup(int group) => Nodes.Where(n => n.Group == group);
        public IEnumerable<int> Groups => Nodes.Select(n => n.Group).Distinct().OrderBy(g => g);

        /// <summary>Open = plain, or secret with its key in <paramref name="discovered"/>.</summary>
        public static bool IsOpen(RouteEdge edge, Func<string, bool> discovered) =>
            !edge.IsSecret || (discovered != null && discovered(edge.Key));

        /// <summary>
        /// Where to go after <paramref name="id"/>: an open secret edge wins over the plain one (Star Fox: earning the
        /// secret takes you down it), unless <paramref name="preferSecret"/> is false. Null at the end of the graph.
        /// </summary>
        public string Next(string id, Func<string, bool> discovered, bool preferSecret = true)
        {
            var open = Outgoing(id).Where(e => IsOpen(e, discovered)).ToList();
            if (open.Count == 0) return null;
            var secret = open.FirstOrDefault(e => e.IsSecret);
            if (preferSecret && secret != null) return secret.To;
            return (open.FirstOrDefault(e => !e.IsSecret) ?? open[0]).To;
        }

        /// <summary>Nodes reachable from the start through open edges (with every key: <paramref name="discovered"/> = _ => true).</summary>
        public HashSet<string> Reachable(Func<string, bool> discovered)
        {
            var seen = new HashSet<string>();
            if (Start == null) return seen;
            var queue = new Queue<string>();
            queue.Enqueue(Start);
            seen.Add(Start);
            while (queue.Count > 0)
            {
                string at = queue.Dequeue();
                foreach (var edge in Outgoing(at))
                    if (IsOpen(edge, discovered) && seen.Add(edge.To)) queue.Enqueue(edge.To);
            }
            return seen;
        }

        /// <summary>Nodes with no way out (the ends of the campaign).</summary>
        public IEnumerable<RouteNode> Ends => Nodes.Where(n => !Outgoing(n.Id).Any());

        /// <summary>The main line: the start, then plain edges only, until the end (every key closed).</summary>
        public List<string> MainLine()
        {
            var line = new List<string>();
            string at = Start;
            var guard = new HashSet<string>();
            while (at != null && guard.Add(at))
            {
                line.Add(at);
                at = Next(at, _ => false, preferSecret: false);
            }
            return line;
        }

        /// <summary>Problems in the data (unknown ids, duplicate nodes, unreachable nodes, dead ends that are not the end, cycles). Empty = valid.</summary>
        public List<string> Validate(IEnumerable<string> allowedEnds = null)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            foreach (var n in Nodes) if (string.IsNullOrEmpty(n.Id) || !ids.Add(n.Id)) problems.Add($"duplicate or empty node '{n.Id}'");
            foreach (var e in Edges)
            {
                if (!ids.Contains(e.From)) problems.Add($"edge from unknown node '{e.From}'");
                if (!ids.Contains(e.To)) problems.Add($"edge to unknown node '{e.To}'");
                if (!string.IsNullOrEmpty(e.Replaces) && !ids.Contains(e.Replaces)) problems.Add($"edge replaces unknown node '{e.Replaces}'");
            }
            var reachable = Reachable(_ => true);
            foreach (var n in Nodes) if (!reachable.Contains(n.Id)) problems.Add($"node '{n.Id}' cannot be reached");
            var ends = new HashSet<string>(allowedEnds ?? Ends.Select(n => n.Id));
            foreach (var n in Nodes) if (!Outgoing(n.Id).Any() && !ends.Contains(n.Id)) problems.Add($"dead end at '{n.Id}'");
            if (HasCycle()) problems.Add("the graph has a cycle");
            return problems;
        }

        private bool HasCycle()
        {
            var state = new Dictionary<string, int>();
            bool Visit(string id)
            {
                if (state.TryGetValue(id, out int s)) return s == 1;
                state[id] = 1;
                foreach (var e in Outgoing(id)) if (Visit(e.To)) return true;
                state[id] = 2;
                return false;
            }
            return Nodes.Any(n => Visit(n.Id));
        }
    }
}
