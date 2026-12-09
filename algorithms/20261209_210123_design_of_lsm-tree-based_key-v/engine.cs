using System;
using System.Collections.Generic;
using System.Linq;

namespace LSMTreeDemo
{
    internal sealed class LSMTree
    {
        private readonly LSMTreeConfig _config;
        private readonly SortedDictionary<string, Record> _memTable = new SortedDictionary<string, Record>();
        private readonly List<Level> _levels = new List<Level>();

        public LSMTree(LSMTreeConfig config = null)
        {
            _config = config ?? new LSMTreeConfig();
            // Initialize levels up to MaxLevels.
            for (int i = 0; i < _config.MaxLevels; i++)
                _levels.Add(new Level());
        }

        // Public API ---------------------------------------------------------

        public void Put(string key, string value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var rec = new Record(key, value, false);
            _memTable[key] = rec;
            if (_memTable.Count >= _config.MemTableFlushThreshold)
                FlushMemTable();
        }

        public void Delete(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var tombstone = new Record(key, null, true);
            _memTable[key] = tombstone;
            if (_memTable.Count >= _config.MemTableFlushThreshold)
                FlushMemTable();
        }

        public string Get(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));

            // 1. Check memtable (most recent).
            if (_memTable.TryGetValue(key, out var memRec))
            {
                return memRec.IsTombstone ? null : memRec.Value;
            }

            // 2. Scan levels from newest to oldest.
            for (int lvl = 0; lvl < _levels.Count; lvl++)
            {
                var level = _levels[lvl];
                // Newer runs are at the end of the list.
                for (int runIdx = level.Runs.Count - 1; runIdx >= 0; runIdx--)
                {
                    var run = level.Runs[runIdx];
                    var rec = run.Find(key);
                    if (rec != null)
                        return rec.IsTombstone ? null : rec.Value;
                }
            }

            // Not found.
            return null;
        }

        // Internal helpers ---------------------------------------------------

        private void FlushMemTable()
        {
            if (_memTable.Count == 0) return;

            // Create a run from the current memtable snapshot.
            var records = _memTable.Values
                .OrderBy(r => r.Key, StringComparer.Ordinal)
                .ToArray();

            var newRun = new Run(records);
            _memTable.Clear();

            // Insert into level 0.
            InsertRunIntoLevel(0, newRun);
        }

        private void InsertRunIntoLevel(int levelIdx, Run run)
        {
            if (levelIdx >= _levels.Count)
                throw new InvalidOperationException("Exceeded maximum level count; bounded tail violated.");

            var level = _levels[levelIdx];
            level.Runs.Add(run);

            if (level.Runs.Count > _config.MaxRunsPerLevel)
                CompactLevel(levelIdx);
        }

        private void CompactLevel(int levelIdx)
        {
            if (levelIdx >= _levels.Count - 1)
                throw new InvalidOperationException("Cannot compact the last level without exceeding tail bound.");

            var srcLevel = _levels[levelIdx];
            var dstLevel = _levels[levelIdx + 1];

            // Merge all runs in srcLevel into a single sorted run.
            var merged = MergeRuns(srcLevel.Runs);
            srcLevel.Runs.Clear();

            // Insert merged run into next level.
            dstLevel.Runs.Add(merged);

            // Recursively compact if next level overflows.
            if (dstLevel.Runs.Count > _config.MaxRunsPerLevel)
                CompactLevel(levelIdx + 1);
        }

        // Merge multiple sorted runs into one sorted run, respecting tombstones.
        private Run MergeRuns(IReadOnlyList<Run> runs)
        {
            // Use a min-heap (priority queue) to perform k-way merge.
            // Since we cannot use external libraries, implement a simple binary heap.

            var heap = new MinHeap<HeapItem>(runs.Count);
            // Initialize heap with first element of each run.
            for (int i = 0; i < runs.Count; i++)
            {
                var run = runs[i];
                if (run.Records.Count > 0)
                {
                    heap.Push(new HeapItem
                    {
                        Record = run.Records[0],
                        RunIndex = i,
                        Position = 0
                    });
                }
            }

            var merged = new List<Record>();
            string lastKey = null;
            Record lastRecord = null;

            while (heap.Count > 0)
            {
                var item = heap.Pop();
                var rec = item.Record;

                // If we encounter a new key, flush the previous key's record.
                if (lastKey != null && rec.Key != lastKey)
                {
                    // Keep the most recent record (the one we just processed last).
                    if (!lastRecord.IsTombstone)
                        merged.Add(lastRecord);
                    // If it is a tombstone we simply drop it (deletion).
                    lastKey = null;
                    lastRecord = null;
                }

                // Update last seen record for this key.
                lastKey = rec.Key;
                lastRecord = rec;

                // Advance in the originating run.
                var run = runs[item.RunIndex];
                int nextPos = item.Position + 1;
                if (nextPos < run.Records.Count)
                {
                    heap.Push(new HeapItem
                    {
                        Record = run.Records[nextPos],
                        RunIndex = item.RunIndex,
                        Position = nextPos
                    });
                }
            }

            // Flush the final pending record.
            if (lastKey != null && lastRecord != null && !lastRecord.IsTombstone)
                merged.Add(lastRecord);

            // Ensure the merged list is sorted (it is by construction).
            return new Run(merged);
        }

        // Helper structs for heap.
        private struct HeapItem : IComparable<HeapItem>
        {
            public Record Record;
            public int RunIndex;
            public int Position;

            public int CompareTo(HeapItem other)
            {
                // Compare by key; if equal, later runs (higher RunIndex) are considered newer.
                int cmp = string.Compare(Record.Key, other.Record.Key, StringComparison.Ordinal);
                if (cmp != 0) return cmp;
                // Newer runs have larger RunIndex; we want them to appear later in merge,
                // so we treat smaller RunIndex as higher priority (older) to be popped first.
                return RunIndex.CompareTo(other.RunIndex);
            }
        }

        // Minimal binary heap implementation for generic IComparable items.
        private sealed class MinHeap<T> where T : IComparable<T>
        {
            private readonly List<T> _data = new List<T>();

            public MinHeap(int capacity)
            {
                _data.Capacity = capacity;
            }

            public int Count => _data.Count;

            public void Push(T item)
            {
                _data.Add(item);
                SiftUp(_data.Count - 1);
            }

            public T Pop()
            {
                if (_data.Count == 0) throw new InvalidOperationException("Heap is empty.");
                T root = _data[0];
                T last = _data[_data.Count - 1];
                _data.RemoveAt(_data.Count - 1);
                if (_data.Count > 0)
                {
                    _data[0] = last;
                    SiftDown(0);
                }
                return root;
            }

            private void SiftUp(int idx)
            {
                while (idx > 0)
                {
                    int parent = (idx - 1) >> 1;
                    if (_data[idx].CompareTo(_data[parent]) >= 0) break;
                    Swap(idx, parent);
                    idx = parent;
                }
            }

            private void SiftDown(int idx)
            {
                int count = _data.Count;
                while (true)
                {
                    int left = (idx << 1) + 1;
                    int right = left + 1;
                    int smallest = idx;

                    if (left < count && _data[left].CompareTo(_data[smallest]) < 0)
                        smallest = left;
                    if (right < count && _data[right].CompareTo(_data[smallest]) < 0)
                        smallest = right;

                    if (smallest == idx) break;
                    Swap(idx, smallest);
                    idx = smallest;
                }
            }

            private void Swap(int i, int j)
            {
                T tmp = _data[i];
                _data[i] = _data[j];
                _data[j] = tmp;
            }
        }
    }
}
