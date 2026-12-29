using System;

namespace DisaggregatedSharedMemory
{
    /// <summary>
    /// Represents the operational state of a node in the disaggregated system.
    /// </summary>
    public enum NodeState
    {
        Up,
        Down
    }

    /// <summary>
    /// A node that can host memory pages. Nodes can be toggled between Up and Down.
    /// </summary>
    public sealed class Node
    {
        public int Id { get; }

        private NodeState _state;
        public NodeState State
        {
            get => _state;
            set => _state = value;
        }

        public Node(int id, NodeState initialState = NodeState.Up)
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id), "Node id must be non‑negative.");
            Id = id;
            _state = initialState;
        }
    }

    /// <summary>
    /// A fixed‑size memory page owned by a node.
    /// </summary>
    public sealed class MemoryPage
    {
        public const int PageSize = 4096; // 4 KiB pages

        public int PageId { get; }
        public int OwnerNodeId { get; }
        private readonly byte[] _data;

        public MemoryPage(int pageId, int ownerNodeId)
        {
            if (pageId < 0) throw new ArgumentOutOfRangeException(nameof(pageId));
            if (ownerNodeId < 0) throw new ArgumentOutOfRangeException(nameof(ownerNodeId));

            PageId = pageId;
            OwnerNodeId = ownerNodeId;
            _data = new byte[PageSize];
        }

        /// <summary>
        /// Reads a slice of the page.
        /// </summary>
        public byte[] Read(int offset, int length)
        {
            if (offset < 0 || length < 0) throw new ArgumentOutOfRangeException("Offset and length must be non‑negative.");
            if (offset + length > PageSize) throw new ArgumentException("Read exceeds page bounds.");

            var result = new byte[length];
            Array.Copy(_data, offset, result, 0, length);
            return result;
        }

        /// <summary>
        /// Writes a slice into the page.
        /// </summary>
        public void Write(int offset, byte[] source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
            if (offset + source.Length > PageSize) throw new ArgumentException("Write exceeds page bounds.");

            Array.Copy(source, 0, _data, offset, source.Length);
        }
    }

    /// <summary>
    /// Exception thrown when an operation targets a node that is currently Down.
    /// </summary>
    public sealed class NodeUnavailableException : InvalidOperationException
    {
        public int NodeId { get; }

        public NodeUnavailableException(int nodeId)
            : base($"Node {nodeId} is unavailable (Down).")
        {
            NodeId = nodeId;
        }
    }

    /// <summary>
    /// Exception thrown when a requested page does not exist.
    /// </summary>
    public sealed class PageNotFoundException : KeyNotFoundException
    {
        public int PageId { get; }

        public PageNotFoundException(int pageId)
            : base($"Memory page {pageId} not found.")
        {
            PageId = pageId;
        }
    }
}
