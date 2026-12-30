using System;
using System.Collections.Generic;

namespace DistributedSnapshot
{
    public enum MessageKind
    {
        Application,
        Marker
    }

    public sealed class Message
    {
        public MessageKind Kind { get; }
        public int Payload { get; }
        public int SenderId { get; }

        public Message(MessageKind kind, int payload, int senderId)
        {
            Kind = kind;
            Payload = payload;
            SenderId = senderId;
        }
    }

    public sealed class Channel
    {
        public int Id { get; }
        public Node Source { get; }
        public Node Target { get; }

        // Messages that have been sent but not yet delivered.
        public Queue<Message> Buffer { get; } = new Queue<Message>();

        public Channel(int id, Node source, Node target)
        {
            Id = id;
            Source = source ?? throw new ArgumentNullException(nameof(source));
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        // Enqueue a message into the channel buffer.
        public void Enqueue(Message msg)
        {
            Buffer.Enqueue(msg);
        }

        // Dequeue a message; returns null if empty.
        public Message Dequeue()
        {
            return Buffer.Count > 0 ? Buffer.Dequeue() : null;
        }
    }

    // Represents the snapshot taken at a node.
    public sealed class SnapshotRecord
    {
        public int LocalState { get; set; }

        // Key: channel Id, Value: list of application messages that were in transit on that channel.
        public Dictionary<int, List<Message>> ChannelStates { get; } = new Dictionary<int, List<Message>>();
    }

    public sealed class Node
    {
        public int Id { get; }
        public int State { get; private set; }

        public List<Channel> Outgoing { get; } = new List<Channel>();
        public List<Channel> Incoming { get; } = new List<Channel>();

        // Snapshot bookkeeping.
        private bool _isRecording;
        private SnapshotRecord _currentSnapshot;
        private readonly HashSet<int> _markerReceivedChannels = new HashSet<int>();
        private readonly Dictionary<int, List<Message>> _recordedChannelMessages = new Dictionary<int, List<Message>>();

        public Node(int id)
        {
            Id = id;
        }

        // Send an application message on a specific outgoing channel.
        public void SendApplication(int payload, Channel channel)
        {
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            if (!Outgoing.Contains(channel))
                throw new InvalidOperationException("Channel is not an outgoing channel of this node.");

            var msg = new Message(MessageKind.Application, payload, Id);
            channel.Enqueue(msg);
        }

        // Internal method used by the system to deliver a message from a channel.
        internal void ReceiveMessage(Message msg, Channel viaChannel)
        {
            if (msg == null) throw new ArgumentNullException(nameof(msg));
            if (viaChannel == null) throw new ArgumentNullException(nameof(viaChannel));

            switch (msg.Kind)
            {
                case MessageKind.Application:
                    // If we are recording and have not yet received a marker on this channel,
                    // record the message as part of the channel state.
                    if (_isRecording && !_markerReceivedChannels.Contains(viaChannel.Id))
                    {
                        _recordedChannelMessages[viaChannel.Id].Add(msg);
                    }

                    // Process the application message (simple state increment).
                    State += msg.Payload;
                    break;

                case MessageKind.Marker:
                    ProcessMarker(viaChannel);
                    break;

                default:
                    throw new InvalidOperationException("Unknown message kind.");
            }
        }

        // Initiates a snapshot from this node.
        public void InitiateSnapshot()
        {
            if (_isRecording)
                throw new InvalidOperationException("Snapshot already in progress on this node.");

            // Record local state.
            _currentSnapshot = new SnapshotRecord { LocalState = State };
            _isRecording = true;

            // Initialize per‑channel recording structures.
            foreach (var inc in Incoming)
            {
                _recordedChannelMessages[inc.Id] = new List<Message>();
                // No marker received yet on any incoming channel.
            }

            // Send marker on all outgoing channels.
            foreach (var outc in Outgoing)
            {
                var marker = new Message(MessageKind.Marker, 0, Id);
                outc.Enqueue(marker);
            }
        }

        // Handles receipt of a marker message.
        private void ProcessMarker(Channel viaChannel)
        {
            if (!_isRecording)
            {
                // First marker received: start recording.
                _currentSnapshot = new SnapshotRecord { LocalState = State };
                _isRecording = true;

                // Initialize per‑channel recording structures.
                foreach (var inc in Incoming)
                {
                    _recordedChannelMessages[inc.Id] = new List<Message>();
                }

                // For the channel on which the marker arrived, the recorded list stays empty.
                // Send markers on all outgoing channels.
                foreach (var outc in Outgoing)
                {
                    var marker = new Message(MessageKind.Marker, 0, Id);
                    outc.Enqueue(marker);
                }
            }

            // Mark that we have received the marker on this channel.
            _markerReceivedChannels.Add(viaChannel.Id);

            // If markers have been received on all incoming channels, finalize snapshot.
            if (_markerReceivedChannels.Count == Incoming.Count)
            {
                FinalizeSnapshot();
            }
        }

        // Finalizes the snapshot and makes it available to the system.
        private void FinalizeSnapshot()
        {
            // Transfer recorded channel messages into the snapshot record.
            foreach (var kvp in _recordedChannelMessages)
            {
                // Clone the list to avoid later mutation.
                _currentSnapshot.ChannelStates[kvp.Key] = new List<Message>(kvp.Value);
            }

            // Reset recording state.
            _isRecording = false;
            _markerReceivedChannels.Clear();
            _recordedChannelMessages.Clear();

            // Notify the system that this node's snapshot is complete.
            SnapshotCompleted?.Invoke(this, _currentSnapshot);
        }

        // Event raised when this node finishes its part of the snapshot.
        internal event EventHandler<SnapshotRecord> SnapshotCompleted;
    }
}
