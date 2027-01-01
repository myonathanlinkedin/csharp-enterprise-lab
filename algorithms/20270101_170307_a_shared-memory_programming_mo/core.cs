using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace DistributedQuantum
{
    /// <summary>
    /// Represents a quantum register stored in shared memory.
    /// Thread‑safe operations are provided via fine‑grained locking.
    /// </summary>
    public sealed class QuantumRegister
    {
        private readonly object _lock = new object();
        private Complex[] _state;          // amplitude vector, length = 2^n
        private readonly int _qubitCount; // number of qubits

        public string Id { get; }

        public int QubitCount => _qubitCount;

        public QuantumRegister(string id, int qubitCount)
        {
            if (qubitCount < 1 || qubitCount > 20)
                throw new ArgumentOutOfRangeException(nameof(qubitCount), "Supported qubit count: 1‑20.");
            Id = id ?? throw new ArgumentNullException(nameof(id));
            _qubitCount = qubitCount;
            int size = 1 << qubitCount;
            _state = new Complex[size];
            _state[0] = Complex.One; // |00..0⟩
        }

        /// <summary>
        /// Returns a copy of the current state vector.
        /// </summary>
        public Complex[] GetState()
        {
            lock (_lock)
            {
                var copy = new Complex[_state.Length];
                Array.Copy(_state, copy, _state.Length);
                return copy;
            }
        }

        /// <summary>
        /// Applies a unitary matrix to the register.
        /// The matrix must be square with dimension 2^n.
        /// </summary>
        public void ApplyUnitary(Complex[,] matrix)
        {
            if (matrix == null) throw new ArgumentNullException(nameof(matrix));
            int dim = 1 << _qubitCount;
            if (matrix.GetLength(0) != dim || matrix.GetLength(1) != dim)
                throw new ArgumentException("Matrix dimensions must match 2^qubitCount.", nameof(matrix));

            lock (_lock)
            {
                var result = new Complex[dim];
                for (int i = 0; i < dim; i++)
                {
                    Complex sum = Complex.Zero;
                    for (int j = 0; j < dim; j++)
                    {
                        sum += matrix[i, j] * _state[j];
                    }
                    result[i] = sum;
                }
                _state = result;
            }
        }

        /// <summary>
        /// Measures the register in the computational basis.
        /// Returns the integer representing the observed basis state.
        /// The state collapses to the measured basis vector.
        /// </summary>
        public int Measure(Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            lock (_lock)
            {
                // Compute cumulative distribution
                double[] cumulative = new double[_state.Length];
                double total = 0.0;
                for (int i = 0; i < _state.Length; i++)
                {
                    total += _state[i].Magnitude * _state[i].Magnitude;
                    cumulative[i] = total;
                }
                if (total <= 0.0) throw new InvalidOperationException("State vector has zero norm.");

                // Normalize cumulative to [0,1]
                for (int i = 0; i < cumulative.Length; i++)
                    cumulative[i] /= total;

                double sample = rng.NextDouble();
                int outcome = Array.BinarySearch(cumulative, sample);
                if (outcome < 0) outcome = ~outcome;
                // Collapse
                var collapsed = new Complex[_state.Length];
                collapsed[outcome] = Complex.One;
                _state = collapsed;
                return outcome;
            }
        }
    }

    /// <summary>
    /// Shared memory container for multiple quantum registers.
    /// Provides allocation, lookup, and thread‑safe operations.
    /// </summary>
    public sealed class SharedQuantumMemory
    {
        private readonly ConcurrentDictionary<string, QuantumRegister> _registers = new ConcurrentDictionary<string, QuantumRegister>();

        /// <summary>
        /// Allocates a new quantum register with the given identifier.
        /// Throws if the identifier already exists.
        /// </summary>
        public QuantumRegister Allocate(string id, int qubitCount)
        {
            var reg = new QuantumRegister(id, qubitCount);
            if (!_registers.TryAdd(id, reg))
                throw new InvalidOperationException($"Register with id '{id}' already exists.");
            return reg;
        }

        /// <summary>
        /// Retrieves an existing register by identifier.
        /// Throws if not found.
        /// </summary>
        public QuantumRegister Get(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            if (_registers.TryGetValue(id, out var reg))
                return reg;
            throw new KeyNotFoundException($"Register with id '{id}' not found.");
        }

        /// <summary>
        /// Removes a register from the shared memory.
        /// Returns true if removal succeeded.
        /// </summary>
        public bool Remove(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            return _registers.TryRemove(id, out _);
        }

        /// <summary>
        /// Returns the current number of allocated registers.
        /// </summary>
        public int Count => _registers.Count;
    }

    /// <summary>
    /// Helper static class providing common quantum gates.
    /// </summary>
    public static class QuantumGates
    {
        public static readonly Complex[,] Hadamard1Qubit = new Complex[,]
        {
            { 1 / Math.Sqrt(2),  1 / Math.Sqrt(2) },
            { 1 / Math.Sqrt(2), -1 / Math.Sqrt(2) }
        };

        public static readonly Complex[,] PauliX = new Complex[,]
        {
            { Complex.Zero, Complex.One },
            { Complex.One,  Complex.Zero }
        };

        // Generates an identity matrix for n qubits (size = 2^n)
        public static Complex[,] Identity(int qubitCount)
        {
            int dim = 1 << qubitCount;
            var id = new Complex[dim, dim];
            for (int i = 0; i < dim; i++)
                id[i, i] = Complex.One;
            return id;
        }
    }
}
