using System.Collections.Generic;
using System;
using CTQueueFramework;
using System.Diagnostics;

static class Tests
{
    public static void RunAll()
    {
        TestSimplePipeline();
        TestCapacityBlocking();
        TestEmptyDequeue();
        Console.WriteLine("All tests passed.");
    }

    // 2‑stage pipeline: x => 2*x, then => x+3
    private static void TestSimplePipeline()
    {
        var processors = new Func<int, int>[]
        {
            x => x * 2,
            x => x + 3
        };
        var pipeline = new MultiStageQueue<int>(processors);

        // Enqueue three items.
        Debug.Assert(pipeline.TryEnqueue(1));
        Debug.Assert(pipeline.TryEnqueue(2));
        Debug.Assert(pipeline.TryEnqueue(3));

        // Run enough steps: each item needs 2 steps to reach final stage.
        for (int step = 0; step < 6; step++)
            pipeline.Step();

        // Dequeue results and verify.
        Debug.Assert(pipeline.TryDequeue(out int r1));
        Debug.Assert(pipeline.TryDequeue(out int r2));
        Debug.Assert(pipeline.TryDequeue(out int r3));
        Debug.Assert(!pipeline.TryDequeue(out _));

        // Expected: ((1*2)+3)=5, ((2*2)+3)=7, ((3*2)+3)=9
        Debug.Assert(r1 == 5);
        Debug.Assert(r2 == 7);
        Debug.Assert(r3 == 9);
    }

    // Verify that a bounded middle stage blocks upstream items.
    private static void TestCapacityBlocking()
    {
        var processors = new Func<int, int>[]
        {
            x => x + 1,   // Stage 0
            x => x * 10   // Stage 1 (capacity 1)
        };
        var capacities = new int[] { int.MaxValue, 1 };
        var pipeline = new MultiStageQueue<int>(processors, capacities);

        // Fill middle stage with one item.
        Debug.Assert(pipeline.TryEnqueue(0)); // will move to stage 0
        pipeline.Step(); // stage0 processes, tries to move to stage1 (succeeds)
        pipeline.Step(); // stage1 processes, stays in final buffer

        // Now middle stage is empty; enqueue two more items.
        Debug.Assert(pipeline.TryEnqueue(1));
        Debug.Assert(pipeline.TryEnqueue(2));

        // First step: both items processed by stage0, one moves to stage1, the other stays.
        pipeline.Step();

        int[] counts = pipeline.GetStageCounts();
        // Stage0 should be empty, Stage1 should have 1 (capacity), Final should have 1 processed item.
        Debug.Assert(counts[0] == 0);
        Debug.Assert(counts[1] == 1);
        Debug.Assert(counts[2] == 1);

        // Dequeue final item (should be (0+1)*10 = 10)
        Debug.Assert(pipeline.TryDequeue(out int final));
        Debug.Assert(final == 10);
    }

    // Ensure TryDequeue behaves correctly on empty pipeline.
    private static void TestEmptyDequeue()
    {
        var pipeline = new MultiStageQueue<int>(new Func<int, int>[] { x => x });
        Debug.Assert(!pipeline.TryDequeue(out _));
    }
}

class Program
{
    static void Main()
    {
        Tests.RunAll();
    }
}
