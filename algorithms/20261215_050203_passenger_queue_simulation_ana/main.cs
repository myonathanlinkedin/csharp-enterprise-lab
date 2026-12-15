using System;
using System.Collections.Generic;
using QueueSimulation;

class Program
{
    static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Assertion failed: " + message);
    }

    static void TestEmpty()
    {
        var sim = new CheckInSimulator(1);
        var metrics = sim.Run();
        Assert(metrics.ProcessedCount == 0, "Empty processed count");
        Assert(metrics.AverageWait == 0, "Empty average wait");
        Assert(metrics.MaxWait == 0, "Empty max wait");
        Assert(metrics.MaxQueueLength == 0, "Empty max queue");
    }

    static void TestSingle()
    {
        var sim = new CheckInSimulator(1);
        sim.AddPassenger(0, 5);
        var m = sim.Run();
        Assert(m.ProcessedCount == 1, "Single count");
        Assert(m.AverageWait == 0, "Single avg wait");
        Assert(m.MaxWait == 0, "Single max wait");
        Assert(m.MaxQueueLength == 0, "Single max queue");
    }

    static void TestOverlapSingleCounter()
    {
        var sim = new CheckInSimulator(1);
        sim.AddPassenger(0, 5);   // P1
        sim.AddPassenger(1, 3);   // P2
        var m = sim.Run();
        Assert(m.ProcessedCount == 2, "Overlap count");
        Assert(Math.Abs(m.AverageWait - 2.0) < 1e-9, "Overlap avg wait");
        Assert(Math.Abs(m.MaxWait - 4.0) < 1e-9, "Overlap max wait");
        Assert(m.MaxQueueLength == 1, "Overlap max queue");
    }

    static void TestMultipleCounters()
    {
        var sim = new CheckInSimulator(2);
        sim.AddPassenger(0, 5);
        sim.AddPassenger(1, 3);
        var m = sim.Run();
        Assert(m.AverageWait == 0, "Multi avg wait");
        Assert(m.MaxWait == 0, "Multi max wait");
        Assert(m.MaxQueueLength == 0, "Multi max queue");
    }

    static void TestFindMinimalCounters()
    {
        var passengers = new List<(double arrival, double service)>
        {
            (0,5), (1,3), (2,4), (3,2)
        };
        int needed = CheckInSimulator.FindMinimalCounters(passengers, maxAllowedWait: 1.0);
        Assert(needed == 3, "Minimal counters for wait <=1");
        needed = CheckInSimulator.FindMinimalCounters(passengers, maxAllowedWait: 0.0);
        Assert(needed == 4, "Minimal counters for wait ==0");
    }

    static void Main()
    {
        try
        {
            TestEmpty();
            TestSingle();
            TestOverlapSingleCounter();
            TestMultipleCounters();
            TestFindMinimalCounters();

            Console.WriteLine("All tests passed.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            Environment.Exit(1);
        }
    }
}
