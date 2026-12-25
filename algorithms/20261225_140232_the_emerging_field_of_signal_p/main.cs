using System;
using System.Diagnostics;

namespace GraphSignalProcessing
{
    internal static class Program
    {
        private static void Main()
        {
            // Unit Test 1: Laplacian of a 3‑node path graph
            var pathGraph = new Graph(3);
            pathGraph.AddEdge(0, 1);
            pathGraph.AddEdge(1, 2);

            double[,] L = GraphEngine.ComputeLaplacian(pathGraph);
            double[,] expectedL = new double[,]
            {
                { 1, -1,  0 },
                { -1, 2, -1 },
                { 0, -1,  1 }
            };
            Debug.Assert(AreMatricesEqual(L, expectedL), "Laplacian matrix mismatch.");

            // Unit Test 2: Eigen‑decomposition of the Laplacian
            var eig = GraphEngine.JacobiEigenDecomposition(L);
            double[] expectedVals = new double[] { 0.0, 1.0, 3.0 };
            Array.Sort(eig.EigenValues);
            Array.Sort(expectedVals);
            Debug.Assert(GraphEngine.AreClose(eig.EigenValues, expectedVals, 1e-6), "Eigenvalues incorrect.");

            // Verify orthonormality of eigenvectors (UᵀU ≈ I)
            Debug.Assert(CheckOrthonormal(eig.EigenVectors, 1e-6), "Eigenvectors are not orthonormal.");

            // Unit Test 3: Graph Fourier Transform round‑trip
            var signal = new GraphSignal(new double[] { 1.0, 2.0, 3.0 });
            double[] spectral = GraphEngine.GraphFourierTransform(signal, eig);
            double[] reconstructed = GraphEngine.InverseGraphFourierTransform(spectral, eig);
            Debug.Assert(GraphEngine.AreClose(signal.Values, reconstructed, 1e-6), "GFT round‑trip failed.");

            // Edge‑case: single‑vertex graph
            var single = new Graph(1);
            double[,] Lsingle = GraphEngine.ComputeLaplacian(single);
            Debug.Assert(Lsingle[0, 0] == 0.0, "Single vertex Laplacian should be zero.");

            var eigSingle = GraphEngine.JacobiEigenDecomposition(Lsingle);
            Debug.Assert(eigSingle.EigenValues.Length == 1 && Math.Abs(eigSingle.EigenValues[0]) < 1e-12, "Single vertex eigenvalue should be zero.");

            Console.WriteLine("All unit tests passed.");
        }

        private static bool AreMatricesEqual(double[,] a, double[,] b, double eps = 1e-12)
        {
            int rows = a.GetLength(0);
            int cols = a.GetLength(1);
            if (rows != b.GetLength(0) || cols != b.GetLength(1))
                return false;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    if (Math.Abs(a[i, j] - b[i, j]) > eps)
                        return false;
            return true;
        }

        private static bool CheckOrthonormal(double[,] U, double eps = 1e-8)
        {
            int n = U.GetLength(0);
            // Compute UᵀU
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    double dot = 0.0;
                    for (int k = 0; k < n; k++)
                        dot += U[k, i] * U[k, j];
                    if (i == j)
                    {
                        if (Math.Abs(dot - 1.0) > eps) return false;
                    }
                    else
                    {
                        if (Math.Abs(dot) > eps) return false;
                    }
                }
            }
            return true;
        }
    }
}
