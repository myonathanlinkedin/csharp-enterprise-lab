using System;
using System.Collections.Generic;
using System.Linq;

namespace SparseApproximation
{
    internal static class LinearAlgebra
    {
        public static double[] Multiply(double[,] A, double[] x)
        {
            int m = A.GetLength(0);
            int n = A.GetLength(1);
            if (x.Length != n) throw new ArgumentException("Dimension mismatch in Multiply.");
            double[] y = new double[m];
            for (int i = 0; i < m; i++)
            {
                double sum = 0.0;
                for (int j = 0; j < n; j++)
                    sum += A[i, j] * x[j];
                y[i] = sum;
            }
            return y;
        }

        public static double[] TransposeMultiply(double[,] A, double[] y)
        {
            int m = A.GetLength(0);
            int n = A.GetLength(1);
            if (y.Length != m) throw new ArgumentException("Dimension mismatch in TransposeMultiply.");
            double[] x = new double[n];
            for (int j = 0; j < n; j++)
            {
                double sum = 0.0;
                for (int i = 0; i < m; i++)
                    sum += A[i, j] * y[i];
                x[j] = sum;
            }
            return x;
        }

        public static double Norm2(double[] v)
        {
            double sum = 0.0;
            foreach (var d in v) sum += d * d;
            return Math.Sqrt(sum);
        }

        public static double ColumnNorm(double[,] A, int col)
        {
            int m = A.GetLength(0);
            double sum = 0.0;
            for (int i = 0; i < m; i++)
                sum += A[i, col] * A[i, col];
            return Math.Sqrt(sum);
        }

        public static double[,] Submatrix(double[,] A, int[] cols)
        {
            int m = A.GetLength(0);
            int p = cols.Length;
            double[,] B = new double[m, p];
            for (int i = 0; i < m; i++)
                for (int j = 0; j < p; j++)
                    B[i, j] = A[i, cols[j]];
            return B;
        }

        public static double[] SolveLinearSystem(double[,] M, double[] b)
        {
            // Gaussian elimination with partial pivoting.
            int n = M.GetLength(0);
            if (M.GetLength(1) != n) throw new ArgumentException("Matrix must be square.");
            if (b.Length != n) throw new ArgumentException("Right‑hand side dimension mismatch.");

            // Build augmented matrix.
            double[,] aug = new double[n, n + 1];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                    aug[i, j] = M[i, j];
                aug[i, n] = b[i];
            }

            // Forward elimination.
            for (int k = 0; k < n; k++)
            {
                // Pivot selection.
                int maxRow = k;
                double maxVal = Math.Abs(aug[k, k]);
                for (int i = k + 1; i < n; i++)
                {
                    double val = Math.Abs(aug[i, k]);
                    if (val > maxVal)
                    {
                        maxVal = val;
                        maxRow = i;
                    }
                }
                if (maxVal < 1e-12) throw new InvalidOperationException("Matrix is singular or near‑singular.");

                // Swap rows if needed.
                if (maxRow != k)
                {
                    for (int j = k; j <= n; j++)
                    {
                        double tmp = aug[k, j];
                        aug[k, j] = aug[maxRow, j];
                        aug[maxRow, j] = tmp;
                    }
                }

                // Eliminate below.
                for (int i = k + 1; i < n; i++)
                {
                    double factor = aug[i, k] / aug[k, k];
                    aug[i, k] = 0.0;
                    for (int j = k + 1; j <= n; j++)
                        aug[i, j] -= factor * aug[k, j];
                }
            }

            // Back substitution.
            double[] x = new double[n];
            for (int i = n - 1; i >= 0; i--)
            {
                double sum = aug[i, n];
                for (int j = i + 1; j < n; j++)
                    sum -= aug[i, j] * x[j];
                x[i] = sum / aug[i, i];
            }
            return x;
        }

