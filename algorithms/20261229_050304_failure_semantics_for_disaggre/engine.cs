using System;
using System.Collections.Generic;

namespace DisaggregatedSharedMemory
{
    /// <summary>
    /// Core engine implementing a deterministic disaggregated shared memory with failure semantics.
    /// All operations are O(1) with respect to the number of nodes/pages.
    /// </summary>
    public sealed class DisaggregatedSharedMemoryEngine
    {
        private readonly Dictionary<int, Node> _nodes = new Dictionary<int, Node>();
        private readonly Dictionary<int, MemoryPage> _pages = new Dictionary<int, MemoryPage>();
        private int _nextPageId = 0;

        /// <summary>
        /// Registers a new node. Throws if a node with the same id already exists.
        /// </summary>
        public void AddNode(Node node)
        {
            if (node is null) throw new ArgumentNullException(nameof(node));
            if (_nodes.ContainsKey(node.Id))
                throw new ArgumentException($"Node with id {node.Id} already exists.");

            _nodes[node.Id] = node;
        }

        /// <summary>
        /// Removes a node. All pages owned by the node are also removed.
        /// </summary>
        public void RemoveNode(int nodeId)
        {
            if (!_nodes.Remove(nodeId))
                throw new KeyNotFoundException($"Node {nodeId} does not exist.");

            var pagesToRemove = new List<int>();
            foreach (var kvp in _pages)
            {
                if (kvp.Value.OwnerNodeId == nodeId)
                    pagesToRemove.Add(kvp.Key);
            }

            foreach (var pid in pagesToRemove)
                _pages.Remove(pid);
        }

        /// <summary>
        /// Sets the operational state of a node.
        /// </summary>
        public void SetNodeState(int nodeId, NodeState newState)
        {
            if (!_nodes.TryGetValue(nodeId, out var node))
                throw new KeyNotFoundException($"Node {nodeId} does not exist.");

            node.State = newState;
        }

        /// <summary>
        /// Allocates a new page on the specified node. Returns the page identifier.
        /// </summary>
        public int AllocatePage(int ownerNodeId)
        {
            if (!_nodes.TryGetValue(ownerNodeId, out var node))
                throw new KeyNotFoundException($"Node {ownerNodeId} does not exist.");

            // Allocation is allowed regardless of node state; the page exists but cannot be accessed while node is Down.
            var pageId = _nextPageId++;
            var page = new MemoryPage(pageId, ownerNodeId);
            _pages[pageId] = page;
            return pageId;
        }

        /// <summary>
        /// Reads data from a page. Throws NodeUnavailableException if the owning node is Down.
        /// </summary>
        public byte[] Read(int pageId, int offset, int length)
        {
            var page = GetPageOrThrow(pageId);
            var node = GetNodeOrThrow(page.OwnerNodeId);

            if (node.State != NodeState.Up)
                throw new NodeUnavailableException(node.Id);

            return page.Read(offset, length);
        }

        /// <summary>
        /// Writes data to a page. Throws NodeUnavailableException if the owning node is Down.
        /// </summary>
        public void Write(int pageId, int offset, byte[] data)
        {
            var page = GetPageOrThrow(pageId);
            var node = GetNodeOrThrow(page.OwnerNodeId);

            if (node.State != NodeState.Up)
                throw new NodeUnavailableException(node.Id);

            page.Write(offset, data);
        }

        /// <summary>
        /// Retrieves a page or throws PageNotFoundException.
        /// </summary>
        private MemoryPage GetPageOrThrow(int pageId)
        {
            if (!_pages.TryGetValue(pageId, out var page))
                throw new PageNotFoundException(pageId);
            return page;
        }

        /// <summary>
        /// Retrieves a node or throws KeyNotFoundException.
        /// </summary>
        private Node GetNodeOrThrow(int nodeId)
        {
            if (!_nodes.TryGetValue(nodeId, out var node))
                throw new KeyNotFoundException($"Node {nodeId} does not exist.");
            return node;
        }

        /// <summary>
        /// Returns the total number of registered nodes (for testing/diagnostics).
        /// </summary>
        public int NodeCount => _nodes.Count;

        /// <summary>
        /// Returns the total number of allocated pages (for testing/diagnostics).
        /// </summary>
        public int PageCount => _pages.Count;
    }
}
