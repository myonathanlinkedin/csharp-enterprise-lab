using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SparseApproximation;

namespace SparseApproximationTest
{
    internal static class TestUtilities
    {
        public static double[] GenerateSparseVector(int n, int k, Random rng)
        {
            double[] x = new double[n];
            var indices = Enumerable.Range(0, n).OrderBy(_ => rng.Next()).Take(k).ToArray();
            foreach (int idx in indices)
                x[idx] = rng.NextDouble() * 2.0 - 1.0; // values in (-1,1)
            return x;
        }

        public static double[,] GenerateRandomMatrix(int m, int n, Random rng)
        {
            double[,] A = new double[m, n];
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                    A[i, j] = rng.NextDouble() * 2.0 - 1.0;
            return A;
        }

        public static double[] AddNoise(double[] y, double sigma, Random rng)
        {
            double[] noisy = new double[y.Length];
            for (int i = 0; i < y.Length; i++)
                noisy[i] = y[i] + rng.NextDouble() * sigma * 2.0 - sigma;
            return noisy;
        }

        public static double RelativeError(double[] xTrue, double[] xEst)
        {
            double normTrue = LinearAlgebra.Norm2(xTrue);
            double normDiff = LinearAlgebra.Norm2(xTrue.Zip(xEst, (a, b) => a - b).ToArray());
            return normDiff / (normTrue + 1e-12);
        }

        public static int SupportOverlap(double[] xTrue, double[] xEst, double threshold = 1e-8)
        {
            var trueSet = new HashSet<int>();
            var estSet = new HashSet<int>();
            for (int i = 0; i < xTrue.Length; i++)
                if (Math.Abs(xTrue[i]) > threshold) trueSet.Add(i);
            for (int i = 0; i < xEst.Length; i++)
                if (Math.Abs(xEst[i]) > threshold) estSet.Add(i);
            trueSet.IntersectWith(estSet);
            return trueSet.Count;
        }
    }

    internal class Program
    {
        private static void Main()
        {
            RunAllTests();
            Console.WriteLine("All tests passed.");
        }

        private static void RunAllTests()
        {
            TestExactRecoveryNoNoise();
            TestRecoveryWithNoise();
            TestInvalidArguments();
        }

        private static void TestExactRecoveryNoNoise()
        {
            var rng = new Random(42);
            int m = 30, n = 60, k = 5;
            double[,] A = TestUtilities.GenerateRandomMatrix(m, n, rng);
            double[] xTrue = TestUtilities.GenerateSparseVector(n, k, rng);
            double[] y = LinearAlgebra.Multiply(A, xTrue);

            var rph = new RandomizedPreconditionedHardThresholdingPursuit(seed: 123);
            double[] xEst = rph.Solve(A, y, k, maxIter: 200, tol: 1e-8);

            double relErr = TestUtilities.RelativeError(xTrue, xEst);
            int overlap = TestUtilities.SupportOverlap(xTrue, xEst);
            Debug.Assert(relErr < 1e-5, $"Relative error too high: {relErr}");
            Debug.Assert(overlap == k, $"Support overlap insufficient: {overlap}/{k}");
        }

        private static void TestRecoveryWithNoise()
        {
            var rng = new Random(99);
            int m = 40, n = 80, k = 8;
            double[,] A = TestUtilities.GenerateRandomMatrix(m, n, rng);
            double[] xTrue = TestUtilities.GenerateSparseVector(n, k, rng);
            double[] yClean = LinearAlgebra.Multiply(A, xTrue);
            double[] yNoisy = TestUtilities.AddNoise(yClean, sigma: 0.01, rng);

            var rph = new RandomizedPreconditionedHardThresholdingPursuit(seed: 555);
            double[] xEst = rph.Solve(A, yNoisy, k, maxIter: 300, tol: 1e-6);

            double relErr = TestUtilities.RelativeError(xTrue, xEst);
            int overlap = TestUtilities.SupportOverlap(xTrue, xEst);
            Debug.Assert(relErr < 0.05, $"Relative error with noise too high: {relErr}");
            Debug.Assert(overlap >= k / 2, $"Support overlap with noise insufficient: {overlap}/{k}");
        }

        private static void TestInvalidArguments()
        {
            var rng = new Random(7);
            double[,] A = TestUtilities.GenerateRandomMatrix(10, 20, rng);
            double[] y = new double[10];
            var rph = new RandomizedPreconditionedHardThresholdingPursuit();

            bool caught = false;
            try
            {
                rph.Solve(A, y, k: 0);
            }
            catch (ArgumentException) { caught = true; }
            Debug.Assert(caught, "Expected exception for k=0 not thrown.");

            caught = false;
            try
            {
                rph.Solve(A, new double[9], k: 3);
            }
            catch (ArgumentException) { caught = true; }
            Debug.Assert(caught, "Expected exception for mismatched y length not thrown.");

            caught = false;
            try
            {
                // Zero column matrix should trigger precondition failure.
                double[,] Azero = new double[5, 5];
                rph.Solve(Azero, new double[5], k: 2);
            }
            catch (InvalidOperationException) { caught = true; }
            Debug.Assert(caught, "Expected exception for zero column not thrown.");
        }
    }
}
