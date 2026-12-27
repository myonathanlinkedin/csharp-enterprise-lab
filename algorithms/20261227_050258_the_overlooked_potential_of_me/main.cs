using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ServerlessMemorySharing;

namespace ServerlessMemorySharing
{
    internal static class Program
    {
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        private static void Main()
        {
            try
            {
                TestSingleThreadReuse();
                TestMultipleSizes();
                TestConcurrentRentDispose().GetAwaiter().GetResult();
                Console.WriteLine($"All tests completed. Passed: {_testsPassed}, Failed: {_testsFailed}");
                if (_testsFailed > 0) Environment.Exit(1);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Unexpected exception: {ex}");
                Environment.Exit(1);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                _testsFailed++;
                throw new InvalidOperationException($"Assertion failed: {message}");
            }
            else
            {
                _testsPassed++;
            }
        }

        // Test that a buffer returned to the pool is reused on the next rent of the same size.
        private static void TestSingleThreadReuse()
        {
            var pool = SharedMemoryPool.Instance;
            MemoryBlock block1 = pool.Rent(1024);
            byte[] buffer1 = block1.Buffer;
            buffer1[0] = 42;
            block1.Dispose();

            MemoryBlock block2 = pool.Rent(1024);
            byte[] buffer2 = block2.Buffer;

            // The pool should have given back the same array instance.
            Assert(Object.ReferenceEquals(buffer1, buffer2), "Buffer should be reused after dispose.");
            // The buffer must have been cleared.
            Assert(buffer2[0] == 0, "Buffer should be cleared on return.");

            block2.Dispose();
        }

        // Test that distinct sizes are kept in separate buckets.
        private static void TestMultipleSizes()
        {
            var pool = SharedMemoryPool.Instance;
            using (var b512 = pool.Rent(512))
            using (var b1024 = pool.Rent(1024))
            {
                Assert(b512.Buffer.Length == 512, "Buffer length 512 expected.");
                Assert(b1024.Buffer.Length == 1024, "Buffer length 1024 expected.");
                Assert(!Object.ReferenceEquals(b512.Buffer, b1024.Buffer), "Buffers of different sizes must not be the same instance.");
            }
        }

        // Stress test with many concurrent rentals and disposals.
        private static async Task TestConcurrentRentDispose()
        {
            var pool = SharedMemoryPool.Instance;
            const int iterations = 10_000;
            const int parallelism = 8;
            var tasks = new List<Task>(parallelism);

            for (int p = 0; p < parallelism; p++)
            {
                tasks.Add(Task.Run(() =>
                {
                    var rnd = new Random(Thread.CurrentThread.ManagedThreadId);
                    for (int i = 0; i < iterations; i++)
                    {
                        int size = (rnd.Next(0, 3) + 1) * 256; // 256, 512, 768
                        using (var block = pool.Rent(size))
                        {
                            // Simulate work.
                            block.Buffer[0] = (byte)size;
                        }
                    }
                }));
            }

            await Task.WhenAll(tasks);
            // If we reach here without exception, the pool behaved correctly under concurrency.
            Assert(true, "Concurrent rent/dispose completed without error.");
        }
    }
}
