using System;
using System.Collections.Generic;
using LsmTreeOptimization;

namespace LsmTreeOptimizationDemo
{
    internal static class Assert
    {
        public static void IsTrue(bool condition, string message = "")
        {
            if (!condition)
                throw new InvalidOperationException("Assertion failed. " + message);
        }

        public static void AreEqual<T>(T expected, T actual, string message = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"Assertion failed. Expected: {expected}, Actual: {actual}. {message}");
        }
    }

    internal static class Tests
    {
        public static void RunAll()
        {
            TestBasicRatio();
            TestNextLevelSmallCapacity();
            TestZeroUsage();
            TestLargeNumbers();
            TestAdjustSizesConsistency();
            Console.WriteLine("All tests passed.");
        }

        private static void TestBasicRatio()
        {
            var opt = new SstableSizeOptimizer(10.0, 3);
            long size = opt.ComputeTargetSize(0, 5_000, 1_000_000);
            // lower = 5_000 * 10 = 50_000, upper = 1_000_000 / 10 = 100_000 => min = 50_000
            Assert.AreEqual(50_000, size, "Basic ratio calculation failed.");
        }

        private static void TestNextLevelSmallCapacity()
        {
            var opt = new SstableSizeOptimizer(5.0, 2);
            long size = opt.ComputeTargetSize(1, 200_000, 300_000);
            // lower = 200_000 * 5 = 1_000_000, upper = 300_000 / 5 = 60_000 => min = 60_000
            Assert.AreEqual(60_000, size, "Upper bound limiting failed.");
        }

        private static void TestZeroUsage()
        {
            var opt = new SstableSizeOptimizer(8.0, 1);
            long size = opt.ComputeTargetSize(0, 0, 500_000);
            // lower = 0, upper = 62_500 => desired = max(minSize, min(62_500,0)) = minSize
            Assert.AreEqual(1024, size, "Zero usage handling failed.");
        }

        private static void TestLargeNumbers()
        {
            var opt = new SstableSizeOptimizer(10.0, 4);
            long size = opt.ComputeTargetSize(2, 9_000_000_000, 1_000_000_000_000);
            // lower = 9e10 * 10 = 9e11, upper = 1e12 / 10 = 1e11 => min = 1e11
            Assert.AreEqual(100_000_000_000, size, "Large number handling failed.");
        }

        private static void TestAdjustSizesConsistency()
        {
            var opt = new SstableSizeOptimizer(10.0, 3);
            var capacities = new List<long> { 1_000_000, 10_000_000, 100_000_000, 1_000_000_000 };
            var usages = new List<long> { 50_000, 200_000, 5_000_000, 0 };
            var suggestions = opt.AdjustSizes(capacities, usages);
            // Level 0: lower=500_000, upper=1_000_000/10=100_000 => min=100_000
            // Level 1: lower=2_000_000, upper=10_000_000/10=1_000_000 => min=1_000_000
            // Level 2: lower=50_000_000, upper=100_000_000/10=10_000_000 => min=10_000_000
            // Level 3: lower=0, upper=1_000_000_000/10=100_000_000 => min=1024 (since lower=0)
            Assert.AreEqual(4, suggestions.Count, "Suggestion count mismatch.");
            Assert.AreEqual(100_000, suggestions[0], "Level 0 suggestion incorrect.");
            Assert.AreEqual(1_000_000, suggestions[1], "Level 1 suggestion incorrect.");
            Assert.AreEqual(10_000_000, suggestions[2], "Level 2 suggestion incorrect.");
            Assert.AreEqual(1024, suggestions[3], "Level 3 suggestion incorrect.");
        }
    }

    internal class Program
    {
        private static void Main()
        {
            try
            {
                Tests.RunAll();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Test failure: {ex.Message}");
                Environment.Exit(1);
            }
        }
    }
}
