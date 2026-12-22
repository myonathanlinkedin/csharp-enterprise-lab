using System;
using System.Collections.Generic;
using ApproxShortestPath;

namespace ApproxShortestPath
{
    public static class Program
    {
        private static void Assert(bool condition, string message = "Assertion failed")
        {
            if (!condition) throw new Exception(message);
        }

        // Simple BFS distance for test harness (exact)
        private static int ExactDistance(Graph g, int source, int target)
        {
            if (!g.ContainsNode(source) || !g.ContainsNode(target)) return -1;
            if (source == target) return 0;

            var queue = new Queue<int>();
            var visited = new HashSet<int>();
            var dist = new Dictionary<int, int>();

            queue.Enqueue(source);
            visited.Add(source);
            dist[source] = 0;

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int curDist = dist[cur];
                foreach (int nb in g.GetNeighbors(cur))
                {
                    if (!visited.Contains(nb))
                    {
                        visited.Add(nb);
                        dist[nb] = curDist + 1;
                        if (nb == target) return dist[nb];
                        queue.Enqueue(nb);
                    }
                }
            }
            return -1; // unreachable
        }

        public static void Main()
        {
            var g = new Graph();
            // Triangle 1-2-3-1
            g.AddEdge(1, 2);
            g.AddEdge(2, 3);
            g.AddEdge(3, 1);
            // Branch 3-4-5-6
            g.AddEdge(3, 4);
            g.AddEdge(4, 5);
            g.AddEdge(5, 6);

            var engine = new ApproxShortestPathEngine(g, landmarkCount: 2, randomSeed: 123);

            // Test 1: source == target
            var res0 = engine.ApproximatePath(1, 1);
            Assert(res0.EstimatedDistance == 0, "Self distance must be 0");
            Assert(res0.Path.Count == 1 && res0.Path[0] == 1, "Self path must contain only the node");

            // Test 2: direct neighbor 1-2
            int exact12 = ExactDistance(g, 1, 2);
            int est12 = engine.EstimateDistance(1, 2);
            Assert(exact12 == 1, "Exact distance 1-2 should be 1");
            Assert(est12 >= exact12, "Estimate must not be smaller than exact");
            Assert(est12 <= exact12 + 2, "Estimate should be close to exact (slack 2)");

            // Test 3: longer path 1-6 (exact 4)
            int exact16 = ExactDistance(g, 1, 6);
            int est16 = engine.EstimateDistance(1, 6);
            Assert(exact16 == 4, "Exact distance 1-6 should be 4");
            Assert(est16 >= exact16, "Estimate must not be smaller than exact");
            Assert(est16 <= exact16 + 3, "Estimate should not exceed exact by more than 3");

            // Test 4: disconnected component
            g.AddEdge(10, 11);
            var engine2 = new ApproxShortestPathEngine(g, landmarkCount: 2, randomSeed: 456);
            int estDisc = engine2.EstimateDistance(1, 10);
            Assert(estDisc == -1, "Distance between disconnected components must be -1");

            // Test 5: path reconstruction
            var resPath = engine.ApproximatePath(2, 5);
            Assert(resPath.Path != null && resPath.Path.Count > 0, "Path must be non‑empty");
            Assert(resPath.Path[0] == 2 && resPath.Path[^1] == 5, "Path endpoints must match query");
            Assert(resPath.EstimatedDistance == resPath.Path.Count - 1, "Estimated distance must equal path length - 1");

            // Self‑distance sanity for all nodes
            foreach (int node in g.Nodes)
            {
                int selfDist = engine2.EstimateDistance(node, node);
                Assert(selfDist == 0, $"Self distance for node {node} must be 0");
            }

            Console.WriteLine("All tests passed.");
        }
    }
}
