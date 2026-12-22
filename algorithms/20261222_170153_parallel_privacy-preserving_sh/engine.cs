using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ParallelPrivacyShortestPath
{
    public static class ShortestPathEngine
    {
        // Sequential Bellman‑Ford (used as baseline)
        public static ShortestPathResult ComputeShortestPathsSequential(Graph graph, int source)
        {
            ValidateInput(graph, source);
            int V = graph.VertexCount;
            long[] dist = new long[V];
            int[] pred = new int[V];
            for (int i = 0; i < V; i++)
            {
                dist[i] = long.MaxValue;
                pred[i] = -1;
            }
            dist[source] = 0;

            for (int i = 0; i < V - 1; i++)
            {
                bool anyUpdate = false;
                foreach (var e in graph.Edges)
                {
                    if (dist[e.From] == long.MaxValue) continue;
                    long newDist = dist[e.From] + e.Weight;
                    if (newDist < dist[e.To])
                    {
                        dist[e.To] = newDist;
                        pred[e.To] = e.From;
                        anyUpdate = true;
                    }
                }
                if (!anyUpdate) break;
            }

            // Optional negative‑cycle detection omitted (algorithm assumes none)
            return new ShortestPathResult(dist, pred);
        }

        // Parallel Bellman‑Ford using lock‑free distance updates
        public static ShortestPathResult ComputeShortestPathsParallel(Graph graph, int source)
        {
            ValidateInput(graph, source);
            int V = graph.VertexCount;
            long[] dist = new long[V];
            int[] pred = new int[V];
            for (int i = 0; i < V; i++)
            {
                dist[i] = long.MaxValue;
                pred[i] = -1;
            }
            dist[source] = 0;

            // Helper array to store predecessor updates atomically
            int[] predTmp = new int[V];
            for (int i = 0; i < V; i++) predTmp[i] = -1;

            for (int iter = 0; iter < V - 1; iter++)
            {
                int updatedFlag = 0;

                Parallel.ForEach(graph.Edges, e =>
                {
                    long du = Volatile.Read(ref dist[e.From]);
                    if (du == long.MaxValue) return;

                    long newDist = du + e.Weight;
                    long oldDist;
                    do
                    {
                        oldDist = Volatile.Read(ref dist[e.To]);
                        if (newDist >= oldDist) break;
                    }
                    while (Interlocked.CompareExchange(ref dist[e.To], newDist, oldDist) != oldDist);

                    // If we succeeded in improving the distance, record predecessor
                    if (newDist < oldDist)
                    {
                        predTmp[e.To] = e.From;
                        Interlocked.Exchange(ref updatedFlag, 1);
                    }
                });

                // Commit predecessor changes after the iteration
                for (int v = 0; v < V; v++)
                {
                    int p = Volatile.Read(ref predTmp[v]);
                    if (p != -1)
                    {
                        pred[v] = p;
                        predTmp[v] = -1; // reset for next iteration
                    }
                }

                if (updatedFlag == 0) break; // early exit
            }

            return new ShortestPathResult(dist, pred);
        }

        // Privacy‑preserving wrapper using vertex permutation
        public static ShortestPathResult ComputeShortestPathsPrivacyPreserving(Graph graph, int source, bool parallel = true)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (source < 0 || source >= graph.VertexCount)
                throw new ArgumentOutOfRangeException(nameof(source));

            // Build permuted view
            var permuted = new PermutedGraph(graph);
            int permutedSource = permuted.Permutation[source];

            ShortestPathResult permutedResult = parallel
                ? ComputeShortestPathsParallel(permuted.Permuted, permutedSource)
                : ComputeShortestPathsSequential(permuted.Permuted, permutedSource);

            // Re‑map distances back to original vertex ordering
            long[] originalDist = new long[graph.VertexCount];
            int[] originalPred = new int[graph.VertexCount];
            for (int i = 0; i < graph.VertexCount; i++)
            {
                int permIdx = permuted.Permutation[i];
                originalDist[i] = permutedResult.Distances[permIdx];
                int predPerm = permutedResult.Predecessors[permIdx];
                originalPred[i] = predPerm == -1 ? -1 : permuted.InversePermutation[predPerm];
            }

            return new ShortestPathResult(originalDist, originalPred);
        }

        private static void ValidateInput(Graph graph, int source)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (source < 0 || source >= graph.VertexCount)
                throw new ArgumentOutOfRangeException(nameof(source));
        }
    }
}
