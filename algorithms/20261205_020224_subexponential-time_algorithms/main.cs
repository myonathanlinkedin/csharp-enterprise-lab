using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SubexpAlgorithms
{
    internal static class Program
    {
        private static void Main()
        {
            TestSetCoverSuccess();
            TestSetCoverFailure();
            TestSetCoverEmptyUniverse();
            TestHamiltonianTriangle();
            TestHamiltonianSquare();
            TestHamiltonianPathNoCycle();

            Console.WriteLine("All assertions passed.");
        }

        private static void TestSetCoverSuccess()
        {
            var universe = new[] { 1, 2, 3, 4 };
            var subsets = new List<HashSet<int>>
            {
                new HashSet<int>{1,2},
                new HashSet<int>{2,3},
                new HashSet<int>{3,4},
                new HashSet<int>{4,1}
            };
            var problem = new SetCoverProblem(universe, subsets, maxSets: 2);
            var result = SetCoverSolver.Solve(problem);
            Debug.Assert(result.IsCover, "Expected a covering solution.");
            Debug.Assert(result.ChosenSubsetIndices.Count == 2, "Expected exactly two subsets.");
            // Verify that chosen subsets indeed cover the universe
            var covered = new HashSet<int>();
            foreach (int idx in result.ChosenSubsetIndices)
                covered.UnionWith(subsets[idx]);
            Debug.Assert(covered.SetEquals(universe), "Chosen subsets do not cover the universe.");
        }

        private static void TestSetCoverFailure()
        {
            var universe = new[] { 1, 2, 3 };
            var subsets = new List<HashSet<int>>
            {
                new HashSet<int>{1},
                new HashSet<int>{2}
                // No subset contains 3
            };
            var problem = new SetCoverProblem(universe, subsets, maxSets: 2);
            var result = SetCoverSolver.Solve(problem);
            Debug.Assert(!result.IsCover, "Expected no covering solution.");
            Debug.Assert(result.ChosenSubsetIndices.Count == 0, "No subsets should be chosen on failure.");
        }

        private static void TestSetCoverEmptyUniverse()
        {
            var universe = new int[] { };
            var subsets = new List<HashSet<int>>
            {
                new HashSet<int>{1,2}
            };
            var problem = new SetCoverProblem(universe, subsets, maxSets: 0);
            var result = SetCoverSolver.Solve(problem);
            Debug.Assert(result.IsCover, "Empty universe should be trivially covered.");
            Debug.Assert(result.ChosenSubsetIndices.Count == 0, "No subsets needed for empty universe.");
        }

        private static void TestHamiltonianTriangle()
        {
            var g = new Graph(3);
            g.AddEdge(0, 1);
            g.AddEdge(1, 2);
            g.AddEdge(2, 0);
            var res = HamiltonianSolver.FindHamiltonianCycle(g);
            Debug.Assert(res.Exists, "Triangle should have a Hamiltonian cycle.");
            Debug.Assert(res.Cycle.Count == 4, "Cycle length should be vertices+1 (closed).");
            // Verify adjacency
            for (int i = 0; i < res.Cycle.Count - 1; i++)
            {
                int u = res.Cycle[i];
                int v = res.Cycle[i + 1];
                Debug.Assert(g.Adj[u].Contains(v), $"Edge {u}-{v} must exist.");
            }
        }

        private static void TestHamiltonianSquare()
        {
            var g = new Graph(4);
            g.AddEdge(0, 1);
            g.AddEdge(1, 2);
            g.AddEdge(2, 3);
            g.AddEdge(3, 0);
            g.AddEdge(0, 2); // diagonal to ensure Hamiltonian cycle exists
            var res = HamiltonianSolver.FindHamiltonianCycle(g);
            Debug.Assert(res.Exists, "Square with diagonal should have a Hamiltonian cycle.");
            Debug.Assert(res.Cycle.Count == 5, "Cycle length should be vertices+1 (closed).");
        }

        private static void TestHamiltonianPathNoCycle()
        {
            var g = new Graph(3);
            g.AddEdge(0, 1);
            g.AddEdge(1, 2);
            // No edge between 0 and 2 => no Hamiltonian cycle
            var res = HamiltonianSolver.FindHamiltonianCycle(g);
            Debug.Assert(!res.Exists, "Path of length 2 should not have a Hamiltonian cycle.");
        }
    }
}
