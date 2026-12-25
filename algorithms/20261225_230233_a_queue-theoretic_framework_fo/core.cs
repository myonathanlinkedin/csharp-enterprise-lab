using System;
using System.Collections.Generic;

namespace CTQueueFramework
{
    /// <summary>
    /// Multi‑stage deterministic queue used to model a pipeline of processing stages.
    /// Each stage applies a pure function to its items and forwards them to the next stage
    /// respecting per‑stage capacity limits.
    /// </summary>
    /// <typeparam name="T">Type of the items flowing through the pipeline.</typeparam>
    public sealed class MultiStageQueue<T>
    {
        private readonly Func<T, T>[] _processors;
        private readonly Queue<T>[] _buffers;
        private readonly int[] _capacities;

        /// <summary>
        /// Constructs a pipeline.
        /// </summary>
        /// <param name="processors">
        /// Array of pure functions, one per stage, applied in order.
        /// </param>
        /// <param name="capacities">
        /// Optional per‑stage capacities; if null or a value is non‑positive,
        /// the stage is considered unbounded (Int32.MaxValue).
        /// </param>
        public MultiStageQueue(Func<T, T>[] processors, int[] capacities = null)
        {
            if (processors == null || processors.Length == 0)
                throw new ArgumentException("At least one processor required.", nameof(processors));

            _processors = processors;
            int stages = processors.Length;
            _buffers = new Queue<T>[stages];
            _capacities = new int[stages];

            for (int i = 0; i < stages; i++)
            {
                _buffers[i] = new Queue<T>();
                if (capacities != null && capacities.Length > i && capacities[i] > 0)
                    _capacities[i] = capacities[i];
                else
                    _capacities[i] = int.MaxValue; // unbounded
            }
        }

        /// <summary>
        /// Attempts to enqueue an item into the first stage.
        /// </summary>
        /// <param name="item">Item to enqueue.</param>
        /// <returns>True if the item was accepted; false if the first stage is full.</returns>
        public bool TryEnqueue(T item)
        {
            if (_buffers[0].Count >= _capacities[0])
                return false;

            _buffers[0].Enqueue(item);
            return true;
        }

        /// <summary>
        /// Advances the pipeline by one deterministic step.
        /// Each item present at the start of the step is processed exactly once.
        /// </summary>
        public void Step()
        {
            // Process from last stage backwards to avoid double‑moving items.
            for (int stage = _buffers.Length - 1; stage >= 0; stage--)
            {
                int itemsAtStart = _buffers[stage].Count;
                for (int i = 0; i < itemsAtStart; i++)
                {
                    T current = _buffers[stage].Dequeue();
                    T processed = _processors[stage](current);

                    if (stage == _buffers.Length - 1)
                    {
                        // Final stage: keep processed item for external dequeue.
                        _buffers[stage].Enqueue(processed);
                    }
                    else
                    {
                        // Attempt to forward to the next stage.
                        if (_buffers[stage + 1].Count < _capacities[stage + 1])
                        {
                            _buffers[stage + 1].Enqueue(processed);
                        }
                        else
                        {
                            // Next stage full – retain in current stage.
                            _buffers[stage].Enqueue(processed);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Attempts to dequeue a fully processed item from the final stage.
        /// </summary>
        /// <param name="result">The dequeued item if successful.</param>
        /// <returns>True if an item was available; otherwise false.</returns>
        public bool TryDequeue(out T result)
        {
            int last = _buffers.Length - 1;
            if (_buffers[last].Count == 0)
            {
                result = default!;
                return false;
            }

            result = _buffers[last].Dequeue();
            return true;
        }

        /// <summary>
        /// Returns the current item count of each stage (useful for testing).
        /// </summary>
        public int[] GetStageCounts()
        {
            int[] counts = new int[_buffers.Length];
            for (int i = 0; i < _buffers.Length; i++)
                counts[i] = _buffers[i].Count;
            return counts;
        }
    }
}
