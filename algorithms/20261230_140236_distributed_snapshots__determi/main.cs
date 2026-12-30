using System;
using System.Collections.Generic;
using System.Diagnostics;
using DistributedSnapshot;

namespace DistributedSnapshotDemo
{
    internal static class Test
    {
        // Simple assertion helper that throws on failure.
        public static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException($"Assertion failed: {message}");
        }
    }

    internal class Program
    {
        private static void Main()
        {
            // Build a ring of three nodes: 0 -> 1 -> 2 -> 0
            var system = new DistributedSystem();

            var node0 = new Node(0);
            var node1 = new Node(1);
            var node2 = new Node(2);

            system.AddNode(node0);
            system.AddNode(node1);
            system.AddNode(node2);

            var ch0 = system.AddChannel(node0, node1); // 0 -> 1
            var ch1 = system.AddChannel(node1, node2); // 1 -> 2
            var ch2 = system.AddChannel(node2, node0); // 2 -> 0

            // Initial state: all nodes have state = 0.
            // Send one application message on each channel, but do NOT deliver yet.
            node0.SendApplication(5, ch0); // Message from 0 to 1 (payload 5)
            node1.SendApplication(7, ch1); // Message from 1 to 2 (payload 7)
            node2.SendApplication(3, ch2); // Message from 2 to 0 (payload 3)

            // At this point, each channel buffer holds exactly one message.
            // Initiate snapshot at node0.
            system.InitiateSnapshot(initiatorNodeId: 0);

            // Now deliver all pending messages (including markers).
            system.Drain();

            // Retrieve the global snapshot.
            var snapshot = system.GetGlobalSnapshot();

            // ------------------------------
            // Expected snapshot reasoning:
            // - Node0 recorded its local state BEFORE processing the incoming marker.
            //   Its state is still 0 because it has not yet received the message from node2.
            // - Channel2 (2->0) still contains the application message (payload 3) because
            //   the marker arrived on that channel before the message was delivered.
            // - Node1 and Node2 each recorded their local state after processing the
            //   application message that arrived before the marker on their incoming channel.
            //   Therefore:
            //   * Node1's state = 5 (it received the message from node0 before the marker).
            //   * Node2's state = 7 (it received the message from node1 before the marker).
            // - Channels 0 and 1 are empty in the snapshot because the markers arrived
            //   before any pending application messages on those channels.
            // ------------------------------

            // Validate node local states.
            Test.Assert(snapshot[0].LocalState == 0, "Node0 local state should be 0.");
            Test.Assert(snapshot[1].LocalState == 5, "Node1 local state should be 5.");
            Test.Assert(snapshot[2].LocalState == 7, "Node2 local state should be 7.");

            // Validate channel states.
            // Helper to fetch channel state list (empty list if not present).
            List<Message> GetChannelState(int nodeId, int channelId)
            {
                return snapshot[nodeId].ChannelStates.TryGetValue(channelId, out var list) ? list : new List<Message>();
            }

            // Channel 0 (0->1) should be empty.
            Test.Assert(GetChannelState(0, ch0.Id).Count == 0, "Channel 0 should be empty in snapshot.");
            // Channel 1 (1->2) should be empty.
            Test.Assert(GetChannelState(1, ch1.Id).Count == 0, "Channel 1 should be empty in snapshot.");
            // Channel 2 (2->0) should contain the pending message from node2.
            var ch2State = GetChannelState(2, ch2.Id);
            Test.Assert(ch2State.Count == 1, "Channel 2 should contain one message.");
            Test.Assert(ch2State[0].Payload == 3 && ch2State[0].SenderId == 2,
                "Channel 2's message should have payload 3 from sender 2.");

            // Ensure that after the snapshot the system continues to operate correctly.
            // Send another round of messages and drain.
            node0.SendApplication(2, ch0);
            node1.SendApplication(4, ch1);
            node2.SendApplication(6, ch2);
            system.Drain();

            // Verify final states (original state + new messages).
            Test.Assert(node0.State == 0 + 6, "Node0 final state should be 6.");
            Test.Assert(node1.State == 5 + 2, "Node1 final state should be 7.");
            Test.Assert(node2.State == 7 + 4, "Node2 final state should be 11.");

            Console.WriteLine("All assertions passed. Distributed snapshot implementation is verified.");
        }
    }
}
