using System.Collections.Generic;

namespace ApproxShortestPath
{
    public class Graph
    {
        private readonly Dictionary<int, List<int>> _adjacency = new Dictionary<int, List<int>>();

        public void AddEdge(int u, int v)
        {
            if (!_adjacency.TryGetValue(u, out var listU))
            {
                listU = new List<int>();
                _adjacency[u] = listU;
            }
            if (!_adjacency.TryGetValue(v, out var listV))
            {
                listV = new List<int>();
                _adjacency[v] = listV;
            }
            if (!listU.Contains(v)) listU.Add(v);
            if (!listV.Contains(u)) listV.Add(u);
        }

        public IEnumerable<int> Nodes => _adjacency.Keys;

        public IReadOnlyList<int> GetNeighbors(int node)
        {
            return _adjacency.TryGetValue(node, out var list) ? list : System.Array.Empty<int>();
        }

        public bool ContainsNode(int node) => _adjacency.ContainsKey(node);
    }

    public struct ApproximationResult
    {
        public int EstimatedDistance { get; init; }
        public List<int> Path { get; init; }
    }
}
