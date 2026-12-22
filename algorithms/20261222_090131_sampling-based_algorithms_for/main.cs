using System;
using System.Collections.Generic;
using System.Diagnostics;
using MotionPlanning;

class Program
{
    static void Main()
    {
        TestEmptySpace();
        TestSingleObstacle();
        TestDeterminism();
        Console.WriteLine("All tests passed.");
    }

    static void TestEmptySpace()
    {
        var start = new Point(0, 0);
        var goal = new Point(5, 5);
        var planner = new RRTStarPlanner(
            start,
            goal,
            xMin: -1, xMax: 6,
            yMin: -1, yMax: 6,
            obstacles: new List<RectangleObstacle>(),
            randomSeed: 42,
            stepSize: 0.5,
            goalSampleRate: 0.1,
            gamma: 2.0);

        var path = planner.Plan(2000);
        Debug.Assert(path.Count >= 2, "Path must contain at least start and goal.");
        Debug.Assert(ArePointsEqual(path[0], start), "Path must start at start point.");
        Debug.Assert(ArePointsEqual(path[^1], goal), "Path must end at goal point.");

        double pathLen = PathLength(path);
        double straight = start.DistanceTo(goal);
        Debug.Assert(pathLen <= straight * 1.2, $"Path length {pathLen} exceeds 1.2× straight distance {straight}.");
    }

    static void TestSingleObstacle()
    {
        var start = new Point(0, 0);
        var goal = new Point(5, 5);
        var obstacle = new RectangleObstacle(2, 3, 2, 3);
        var planner = new RRTStarPlanner(
            start,
            goal,
            xMin: -1, xMax: 6,
            yMin: -1, yMax: 6,
            obstacles: new[] { obstacle },
            randomSeed: 123,
            stepSize: 0.5,
            goalSampleRate: 0.1,
            gamma: 2.0);

        var path = planner.Plan(3000);
        Debug.Assert(path.Count >= 2, "Path must contain at least start and goal.");
        Debug.Assert(ArePointsEqual(path[0], start), "Start mismatch.");
        Debug.Assert(ArePointsEqual(path[^1], goal), "Goal mismatch.");

        // Verify that no segment intersects the obstacle
        for (int i = 0; i < path.Count - 1; i++)
        {
            Debug.Assert(!obstacle.Intersects(path[i], path[i + 1]), "Path segment collides with obstacle.");
        }

        double pathLen = PathLength(path);
        double straight = start.DistanceTo(goal);
        Debug.Assert(pathLen > straight, "Path should be longer than straight line due to obstacle.");
    }

    static void TestDeterminism()
    {
        var start = new Point(0, 0);
        var goal = new Point(4, 0);
        var planner1 = new RRTStarPlanner(
            start,
            goal,
            -1, 5, -1, 1,
            new List<RectangleObstacle>(),
            randomSeed: 777,
            stepSize: 0.5,
            goalSampleRate: 0.2,
            gamma: 2.0);
        var planner2 = new RRTStarPlanner(
            start,
            goal,
            -1, 5, -1, 1,
            new List<RectangleObstacle>(),
            randomSeed: 777,
            stepSize: 0.5,
            goalSampleRate: 0.2,
            gamma: 2.0);

        var path1 = planner1.Plan(1500);
        var path2 = planner2.Plan(1500);
        Debug.Assert(path1.Count == path2.Count, "Deterministic runs must produce same number of waypoints.");
        for (int i = 0; i < path1.Count; i++)
        {
            Debug.Assert(ArePointsEqual(path1[i], path2[i]), $"Deterministic mismatch at index {i}.");
        }
    }

    // Helper utilities
    static bool ArePointsEqual(Point a, Point b, double eps = 1e-6) =>
        Math.Abs(a.X - b.X) < eps && Math.Abs(a.Y - b.Y) < eps;

    static double PathLength(IReadOnlyList<Point> pts)
    {
        double sum = 0.0;
        for (int i = 0; i < pts.Count - 1; i++)
            sum += pts[i].DistanceTo(pts[i + 1]);
        return sum;
    }
}
