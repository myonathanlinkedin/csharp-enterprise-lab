using System;
using System.Collections.Generic;
using System.Linq;

namespace DistributedSnapshot
{
    public static class SnapshotEngine
    {
        // Initiates a global snapshot from the given initiator process.
        // Returns the collection of per‑process snapshot states once the algorithm terminates.
        public static List<SnapshotState> RunGlobalSnapshot(Process initiator, IEnumerable<Process> allProcesses)
        {
            // 1. Kick off the snapshot
            initiator.InitiateSnapshot();

            // 2. Deterministic simulation loop: keep processing pending messages until every process reports completion.
            var processes = allProcesses.ToList();

            // Safety guard to avoid infinite loops in pathological cases.
            const int maxIterations = 10_000;
            int iteration = 0;

            while (processes.Any(p => !p.HasCompletedSnapshot))
            {
                if (iteration++ > maxIterations)
                    throw new InvalidOperationException("Snapshot did not converge within iteration limit.");

                // For each process, attempt to process one message from each incoming channel.
                foreach (var proc in processes)
                {
                    foreach (var inc in proc.IncomingChannels)
                    {
                        // Process all messages currently queued on this channel.
                        // The loop continues until the channel is empty.
                        while (inc.PendingCount > 0 && !proc.HasCompletedSnapshot)
                        {
                            proc.ProcessNextMessageOn(inc);
                        }
                    }
                }
            }

            // 3. Collect snapshots
            var result = new List<SnapshotState>();
            foreach (var proc in processes)
            {
                result.Add(proc.RetrieveSnapshot());
            }
            return result;
        }
    }
}
