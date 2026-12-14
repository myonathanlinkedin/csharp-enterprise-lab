using System;
using GraphOptimization;

namespace GraphOptimization
{
    internal static class Program
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"Assertion failed: {message}");
        }

        private static void TestTopologicalSort()
        {
            var g = new Graph();
            g.AddNode(1, 5);
            g.AddNode(2, 3);
            g.AddNode(3, 2);
            g.AddNode(4, 4);
            g.AddEdge(1, 2, 1);
            g.AddEdge(1, 3, 2);
            g.AddEdge(2, 4, 1);
            g.AddEdge(3, 4, 3);

            var order = g.TopologicalSort();
            // Valid topological orders: 1 before 2&3, 2&3 before 4.
            Assert(order[0] == 1, "First element must be 1");
            Assert(order[order.Count - 1] == 4, "Last element must be 4");
            Assert(order.Contains(2) && order.Contains(3), "Order must contain 2 and 3");
        }

        private static void TestCriticalPath()
        {
            var g = new Graph();
            g.AddNode(1, 2);
            g.AddNode(2, 3);
            g.AddNode(3, 1);
            g.AddNode(4, 4);
            g.AddEdge(1, 2, 5);
            g.AddEdge(2, 4, 2);
            g.AddEdge(1, 3, 1);
            g.AddEdge(3, 4, 1);

            // Paths:
            // 1->2->4: 2 +5+3 +2+4 = 16
            // 1->3->4: 2 +1+1 +1+4 = 9
            long cp = g.CriticalPathLength();
            Assert(cp == 16, $"Critical path should be 16, got {cp}");
        }

        private static void TestCycleDetection()
        {
            var g = new Graph();
            g.AddNode(1, 1);
            g.AddNode(2, 1);
            g.AddEdge(1, 2, 1);
            g.AddEdge(2, 1, 1); // creates a cycle

            bool threw = false;
            try
            {
                g.TopologicalSort();
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Assert(threw, "Cycle should cause TopologicalSort to throw");
        }

        private static void TestFuseNodes()
        {
            var g = new Graph();
            g.AddNode(1, 2);
            g.AddNode(2, 3);
            g.AddNode(3, 5);
            g.AddNode(4, 1);
            g.AddEdge(1, 4, 1);
            g.AddEdge(2, 4, 2);
            g.AddEdge(3, 4, 3);
            g.AddEdge(1, 2, 1); // internal edge to be removed after fusion

            int fusedId = g.FuseNodes(new[] { 1, 2, 3 });
            Assert(g.NodeCount == 2, "After fusion there should be 2 nodes");
            Assert(g.EdgeCount == 1, "Only one external edge should remain");
            Assert(g.GetComputeCost(fusedId) == 10, "Aggregated compute cost must be 10");
            var edge = g.Edges[0];
            Assert(edge.From == fusedId && edge.To == 4, "Edge must be from fused node to 4");
        }

        private static void TestEmptyGraph()
        {
            var g = new Graph();
            var order = g.TopologicalSort();
            Assert(order.Count == 0, "Empty graph topological order should be empty");
            long cp = g.CriticalPathLength();
            Assert(cp == 0, "Empty graph critical path length should be 0");
        }

        private static void RunAllTests()
        {
            TestTopologicalSort();
            TestCriticalPath();
            TestCycleDetection();
            TestFuseNodes();
            TestEmptyGraph();
        }

        private static void Main()
        {
            try
            {
                RunAllTests();
                Console.WriteLine("All tests passed.");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Test failure: {ex.Message}");
                Environment.Exit(1);
            }
        }
    }
}
