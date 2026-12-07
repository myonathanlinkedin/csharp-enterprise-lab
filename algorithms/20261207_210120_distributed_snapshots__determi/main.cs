using System;
using System.Collections.Generic;
using System.Diagnostics;
using DistributedSnapshot;

class Program
{
    static void Main()
    {
        // Build a simple ring of three processes.
        var sim = new Simulation();
        var p0 = sim.CreateProcess(0);
        var p1 = sim.CreateProcess(1);
        var p2 = sim.CreateProcess(2);

        // Connect processes: 0->1, 1->2, 2->0 (ring)
        sim.Connect(0, 1);
        sim.Connect(1, 2);
        sim.Connect(2, 0);

        // Additional cross link 0->2 to increase channel diversity.
        sim.Connect(0, 2);

        // Phase 1: send some application messages before snapshot.
        p0.SendApplicationMessage(5); // increments p0 counter to 5, enqueues on 0->1 and 0->2
        p1.SendApplicationMessage(3); // p1 counter = 3, enqueues on 1->2
        p2.SendApplicationMessage(2); // p2 counter = 2, enqueues on 2->0

        // Deliver all messages so far.
        sim.Step();

        // Verify local states after Phase 1.
        Debug.Assert(p0.Counter == 5, "p0 counter mismatch after Phase 1");
        Debug.Assert(p1.Counter == 3, "p1 counter mismatch after Phase 1");
        Debug.Assert(p2.Counter == 2, "p2 counter mismatch after Phase 1");

        // Phase 2: initiate snapshot at process 0.
        const int snapshotId = 1;
        p0.InitiateSnapshot(snapshotId);

        // While snapshot propagates, let processes continue normal operation.
        // Send additional messages that will appear after markers.
        p1.SendApplicationMessage(7); // p1 counter becomes 10
        p2.SendApplicationMessage(4); // p2 counter becomes 6

        // Run simulation until snapshot is complete on all processes.
        sim.RunUntilSnapshotComplete(snapshotId);

        // Collect snapshot records.
        var records = new Dictionary<int, SnapshotRecord>
        {
            [p0.Id] = p0.GetSnapshot(snapshotId) ?? throw new InvalidOperationException("Missing snapshot on p0"),
            [p1.Id] = p1.GetSnapshot(snapshotId) ?? throw new InvalidOperationException("Missing snapshot on p1"),
            [p2.Id] = p2.GetSnapshot(snapshotId) ?? throw new InvalidOperationException("Missing snapshot on p2")
        };

        // Verify each snapshot is complete.
        foreach (var rec in records.Values)
            Debug.Assert(rec.IsComplete, $"Snapshot {snapshotId} not complete on a process.");

        // Compute global state according to the snapshot:
        //   sum of recorded local states + sum of payloads of recorded in‑transit messages.
        int globalLocalSum = 0;
        int globalInTransitSum = 0;

        foreach (var rec in records.Values)
        {
            globalLocalSum += rec.LocalState;
            foreach (var kvp in rec.ChannelMessages)
            {
                foreach (var msg in kvp.Value)
                {
                    if (msg.Payload.HasValue)
                        globalInTransitSum += msg.Payload.Value;
                }
            }
        }

        // Expected values:
        //   Local states recorded:
        //     p0 recorded 5 (its state before sending post‑snapshot messages)
        //     p1 recorded 10 (processed its own post‑snapshot message before receiving marker)
        //     p2 recorded 6  (processed its own post‑snapshot message before receiving marker)
        //   No messages are in‑transit because markers were sent before any new application messages
        //   reached their destinations.
        const int expectedLocalSum = 5 + 10 + 6;
        const int expectedInTransitSum = 0;

        Debug.Assert(globalLocalSum == expectedLocalSum,
            $"Global local sum mismatch: expected {expectedLocalSum}, got {globalLocalSum}");
        Debug.Assert(globalInTransitSum == expectedInTransitSum,
            $"Global in‑transit sum mismatch: expected {expectedInTransitSum}, got {globalInTransitSum}");

        // If we reach this point, all assertions passed.
        Console.WriteLine("All distributed snapshot tests passed.");
    }
}
