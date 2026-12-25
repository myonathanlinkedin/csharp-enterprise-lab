using System;
using System.Diagnostics;

namespace GraphSignalProcessing
{
    public static class GraphEngine
    {
        // Compute the combinatorial Laplacian L = D - A
        public static double[,] ComputeLaplacian(Graph graph)
        {
            int n = graph.VertexCount;
            var L = new double[n, n];
            var degree = new int[n];

            foreach (var (u, v) in graph.Edges)
            {
                degree[u]++;
                L[u, v] = -1.0;
            }

            for (int i = 0; i < n; i++)
                L[i, i] = degree[i];

            return L;
        }

        // Jacobi eigenvalue algorithm for symmetric matrices
        public static EigenDecomposition JacobiEigenDecomposition(double[,] A, double tolerance = 1e-10, int maxIterations = 100)
        {
            int n = A.GetLength(0);
            Debug.Assert(A.GetLength(1) == n, "Matrix must be square.");

            // Initialize eigenvectors as identity
            var V = new double[n, n];
            for (int i = 0; i < n; i++)
                V[i, i] = 1.0;

            var B = (double[,])A.Clone();

            for (int iter = 0; iter < maxIterations; iter++)
            {
                // Find largest off‑diagonal absolute element
                double max = 0.0;
                int p = 0, q = 0;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        double abs = Math.Abs(B[i, j]);
                        if (abs > max)
                        {
                            max = abs;
                            p = i;
                            q = j;
                        }
                    }
                }

                if (max < tolerance)
                    break; // converged

                // Compute rotation angle
                double phi = 0.5 * Math.Atan2(2.0 * B[p, q], B[q, q] - B[p, p]);
                double c = Math.Cos(phi);
                double s = Math.Sin(phi);

                // Apply rotation to B (similarity transformation)
                for (int i = 0; i < n; i++)
                {
                    if (i != p && i != q)
                    {
                        double Bik = B[i, p];
                        double Bij = B[i, q];
                        B[i, p] = c * Bik - s * Bij;
                        B[p, i] = B[i, p];
                        B[i, q] = s * Bik + c * Bij;
                        B[q, i] = B[i, q];
                    }
                }

                double Bpp = B[p, p];
                double Bqq = B[q, q];
                double Bpq = B[p, q];

                B[p, p] = c * c * Bpp - 2.0 * s * c * Bpq + s * s * Bqq;
                B[q, q] = s * s * Bpp + 2.0 * s * c * Bpq + c * c * Bqq;
                B[p, q] = 0.0;
                B[q, p] = 0.0;

                // Accumulate rotations into eigenvector matrix V
                for (int i = 0; i < n; i++)
                {
                    double Vip = V[i, p];
                    double Viq = V[i, q];
                    V[i, p] = c * Vip - s * Viq;
                    V[i, q] = s * Vip + c * Viq;
                }
            }

            // Extract eigenvalues from diagonal of B
            var eigenValues = new double[n];
            for (int i = 0; i < n; i++)
                eigenValues[i] = B[i, i];

            // Orthonormalize columns of V (Jacobi preserves orthogonality, but numerical drift may occur)
            OrthonormalizeColumns(V);

            return new EigenDecomposition(eigenValues, V);
        }

        // Gram‑Schmidt orthonormalization of matrix columns (in‑place)
        private static void OrthonormalizeColumns(double[,] M)
        {
            int n = M.GetLength(0);
            int k = M.GetLength(1);
            for (int i = 0; i < k; i++)
            {
                // Normalize column i
                double norm = 0.0;
                for (int r = 0; r < n; r++)
                    norm += M[r, i] * M[r, i];
                norm = Math.Sqrt(norm);
                if (norm < 1e-12)
                    continue; // skip degenerate column
                for (int r = 0; r < n; r++)
                    M[r, i] /= norm;

                // Orthogonalize subsequent columns
                for (int j = i + 1; j < k; j++)
                {
                    double dot = 0.0;
                    for (int r = 0; r < n; r++)
                        dot += M[r, i] * M[r, j];
                    for (int r = 0; r < n; r++)
                        M[r, j] -= dot * M[r, i];
                }
            }
        }

        // Graph Fourier Transform: y = Uᵀ x
        public static double[] GraphFourierTransform(GraphSignal signal, EigenDecomposition eig)
        {
            int n = signal.Length;
            if (eig.EigenVectors.GetLength(0) != n)
                throw new ArgumentException("Eigenvector matrix dimension must match signal length.");

            var result = new double[n];
            for (int i = 0; i < n; i++) // frequency index
            {
                double sum = 0.0;
                for (int j = 0; j < n; j++) // vertex index
                {
                    sum += eig.EigenVectors[j, i] * signal.Values[j];
                }
                result[i] = sum;
            }
            return result;
        }

        // Inverse Graph Fourier Transform: x = U y
        public static double[] InverseGraphFourierTransform(double[] spectralCoeffs, EigenDecomposition eig)
        {
            int n = spectralCoeffs.Length;
            if (eig.EigenVectors.GetLength(0) != n)
                throw new ArgumentException("Eigenvector matrix dimension must match coefficient length.");

            var result = new double[n];
            for (int i = 0; i < n; i++) // vertex index
            {
                double sum = 0.0;
                for (int j = 0; j < n; j++) // frequency index
                {
                    sum += eig.EigenVectors[i, j] * spectralCoeffs[j];
                }
                result[i] = sum;
            }
            return result;
        }

        // Helper to compare two double arrays within tolerance
        public static bool AreClose(double[] a, double[] b, double eps = 1e-8)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (Math.Abs(a[i] - b[i]) > eps) return false;
            return true;
        }
    }
}
