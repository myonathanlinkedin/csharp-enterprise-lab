using System;
using System.Diagnostics;

namespace LSMTreeEngine
{
    internal static class Program
    {
        private static void Main()
        {
            // Basic functional tests
            TestBasicPutGet();
            TestDelete();
            TestFlushAndRead();
            TestCompaction();
            TestOverwriteAndTombstoneHandling();

            Console.WriteLine("All LSM‑tree unit tests passed.");
        }

        private static void TestBasicPutGet()
        {
            var tree = new LSMTree(memTableFlushThreshold: 10);
            tree.Put("a", "1");
            tree.Put("b", "2");
            tree.Put("c", "3");

            Debug.Assert(tree.Get("a") == "1");
            Debug.Assert(tree.Get("b") == "2");
            Debug.Assert(tree.Get("c") == "3");
            Debug.Assert(tree.Get("nonexistent") == null);
        }

        private static void TestDelete()
        {
            var tree = new LSMTree(memTableFlushThreshold: 10);
            tree.Put("x", "100");
            Debug.Assert(tree.Get("x") == "100");
            tree.Delete("x");
            Debug.Assert(tree.Get("x") == null);
        }

        private static void TestFlushAndRead()
        {
            var tree = new LSMTree(memTableFlushThreshold: 2); // force early flush
            tree.Put("k1", "v1"); // memtable size 1
            tree.Put("k2", "v2"); // triggers flush
            Debug.Assert(tree.GetMemTable().Count == 0);
            Debug.Assert(tree.GetSSTables().Count == 1);
            Debug.Assert(tree.Get("k1") == "v1");
            Debug.Assert(tree.Get("k2") == "v2");

            // Add more entries to create a second SSTable
            tree.Put("k3", "v3");
            tree.Put("k4", "v4"); // flush again
            Debug.Assert(tree.GetSSTables().Count == 2);
            Debug.Assert(tree.Get("k3") == "v3");
            Debug.Assert(tree.Get("k4") == "v4");
        }

        private static void TestCompaction()
        {
            var tree = new LSMTree(memTableFlushThreshold: 2, maxSSTableCountBeforeCompaction: 2);
            // Create three SSTables to trigger compaction
            tree.Put("a", "1");
            tree.Put("b", "2"); // flush -> SSTable0
            tree.Put("c", "3");
            tree.Put("d", "4"); // flush -> SSTable1
            tree.Put("e", "5");
            tree.Put("f", "6"); // flush -> SSTable2 triggers compaction of oldest two

            Debug.Assert(tree.GetSSTables().Count == 2); // after compaction
            // Verify that all keys are still readable
            Debug.Assert(tree.Get("a") == "1");
            Debug.Assert(tree.Get("b") == "2");
            Debug.Assert(tree.Get("c") == "3");
            Debug.Assert(tree.Get("d") == "4");
            Debug.Assert(tree.Get("e") == "5");
            Debug.Assert(tree.Get("f") == "6");
        }

        private static void TestOverwriteAndTombstoneHandling()
        {
            var tree = new LSMTree(memTableFlushThreshold: 2, maxSSTableCountBeforeCompaction: 2);
            tree.Put("dup", "old");
            tree.Put("dup", "new"); // memtable now holds latest version
            tree.Flush(); // SSTable0 contains "dup":"new"

            // Overwrite again after flush
            tree.Put("dup", "newer");
            tree.Delete("dup"); // tombstone in memtable
            tree.Flush(); // SSTable1 contains tombstone for "dup"

            // At this point we have two SSTables; compaction should drop the key entirely
            tree.Put("x", "1");
            tree.Put("y", "2"); // trigger another flush and compaction
            Debug.Assert(tree.Get("dup") == null);
            Debug.Assert(tree.Get("x") == "1");
            Debug.Assert(tree.Get("y") == "2");
        }
    }
}
