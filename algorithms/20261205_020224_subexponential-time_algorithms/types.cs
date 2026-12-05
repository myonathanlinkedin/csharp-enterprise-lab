using System;
using System.Collections.Generic;

namespace SubexpAlgorithms
{
    // Set Cover problem definition
    public sealed class SetCoverProblem
    {
        public HashSet<int> Universe { get; }
        public List<HashSet<int>> Subsets { get; }
        public int MaxSets { get; }

        public SetCoverProblem(IEnumerable<int> universe, IEnumerable<HashSet<int>> subsets, int maxSets)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            if (subsets == null) throw new ArgumentNullException(nameof(subsets));
            if (maxSets < 0) throw new ArgumentOutOfRangeException(nameof(maxSets));

            Universe = new HashSet<int>(universe);
            Subsets = new List<HashSet<int>>(subsets);
            MaxSets = maxSets;
        }
    }

    // Result of a Set Cover computation
    public sealed class SetCoverResult
    {
        public bool IsCover { get; }
        public List<int> ChosenSubsetIndices { get; }

        public SetCoverResult(bool isCover, List<int> chosenSubsetIndices)
        {
            IsCover = isCover;
            ChosenSubsetIndices = chosenSubsetIndices ?? new List<int>();
        }
    }

    // Simple undirected graph representation
    public sealed class Graph
    {
        public int VertexCount { get; }
        public List<int>[] Adj { get; }

        public Graph(int vertexCount)
        {
            if (vertexCount < 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
            VertexCount = vertexCount;
            Adj = new List<int>[vertexCount];
            for (int i = 0; i < vertexCount; i++)
                Adj[i] = new List<int>();
        }

        public void AddEdge(int u, int v)
        {
            if (u < 0 || u >= VertexCount) throw new ArgumentOutOfRangeException(nameof(u));
            if (v < 0 || v >= VertexCount) throw new ArgumentOutOfRangeException(nameof(v));
            if (u == v) throw new ArgumentException("No loops allowed.");
            Adj[u].Add(v);
            Adj[v].Add(u);
        }
    }

    // Result of Hamiltonian cycle detection
    public sealed class HamiltonianResult
    {
        public bool Exists { get; }
        public List<int> Cycle { get; }

        public HamiltonianResult(bool exists, List<int> cycle)
        {
            Exists = exists;
            Cycle = cycle ?? new List<int>();
        }
    }
}
