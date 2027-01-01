using System;
using System.Numerics;
using System.Threading.Tasks;
using DistributedQuantum;

namespace DistributedQuantumTest
{
    class Program
    {
        static void Main()
        {
            TestAllocationAndRetrieval();
            TestHadamardSingleQubit();
            TestConcurrentAccess();
            Console.WriteLine("All tests passed.");
        }

        static void TestAllocationAndRetrieval()
        {
            var mem = new SharedQuantumMemory();
            var reg = mem.Allocate("regA", 2);
            if (reg.QubitCount != 2) throw new Exception("Qubit count mismatch.");
            if (mem.Count != 1) throw new Exception("Register count mismatch.");

            var fetched = mem.Get("regA");
            if (!ReferenceEquals(reg, fetched)) throw new Exception("Fetched register differs.");

            bool removed = mem.Remove("regA");
            if (!removed || mem.Count != 0) throw new Exception("Removal failed.");
        }

        static void TestHadamardSingleQubit()
        {
            var rng = new Random(42); // deterministic seed
            var mem = new SharedQuantumMemory();
            var reg = mem.Allocate("hReg", 1);
            reg.ApplyUnitary(QuantumGates.Hadamard1Qubit);

            // Perform many measurements to verify ~50/50 distribution
            int zeroCount = 0, oneCount = 0;
            const int trials = 1000;
            for (int i = 0; i < trials; i++)
            {
                // Re‑prepare the state for each trial
                reg = mem.Get("hReg");
                reg.ApplyUnitary(QuantumGates.Hadamard1Qubit);
                int outcome = reg.Measure(rng);
                if (outcome == 0) zeroCount++;
                else if (outcome == 1) oneCount++;
                else throw new Exception("Invalid measurement outcome.");
            }

            double ratio = Math.Abs(zeroCount - oneCount) / (double)trials;
            if (ratio > 0.1) // allow 10% statistical deviation
                throw new Exception($"Hadamard measurement bias too large: {ratio:P}");
        }

        static void TestConcurrentAccess()
        {
            var mem = new SharedQuantumMemory();
            var reg = mem.Allocate("concReg", 2);
            // Apply Pauli-X on qubit 0 (simulated by full 2‑qubit X on first qubit)
            // For simplicity we use a full 4x4 X⊗I matrix.
            var xGate = QuantumGates.PauliX;
            var identity = QuantumGates.Identity(1);
            var fullX = TensorProduct(xGate, identity);
            reg.ApplyUnitary(fullX);

            // Parallel measurements
            var rng = new Random(123);
            int[] counts = new int[4];
            Parallel.For(0, 200, _ =>
            {
                // Clone current state for each thread by re‑applying the same unitary
                var localReg = mem.Get("concReg");
                localReg.ApplyUnitary(fullX); // re‑prepare same state
                int outcome = localReg.Measure(rng);
                lock (counts)
                {
                    counts[outcome]++;
                }
            });

            // After X on qubit 0, the state should be |10⟩ (binary 2)
            if (counts[2] != 200) throw new Exception("Concurrent measurement produced unexpected outcomes.");
        }

        // Helper to compute tensor (Kronecker) product of two matrices.
        static Complex[,] TensorProduct(Complex[,] a, Complex[,] b)
        {
            int aRows = a.GetLength(0);
            int aCols = a.GetLength(1);
            int bRows = b.GetLength(0);
            int bCols = b.GetLength(1);
            var result = new Complex[aRows * bRows, aCols * bCols];
            for (int i = 0; i < aRows; i++)
                for (int j = 0; j < aCols; j++)
                    for (int k = 0; k < bRows; k++)
                        for (int l = 0; l < bCols; l++)
                            result[i * bRows + k, j * bCols + l] = a[i, j] * b[k, l];
            return result;
        }
    }
}
