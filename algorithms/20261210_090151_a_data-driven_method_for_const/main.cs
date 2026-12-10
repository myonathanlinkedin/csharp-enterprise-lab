using System;
using System.Threading.Tasks;
using System.Diagnostics;
using MultiscaleAnalysis;

namespace MultiscaleAnalysis
{
    internal static class TestHelper
    {
        public static void Assert(bool condition, string message = "Assertion failed")
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        public static void AssertEqual<T>(T expected, T actual, string message = null)
        {
            if (!Equals(expected, actual))
                throw new InvalidOperationException(message ?? $"Expected {expected}, got {actual}");
        }

        public static void AssertArrayEqual(int[] expected, int[] actual, string message = null)
        {
            if (expected.Length != actual.Length)
                throw new InvalidOperationException(message ?? "Array lengths differ");

            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual[i])
                    throw new InvalidOperationException(message ?? $"Arrays differ at index {i}");
        }
    }

    internal static class UnitTests
    {
        public static void TestBasicFunctionality()
        {
            var hist = new MultiscaleHistogram(0.0, 1.0, 2); // scales: 1,2,4 bins

            // Add deterministic values
            hist.Add(0.1);
            hist.Add(0.4);
            hist.Add(0.9);

            // Scale 0 (1 bin) should contain all three samples
            var s0 = hist.GetHistogram(0);
            TestHelper.AssertEqual(1, s0.Length);
            TestHelper.AssertEqual(3, s0[0]);

            // Scale 1 (2 bins): [0,0.5) and [0.5,1)
            var s1 = hist.GetHistogram(1);
            TestHelper.AssertArrayEqual(new[] { 2, 1 }, s1);

            // Scale 2 (4 bins): [0,0.25),[0.25,0.5),[0.5,0.75),[0.75,1)
            var s2 = hist.GetHistogram(2);
            TestHelper.AssertArrayEqual(new[] { 1, 1, 0, 1 }, s2);

            TestHelper.AssertEqual(3L, hist.TotalCount);
        }

        public static void TestEmptyHistogram()
        {
            var hist = new MultiscaleHistogram(-5.0, 5.0, 3);
            for (int s = 0; s <= 3; s++)
            {
                var bins = hist.GetHistogram(s);
                foreach (int c in bins) TestHelper.AssertEqual(0, c);
            }
            TestHelper.AssertEqual(0L, hist.TotalCount);
        }

        public static void TestOutOfRangeSamples()
        {
            var hist = new MultiscaleHistogram(0.0, 10.0, 1);
            hist.Add(-1.0); // ignored
            hist.Add(10.0); // ignored (max is exclusive)
            hist.Add(5.0);  // accepted

            var s0 = hist.GetHistogram(0);
            TestHelper.AssertEqual(1, s0[0]);

            var s1 = hist.GetHistogram(1);
            // bins: [0,5) and [5,10)
            TestHelper.AssertArrayEqual(new[] { 0, 1 }, s1);
        }

        public static void TestConcurrency()
        {
            var hist = new MultiscaleHistogram(0.0, 100.0, 4);
            int samples = 100_000;
            Parallel.For(0, samples, i =>
            {
                double value = (i % 100) + 0.5; // deterministic within range
                hist.Add(value);
            });

            TestHelper.AssertEqual(samples, hist.TotalCount);
            // Verify that the finest scale (16 bins) sums to samples
            var fine = hist.GetHistogram(4);
            long sum = 0;
            foreach (int c in fine) sum += c;
            TestHelper.AssertEqual(samples, sum);
        }

        public static void TestMerge()
        {
            var a = new MultiscaleHistogram(0.0, 1.0, 2);
            var b = new MultiscaleHistogram(0.0, 1.0, 2);

            a.Add(0.2);
            a.Add(0.8);
            b.Add(0.5);
            b.Add(0.9);
            b.Add(0.1);

            a.Merge(b);
            TestHelper.AssertEqual(5L, a.TotalCount);

            var s1 = a.GetHistogram(1);
            // bins: [0,0.5), [0.5,1)
            TestHelper.AssertArrayEqual(new[] { 2, 3 }, s1);
        }

        public static void RunAll()
        {
            TestBasicFunctionality();
            TestEmptyHistogram();
            TestOutOfRangeSamples();
            TestConcurrency();
            TestMerge();
        }
    }

    internal class Program
    {
        private static void Main()
        {
            try
            {
                UnitTests.RunAll();
                Console.WriteLine("All multiscale histogram tests passed.");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Test failure: {ex.Message}");
                Environment.Exit(1);
            }
        }
    }
}
