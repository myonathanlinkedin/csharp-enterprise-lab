using System;
using System.Collections.Generic;

namespace ConsensusSimulation
{
    public enum NodeState { Follower, Candidate, Leader }

    public sealed class LogEntry
    {
        public int Term { get; }
        public string Command { get; }

        public LogEntry(int term, string command)
        {
            Term = term;
            Command = command ?? throw new ArgumentNullException(nameof(command));
        }
    }

    // Message hierarchy -------------------------------------------------------
    public abstract class Message
    {
        public int FromId { get; }
        public int ToId { get; }
        protected Message(int fromId, int toId) => (FromId, ToId) = (fromId, toId);
    }

    public sealed class RequestVote : Message
    {
        public int Term { get; }
        public int LastLogIndex { get; }
        public int LastLogTerm { get; }
        public RequestVote(int fromId, int toId, int term, int lastLogIndex, int lastLogTerm)
            : base(fromId, toId) => (Term, LastLogIndex, LastLogTerm) = (term, lastLogIndex, lastLogTerm);
    }

    public sealed class RequestVoteResponse : Message
    {
        public int Term { get; }
        public bool VoteGranted { get; }
        public RequestVoteResponse(int fromId, int toId, int term, bool voteGranted)
            : base(fromId, toId) => (Term, VoteGranted) = (term, voteGranted);
    }

    public sealed class AppendEntries : Message
    {
        public int Term { get; }
        public int PrevLogIndex { get; }
        public int PrevLogTerm { get; }
        public List<LogEntry> Entries { get; }
        public int LeaderCommit { get; }
        public AppendEntries(int fromId, int toId, int term, int prevLogIndex, int prevLogTerm,
            List<LogEntry> entries, int leaderCommit)
            : base(fromId, toId) => (Term, PrevLogIndex, PrevLogTerm, Entries, LeaderCommit)
                = (term, prevLogIndex, prevLogTerm, entries, leaderCommit);
    }

    public sealed class AppendEntriesResponse : Message
    {
        public int Term { get; }
        public bool Success { get; }
        public int MatchIndex { get; }
        public AppendEntriesResponse(int fromId, int toId, int term, bool success, int matchIndex)
            : base(fromId, toId) => (Term, Success, MatchIndex) = (term, success, matchIndex);
    }

    // Core node implementation ------------------------------------------------
    public sealed class Node
    {
        private readonly int _id;
        private readonly int _clusterSize;
        private readonly Random _rand;
        private readonly ICluster _cluster;

        public NodeState State { get; private set; } = NodeState.Follower;
        public int CurrentTerm { get; private set; } = 0;
        public int? VotedFor { get; private set; } = null;
        public List<LogEntry> Log { get; } = new List<LogEntry>();
        public int CommitIndex { get; private set; } = -1;
        public int LastApplied { get; private set; } = -1;

        // Leader state
        private readonly Dictionary<int, int> _nextIndex = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _matchIndex = new Dictionary<int, int>();

        // Timers (in milliseconds)
        private int _electionTimeout;
        private int _heartbeatInterval = 150;
        private int _timeSinceLastMessage = 0;

        public Node(int id, int clusterSize, ICluster cluster, int seed)
        {
            _id = id;
            _clusterSize = clusterSize;
            _cluster = cluster;
            _rand = new Random(seed);
            ResetElectionTimeout();
        }

        private void ResetElectionTimeout()
        {
            // Randomized between 300 and 500 ms
            _electionTimeout = _rand.Next(300, 501);
            _timeSinceLastMessage = 0;
        }

        public void Tick(int deltaMs)
        {
            _timeSinceLastMessage += deltaMs;
            if (State != NodeState.Leader && _timeSinceLastMessage >= _electionTimeout)
            {
                StartElection();
            }
            else if (State == NodeState.Leader && _timeSinceLastMessage >= _heartbeatInterval)
            {
                SendHeartbeats();
                _timeSinceLastMessage = 0;
            }
        }

        private void StartElection()
        {
            State = NodeState.Candidate;
            CurrentTerm += 1;
            VotedFor = _id;
            int votesGranted = 1;
            ResetElectionTimeout();

            foreach (var peerId in GetPeerIds())
            {
                var rv = new RequestVote(_id, peerId, CurrentTerm, Log.Count - 1,
                    Log.Count > 0 ? Log[Log.Count - 1].Term : 0);
                _cluster.Send(rv);
            }

            // Local handler for responses will update state.
            // Store temporary vote count in a field for simplicity.
            _pendingVotes = votesGranted;
        }

