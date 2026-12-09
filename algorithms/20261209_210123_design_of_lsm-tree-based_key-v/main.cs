using System;
using System.Collections.Generic;

namespace LSMTreeDemo
{
    internal static class Program
    {
        private static void Assert(bool condition, string message = null)
        {
            if (!condition)
                throw new InvalidOperationException(message ?? "Assertion failed");
        }

        static void Main()
        {
            // Basic functionality test.
            var tree = new LSMTree(new LSMTreeConfig(maxRunsPerLevel: 2, maxLevels: 3, memTableFlushThreshold: 3));

            // Insert a few keys.
            tree.Put("apple", "red");
            tree.Put("banana", "yellow");
            tree.Put("cherry", "red"); // Triggers first flush (threshold=3)

            Assert(tree.Get("apple") == "red", "apple should be red");
            Assert(tree.Get("banana") == "yellow", "banana should be yellow");
            Assert(tree.Get("cherry") == "red", "cherry should be red");
            Assert(tree.Get("date") == null, "date not present");

            // Update a key and delete another.
            tree.Put("banana", "green");
            tree.Delete("apple");
            tree.Put("date", "brown"); // Flush again (3 entries in memtable)

            // At this point compaction may have occurred.
            Assert(tree.Get("banana") == "green", "banana should be updated to green");
            Assert(tree.Get("apple") == null, "apple should be deleted");
            Assert(tree.Get("date") == "brown", "date should be brown");
            Assert(tree.Get("cherry") == "red", "cherry should remain red");

            // Stress test: many inserts to force multiple compactions.
            for (int i = 0; i < 30; i++)
            {
                string key = "k" + i;
                string val = "v" + i;
                tree.Put(key, val);
            }

            // Verify a random sample.
            for (int i = 0; i < 30; i += 5)
            {
                string key = "k" + i;
                string expected = "v" + i;
                Assert(tree.Get(key) == expected, $"Key {key} should map to {expected}");
            }

            // Verify that bounded tail invariant holds: no level exceeds max runs.
            VerifyTailBound(tree, expectedMaxRunsPerLevel: 2, expectedMaxLevels: 3);

            Console.WriteLine("All LSM‑Tree tests passed.");
        }

        private static void VerifyTailBound(LSMTree tree, int expectedMaxRunsPerLevel, int expectedMaxLevels)
        {
            // Use reflection to inspect private fields (allowed for testing only).
            var levelsField = typeof(LSMTree).GetField("_levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var levels = (List<Level>)levelsField.GetValue(tree);
            Assert(levels.Count <= expectedMaxLevels, "Exceeded maximum number of levels.");

            foreach (var level in levels)
            {
                Assert(level.Runs.Count <= expectedMaxRunsPerLevel,
                    $"Level has {level.Runs.Count} runs, exceeding bound of {expectedMaxRunsPerLevel}");
            }
        }
    }
}
