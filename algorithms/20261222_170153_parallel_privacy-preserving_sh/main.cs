using System;
using System.Diagnostics;
using ParallelPrivacyShortestPath;

namespace ParallelPrivacyShortestPath
{
    internal static class Program
    {
        private static void Assert(bool condition, string message = "Assertion failed")
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void TestSimpleGraph()
        {
            var g = new Graph(5);
            g.AddEdge(0, 1, 6);
            g.AddEdge(0, 3, 7);
            g.AddEdge(1, 2, 5);
            g.AddEdge(1, 3, 8);
            g.AddEdge(1, 4, -4);
            g.AddEdge(2, 1, -2);
            g.AddEdge(3, 2, -3);
            g.AddEdge(3, 4, 9);
            g.AddEdge(4, 0, 2);
            g.AddEdge(4, 2, 7);

            var seq = ShortestPathEngine.ComputeShortestPathsSequential(g, 0);
            var par = ShortestPathEngine.ComputeShortestPathsParallel(g, 0);
            var priv = ShortestPathEngine.ComputeShortestPathsPrivacyPreserving(g, 0, parallel: true);

            // Expected distances from classic Bellman‑Ford example
            long[] expected = { 0, 2, 4, 7, -2 };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert(seq.Distances[i] == expected[i], $"Seq distance to {i} incorrect");
                Assert(par.Distances[i] == expected[i], $"Par distance to {i} incorrect");
                Assert(priv.Distances[i] == expected[i], $"Priv distance to {i} incorrect");
            }
        }

        private static void TestSingleVertex()
        {
            var g = new Graph(1);
            var res = ShortestPathEngine.ComputeShortestPathsParallel(g, 0);
            Assert(res.Distances.Length == 1 && res.Distances[0] == 0, "Single vertex distance incorrect");
        }

        private static void TestDisconnectedGraph()
        {
            var g = new Graph(4);
            g.AddEdge(0, 1, 3);
            // vertices 2 and 3 are isolated
            var res = ShortestPathEngine.ComputeShortestPathsParallel(g, 0);
            Assert(res.Distances[0] == 0, "Source distance should be zero");
            Assert(res.Distances[1] == 3, "Connected vertex distance incorrect");
            Assert(res.Distances[2] == long.MaxValue, "Disconnected vertex distance should be MaxValue");
            Assert(res.Distances[3] == long.MaxValue, "Disconnected vertex distance should be MaxValue");
        }

        private static void TestNegativeEdgeNoCycle()
        {
            var g = new Graph(3);
            g.AddEdge(0, 1, 4);
            g.AddEdge(1, 2, -2);
            g.AddEdge(0, 2, 5);
            var seq = ShortestPathEngine.ComputeShortestPathsSequential(g, 0);
            var par = ShortestPathEngine.ComputeShortestPathsParallel(g, 0);
            long[] expected = { 0, 4, 2 };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert(seq.Distances[i] == expected[i], $"Seq negative edge distance {i} incorrect");
                Assert(par.Distances[i] == expected[i], $"Par negative edge distance {i} incorrect");
            }
        }

        private static void RunAllTests()
        {
            TestSimpleGraph();
            TestSingleVertex();
            TestDisconnectedGraph();
            TestNegativeEdgeNoCycle();
            Console.WriteLine("All unit tests passed.");
        }

        static void Main()
        {
            RunAllTests();

            // Demonstration of privacy‑preserving call
            var demo = new Graph(4);
            demo.AddEdge(0, 1, 10);
            demo.AddEdge(1, 2, 5);
            demo.AddEdge(2, 3, 2);
            demo.AddEdge(0, 3, 20);
            var result = ShortestPathEngine.ComputeShortestPathsPrivacyPreserving(demo, 0, parallel: true);
            Console.WriteLine("Privacy‑preserving shortest distances from vertex 0:");
            for (int i = 0; i < result.Distances.Length; i++)
            {
                Console.WriteLine($"  to {i}: {result.Distances[i]}");
            }
        }
    }
}
