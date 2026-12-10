using System;
using System.Collections.Generic;

namespace MultiscaleAnalysis
{
    /// <summary>
    /// A thread‑safe multiscale histogram that maintains counts for a set of
    /// resolutions (powers of two). The histogram is purely data‑driven: it
    /// aggregates raw samples without any constitutive model.
    /// </summary>
    public sealed class MultiscaleHistogram
    {
        private readonly double _min;
        private readonly double _max;
        private readonly int _scaleCount;               // number of scales (0.._scaleCount‑1)
        private readonly int[][] _bins;                 // bins[scale][binIndex]
        private readonly int[] _binsPerScale;           // number of bins for each scale
        private readonly object _sync = new object();   // simple lock for thread safety

        /// <summary>
        /// Creates a histogram covering the interval [min, max] with resolutions
        /// 2^0, 2^1, …, 2^(maxScale) bins.
        /// </summary>
        /// <param name="min">Inclusive lower bound of the domain.</param>
        /// <param name="max">Exclusive upper bound of the domain.</param>
        /// <param name="maxScale">Maximum exponent; total scales = maxScale+1.</param>
        public MultiscaleHistogram(double min, double max, int maxScale)
        {
            if (max <= min) throw new ArgumentException("max must be greater than min");
            if (maxScale < 0) throw new ArgumentOutOfRangeException(nameof(maxScale));

            _min = min;
            _max = max;
            _scaleCount = maxScale + 1;
            _bins = new int[_scaleCount][];
            _binsPerScale = new int[_scaleCount];

            for (int s = 0; s < _scaleCount; s++)
            {
                int binCount = 1 << s;               // 2^s bins
                _binsPerScale[s] = binCount;
                _bins[s] = new int[binCount];
            }
        }

        /// <summary>
        /// Adds a sample to all scales. Values outside [min, max) are ignored.
        /// </summary>
        public void Add(double value)
        {
            if (value < _min || value >= _max) return; // out‑of‑range samples are discarded

            lock (_sync)
            {
                for (int s = 0; s < _scaleCount; s++)
                {
                    int binIdx = GetBinIndex(value, _binsPerScale[s]);
                    _bins[s][binIdx]++;
                }
            }
        }

        /// <summary>
        /// Returns a copy of the bin counts for the requested scale.
        /// </summary>
        /// <param name="scale">Zero‑based scale index (0 = 1 bin, 1 = 2 bins, …).</param>
        public int[] GetHistogram(int scale)
        {
            if (scale < 0 || scale >= _scaleCount)
                throw new ArgumentOutOfRangeException(nameof(scale));

            lock (_sync)
            {
                int[] copy = new int[_binsPerScale[scale]];
                Array.Copy(_bins[scale], copy, copy.Length);
                return copy;
            }
        }

        /// <summary>
        /// Merges another histogram into this one. Both histograms must share the
        /// same configuration (bounds and scale count).
        /// </summary>
        public void Merge(MultiscaleHistogram other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (other._min != _min || other._max != _max || other._scaleCount != _scaleCount)
                throw new InvalidOperationException("Histograms are not compatible for merging.");

            lock (_sync)
            {
                lock (other._sync)
                {
                    for (int s = 0; s < _scaleCount; s++)
                    {
                        for (int i = 0; i < _binsPerScale[s]; i++)
                        {
                            _bins[s][i] += other._bins[s][i];
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Returns the total number of samples recorded across all scales (identical for each scale).
        /// </summary>
        public long TotalCount
        {
            get
            {
                lock (_sync)
                {
                    long sum = 0;
                    // any scale works; use the finest resolution for exact count
                    foreach (int c in _bins[_scaleCount - 1])
                        sum += c;
                    return sum;
                }
            }
        }

        private int GetBinIndex(double value, int binCount)
        {
            double normalized = (value - _min) / (_max - _min); // in [0,1)
            int idx = (int)(normalized * binCount);
            // Guard against rounding edge case where value == max (excluded above)
            if (idx < 0) idx = 0;
            if (idx >= binCount) idx = binCount - 1;
            return idx;
        }
    }
}
