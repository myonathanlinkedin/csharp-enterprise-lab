using System;
using System.Collections.Generic;

namespace DistributedSnapshot
{
    public enum MessageType
    {
        Application,
        Marker
    }

    public sealed class Message
    {
        public MessageType Type { get; }
        public int Payload { get; } // Ignored for Marker messages

        public Message(MessageType type, int payload = 0)
        {
            Type = type;
            Payload = payload;
        }
    }

    public sealed class Channel
    {
        public int SourceId { get; }
        public int DestinationId { get; }

        private readonly Queue<Message> _queue = new Queue<Message>();

        public Channel(int sourceId, int destinationId)
        {
            SourceId = sourceId;
            DestinationId = destinationId;
        }

        public void Enqueue(Message message)
        {
            _queue.Enqueue(message);
        }

        public bool TryDequeue(out Message message)
        {
            if (_queue.Count > 0)
            {
                message = _queue.Dequeue();
                return true;
            }
            message = null;
            return false;
        }

        public int PendingCount => _queue.Count;
    }

    public sealed class SnapshotState
    {
        public int ProcessId { get; }
        public int LocalState { get; }
        public IReadOnlyDictionary<(int src, int dst), List<Message>> ChannelMessages { get; }

        public SnapshotState(int processId, int localState,
            Dictionary<(int src, int dst), List<Message>> channelMessages)
        {
            ProcessId = processId;
            LocalState = localState;
            // Deep copy to guarantee immutability
            var copy = new Dictionary<(int src, int dst), List<Message>>();
            foreach (var kvp in channelMessages)
            {
                copy[kvp.Key] = new List<Message>(kvp.Value);
            }
            ChannelMessages = copy;
        }
    }

    public sealed class Process
    {
        public int Id { get; }
        public int LocalState { get; private set; }

        private readonly List<Channel> _outgoing = new List<Channel>();
        private readonly List<Channel> _incoming = new List<Channel>();

        // Snapshot recording fields
        private bool _isRecording;
        private readonly HashSet<Channel> _markersReceived = new HashSet<Channel>();
        private readonly Dictionary<Channel, List<Message>> _recordedChannelMessages = new Dictionary<Channel, List<Message>>();
        private SnapshotState _completedSnapshot; // Holds the snapshot once recording finishes

        public Process(int id, int initialState = 0)
        {
            Id = id;
            LocalState = initialState;
        }

        public void AddOutgoing(Channel channel)
        {
            if (channel.SourceId != Id)
                throw new InvalidOperationException("Outgoing channel source mismatch.");
            _outgoing.Add(channel);
        }

        public void AddIncoming(Channel channel)
        {
            if (channel.DestinationId != Id)
                throw new InvalidOperationException("Incoming channel destination mismatch.");
            _incoming.Add(channel);
        }

        public IReadOnlyList<Channel> OutgoingChannels => _outgoing;
        public IReadOnlyList<Channel> IncomingChannels => _incoming;

        // -----------------------------------------------------------------
        // Application logic (sending/receiving)
        // -----------------------------------------------------------------
        public void SendApplicationMessage(int payload, Channel channel)
        {
            if (!_outgoing.Contains(channel))
                throw new InvalidOperationException("Channel not outgoing from this process.");
            channel.Enqueue(new Message(MessageType.Application, payload));
        }

        // Called by the engine to process the next message on a specific incoming channel
        public void ProcessNextMessageOn(Channel channel)
        {
            if (!_incoming.Contains(channel))
                throw new InvalidOperationException("Channel not incoming to this process.");

            if (channel.TryDequeue(out Message msg))
            {
                HandleMessage(msg, channel);
            }
        }

        private void HandleMessage(Message msg, Channel channel)
        {
            if (msg.Type == MessageType.Marker)
            {
                HandleMarker(channel);
            }
            else // Application message
            {
                if (_isRecording && !_markersReceived.Contains(channel))
                {
                    // Record the message as in-transit
                    _recordedChannelMessages[channel].Add(msg);
                }
                else
                {
                    // Apply the message to local state
                    LocalState += msg.Payload;
                }
            }
        }

        private void HandleMarker(Channel channel)
        {
            if (!_isRecording)
            {
                // First marker received – start recording
                StartRecording();
                // Record that this channel has received its marker
                _markersReceived.Add(channel);
                // Send markers on all outgoing channels
                foreach (var outChan in _outgoing)
                {
                    outChan.Enqueue(new Message(MessageType.Marker));
                }
            }
            else
            {
                // Subsequent marker – stop recording on this channel
                _markersReceived.Add(channel);
            }

            // Check if recording is complete
            if (_markersReceived.Count == _incoming.Count)
            {
                // Recording complete – capture snapshot
                var channelMsgCopy = new Dictionary<(int src, int dst), List<Message>>();
                foreach (var kvp in _recordedChannelMessages)
                {
                    var key = (kvp.Key.SourceId, kvp.Key.DestinationId);
                    channelMsgCopy[key] = new List<Message>(kvp.Value);
                }
                _completedSnapshot = new SnapshotState(Id, LocalState, channelMsgCopy);
                // Reset recording flags for potential future snapshots
                _isRecording = false;
                _markersReceived.Clear();
                _recordedChannelMessages.Clear();
            }
        }

        private void StartRecording()
        {
            _isRecording = true;
            _recordedChannelMessages.Clear();
            foreach (var inc in _incoming)
            {
                _recordedChannelMessages[inc] = new List<Message>();
            }
        }

        // -----------------------------------------------------------------
        // Snapshot API
        // -----------------------------------------------------------------
        public void InitiateSnapshot()
        {
            if (_isRecording)
                throw new InvalidOperationException("Snapshot already in progress on this process.");

            // Record own state
            StartRecording();

            // Send marker messages on all outgoing channels
            foreach (var outChan in _outgoing)
            {
                outChan.Enqueue(new Message(MessageType.Marker));
            }

            // Edge case: process with no incoming channels finishes immediately
            if (_incoming.Count == 0)
            {
                // No markers to wait for – snapshot complete now
                var channelMsgCopy = new Dictionary<(int src, int dst), List<Message>>();
                _completedSnapshot = new SnapshotState(Id, LocalState, channelMsgCopy);
                _isRecording = false;
            }
        }

        public bool HasCompletedSnapshot => _completedSnapshot != null;

        public SnapshotState RetrieveSnapshot()
        {
            if (_completedSnapshot == null)
                throw new InvalidOperationException("Snapshot not yet completed.");
            var snapshot = _completedSnapshot;
            _completedSnapshot = null; // Allow fresh snapshots later
            return snapshot;
        }
    }
}
