using System;
using System.Collections.Generic;
using System.Linq;

namespace GraphOptimization
{
    // Represents a node in the computation graph.
    public sealed class Node
    {
        public int Id { get; }
        public int ComputeCost { get; set; }

        public Node(int id, int computeCost)
        {
            if (computeCost < 0) throw new ArgumentOutOfRangeException(nameof(computeCost));
            Id = id;
            ComputeCost = computeCost;
        }
    }

    // Represents a directed edge with communication cost.
    public sealed class Edge
    {
        public int From { get; set; }
        public int To { get; set; }
        public int CommCost { get; set; }

        public Edge(int from, int to, int commCost)
        {
            if (commCost < 0) throw new ArgumentOutOfRangeException(nameof(commCost));
            From = from;
            To = to;
            CommCost = commCost;
        }
    }

    // Core graph implementation with optimization utilities.
    public sealed class Graph
    {
        private readonly Dictionary<int, Node> _nodes = new Dictionary<int, Node>();
        private readonly List<Edge> _edges = new List<Edge>();

        // Adds a node; throws if id already exists.
        public void AddNode(int id, int computeCost)
        {
            if (_nodes.ContainsKey(id))
                throw new InvalidOperationException($"Node with id {id} already exists.");
            _nodes[id] = new Node(id, computeCost);
        }

        // Adds a directed edge; throws if nodes are missing or creates a self‑loop.
        public void AddEdge(int from, int to, int commCost)
        {
            if (!_nodes.ContainsKey(from))
                throw new InvalidOperationException($"Source node {from} does not exist.");
            if (!_nodes.ContainsKey(to))
                throw new InvalidOperationException($"Target node {to} does not exist.");
            if (from == to)
                throw new InvalidOperationException("Self‑loops are not allowed.");
            _edges.Add(new Edge(from, to, commCost));
        }

        // Returns a topological ordering of node ids; throws if a cycle exists.
        public IList<int> TopologicalSort()
        {
            var indegree = new Dictionary<int, int>();
            foreach (var n in _nodes.Keys) indegree[n] = 0;
            foreach (var e in _edges) indegree[e.To]++;

            var queue = new Queue<int>(indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key));
            var result = new List<int>();

            while (queue.Count > 0)
            {
                int v = queue.Dequeue();
                result.Add(v);
                foreach (var e in _edges.Where(e => e.From == v))
                {
                    indegree[e.To]--;
                    if (indegree[e.To] == 0) queue.Enqueue(e.To);
                }
            }

            if (result.Count != _nodes.Count)
                throw new InvalidOperationException("Graph contains a cycle; topological sort impossible.");

            return result;
        }

        // Computes the length (cost) of the critical path (longest weighted path).
        public long CriticalPathLength()
        {
            var order = TopologicalSort(); // will throw if cyclic
            var longest = new Dictionary<int, long>();
            foreach (var id in order) longest[id] = _nodes[id].ComputeCost;

            foreach (var v in order)
            {
                foreach (var e in _edges.Where(e => e.From == v))
                {
                    long candidate = longest[v] + e.CommCost + _nodes[e.To].ComputeCost;
                    if (candidate > longest[e.To])
                        longest[e.To] = candidate;
                }
            }

            return longest.Values.Max();
        }

        // Merges a set of nodes into a single node. Returns the new node id.
        // The merged set must be non‑empty and all ids must exist.
        public int FuseNodes(ICollection<int> nodeIds)
        {
            if (nodeIds == null || nodeIds.Count == 0)
                throw new ArgumentException("nodeIds must contain at least one element.", nameof(nodeIds));

            foreach (int id in nodeIds)
                if (!_nodes.ContainsKey(id))
                    throw new InvalidOperationException($"Node {id} does not exist.");

            // Generate new id.
            int newId = _nodes.Keys.Max() + 1;
            int aggregatedCost = nodeIds.Sum(id => _nodes[id].ComputeCost);
            var newNode = new Node(newId, aggregatedCost);
            _nodes[newId] = newNode;

            // Redirect edges.
            var newEdges = new List<Edge>();
            foreach (var e in _edges)
            {
                bool fromIn = nodeIds.Contains(e.From);
                bool toIn = nodeIds.Contains(e.To);

                if (fromIn && toIn)
                {
                    // Internal edge – discard.
                    continue;
                }

                int newFrom = fromIn ? newId : e.From;
                int newTo = toIn ? newId : e.To;
                newEdges.Add(new Edge(newFrom, newTo, e.CommCost));
            }

            // Remove old nodes and replace edge list.
            foreach (int id in nodeIds) _nodes.Remove(id);
            _edges.Clear();
            _edges.AddRange(newEdges);

            return newId;
        }

        // Helper for unit tests: expose node count.
        public int NodeCount => _nodes.Count;

        // Helper for unit tests: expose edge count.
        public int EdgeCount => _edges.Count;

        // Retrieves compute cost of a node (throws if missing).
        public int GetComputeCost(int nodeId) => _nodes.TryGetValue(nodeId, out var n) ? n.ComputeCost : throw new InvalidOperationException();

        // Retrieves a copy of edges for inspection.
        public IReadOnlyList<Edge> Edges => _edges.AsReadOnly();
    }
}