        private int _pendingVotes = 0;
        private readonly HashSet<int> _responded = new HashSet<int>();

        private IEnumerable<int> GetPeerIds()
        {
            for (int i = 0; i < _clusterSize; i++)
                if (i != _id) yield return i;
        }

        private void SendHeartbeats()
        {
            foreach (var peerId in GetPeerIds())
            {
                var prevLogIndex = _nextIndex.ContainsKey(peerId) ? _nextIndex[peerId] - 1 : Log.Count - 1;
                var prevLogTerm = prevLogIndex >= 0 ? Log[prevLogIndex].Term : 0;
                var ae = new AppendEntries(_id, peerId, CurrentTerm, prevLogIndex, prevLogTerm,
                    new List<LogEntry>(), CommitIndex);
                _cluster.Send(ae);
            }
        }

        public void Receive(Message msg)
        {
            _timeSinceLastMessage = 0; // reset timer on any valid message

            switch (msg)
            {
                case RequestVote rv:
                    HandleRequestVote(rv);
                    break;
                case RequestVoteResponse rvr:
                    HandleRequestVoteResponse(rvr);
                    break;
                case AppendEntries ae:
                    HandleAppendEntries(ae);
                    break;
                case AppendEntriesResponse aer:
                    HandleAppendEntriesResponse(aer);
                    break;
                default:
                    throw new InvalidOperationException("Unknown message type");
            }
        }

        private void HandleRequestVote(RequestVote rv)
        {
            bool voteGranted = false;
            if (rv.Term < CurrentTerm)
            {
                voteGranted = false;
            }
            else
            {
                if (rv.Term > CurrentTerm)
                {
                    CurrentTerm = rv.Term;
                    State = NodeState.Follower;
                    VotedFor = null;
                }

                bool logOk = (rv.LastLogTerm > (Log.Count > 0 ? Log[Log.Count - 1].Term : 0)) ||
                             (rv.LastLogTerm == (Log.Count > 0 ? Log[Log.Count - 1].Term : 0) &&
                              rv.LastLogIndex >= Log.Count - 1);

                if ((VotedFor == null || VotedFor == rv.FromId) && logOk)
                {
                    VotedFor = rv.FromId;
                    voteGranted = true;
                }
            }

            var resp = new RequestVoteResponse(_id, rv.FromId, CurrentTerm, voteGranted);
            _cluster.Send(resp);
        }

        private void HandleRequestVoteResponse(RequestVoteResponse rvr)
        {
            if (State != NodeState.Candidate) return;
            if (rvr.Term > CurrentTerm)
            {
                CurrentTerm = rvr.Term;
                State = NodeState.Follower;
                VotedFor = null;
                ResetElectionTimeout();
                return;
            }

            if (rvr.Term < CurrentTerm) return; // stale response

            if (_responded.Contains(rvr.FromId)) return; // duplicate
            _responded.Add(rvr.FromId);

            if (rvr.VoteGranted) _pendingVotes++;

            if (_pendingVotes > _clusterSize / 2)
            {
                BecomeLeader();
            }
        }

        private void BecomeLeader()
        {
            State = NodeState.Leader;
            // Initialize leader state
            foreach (var peerId in GetPeerIds())
            {
                _nextIndex[peerId] = Log.Count;
                _matchIndex[peerId] = -1;
            }
            SendHeartbeats();
        }

        private void HandleAppendEntries(AppendEntries ae)
        {
            if (ae.Term < CurrentTerm)
            {
                var respFail = new AppendEntriesResponse(_id, ae.FromId, CurrentTerm, false, -1);
                _cluster.Send(respFail);
                return;
            }

            // If term is newer, update term and convert to follower
            if (ae.Term > CurrentTerm)
            {
                CurrentTerm = ae.Term;
                State = NodeState.Follower;
                VotedFor = null;
            }

            // Reset election timer
            ResetElectionTimeout();

            // Log consistency check
            if (ae.PrevLogIndex >= 0)
            {
                if (ae.PrevLogIndex >= Log.Count ||
                    Log[ae.PrevLogIndex].Term != ae.PrevLogTerm)
                {
                    var respFail = new AppendEntriesResponse(_id, ae.FromId, CurrentTerm, false, -1);
                    _cluster.Send(respFail);
                    return;
                }
            }

            // Append any new entries
            int index = ae.PrevLogIndex + 1;
            foreach (var entry in ae.Entries)
            {
                if (index < Log.Count)
                {
                    if (Log[index].Term != entry.Term)
                    {
                        // Delete conflict entry and all that follow
                        Log.RemoveRange(index, Log.Count - index);
                        Log.Add(entry);
                    }
                }
                else
                {
                    Log.Add(entry);
                }
                index++;
            }

            // Update commit index
            if (ae.LeaderCommit > CommitIndex)
            {
                CommitIndex = Math.Min(ae.LeaderCommit, Log.Count - 1);
            }

            var respSuccess = new AppendEntriesResponse(_id, ae.FromId, CurrentTerm, true, index - 1);
            _cluster.Send(respSuccess);
        }

