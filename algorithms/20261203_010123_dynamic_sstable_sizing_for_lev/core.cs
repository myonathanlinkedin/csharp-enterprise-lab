using System;
using System.Collections.Generic;

namespace LsmTreeOptimization
{
    /// <summary>
    /// Provides algorithms for dynamically sizing SSTables in a level‑aware LSM‑tree.
    /// The implementation follows deterministic formulas and validates inputs.
    /// </summary>
    public sealed class SstableSizeOptimizer
    {
        private readonly double _sizeRatio;
        private readonly int _maxLevel;
        private const long MinimumSstableSize = 1024; // 1 KiB

        /// <summary>
        /// Initializes a new optimizer.
        /// </summary>
        /// <param name="sizeRatio">Typical growth factor between consecutive levels (e.g., 10).</param>
        /// <param name="maxLevel">Maximum level index (zero‑based).</param>
        public SstableSizeOptimizer(double sizeRatio, int maxLevel)
        {
            if (sizeRatio <= 1.0)
                throw new ArgumentException("Size ratio must be greater than 1.", nameof(sizeRatio));
            if (maxLevel < 0)
                throw new ArgumentException("Max level must be non‑negative.", nameof(maxLevel));

            _sizeRatio = sizeRatio;
            _maxLevel = maxLevel;
        }

        /// <summary>
        /// Computes the target size for a new SSTable at a specific level.
        /// </summary>
        /// <param name="level">Zero‑based level index.</param>
        /// <param name="currentLevelSize">Total size of existing SSTables at this level.</param>
        /// <param name="nextLevelCapacity">Maximum allowed size of the next level.</param>
        /// <returns>Suggested SSTable size in bytes.</returns>
        public long ComputeTargetSize(int level, long currentLevelSize, long nextLevelCapacity)
        {
            if (level < 0 || level > _maxLevel)
                throw new ArgumentOutOfRangeException(nameof(level));
            if (currentLevelSize < 0)
                throw new ArgumentOutOfRangeException(nameof(currentLevelSize));
            if (nextLevelCapacity < 0)
                throw new ArgumentOutOfRangeException(nameof(nextLevelCapacity));

            // Upper bound: we should not create a table that would overflow the next level after compaction.
            long upper = (long)Math.Floor(nextLevelCapacity / _sizeRatio);
            // Lower bound: maintain the size‑ratio invariant with the current level.
            long lower = (long)Math.Floor(currentLevelSize * _sizeRatio);

            // Desired size is the median of the two bounds, but never below the minimum.
            long desired = Math.Max(MinimumSstableSize, Math.Min(upper, lower));

            // Guard against pathological cases where upper or lower may be zero.
            if (desired <= 0)
                desired = MinimumSstableSize;

            return desired;
        }

        /// <summary>
        /// Generates suggested SSTable sizes for all levels based on current usage and level capacities.
        /// </summary>
        /// <param name="levelCapacities">Maximum capacity per level (index = level).</param>
        /// <param name="levelUsages">Current total size per level (index = level).</param>
        /// <returns>List of suggested SSTable sizes per level.</returns>
        public IList<long> AdjustSizes(IList<long> levelCapacities, IList<long> levelUsages)
        {
            if (levelCapacities == null) throw new ArgumentNullException(nameof(levelCapacities));
            if (levelUsages == null) throw new ArgumentNullException(nameof(levelUsages));
            if (levelCapacities.Count != levelUsages.Count)
                throw new ArgumentException("Capacities and usages must have the same length.");

            int levels = Math.Min(_maxLevel + 1, levelCapacities.Count);
            var suggestions = new List<long>(levels);

            for (int lvl = 0; lvl < levels; ++lvl)
            {
                long usage = levelUsages[lvl];
                long nextCap = (lvl + 1 < levelCapacities.Count) ? levelCapacities[lvl + 1] : long.MaxValue;
                long suggestion = ComputeTargetSize(lvl, usage, nextCap);
                suggestions.Add(suggestion);
            }

            return suggestions;
        }
    }
}
