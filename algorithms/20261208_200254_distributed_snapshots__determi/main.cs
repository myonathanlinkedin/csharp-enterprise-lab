using System;
using System.Collections.Generic;
using System.Linq;

namespace DistributedSnapshot
{
    internal static class Assert
    {
        public static void IsTrue(bool condition, string message = "")
        {
            if (!condition)
                throw new InvalidOperationException("Assertion failed: " + message);
        }

        public static void AreEqual<T>(T expected, T actual, string message = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"Assertion failed: Expected {expected}, Got {actual}. {message}");
        }

        public static void IsNotNull(object obj, string message = "")
        {
            if (obj == null)
                throw new InvalidOperationException("Assertion failed: Object is null. " + message);
        }
    }

    public static class Program
    {
        public static void Main()
        {
            TestTwoProcessSingleMessageInTransit();
            TestRingThreeProcessesMultipleMessages();
            Console.WriteLine("All tests passed.");
        }

        // -----------------------------------------------------------------
        // Test 1: Two processes, one message in transit at snapshot start.
        // -----------------------------------------------------------------
        private static void TestTwoProcessSingleMessageInTransit()
        {
            // Create processes
            var p0 = new Process(0);
            var p1 = new Process(1);

            // Create channel p0 -> p1
            var c01 = new Channel(0, 1);
            p0.AddOutgoing(c01);
            p1.AddIncoming(c01);

            // p0 sends a message but we do NOT deliver it yet (it stays in the channel)
            p0.SendApplicationMessage(5, c01);
            Assert.AreEqual(1, c01.PendingCount, "Message should be pending in channel before snapshot.");

            // Initiate snapshot from p0
            var snapshot = SnapshotEngine.RunGlobalSnapshot(p0, new[] { p0, p1 });

            // Verify snapshot contents
            var snapP0 = snapshot.Single(s => s.ProcessId == 0);
            var snapP1 = snapshot.Single(s => s.ProcessId == 1);

            // Local states should be unchanged (both zero)
            Assert.AreEqual(0, snapP0.LocalState, "Process 0 local state mismatch.");
            Assert.AreEqual(0, snapP1.LocalState, "Process 1 local state mismatch.");

            // Channel (0->1) should contain the in‑transit message
            var key = (src: 0, dst: 1);
            Assert.IsTrue(snapP0.ChannelMessages.ContainsKey(key), "Channel (0->1) missing in snapshot of Process 0.");
            var msgs = snapP0.ChannelMessages[key];
            Assert.AreEqual(1, msgs.Count, "Exactly one in‑transit message expected.");
            Assert.AreEqual(MessageType.Application, msgs[0].Type, "In‑transit message type mismatch.");
            Assert.AreEqual(5, msgs[0].Payload, "In‑transit message payload mismatch.");

            // Deliver the pending message after snapshot and verify state update
            p1.ProcessNextMessageOn(c01);
            Assert.AreEqual(5, p1.LocalState, "Process 1 state after delivering in‑transit message.");
        }

        // -----------------------------------------------------------------
        // Test 2: Ring of three processes with multiple messages.
        // -----------------------------------------------------------------
        private static void TestRingThreeProcessesMultipleMessages()
        {
            // Create processes
            var p0 = new Process(0);
            var p1 = new Process(1);
            var p2 = new Process(2);

            // Create channels forming a ring: 0->1, 1->2, 2->0
            var c01 = new Channel(0, 1);
            var c12 = new Channel(1, 2);
            var c20 = new Channel(2, 0);

            // Wire processes
            p0.AddOutgoing(c01); p1.AddIncoming(c01);
            p1.AddOutgoing(c12); p2.AddIncoming(c12);
            p2.AddOutgoing(c20); p0.AddIncoming(c20);

            // Send a burst of messages around the ring
            p0.SendApplicationMessage(10, c01); // pending
            p1.SendApplicationMessage(20, c12); // pending
            p2.SendApplicationMessage(30, c20); // pending

            // Deliver some messages before snapshot
            p1.ProcessNextMessageOn(c01); // p1 receives 10
            p2.ProcessNextMessageOn(c12); // p2 receives 20

            // At this point:
            // - p0 local = 0, pending on c01 (sent)
            // - p1 local = 10, pending on c12 (sent)
            // - p2 local = 20, pending on c20 (sent)

            // Initiate snapshot from p1
            var snapshot = SnapshotEngine.RunGlobalSnapshot(p1, new[] { p0, p1, p2 });

            // Extract per‑process snapshots
            var snap0 = snapshot.Single(s => s.ProcessId == 0);
            var snap1 = snapshot.Single(s => s.ProcessId == 1);
            var snap2 = snapshot.Single(s => s.ProcessId == 2);

            // Verify local states captured at snapshot instant
            Assert.AreEqual(0, snap0.LocalState, "Process 0 local state mismatch.");
            Assert.AreEqual(10, snap1.LocalState, "Process 1 local state mismatch.");
            Assert.AreEqual(20, snap2.LocalState, "Process 2 local state mismatch.");

            // Verify in‑transit messages:
            // Channel 0->1 should have the message sent by p0 (still pending)
            var key01 = (src: 0, dst: 1);
            Assert.IsTrue(snap0.ChannelMessages.ContainsKey(key01), "Channel 0->1 missing in snapshot of Process 0.");
            Assert.AreEqual(1, snap0.ChannelMessages[key01].Count, "Channel 0->1 should have one in‑transit message.");
            Assert.AreEqual(10, snap0.ChannelMessages[key01][0].Payload, "Payload mismatch on channel 0->1.");

            // Channel 1->2 should have the message sent by p1 (still pending)
            var key12 = (src: 1, dst: 2);
            Assert.IsTrue(snap1.ChannelMessages.ContainsKey(key12), "Channel 1->2 missing in snapshot of Process 1.");
            Assert.AreEqual(1, snap1.ChannelMessages[key12].Count, "Channel 1->2 should have one in‑transit message.");
            Assert.AreEqual(20, snap1.ChannelMessages[key12][0].Payload, "Payload mismatch on channel 1->2.");

            // Channel 2->0 should have the message sent by p2 (still pending)
            var key20 = (src: 2, dst: 0);
            Assert.IsTrue(snap2.ChannelMessages.ContainsKey(key20), "Channel 2->0 missing in snapshot of Process 2.");
            Assert.AreEqual(1, snap2.ChannelMessages[key20].Count, "Channel 2->0 should have one in‑transit message.");
            Assert.AreEqual(30, snap2.ChannelMessages[key20][0].Payload, "Payload mismatch on channel 2->0.");

            // After snapshot, deliver remaining messages and verify final states
            p0.ProcessNextMessageOn(c20); // p0 receives 30
            p1.ProcessNextMessageOn(c01); // p1 receives 10 (already received before snapshot, no effect)
            p2.ProcessNextMessageOn(c12); // p2 receives 20 (already received before snapshot, no effect)

            Assert.AreEqual(30, p0.LocalState, "Process 0 final state after delivering pending message.");
            Assert.AreEqual(10, p1.LocalState, "Process 1 final state unchanged after snapshot.");
            Assert.AreEqual(20, p2.LocalState, "Process 2 final state unchanged after snapshot.");
        }
    }
}
