using System;
using System.Collections.Generic;
using System.Linq;

namespace QueueSimulation
{
    public sealed class Passenger
    {
        public double Arrival { get; }
        public double Service { get; }

        // Filled during simulation
        public double StartTime { get; internal set; }
        public double EndTime { get; internal set; }

        public Passenger(double arrival, double service)
        {
            if (arrival < 0) throw new ArgumentOutOfRangeException(nameof(arrival));
            if (service <= 0) throw new ArgumentOutOfRangeException(nameof(service));
            Arrival = arrival;
            Service = service;
        }
    }

    public sealed class Metrics
    {
        public double AverageWait { get; }
        public double MaxWait { get; }
        public int MaxQueueLength { get; }
        public int ProcessedCount { get; }

        public Metrics(double averageWait, double maxWait, int maxQueueLength, int processedCount)
        {
            AverageWait = averageWait;
            MaxWait = maxWait;
            MaxQueueLength = maxQueueLength;
            ProcessedCount = processedCount;
        }
    }

    public sealed class CheckInSimulator
    {
        private readonly List<Passenger> _passengers = new();
        private readonly int _counterCount;

        public CheckInSimulator(int counterCount)
        {
            if (counterCount <= 0) throw new ArgumentOutOfRangeException(nameof(counterCount));
            _counterCount = counterCount;
        }

        public void AddPassenger(double arrival, double service)
        {
            _passengers.Add(new Passenger(arrival, service));
        }

        public Metrics Run()
        {
            if (_passengers.Count == 0)
                return new Metrics(0, 0, 0, 0);

            // Sort passengers by arrival time (stable)
            var sorted = _passengers.OrderBy(p => p.Arrival).ToList();

            // Track when each counter becomes free
            double[] counterFreeAt = new double[_counterCount];
            // Events for queue length calculation: (time, delta)
            var events = new List<(double time, int delta)>(sorted.Count * 2);

            double totalWait = 0;
            double maxWait = 0;
            foreach (var p in sorted)
            {
                // Find the earliest counter that is free at or before arrival
                int chosenCounter = -1;
                double earliestFree = double.MaxValue;
                for (int i = 0; i < _counterCount; i++)
                {
                    if (counterFreeAt[i] <= p.Arrival)
                    {
                        chosenCounter = i;
                        break;
                    }
                    if (counterFreeAt[i] < earliestFree)
                    {
                        earliestFree = counterFreeAt[i];
                        chosenCounter = i;
                    }
                }

                double wait = Math.Max(0, counterFreeAt[chosenCounter] - p.Arrival);
                double start = p.Arrival + wait;
                double end = start + p.Service;

                p.StartTime = start;
                p.EndTime = end;

                counterFreeAt[chosenCounter] = end;

                totalWait += wait;
                if (wait > maxWait) maxWait = wait;

                // Queue length events
                events.Add((p.Arrival, +1));
                events.Add((p.StartTime, -1));
            }

            // Compute max queue length
            events.Sort((a, b) =>
            {
                int cmp = a.time.CompareTo(b.time);
                if (cmp != 0) return cmp;
                // Process departures (-1) before arrivals (+1) at same timestamp
                return a.delta.CompareTo(b.delta);
            });

            int currentQueue = 0;
            int maxQueue = 0;
            foreach (var e in events)
            {
                currentQueue += e.delta;
                if (currentQueue > maxQueue) maxQueue = currentQueue;
            }

            double avgWait = totalWait / sorted.Count;
            return new Metrics(avgWait, maxWait, maxQueue, sorted.Count);
        }

        // Utility: given a max allowed wait, find minimal counters needed.
        public static int FindMinimalCounters(IEnumerable<(double arrival, double service)> passengers, double maxAllowedWait)
        {
            if (maxAllowedWait < 0) throw new ArgumentOutOfRangeException(nameof(maxAllowedWait));
            var list = passengers.Select(p => new Passenger(p.arrival, p.service)).ToList();
            if (list.Count == 0) return 1; // at least one counter for non‑empty system

            int low = 1;
            int high = list.Count; // worst case one counter per passenger

            while (low < high)
            {
                int mid = (low + high) / 2;
                var sim = new CheckInSimulator(mid);
                foreach (var p in list) sim.AddPassenger(p.Arrival, p.Service);
                var metrics = sim.Run();
                if (metrics.MaxWait <= maxAllowedWait)
                    high = mid;
                else
                    low = mid + 1;
            }
            return low;
        }
    }
}
