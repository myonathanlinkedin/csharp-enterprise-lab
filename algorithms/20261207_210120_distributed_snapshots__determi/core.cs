using System;
using System.Collections.Generic;

namespace DistributedSnapshot
{
    internal enum MessageType { Application, Marker }

    internal sealed class Message
    {
        public MessageType Type { get; init; }
        public int? Payload { get; init; }          // Only for Application messages
        public int SnapshotId { get; init; }        // Only for Marker messages
    }

    internal sealed class Channel
    {
        public int From { get; }
        public int To { get; }

        private readonly Queue<Message> _queue = new Queue<Message>();

        public Channel(int from, int to)
        {
            From = from;
            To = to;
        }

        public void Send(Message msg) => _queue.Enqueue(msg);

        public bool TryReceive(out Message msg)
        {
            if (_queue.Count > 0)
            {
                msg = _queue.Dequeue();
                return true;
            }
            msg = null!;
            return false;
        }
    }

    internal sealed class SnapshotRecord
    {
        public int SnapshotId { get; }
        public int LocalState { get; }

        private readonly Dictionary<Channel, List<Message>> _channelMessages = new();
        private readonly HashSet<Channel> _recordingChannels = new();

        public SnapshotRecord(int snapshotId, int localState)
        {
            SnapshotId = snapshotId;
            LocalState = localState;
        }

        public void StartRecording(IReadOnlyList<Channel> incoming)
        {
            foreach (var ch in incoming)
            {
                _recordingChannels.Add(ch);
                _channelMessages[ch] = new List<Message>();
            }
        }

        public bool IsRecordingChannel(Channel ch) => _recordingChannels.Contains(ch);

        public void ReceiveMarker(Channel ch)
        {
            if (_recordingChannels.Contains(ch))
                _recordingChannels.Remove(ch);
        }

        public void RecordChannelMessage(Channel ch, Message msg)
        {
            if (_recordingChannels.Contains(ch))
                _channelMessages[ch].Add(msg);
        }

        public bool IsComplete => _recordingChannels.Count == 0;

        public IReadOnlyDictionary<Channel, List<Message>> ChannelMessages => _channelMessages;
    }

    internal sealed class Process
    {
        public int Id { get; }
        public int Counter { get; private set; }

        private readonly List<Channel> _outgoing = new();
        private readonly List<Channel> _incoming = new();

        private readonly Dictionary<int, SnapshotRecord> _snapshots = new();

        public Process(int id) => Id = id;

        public void AddOutgoing(Channel ch) => _outgoing.Add(ch);
        public void AddIncoming(Channel ch) => _incoming.Add(ch);

        // Sends an application message on all outgoing channels.
        public void SendApplicationMessage(int payload)
        {
            Counter += payload;
            var msg = new Message { Type = MessageType.Application, Payload = payload };
            foreach (var ch in _outgoing)
                ch.Send(msg);
        }

        // Initiates a snapshot with a given identifier.
        public void InitiateSnapshot(int snapshotId)
        {
            var record = new SnapshotRecord(snapshotId, Counter);
            _snapshots[snapshotId] = record;
            record.StartRecording(_incoming);
            var marker = new Message { Type = MessageType.Marker, SnapshotId = snapshotId };
            foreach (var ch in _outgoing)
                ch.Send(marker);
        }

        // Processes all pending messages on incoming channels.
        public void ProcessIncoming()
        {
            foreach (var ch in _incoming)
            {
                while (ch.TryReceive(out var msg))
                    HandleMessage(ch, msg);
            }
        }

        private void HandleMessage(Channel ch, Message msg)
        {
            if (msg.Type == MessageType.Marker)
            {
                // First time we see this snapshot on this process.
                if (!_snapshots.ContainsKey(msg.SnapshotId))
                {
                    var rec = new SnapshotRecord(msg.SnapshotId, Counter);
                    _snapshots[msg.SnapshotId] = rec;
                    rec.StartRecording(_incoming);
                    var marker = new Message { Type = MessageType.Marker, SnapshotId = msg.SnapshotId };
                    foreach (var outCh in _outgoing)
                        outCh.Send(marker);
                }

                // Record marker reception for all snapshots that are still recording this channel.
                foreach (var rec in _snapshots.Values)
                {
                    if (rec.IsRecordingChannel(ch))
                        rec.ReceiveMarker(ch);
                }

                return;
            }

            // Application message: first record it for any snapshot still recording this channel.
            foreach (var rec in _snapshots.Values)
            {
                if (rec.IsRecordingChannel(ch))
                    rec.RecordChannelMessage(ch, msg);
            }

            // Apply payload to local state.
            if (msg.Payload.HasValue)
                Counter += msg.Payload.Value;
        }

        public SnapshotRecord? GetSnapshot(int snapshotId) =>
            _snapshots.TryGetValue(snapshotId, out var rec) ? rec : null;
    }

    internal sealed class Simulation
    {
        private readonly List<Process> _processes = new();
        private readonly List<Channel> _channels = new();

        public IReadOnlyList<Process> Processes => _processes;
        public IReadOnlyList<Channel> Channels => _channels;

        public Process CreateProcess(int id)
        {
            var p = new Process(id);
            _processes.Add(p);
            return p;
        }

        public Channel Connect(int fromId, int toId)
        {
            var from = _processes.Find(p => p.Id == fromId) ??
                       throw new InvalidOperationException($"Process {fromId} not found.");
            var to = _processes.Find(p => p.Id == toId) ??
                     throw new InvalidOperationException($"Process {toId} not found.");

            var ch = new Channel(fromId, toId);
            _channels.Add(ch);
            from.AddOutgoing(ch);
            to.AddIncoming(ch);
            return ch;
        }

        // Executes one simulation step: each process consumes all pending incoming messages.
        public void Step()
        {
            foreach (var p in _processes)
                p.ProcessIncoming();
        }

        // Runs steps until every process has completed the given snapshot.
        public void RunUntilSnapshotComplete(int snapshotId)
        {
            while (true)
            {
                bool allComplete = true;
                foreach (var p in _processes)
                {
                    var rec = p.GetSnapshot(snapshotId);
                    if (rec == null || !rec.IsComplete)
                    {
                        allComplete = false;
                        break;
                    }
                }

                if (allComplete)
                    break;

                Step();
            }
        }
    }
}
