using System;
using System.Collections.Generic;
using System.Linq;

namespace DistributedSnapshot
{
    public sealed class DistributedSystem
    {
        private readonly List<Node> _nodes = new List<Node>();
        private readonly List<Channel> _channels = new List<Channel>();
        private readonly Dictionary<int, SnapshotRecord> _globalSnapshot = new Dictionary<int, SnapshotRecord>();
        private int _nextChannelId = 0;

        // Adds a node to the system.
        public void AddNode(Node node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (_nodes.Any(n => n.Id == node.Id))
                throw new InvalidOperationException($"Node with Id {node.Id} already exists.");

            _nodes.Add(node);
        }

        // Connects two nodes with a unidirectional channel.
        public Channel AddChannel(Node source, Node target)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (target == null) throw new ArgumentNullException(nameof(target));

            var channel = new Channel(_nextChannelId++, source, target);
            _channels.Add(channel);
            source.Outgoing.Add(channel);
            target.Incoming.Add(channel);
            return channel;
        }

        // Initiates a global snapshot from the node with the given Id.
        public void InitiateSnapshot(int initiatorNodeId)
        {
            var initiator = _nodes.FirstOrDefault(n => n.Id == initiatorNodeId)
                ?? throw new InvalidOperationException($"Node {initiatorNodeId} not found.");

            // Subscribe to snapshot completion events.
            foreach (var node in _nodes)
            {
                node.SnapshotCompleted += OnNodeSnapshotCompleted;
            }

            initiator.InitiateSnapshot();
        }

        // Event handler called when a node finishes its local snapshot.
        private void OnNodeSnapshotCompleted(object sender, SnapshotRecord record)
        {
            var node = sender as Node ?? throw new InvalidOperationException("Sender is not a Node.");
            _globalSnapshot[node.Id] = record;

            // If all nodes have reported, we can stop listening.
            if (_globalSnapshot.Count == _nodes.Count)
            {
                foreach (var n in _nodes)
                {
                    n.SnapshotCompleted -= OnNodeSnapshotCompleted;
                }
            }
        }

        // Returns the collected global snapshot; throws if snapshot not yet complete.
        public Dictionary<int, SnapshotRecord> GetGlobalSnapshot()
        {
            if (_globalSnapshot.Count != _nodes.Count)
                throw new InvalidOperationException("Snapshot not yet complete.");

            // Return a shallow copy to preserve encapsulation.
            return new Dictionary<int, SnapshotRecord>(_globalSnapshot);
        }

        // Delivers all pending messages in all channel buffers.
        // The method processes messages in FIFO order per channel.
        public void Drain()
        {
            bool progress;
            do
            {
                progress = false;
                foreach (var channel in _channels)
                {
                    while (channel.Buffer.Count > 0)
                    {
                        var msg = channel.Dequeue();
                        channel.Target.ReceiveMessage(msg, channel);
                        progress = true;
                    }
                }
            } while (progress);
        }

        // Helper to retrieve a node by Id.
        public Node GetNode(int id) => _nodes.FirstOrDefault(n => n.Id == id);
    }
}
