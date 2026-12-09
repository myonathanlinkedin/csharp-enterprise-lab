using System;
using System.Collections.Generic;

namespace LSMTreeDemo
{
    // Represents a key/value record stored in the LSM tree.
    // If IsTombstone is true the record represents a deletion.
    internal sealed class Record : IComparable<Record>
    {
        public string Key { get; }
        public string Value { get; }
        public bool IsTombstone { get; }

        public Record(string key, string value, bool isTombstone = false)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            Key = key;
            Value = value;
            IsTombstone = isTombstone;
        }

        public int CompareTo(Record other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            return string.Compare(Key, other.Key, StringComparison.Ordinal);
        }
    }

    // Immutable sorted run of records.
    internal sealed class Run
    {
        // Records are stored sorted by key.
        public IReadOnlyList<Record> Records { get; }

        public Run(IReadOnlyList<Record> records)
        {
            Records = records ?? throw new ArgumentNullException(nameof(records));
        }

        // Binary search for a key inside the run.
        public Record Find(string key)
        {
            int lo = 0, hi = Records.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = string.Compare(key, Records[mid].Key, StringComparison.Ordinal);
                if (cmp == 0) return Records[mid];
                if (cmp < 0) hi = mid - 1;
                else lo = mid + 1;
            }
            return null;
        }
    }

    // A level contains a list of runs. Newer runs are appended at the end.
    internal sealed class Level
    {
        public List<Run> Runs { get; } = new List<Run>();
    }

    // Simple configuration holder.
    internal sealed class LSMTreeConfig
    {
        // Maximum number of runs allowed per level before compaction.
        public int MaxRunsPerLevel { get; }

        // Maximum number of levels (bounded tail).
        public int MaxLevels { get; }

        // MemTable flush size (number of entries) before automatic flush.
        public int MemTableFlushThreshold { get; }

        public LSMTreeConfig(int maxRunsPerLevel = 4, int maxLevels = 5, int memTableFlushThreshold = 8)
        {
            if (maxRunsPerLevel < 2) throw new ArgumentOutOfRangeException(nameof(maxRunsPerLevel));
            if (maxLevels < 1) throw new ArgumentOutOfRangeException(nameof(maxLevels));
            if (memTableFlushThreshold < 1) throw new ArgumentOutOfRangeException(nameof(memTableFlushThreshold));

            MaxRunsPerLevel = maxRunsPerLevel;
            MaxLevels = maxLevels;
            MemTableFlushThreshold = memTableFlushThreshold;
        }
    }
}
