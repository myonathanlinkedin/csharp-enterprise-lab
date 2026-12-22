using System;
using System.Collections.Generic;

namespace ParallelPrivacyShortestPath
{
    // Simple immutable edge representation
    public sealed record Edge(int From, int To, long Weight);

    // Directed weighted graph
    public sealed class Graph
    {
        private readonly List<Edge> _edges = new();
        public IReadOnlyList<Edge> Edges => _edges;
        public int VertexCount { get; }

        public Graph(int vertexCount)
        {
            if (vertexCount <= 0)
                throw new ArgumentException("Vertex count must be positive.", nameof(vertexCount));
            VertexCount = vertexCount;
        }

        public void AddEdge(int from, int to, long weight)
        {
            if (from < 0 || from >= VertexCount)
                throw new ArgumentOutOfRangeException(nameof(from));
            if (to < 0 || to >= VertexCount)
                throw new ArgumentOutOfRangeException(nameof(to));
            _edges.Add(new Edge(from, to, weight));
        }
    }

    // Result of shortest‑path computation
    public sealed class ShortestPathResult
    {
        public long[] Distances { get; }
        public int[] Predecessors { get; }

        public ShortestPathResult(long[] distances, int[] predecessors)
        {
            Distances = distances ?? throw new ArgumentNullException(nameof(distances));
            Predecessors = predecessors ?? throw new ArgumentNullException(nameof(predecessors));
        }
    }

    // Helper for privacy‑preserving computation via vertex permutation
    public sealed class PermutedGraph
    {
        public Graph Permuted { get; }
        public int[] Permutation { get; }
        public int[] InversePermutation { get; }

        public PermutedGraph(Graph original, int seed = 42)
        {
            if (original == null) throw new ArgumentNullException(nameof(original));
            var rnd = new Random(seed);
            int n = original.VertexCount;
            Permutation = new int[n];
            InversePermutation = new int[n];
            var indices = new List<int>(n);
            for (int i = 0; i < n; i++) indices.Add(i);
            // Fisher‑Yates shuffle
            for (int i = n - 1; i >= 0; i--)
            {
                int j = rnd.Next(i + 1);
                int tmp = indices[i];
                indices[i] = indices[j];
                indices[j] = tmp;
            }
            for (int i = 0; i < n; i++)
            {
                Permutation[i] = indices[i];
                InversePermutation[Permutation[i]] = i;
            }

            Permuted = new Graph(n);
            foreach (var e in original.Edges)
            {
                int pFrom = Permutation[e.From];
                int pTo = Permutation[e.To];
                Permuted.AddEdge(pFrom, pTo, e.Weight);
            }
        }
    }
}
