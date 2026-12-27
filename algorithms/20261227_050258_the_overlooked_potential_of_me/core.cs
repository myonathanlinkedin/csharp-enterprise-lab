using System.Collections.Generic;
using System;
using System.Collections.Concurrent;

namespace ServerlessMemorySharing
{
    /// <summary>
    /// Represents a rented memory buffer that returns to the pool when disposed.
    /// </summary>
    public sealed class MemoryBlock : IDisposable
    {
        private readonly SharedMemoryPool _pool;
        private bool _disposed;

        /// <summary>
        /// The underlying byte array. Consumers may read/write directly.
        /// </summary>
        public byte[] Buffer { get; }

        internal MemoryBlock(byte[] buffer, SharedMemoryPool pool)
        {
            Buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _disposed = false;
        }

        /// <summary>
        /// Returns the buffer to the originating pool. Subsequent calls are ignored.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _pool.Return(Buffer);
            _disposed = true;
        }
    }

    /// <summary>
    /// Thread‑safe pool that shares byte[] instances across logical serverless invocations.
    /// </summary>
    public sealed class SharedMemoryPool
    {
        private readonly ConcurrentDictionary<int, ConcurrentStack<byte[]>> _buckets;
        private static readonly Lazy<SharedMemoryPool> _lazyInstance = new(() => new SharedMemoryPool());

        /// <summary>
        /// Global singleton instance.
        /// </summary>
        public static SharedMemoryPool Instance => _lazyInstance.Value;

        private SharedMemoryPool()
        {
            _buckets = new ConcurrentDictionary<int, ConcurrentStack<byte[]>>();
        }

        /// <summary>
        /// Rents a buffer of at least <paramref name="size"/> bytes.
        /// The returned <see cref="MemoryBlock"/> must be disposed to return the buffer.
        /// </summary>
        public MemoryBlock Rent(int size)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size), "Size must be positive.");

            // Use exact size as bucket key; could be rounded to power‑of‑two for real‑world use.
            var stack = _buckets.GetOrAdd(size, _ => new ConcurrentStack<byte[]>());

            if (!stack.TryPop(out var buffer))
            {
                buffer = new byte[size];
            }

            return new MemoryBlock(buffer, this);
        }

        internal void Return(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));

            var size = buffer.Length;
            var stack = _buckets.GetOrAdd(size, _ => new ConcurrentStack<byte[]>());
            // Clear the buffer to avoid accidental data leakage between invocations.
            Array.Clear(buffer, 0, size);
            stack.Push(buffer);
        }
    }
}
