using System;
using System.Collections.Generic;
using System.Linq;

namespace MotionPlanning
{
    // Simple 2D point
    public readonly struct Point
    {
        public double X { get; }
        public double Y { get; }

        public Point(double x, double y) => (X, Y) = (x, y);

        public double DistanceTo(Point other)
        {
            double dx = X - other.X;
            double dy = Y - other.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }

    // Axis-aligned rectangular obstacle
    public sealed class RectangleObstacle
    {
        public double MinX { get; }
        public double MaxX { get; }
        public double MinY { get; }
        public double MaxY { get; }

        public RectangleObstacle(double minX, double maxX, double minY, double maxY)
        {
            if (minX > maxX || minY > maxY)
                throw new ArgumentException("Invalid rectangle bounds.");
            MinX = minX;
            MaxX = maxX;
            MinY = minY;
            MaxY = maxY;
        }

        // Checks if a point lies inside the rectangle (including border)
        public bool Contains(Point p) =>
            p.X >= MinX && p.X <= MaxX && p.Y >= MinY && p.Y <= MaxY;

        // Checks if a line segment intersects the rectangle
        public bool Intersects(Point a, Point b)
        {
            // Liang‑Barsky algorithm for axis-aligned rectangle
            double t0 = 0.0, t1 = 1.0;
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;

            bool Clip(double p, double q)
            {
                if (Math.Abs(p) < 1e-10)
                {
                    if (q < 0) return false;
                    return true;
                }
                double r = q / p;
                if (p < 0)
                {
                    if (r > t1) return false;
                    if (r > t0) t0 = r;
                }
                else
                {
                    if (r < t0) return false;
                    if (r < t1) t1 = r;
                }
                return true;
            }

            if (!Clip(-dx, a.X - MinX)) return false;
            if (!Clip(dx, MaxX - a.X)) return false;
            if (!Clip(-dy, a.Y - MinY)) return false;
            if (!Clip(dy, MaxY - a.Y)) return false;
            return true;
        }
    }

    // Node used by RRT*
    internal sealed class Node
    {
        public Point Position { get; }
        public Node? Parent { get; set; }
        public double CostFromRoot { get; set; }

        public Node(Point position)
        {
            Position = position;
            Parent = null;
            CostFromRoot = 0.0;
        }
    }

    // Core RRT* planner
    public sealed class RRTStarPlanner
    {
        private readonly Point _start;
        private readonly Point _goal;
        private readonly double _xMin, _xMax, _yMin, _yMax;
        private readonly List<RectangleObstacle> _obstacles;
        private readonly Random _rand;
        private readonly double _stepSize;
        private readonly double _goalSampleRate; // probability [0,1] to sample goal directly
        private readonly double _gamma; // rewiring constant

        private readonly List<Node> _nodes = new();

        public RRTStarPlanner(
            Point start,
            Point goal,
            double xMin,
            double xMax,
            double yMin,
            double yMax,
            IEnumerable<RectangleObstacle> obstacles,
            int randomSeed = 0,
            double stepSize = 0.5,
            double goalSampleRate = 0.05,
            double gamma = 2.0)
        {
            if (xMin >= xMax || yMin >= yMax)
                throw new ArgumentException("Invalid planning bounds.");
            _start = start;
            _goal = goal;
            _xMin = xMin; _xMax = xMax; _yMin = yMin; _yMax = yMax;
            _obstacles = obstacles?.ToList() ?? new List<RectangleObstacle>();
            _rand = new Random(randomSeed);
            _stepSize = stepSize;
            _goalSampleRate = goalSampleRate;
            _gamma = gamma;

            var root = new Node(_start);
            _nodes.Add(root);
        }

        // Public entry point
        public List<Point> Plan(int maxIterations = 1000)
        {
            if (maxIterations <= 0) throw new ArgumentException("maxIterations must be positive.");

            for (int i = 0; i < maxIterations; i++)
            {
                Point sample = SampleFree();
                Node nearest = Nearest(sample);
                Point newPos = Steer(nearest.Position, sample);
                if (IsCollisionFree(nearest.Position, newPos))
                {
                    Node newNode = new Node(newPos);
                    List<Node> nearNodes = Near(newNode);
                    Node? bestParent = ChooseParent(nearest, nearNodes, newNode);
                    if (bestParent != null)
                    {
                        newNode.Parent = bestParent;
                        newNode.CostFromRoot = bestParent.CostFromRoot + bestParent.Position.DistanceTo(newNode.Position);
                    }
                    _nodes.Add(newNode);
                    Rewire(newNode, nearNodes);
                }
            }

            Node? goalNode = FindGoalNode();
            if (goalNode == null) return new List<Point>(); // failure

            return ExtractPath(goalNode);
        }

        // Sample a random point; with probability goalSampleRate return goal directly
        private Point SampleFree()
        {
            if (_rand.NextDouble() < _goalSampleRate)
                return _goal;
            double x = _xMin + _rand.NextDouble() * (_xMax - _xMin);
            double y = _yMin + _rand.NextDouble() * (_yMax - _yMin);
            return new Point(x, y);
        }

        // Find nearest node (Euclidean)
        private Node Nearest(Point p)
        {
            Node? nearest = null;
            double bestDist = double.MaxValue;
            foreach (var n in _nodes)
            {
                double d = n.Position.DistanceTo(p);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = n;
                }
            }
            return nearest ?? throw new InvalidOperationException("No nodes in tree.");
        }

        // Move from 'from' towards 'to' by at most _stepSize
        private Point Steer(Point from, Point to)
        {
            double dist = from.DistanceTo(to);
            if (dist <= _stepSize) return to;
            double ratio = _stepSize / dist;
            double nx = from.X + (to.X - from.X) * ratio;
            double ny = from.Y + (to.Y - from.Y) * ratio;
            return new Point(nx, ny);
        }

        // Collision check for a line segment against all obstacles
        private bool IsCollisionFree(Point a, Point b)
        {
            foreach (var obs in _obstacles)
            {
                if (obs.Intersects(a, b))
                    return false;
            }
            return true;
        }

        // Return nodes within radius r of newNode
        private List<Node> Near(Node newNode)
        {
            int n = _nodes.Count + 1; // +1 for the prospective new node
            double radius = _gamma * Math.Sqrt(Math.Log(n) / n);
            radius = Math.Max(radius, _stepSize); // ensure at least stepSize
            var result = new List<Node>();
            foreach (var node in _nodes)
            {
                if (node.Position.DistanceTo(newNode.Position) <= radius)
                    result.Add(node);
            }
            return result;
        }

        // Choose the best parent among near nodes
        private Node? ChooseParent(Node nearest, List<Node> nearNodes, Node newNode)
        {
            Node? best = nearest;
            double bestCost = nearest.CostFromRoot + nearest.Position.DistanceTo(newNode.Position);
            foreach (var node in nearNodes)
            {
                double tentative = node.CostFromRoot + node.Position.DistanceTo(newNode.Position);
                if (tentative < bestCost && IsCollisionFree(node.Position, newNode.Position))
                {
                    best = node;
                    bestCost = tentative;
                }
            }
            return best;
        }

        // Rewire the tree around newNode
        private void Rewire(Node newNode, List<Node> nearNodes)
        {
            foreach (var node in nearNodes)
            {
                if (node == newNode.Parent) continue;
                double potentialCost = newNode.CostFromRoot + newNode.Position.DistanceTo(node.Position);
                if (potentialCost < node.CostFromRoot && IsCollisionFree(newNode.Position, node.Position))
                {
                    node.Parent = newNode;
                    node.CostFromRoot = potentialCost;
                }
            }
        }

        // Find a node that can connect to goal within stepSize and collision‑free
        private Node? FindGoalNode()
        {
            Node? best = null;
            double bestCost = double.MaxValue;
            foreach (var node in _nodes)
            {
                if (node.Position.DistanceTo(_goal) <= _stepSize && IsCollisionFree(node.Position, _goal))
                {
                    double totalCost = node.CostFromRoot + node.Position.DistanceTo(_goal);
                    if (totalCost < bestCost)
                    {
                        best = node;
                        bestCost = totalCost;
                    }
                }
            }
            if (best == null) return null;
            // Attach virtual goal node for path extraction
            var goalNode = new Node(_goal) { Parent = best, CostFromRoot = bestCost };
            _nodes.Add(goalNode);
            return goalNode;
        }

        // Backtrack from goal to start
        private List<Point> ExtractPath(Node goalNode)
        {
            var path = new List<Point>();
            Node? cur = goalNode;
            while (cur != null)
            {
                path.Add(cur.Position);
                cur = cur.Parent;
            }
            path.Reverse();
            return path;
        }
    }
}