        public static int[] GetTopIndices(double[] v, int count)
        {
            if (count <= 0) return Array.Empty<int>();
            int n = v.Length;
            count = Math.Min(count, n);
            // Use a simple partial sort via LINQ (acceptable for modest n).
            return v
                .Select((value, index) => new { value, index })
                .OrderByDescending(pair => Math.Abs(pair.value))
                .Take(count)
                .Select(pair => pair.index)
                .ToArray();
        }
    }

    public class RandomizedPreconditionedHardThresholdingPursuit
    {
        private readonly Random _rng;

        public RandomizedPreconditionedHardThresholdingPursuit(int seed = 0)
        {
            _rng = new Random(seed);
        }

        public double[] Solve(double[,] A, double[] y, int k, int maxIter = 100, double tol = 1e-6)
        {
            int m = A.GetLength(0);
            int n = A.GetLength(1);
            if (y.Length != m) throw new ArgumentException("Measurement vector length mismatch.");
            if (k <= 0 || k > n) throw new ArgumentException("Invalid sparsity level.");

            // 1. Precondition: scale columns to unit ℓ2 norm.
            double[] colScales = new double[n];
            double[,] Apre = new double[m, n];
            for (int j = 0; j < n; j++)
            {
                double norm = LinearAlgebra.ColumnNorm(A, j);
                if (norm < 1e-12) throw new InvalidOperationException("Zero column encountered in A.");
                colScales[j] = 1.0 / norm;
                for (int i = 0; i < m; i++)
                    Apre[i, j] = A[i, j] * colScales[j];
            }

            double[] x = new double[n]; // current estimate in preconditioned space (all zeros)
            double[] residual = (double[])y.Clone();

            for (int iter = 0; iter < maxIter; iter++)
            {
                // Gradient step.
                double[] grad = LinearAlgebra.TransposeMultiply(Apre, residual);

                // Randomized candidate selection: pick 2k largest magnitudes, then randomly drop half if >2k.
                int[] candidate = LinearAlgebra.GetTopIndices(grad, 2 * k);
                if (candidate.Length > 2 * k)
                {
                    // Randomly shuffle and keep first 2k.
                    candidate = candidate.OrderBy(_ => _rng.Next()).Take(2 * k).ToArray();
                }

                // Merge with current support.
                var supportSet = new HashSet<int>(candidate);
                for (int i = 0; i < n; i++)
                    if (Math.Abs(x[i]) > 0) supportSet.Add(i);
                int[] mergedSupport = supportSet.ToArray();

                // Least‑squares on merged support.
                double[,] Asub = LinearAlgebra.Submatrix(Apre, mergedSupport);
                double[] b = y;
                // Solve (Asubᵀ Asub) z = Asubᵀ b
                double[,] AtA = new double[mergedSupport.Length, mergedSupport.Length];
                double[] Atb = new double[mergedSupport.Length];
                for (int i = 0; i < mergedSupport.Length; i++)
                {
                    for (int j = 0; j < mergedSupport.Length; j++)
                    {
                        double sum = 0.0;
                        for (int r = 0; r < m; r++)
                            sum += Asub[r, i] * Asub[r, j];
                        AtA[i, j] = sum;
                    }
                    double sumb = 0.0;
                    for (int r = 0; r < m; r++)
                        sumb += Asub[r, i] * b[r];
                    Atb[i] = sumb;
                }
                double[] z = LinearAlgebra.SolveLinearSystem(AtA, Atb);

                // Form full vector in preconditioned space.
                double[] xTemp = new double[n];
                for (int idx = 0; idx < mergedSupport.Length; idx++)
                    xTemp[mergedSupport[idx]] = z[idx];

                // Hard threshold to keep k largest entries.
                int[] topK = LinearAlgebra.GetTopIndices(xTemp, k);
                double[] xNew = new double[n];
                foreach (int idx in topK)
                    xNew[idx] = xTemp[idx];

                // Update residual.
                double[] Ax = LinearAlgebra.Multiply(Apre, xNew);
                double[] newResidual = new double[m];
                for (int i = 0; i < m; i++)
                    newResidual[i] = y[i] - Ax[i];

                // Convergence test.
                double resNorm = LinearAlgebra.Norm2(newResidual);
                if (resNorm < tol) { x = xNew; break; }

                // Prepare next iteration.
                x = xNew;
                residual = newResidual;
            }

            // Undo preconditioning.
            double[] xFinal = new double[n];
            for (int i = 0; i < n; i++)
                xFinal[i] = x[i] * colScales[i];
            return xFinal;
        }
    }
}
