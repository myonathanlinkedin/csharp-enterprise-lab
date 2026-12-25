using System;
using System.Collections.Generic;

namespace GraphSignalProcessing
{
    // Simple undirected graph represented by adjacency list
    public sealed class Graph
    {
        public int VertexCount { get; }
        private readonly List<(int, int)> _edges = new List<(int, int)>();

        public Graph(int vertexCount)
        {
            if (vertexCount <= 0)
                throw new ArgumentException("Vertex count must be positive.", nameof(vertexCount));
            VertexCount = vertexCount;
        }

        public void AddEdge(int u, int v)
        {
            if (u < 0 || u >= VertexCount || v < 0 || v >= VertexCount)
                throw new ArgumentOutOfRangeException("Edge vertices must be within graph bounds.");
            if (u == v)
                throw new ArgumentException("Self‑loops are not supported.");
            _edges.Add((u, v));
            _edges.Add((v, u)); // undirected
        }

        public IEnumerable<(int, int)> Edges => _edges;
    }

    // A signal defined on the vertices of a graph
    public sealed class GraphSignal
    {
        public double[] Values { get; }

        public GraphSignal(double[] values)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
        }

        public int Length => Values.Length;
    }

    // Result of eigen‑decomposition: eigenvalues and orthonormal eigenvectors (columns)
    public sealed class EigenDecomposition
    {
        public double[] EigenValues { get; }
        public double[,] EigenVectors { get; } // column‑wise eigenvectors

        public EigenDecomposition(double[] eigenValues, double[,] eigenVectors)
        {
            EigenValues = eigenValues ?? throw new ArgumentNullException(nameof(eigenValues));
            EigenVectors = eigenVectors ?? throw new ArgumentNullException(nameof(eigenVectors));
        }
    }
}
