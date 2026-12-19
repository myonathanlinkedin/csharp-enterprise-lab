using System;
using System.Diagnostics;
using FeynRules;

namespace FeynRules.Tests
{
    public static class Program
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void Assert(bool condition, string testName)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine($"[PASS] {testName}");
            }
            else
            {
                _failed++;
                Console.WriteLine($"[FAIL] {testName}");
            }
        }

        private static void AssertClose(double actual, double expected, double tolerance, string testName)
        {
            bool ok = Math.Abs(actual - expected) < tolerance;
            if (ok)
            {
                _passed++;
                Console.WriteLine($"[PASS] {testName} (actual={actual:F6}, expected={expected:F6})");
            }
            else
            {
                _failed++;
                Console.WriteLine($"[FAIL] {testName} (actual={actual:F6}, expected={expected:F6})");
            }
        }

        public static int Main()
        {
            Console.WriteLine("=== FeynRules 2.0 — Tree-Level Phenomenology Test Suite ===");
            Console.WriteLine();

            // Test 1: Model construction and validation
            var engine = new FeynRulesEngine();
            var electron = new Particle("e", 0.511, 1, true);
            var photon = new Particle("gamma", 0.0, 1, false);
            var higgs = new Particle("H", 125.0, 0, false);

            engine.AddParticle(electron);
            engine.AddParticle(photon);
            engine.AddParticle(higgs);

            var vertex1 = new Vertex("e-e-gamma", new[] { electron, electron, photon }, 0.3, true);
            var vertex2 = new Vertex("H-H-gamma", new[] { higgs, higgs, photon }, 0.1, false);

            engine.AddVertex(vertex1);
            engine.AddVertex(vertex2);

            var diagram1 = new Diagram("e+e- -> gamma gamma", new[] { vertex1, vertex1 }, 4);
            engine.AddDiagram(diagram1);

            Assert(engine.ValidateModel(), "Test 1: Valid model passes validation");

            // Test 2: Invalid model detection
            var badEngine = new FeynRulesEngine();
            var p1 = new Particle("X", 1.0, 0, false);
            var p2 = new Particle("X", 2.0, 0, false); // Duplicate name
            badEngine.AddParticle(p1);
            badEngine.AddParticle(p2);
            Assert(!badEngine.ValidateModel(), "Test 2: Duplicate particles fail validation");

            // Test 3: Phase space computation
            double s = 100.0;
            double mFinal = 1.0;
            double ps = engine.ComputePhaseSpace(s, mFinal);
            double expectedPs = (1.0 / (8.0 * Math.PI)) * Math.Sqrt(1.0 - 4.0 * 1.0 / 100.0);
            AssertClose(ps, expectedPs, 1e-10, "Test 3: Phase space calculation");

            // Test 4: Phase space below threshold
            double psBelow = engine.ComputePhaseSpace(1.0, 1.0);
            AssertClose(psBelow, 0.0, 1e-10, "Test 4: Phase space below threshold is zero");

            // Test 5: Squared amplitude computation
            double m2 = engine.ComputeSquaredAmplitude(diagram1, 100.0, -50.0, -50.0);
            Assert(m2 > 0, "Test 5: Squared amplitude is positive");

            // Test 6: Cross-section computation
            double sigma = engine.ComputeCrossSection(diagram1, 100.0, 1.0);
            Assert(sigma > 0, "Test 6: Cross-section is positive");

            // Test 7: Decay width computation
            double width = engine.ComputeDecayWidth(higgs, diagram1, 1.0);
            Assert(width > 0, "Test 7: Decay width is positive");

            // Test 8: Edge case - zero mass final state
            double psMassless = engine.ComputePhaseSpace(100.0, 0.0);
            double expectedPsMassless = 1.0 / (8.0 * Math.PI);
            AssertClose(psMassless, expectedPsMassless, 1e-10, "Test 8: Massless phase space");

            // Test 9: Edge case - very high energy
            double psHigh = engine.ComputePhaseSpace(1e6, 1.0);
            Assert(psHigh > 0 && psHigh < 1.0, "Test 9: High-energy phase space is bounded");

            // Test 10: Null argument handling
            bool threwNull = false;
            try
            {
                engine.ComputeSquaredAmplitude(null, 1.0, 1.0, 1.0);
            }
            catch (ArgumentNullException)
            {
                threwNull = true;
            }
            Assert(threwNull, "Test 10: Null diagram throws ArgumentNullException");

            // Test 11: Negative Mandelstam variables
            bool threwNeg = false;
            try
            {
                engine.ComputeSquaredAmplitude(diagram1, -1.0, 1.0, 1.0);
            }
            catch (ArgumentException)
            {
                threwNeg = true;
            }
            Assert(threwNeg, "Test 11: Negative s throws ArgumentException");

            // Test 12: Model with no vertices
            var emptyEngine = new FeynRulesEngine();
            var p = new Particle("Y", 1.0, 0, false);
            emptyEngine.AddParticle(p);
            Assert(emptyEngine.ValidateModel(), "Test 12: Model with no vertices is valid");

            // Test 13: Diagram with no vertices
            var badDiagram = new Diagram("empty", Array.Empty<Vertex>(), 4);
            var badEngine2 = new FeynRulesEngine();
            badEngine2.AddParticle(p);
            badEngine2.AddDiagram(badDiagram);
            Assert(!badEngine2.ValidateModel(), "Test 13: Diagram with no vertices fails validation");

            // Test 14: Vertex with too few particles
            var badVertex = new Vertex("bad", new[] { p }, 1.0, false);
            var badEngine3 = new FeynRulesEngine();
            badEngine3.AddParticle(p);
            badEngine3.AddVertex(badVertex);
            Assert(!badEngine3.ValidateModel(), "Test 14: Vertex with <2 particles fails validation");

            // Test 15: Vertex referencing unknown particle
            var unknownP = new Particle("Z", 1.0, 0, false);
            var badVertex2 = new Vertex("bad2", new[] { p, unknownP }, 1.0, false);
            var badEngine4 = new FeynRulesEngine();
            badEngine4.AddParticle(p);
            badEngine4.AddVertex(badVertex2);
            Assert(!badEngine4.ValidateModel(), "Test 15: Vertex with unknown particle fails validation");

            // Test 16: Resonance approximation
            var resonanceDiagram = new Diagram("res", new[] { vertex1 }, 4);
            double m2Res = engine.ComputeSquaredAmplitude(resonanceDiagram, 0.511 * 0.511, -0.1, -0.1);
            Assert(m2Res > 1e8, "Test 16: Resonance enhances amplitude");

            // Test 17: Multiple diagrams
            var diagram2 = new Diagram("e+e- -> H H", new[] { vertex2, vertex2 }, 4);
            engine.AddDiagram(diagram2);
            Assert(engine.Diagrams.Count == 2, "Test 17: Multiple diagrams stored correctly");

            // Test 18: Particle count
            Assert(engine.Particles.Count == 3, "Test 18: Particle count is correct");

            // Test 19: Vertex count
            Assert(engine.Vertices.Count == 2, "Test 19: Vertex count is correct");

            // Test 20: Cross-section scaling with energy
            double sigmaLow = engine.ComputeCrossSection(diagram1, 10.0, 1.0);
            double sigmaHigh = engine.ComputeCrossSection(diagram1, 100.0, 1.0);
            Assert(sigmaHigh > 0 && sigmaLow > 0, "Test 20: Cross-sections are positive at different energies");

            // Benchmark
            var sw = Stopwatch.StartNew();
            int iterations = 10000;
            for (int i = 0; i < iterations; i++)
            {
                engine.ComputeCrossSection(diagram1, 100.0 + i * 0.1, 1.0);
            }
            sw.Stop();
            Console.WriteLine();
            Console.WriteLine($"Benchmark: {iterations} cross-section computations in {sw.ElapsedMilliseconds} ms");
            Console.WriteLine($"Average: {sw.Elapsed.TotalMilliseconds / iterations:F4} ms per computation");

            Console.WriteLine();
            Console.WriteLine($"=== Results: {_passed} passed, {_failed} failed, {_passed + _failed} total ===");

            return _failed == 0 ? 0 : 1;
        }
    }
}