        private void HandleAppendEntriesResponse(AppendEntriesResponse aer)
        {
            if (State != NodeState.Leader) return;
            if (aer.Term > CurrentTerm)
            {
                CurrentTerm = aer.Term;
                State = NodeState.Follower;
                VotedFor = null;
                ResetElectionTimeout();
                return;
            }

            if (!aer.Success)
            {
                // Decrement nextIndex and retry
                if (_nextIndex.ContainsKey(aer.FromId) && _nextIndex[aer.FromId] > 0)
                {
                    _nextIndex[aer.FromId]--;
                    ResendAppendEntries(aer.FromId);
                }
                return;
            }

            // Successful replication
            _matchIndex[aer.FromId] = aer.MatchIndex;
            _nextIndex[aer.FromId] = aer.MatchIndex + 1;

            // Advance commitIndex if a majority have replicated an entry from current term
            for (int N = Log.Count - 1; N > CommitIndex; N--)
            {
                int count = 1; // leader itself
                foreach (var peerId in GetPeerIds())
                {
                    if (_matchIndex.TryGetValue(peerId, out int matchIdx) && matchIdx >= N)
                        count++;
                }
                if (count > _clusterSize / 2 && Log[N].Term == CurrentTerm)
                {
                    CommitIndex = N;
                    break;
                }
            }
        }

        private void ResendAppendEntries(int peerId)
        {
            int nextIdx = _nextIndex[peerId];
            int prevLogIndex = nextIdx - 1;
            int prevLogTerm = prevLogIndex >= 0 ? Log[prevLogIndex].Term : 0;
            var entries = Log.GetRange(nextIdx, Log.Count - nextIdx);
            var ae = new AppendEntries(_id, peerId, CurrentTerm, prevLogIndex, prevLogTerm,
                entries, CommitIndex);
            _cluster.Send(ae);
        }

        // Public API for client commands (only leader should be called)
        public void ProposeCommand(string command)
        {
            if (State != NodeState.Leader)
                throw new InvalidOperationException("Only leader can propose commands.");

            var entry = new LogEntry(CurrentTerm, command);
            Log.Add(entry);
            // Immediately try to replicate
            foreach (var peerId in GetPeerIds())
            {
                ResendAppendEntries(peerId);
            }
        }
    }

    // Cluster abstraction ----------------------------------------------------
    public interface ICluster
    {
        void Send(Message msg);
    }

    public sealed class InMemoryCluster : ICluster
    {
        private readonly List<Node> _nodes;
        private readonly Queue<Message> _messageQueue = new Queue<Message>();

        public InMemoryCluster(int nodeCount, int seedBase = 12345)
        {
            _nodes = new List<Node>(nodeCount);
            for (int i = 0; i < nodeCount; i++)
            {
                var node = new Node(i, nodeCount, this, seedBase + i);
                _nodes.Add(node);
            }
        }

        public void Send(Message msg) => _messageQueue.Enqueue(msg);

        // Process all queued messages synchronously
        public void DeliverAll()
        {
            while (_messageQueue.Count > 0)
            {
                var msg = _messageQueue.Dequeue();
                _nodes[msg.ToId].Receive(msg);
            }
        }

        public void TickAll(int deltaMs)
        {
            foreach (var node in _nodes)
                node.Tick(deltaMs);
            DeliverAll();
        }

        public IReadOnlyList<Node> Nodes => _nodes;

        public Node GetLeader()
        {
            foreach (var node in _nodes)
                if (node.State == NodeState.Leader) return node;
            return null;
        }
    }
}
