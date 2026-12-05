using System;
using System.Collections.Generic;
using System.Linq;

namespace SubexpAlgorithms
{
    public static class SetCoverSolver
    {
        // Public entry point
        public static SetCoverResult Solve(SetCoverProblem problem)
        {
            if (problem == null) throw new ArgumentNullException(nameof(problem));
            var chosen = new List<int>();
            bool success = SolveRecursive(problem.Universe, problem.Subsets, problem.MaxSets, chosen);
            return new SetCoverResult(success, success ? new List<int>(chosen) : new List<int>());
        }

        // Recursive backtracking with simple heuristic (choose element with fewest covering subsets)
        private static bool SolveRecursive(
            HashSet<int> remaining,
            List<HashSet<int>> subsets,
            int remainingSets,
            List<int> chosenIndices)
        {
            if (remaining.Count == 0) return true;
            if (remainingSets == 0) return false;

            // Heuristic: pick element that appears in the fewest subsets
            int pivot = -1;
            int minCover = int.MaxValue;
            var elementToSubsets = new Dictionary<int, List<int>>();

            for (int i = 0; i < subsets.Count; i++)
            {
                foreach (int elem in subsets[i])
                {
                    if (!remaining.Contains(elem)) continue;
                    if (!elementToSubsets.TryGetValue(elem, out var list))
                    {
                        list = new List<int>();
                        elementToSubsets[elem] = list;
                    }
                    list.Add(i);
                }
            }

            foreach (var kvp in elementToSubsets)
            {
                if (kvp.Value.Count < minCover)
                {
                    minCover = kvp.Value.Count;
                    pivot = kvp.Key;
                    if (minCover == 1) break; // optimal heuristic
                }
            }

            if (pivot == -1) return false; // no covering subset exists

            foreach (int subsetIdx in elementToSubsets[pivot])
            {
                var subset = subsets[subsetIdx];
                // Prepare new remaining set
                var newRemaining = new HashSet<int>(remaining);
                newRemaining.ExceptWith(subset);

                chosenIndices.Add(subsetIdx);
                bool ok = SolveRecursive(newRemaining, subsets, remainingSets - 1, chosenIndices);
                if (ok) return true;
                chosenIndices.RemoveAt(chosenIndices.Count - 1);
            }

            return false;
        }
    }

    public static class HamiltonianSolver
    {
        // Public entry point
        public static HamiltonianResult FindHamiltonianCycle(Graph graph)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (graph.VertexCount == 0) return new HamiltonianResult(true, new List<int>());

            // Use bitmask for visited vertices (supports up to 32 vertices)
            if (graph.VertexCount > 32)
                throw new NotSupportedException("Current implementation supports up to 32 vertices.");

            int n = graph.VertexCount;
            var path = new int[n];
            int start = 0; // arbitrary start vertex
            int visitedMask = 1 << start;
            path[0] = start;

            bool found = Search(start, visitedMask, 1, path, graph);
            if (!found) return new HamiltonianResult(false, new List<int>());

            var cycle = new List<int>(path);
            cycle.Add(start); // close the cycle
            return new HamiltonianResult(true, cycle);
        }

        private static bool Search(int current, int visitedMask, int depth, int[] path, Graph graph)
        {
            int n = graph.VertexCount;
            if (depth == n)
            {
                // Check if there is an edge back to the start vertex
                return graph.Adj[current].Contains(path[0]);
            }

            foreach (int neighbor in graph.Adj[current])
            {
                int bit = 1 << neighbor;
                if ((visitedMask & bit) != 0) continue; // already visited

                path[depth] = neighbor;
                if (Search(neighbor, visitedMask | bit, depth + 1, path, graph))
                    return true;
            }

            return false;
        }
    }
}
