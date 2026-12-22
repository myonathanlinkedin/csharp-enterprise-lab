using System;
using System.Collections.Generic;
using System.Linq;

namespace ApproxShortestPath
{
    public class ApproxShortestPathEngine
    {
        private readonly Graph _graph;
        private readonly int[] _landmarks;
        private readonly int[,] _distToLandmark; // [nodeIndex, landmarkIndex]

        // Mapping from node id to contiguous index for array storage
        private readonly Dictionary<int, int> _nodeIdToIndex;
        private readonly int[] _indexToNodeId;

        public ApproxShortestPathEngine(Graph graph, int landmarkCount, int randomSeed = 42)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            if (landmarkCount <= 0) throw new ArgumentOutOfRangeException(nameof(landmarkCount));

            // Build node index mapping
            var nodes = graph.Nodes.OrderBy(n => n).ToArray();
            _nodeIdToIndex = new Dictionary<int, int>();
            _indexToNodeId = new int[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                _nodeIdToIndex[nodes[i]] = i;
                _indexToNodeId[i] = nodes[i];
            }

            // Select landmarks deterministically
            _landmarks = SelectLandmarks(nodes, landmarkCount, randomSeed);
            _distToLandmark = new int[nodes.Length, _landmarks.Length];
            ComputeAllDistancesToLandmarks();
        }

        private static int[] SelectLandmarks(int[] nodes, int count, int seed)
        {
            if (count > nodes.Length) count = nodes.Length;
            var rnd = new Random(seed);
            var shuffled = nodes.ToArray();
            for (int i = shuffled.Length - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                var tmp = shuffled[i];
                shuffled[i] = shuffled[j];
                shuffled[j] = tmp;
            }
            var selected = new int[count];
            Array.Copy(shuffled, selected, count);
            return selected;
        }

        private void ComputeAllDistancesToLandmarks()
        {
            for (int l = 0; l < _landmarks.Length; l++)
            {
                int landmark = _landmarks[l];
                var distances = BreadthFirstDistances(landmark);
                foreach (var kvp in distances)
                {
                    int nodeIdx = _nodeIdToIndex[kvp.Key];
                    _distToLandmark[nodeIdx, l] = kvp.Value;
                }

                // Unreachable nodes keep sentinel -1
                foreach (int nodeId in _graph.Nodes)
                {
                    int idx = _nodeIdToIndex[nodeId];
                    if (!distances.ContainsKey(nodeId))
                    {
                        _distToLandmark[idx, l] = -1;
                    }
                }
            }
        }

        private Dictionary<int, int> BreadthFirstDistances(int source)
        {
            var result = new Dictionary<int, int>();
            var queue = new Queue<int>();
            var visited = new HashSet<int>();

            queue.Enqueue(source);
            visited.Add(source);
            result[source] = 0;

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int curDist = result[cur];
                foreach (int nb in _graph.GetNeighbors(cur))
                {
                    if (!visited.Contains(nb))
                    {
                        visited.Add(nb);
                        result[nb] = curDist + 1;
                        queue.Enqueue(nb);
                    }
                }
            }
            return result;
        }

        private List<int> BreadthFirstPath(int source, int target)
        {
            if (source == target) return new List<int> { source };
            var prev = new Dictionary<int, int>();
            var queue = new Queue<int>();
            var visited = new HashSet<int>();

            queue.Enqueue(source);
            visited.Add(source);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int nb in _graph.GetNeighbors(cur))
                {
                    if (!visited.Contains(nb))
                    {
                        visited.Add(nb);
                        prev[nb] = cur;
                        if (nb == target)
                        {
                            var path = new List<int>();
                            int step = target;
                            while (true)
                            {
                                path.Add(step);
                                if (step == source) break;
                                step = prev[step];
                            }
                            path.Reverse();
                            return path;
                        }
                        queue.Enqueue(nb);
                    }
                }
            }
            return null; // unreachable
        }

        public int EstimateDistance(int source, int target)
        {
            if (!_graph.ContainsNode(source) || !_graph.ContainsNode(target))
                throw new ArgumentException("Source or target not present in graph.");

            if (source == target) return 0;

            int srcIdx = _nodeIdToIndex[source];
            int tgtIdx = _nodeIdToIndex[target];
            int best = int.MaxValue;

            for (int l = 0; l < _landmarks.Length; l++)
            {
                int d1 = _distToLandmark[srcIdx, l];
                int d2 = _distToLandmark[tgtIdx, l];
                if (d1 == -1 || d2 == -1) continue;
                long sum = (long)d1 + d2;
                if (sum < best) best = (int)sum;
            }

            if (best == int.MaxValue)
            {
                var exactPath = BreadthFirstPath(source, target);
                return exactPath?.Count - 1 ?? -1;
            }

            return best;
        }

        public ApproximationResult ApproximatePath(int source, int target)
        {
            if (!_graph.ContainsNode(source) || !_graph.ContainsNode(target))
                throw new ArgumentException("Source or target not present in graph.");

            if (source == target)
                return new ApproximationResult { EstimatedDistance = 0, Path = new List<int> { source } };

            int srcIdx = _nodeIdToIndex[source];
            int tgtIdx = _nodeIdToIndex[target];
            int bestSum = int.MaxValue;
            int bestLandmark = -1;

            for (int l = 0; l < _landmarks.Length; l++)
            {
                int d1 = _distToLandmark[srcIdx, l];
                int d2 = _distToLandmark[tgtIdx, l];
                if (d1 == -1 || d2 == -1) continue;
                int sum = d1 + d2;
                if (sum < bestSum)
                {
                    bestSum = sum;
                    bestLandmark = _landmarks[l];
                }
            }

            if (bestLandmark == -1)
            {
                var exact = BreadthFirstPath(source, target);
                return new ApproximationResult
                {
                    EstimatedDistance = exact?.Count - 1 ?? -1,
                    Path = exact ?? new List<int>()
                };
            }

            var pathToLandmark = BreadthFirstPath(source, bestLandmark);
            var pathFromLandmark = BreadthFirstPath(bestLandmark, target);
            if (pathToLandmark == null || pathFromLandmark == null)
            {
                var exact = BreadthFirstPath(source, target);
                return new ApproximationResult
                {
                    EstimatedDistance = exact?.Count - 1 ?? -1,
                    Path = exact ?? new List<int>()
                };
            }

            var fullPath = new List<int>(pathToLandmark);
            fullPath.AddRange(pathFromLandmark.Skip(1));

            return new ApproximationResult
            {
                EstimatedDistance = fullPath.Count - 1,
                Path = fullPath
            };
        }
    }
}
