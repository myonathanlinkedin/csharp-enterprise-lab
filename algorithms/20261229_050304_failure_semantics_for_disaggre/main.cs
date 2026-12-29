using System;
using System.Collections.Generic;

namespace DisaggregatedSharedMemory
{
    internal static class Program
    {
        private static void Assert(bool condition, string message = "Assertion failed.")
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void ExpectException<TException>(Action action, string description) where TException : Exception
        {
            try
            {
                action();
                throw new InvalidOperationException($"Expected exception of type {typeof(TException).Name} was not thrown: {description}");
            }
            catch (TException)
            {
                // Expected path.
            }
        }

        private static void RunAllTests()
        {
            // Test 1: Basic node registration and page allocation.
            var engine = new DisaggregatedSharedMemoryEngine();
            engine.AddNode(new Node(0));
            engine.AddNode(new Node(1, NodeState.Down));
            Assert(engine.NodeCount == 2, "Node count should be 2 after registration.");

            int pageA = engine.AllocatePage(0);
            int pageB = engine.AllocatePage(1);
            Assert(engine.PageCount == 2, "Page count should be 2 after allocation.");

            // Test 2: Successful read/write on an Up node.
            byte[] payload = new byte[] { 10, 20, 30, 40 };
            engine.Write(pageA, 0, payload);
            var readBack = engine.Read(pageA, 0, payload.Length);
            Assert(readBack.Length == payload.Length, "Read length mismatch.");
            for (int i = 0; i < payload.Length; i++)
                Assert(readBack[i] == payload[i], $"Byte {i} mismatch after write/read.");

            // Test 3: Failure semantics – operations on a Down node must throw.
            ExpectException<NodeUnavailableException>(() => engine.Read(pageB, 0, 1), "Read from Down node should fail.");
            ExpectException<NodeUnavailableException>(() => engine.Write(pageB, 0, new byte[] { 1 }), "Write to Down node should fail.");

            // Test 4: Transition node state from Down to Up and verify operations succeed.
            engine.SetNodeState(1, NodeState.Up);
            engine.Write(pageB, 100, new byte[] { 99 });
            var val = engine.Read(pageB, 100, 1)[0];
            Assert(val == 99, "Value after node recovery mismatch.");

            // Test 5: Bounds checking – reads/writes beyond page size must throw.
            ExpectException<ArgumentException>(() => engine.Read(pageA, MemoryPage.PageSize - 2, 5), "Read beyond page bounds should fail.");
            ExpectException<ArgumentException>(() => engine.Write(pageA, MemoryPage.PageSize - 1, new byte[] { 1, 2 }), "Write beyond page bounds should fail.");

            // Test 6: Removing a node also removes its pages.
            engine.RemoveNode(0);
            Assert(engine.NodeCount == 1, "Node count after removal should be 1.");
            Assert(engine.PageCount == 1, "Only page owned by node 1 should remain.");
            ExpectException<PageNotFoundException>(() => engine.Read(pageA, 0, 1), "Reading a page whose node was removed should fail.");

            // Test 7: Attempt to allocate a page on a non‑existent node.
            ExpectException<KeyNotFoundException>(() => engine.AllocatePage(42), "Allocation on unknown node should fail.");

            // Test 8: Duplicate node registration must be rejected.
            ExpectException<ArgumentException>(() => engine.AddNode(new Node(1)), "Adding duplicate node id should fail.");

            // Test 9: Verify that setting state on unknown node throws.
            ExpectException<KeyNotFoundException>(() => engine.SetNodeState(99, NodeState.Up), "Setting state on unknown node should fail.");

            // Test 10: Verify that removing unknown node throws.
            ExpectException<KeyNotFoundException>(() => engine.RemoveNode(99), "Removing unknown node should fail.");

            Console.WriteLine("All unit tests passed.");
        }

        private static void Demo()
        {
            var engine = new DisaggregatedSharedMemoryEngine();
            engine.AddNode(new Node(0));
            engine.AddNode(new Node(1));

            int page0 = engine.AllocatePage(0);
            int page1 = engine.AllocatePage(1);

            // Fill page0 with a pattern.
            var pattern = new byte[MemoryPage.PageSize];
            for (int i = 0; i < pattern.Length; i++) pattern[i] = (byte)(i % 256);
            engine.Write(page0, 0, pattern);

            // Simulate failure of node 0.
            engine.SetNodeState(0, NodeState.Down);
            ExpectException<NodeUnavailableException>(() => engine.Read(page0, 0, 1), "Read after node failure should fail.");

            // Recover node 0.
            engine.SetNodeState(0, NodeState.Up);
            var firstByte = engine.Read(page0, 0, 1)[0];
            Assert(firstByte == pattern[0], "Recovered node should return original data.");

            Console.WriteLine("Demo completed successfully.");
        }

        static void Main()
        {
            RunAllTests();
            Demo();
        }
    }
}
