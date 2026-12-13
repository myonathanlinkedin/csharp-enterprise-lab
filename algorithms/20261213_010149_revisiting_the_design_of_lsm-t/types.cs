using System.Linq;
using System;
using System.Collections.Generic;

namespace LSMTreeEngine
{
    /// <summary>
    /// Represents a record stored in the LSM tree.
    /// </summary>
    public sealed class Record : IComparable<Record>
    {
        public string Key { get; }
        public string? Value { get; }
        public bool IsTombstone { get; }

        public Record(string key, string? value, bool isTombstone = false)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            Key = key;
            Value = value;
            IsTombstone = isTombstone;
        }

        public int CompareTo(Record? other)
        {
            if (other == null) return 1;
            return string.Compare(Key, other.Key, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Immutable sorted segment (SSTable) stored on "disk".
    /// </summary>
    public sealed class SSTable
    {
        private readonly Record[] _records; // sorted by key ascending

        public IReadOnlyList<Record> Records => _records;

        public SSTable(IEnumerable<Record> records)
        {
            if (records == null) throw new ArgumentNullException(nameof(records));
            var list = new List<Record>(records);
            list.Sort(); // uses Record.CompareTo
            _records = list.ToArray();
        }

        /// <summary>
        /// Binary search for a key within the SSTable.
        /// Returns the Record if found, otherwise null.
        /// </summary>
        public Record? Find(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int lo = 0, hi = _records.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = string.Compare(_records[mid].Key, key, StringComparison.Ordinal);
                if (cmp == 0) return _records[mid];
                if (cmp < 0) lo = mid + 1;
                else hi = mid - 1;
            }
            return null;
        }
    }

    /// <summary>
    /// In‑memory mutable table (memtable) using a sorted dictionary.
    /// </summary>
    public sealed class MemTable
    {
        private readonly SortedDictionary<string, Record> _map = new SortedDictionary<string, Record>(StringComparer.Ordinal);

        public int Count => _map.Count;

        public void Upsert(Record rec)
        {
            if (rec == null) throw new ArgumentNullException(nameof(rec));
            _map[rec.Key] = rec;
        }

        public Record? Get(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return _map.TryGetValue(key, out var rec) ? rec : null;
        }

        public IEnumerable<Record> Enumerate()
        {
            foreach (var kvp in _map)
                yield return kvp.Value;
        }

        public void Clear()
        {
            _map.Clear();
        }
    }

    /// <summary>
    /// Core LSM‑tree structure exposing Put/Get/Delete and internal maintenance.
    /// </summary>
    public sealed class LSMTree
    {
        private readonly MemTable _memTable = new MemTable();
        private readonly List<SSTable> _sstables = new List<SSTable>(); // newest first

        // Configuration thresholds (tiny values for unit‑test speed)
        private readonly int _memTableFlushThreshold;
        private readonly int _maxSSTableCountBeforeCompaction;

        public LSMTree(int memTableFlushThreshold = 4, int maxSSTableCountBeforeCompaction = 3)
        {
            if (memTableFlushThreshold <= 0) throw new ArgumentOutOfRangeException(nameof(memTableFlushThreshold));
            if (maxSSTableCountBeforeCompaction <= 0) throw new ArgumentOutOfRangeException(nameof(maxSSTableCountBeforeCompaction));

            _memTableFlushThreshold = memTableFlushThreshold;
            _maxSSTableCountBeforeCompaction = maxSSTableCountBeforeCompaction;
        }

        /// <summary>
        /// Inserts or updates a key with a non‑null value.
        /// </summary>
        public void Put(string key, string value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (value == null) throw new ArgumentNullException(nameof(value));
            var rec = new Record(key, value, isTombstone: false);
            _memTable.Upsert(rec);
            MaybeFlush();
        }

        /// <summary>
        /// Deletes a key (writes a tombstone).
        /// </summary>
        public void Delete(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            var rec = new Record(key, null, isTombstone: true);
            _memTable.Upsert(rec);
            MaybeFlush();
        }

        /// <summary>
        /// Retrieves the value for a key, or null if not present or deleted.
        /// </summary>
        public string? Get(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));

            // 1. Search memtable
            var memRec = _memTable.Get(key);
            if (memRec != null)
                return memRec.IsTombstone ? null : memRec.Value;

            // 2. Search SSTables from newest to oldest
            foreach (var sstable in _sstables)
            {
                var rec = sstable.Find(key);
                if (rec != null)
                    return rec.IsTombstone ? null : rec.Value;
            }

            return null; // not found
        }

        /// <summary>
        /// Forces a memtable flush regardless of size.
        /// </summary>
        public void Flush()
        {
            if (_memTable.Count == 0) return;
            var newSSTable = new SSTable(_memTable.Enumerate());
            _sstables.Insert(0, newSSTable); // prepend as newest
            _memTable.Clear();
            MaybeCompact();
        }

        private void MaybeFlush()
        {
            if (_memTable.Count >= _memTableFlushThreshold)
                Flush();
        }

        private void MaybeCompact()
        {
            while (_sstables.Count > _maxSSTableCountBeforeCompaction)
                CompactOldestTwo();
        }

        /// <summary>
        /// Merges the two oldest SSTables into a single one.
        /// </summary>
        private void CompactOldestTwo()
        {
            if (_sstables.Count < 2) throw new InvalidOperationException("Not enough SSTables to compact.");

            // Oldest are at the end of the list
            var sstA = _sstables[_sstables.Count - 1];
            var sstB = _sstables[_sstables.Count - 2];

            var merged = MergeSSTables(sstA, sstB);
            // Remove the two old tables
            _sstables.RemoveAt(_sstables.Count - 1);
            _sstables.RemoveAt(_sstables.Count - 1);
            // Insert merged as newest among the remaining older tables
            _sstables.Add(merged);
        }

        /// <summary>
        /// Merges two sorted SSTables, keeping the most recent version of each key.
        /// Older table is the one later in the list (sstA), newer is sstB.
        /// </summary>
        private static SSTable MergeSSTables(SSTable older, SSTable newer)
        {
            var result = new List<Record>(older.Records.Count + newer.Records.Count);
            int i = 0, j = 0;
            while (i < older.Records.Count && j < newer.Records.Count)
            {
                var recA = older.Records[i];
                var recB = newer.Records[j];
                int cmp = string.Compare(recA.Key, recB.Key, StringComparison.Ordinal);
                if (cmp == 0)
                {
                    // newer wins (appears later in the list)
                    result.Add(recB);
                    i++; j++;
                }
                else if (cmp < 0)
                {
                    result.Add(recA);
                    i++;
                }
                else
                {
                    result.Add(recB);
                    j++;
                }
            }
            while (i < older.Records.Count) { result.Add(older.Records[i]); i++; }
            while (j < newer.Records.Count) { result.Add(newer.Records[j]); j++; }

            // Remove tombstones that are the latest version of a key
            var filtered = new List<Record>(result.Count);
            string? lastKey = null;
            foreach (var rec in result)
            {
                if (rec.Key != lastKey)
                {
                    if (!rec.IsTombstone)
                        filtered.Add(rec);
                    // If it is a tombstone we simply drop it (key considered deleted)
                    lastKey = rec.Key;
                }
                // else duplicate key should not happen after merge logic
            }

            return new SSTable(filtered);
        }

        // Expose internal state for testing (read‑only)
        public IReadOnlyList<SSTable> GetSSTables() => _sstables.AsReadOnly();
        public MemTable GetMemTable() => _memTable;
    }
}
