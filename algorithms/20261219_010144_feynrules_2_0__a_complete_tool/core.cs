using System;
using System.Collections.Generic;
using System.Linq;

namespace FeynRules
{
    /// <summary>
    /// Represents a particle in the model (e.g., quark, lepton, gauge boson, Higgs).
    /// </summary>
    public sealed class Particle
    {
        public string Name { get; }
        public double Mass { get; }
        public int Spin { get; } // 0, 1, 2
        public bool IsFermion { get; }

        public Particle(string name, double mass, int spin, bool isFermion)
        {
            Name = name;
            Mass = mass;
            Spin = spin;
            IsFermion = isFermion;
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Represents a Feynman vertex (interaction term) in the Lagrangian.
    /// </summary>
    public sealed class Vertex
    {
        public string Name { get; }
        public Particle[] Particles { get; }
        public double Coupling { get; }
        public bool IsCharged { get; }

        public Vertex(string name, Particle[] particles, double coupling, bool isCharged)
        {
            Name = name;
            Particles = particles;
            Coupling = coupling;
            IsCharged = isCharged;
        }
    }

    /// <summary>
    /// Represents a tree-level Feynman diagram topology.
    /// </summary>
    public sealed class Diagram
    {
        public string Name { get; }
        public Vertex[] Vertices { get; }
        public int ExternalLegs { get; }

        public Diagram(string name, Vertex[] vertices, int externalLegs)
        {
            Name = name;
            Vertices = vertices;
            ExternalLegs = externalLegs;
        }
    }

    /// <summary>
    /// Core engine for tree-level phenomenology calculations.
    /// Implements amplitude computation, phase space integration, and cross-section estimation.
    /// </summary>
    public sealed class FeynRulesEngine
    {
        private readonly List<Particle> _particles;
        private readonly List<Vertex> _vertices;
        private readonly List<Diagram> _diagrams;

        public FeynRulesEngine()
        {
            _particles = new List<Particle>();
            _vertices = new List<Vertex>();
            _diagrams = new List<Diagram>();
        }

        public void AddParticle(Particle p) => _particles.Add(p);
        public void AddVertex(Vertex v) => _vertices.Add(v);
        public void AddDiagram(Diagram d) => _diagrams.Add(d);

        public IReadOnlyList<Particle> Particles => _particles;
        public IReadOnlyList<Vertex> Vertices => _vertices;
        public IReadOnlyList<Diagram> Diagrams => _diagrams;

        /// <summary>
        /// Computes the squared matrix element for a given diagram at tree level.
        /// Simplified model: |M|^2 = |sum of vertex couplings|^2 * phase-space factor.
        /// </summary>
        public double ComputeSquaredAmplitude(Diagram diagram, double s, double t, double u)
        {
            if (diagram == null) throw new ArgumentNullException(nameof(diagram));
            if (s < 0 || t < 0 || u < 0) throw new ArgumentException("Mandelstam variables must be non-negative.");

            double sumCouplings = 0.0;
            foreach (var v in diagram.Vertices)
            {
                sumCouplings += v.Coupling;
            }

            // Simplified propagator factor: 1/(s - m^2) for each internal line
            double propagatorFactor = 1.0;
            foreach (var v in diagram.Vertices)
            {
                double m2 = v.Particles.Length > 0 ? v.Particles[0].Mass * v.Particles[0].Mass : 0.0;
                if (Math.Abs(s - m2) < 1e-10)
                    propagatorFactor *= 1e10; // Resonance approximation
                else
                    propagatorFactor *= 1.0 / (s - m2);
            }

            double amplitude = sumCouplings * propagatorFactor;
            return amplitude * amplitude;
        }

        /// <summary>
        /// Computes the 2-body phase space integral for a process with center-of-mass energy sqrt(s).
        /// Phase space = (1/(8*pi)) * sqrt(1 - 4*m^2/s) for equal-mass final states.
        /// </summary>
        public double ComputePhaseSpace(double s, double mFinal)
        {
            if (s <= 0) throw new ArgumentException("s must be positive.");
            double beta = 1.0 - 4.0 * mFinal * mFinal / s;
            if (beta < 0) return 0.0; // Below threshold
            return (1.0 / (8.0 * Math.PI)) * Math.Sqrt(beta);
        }

        /// <summary>
        /// Computes the total cross-section for a 2->2 process.
        /// sigma = (1/(2s)) * |M|^2 * PhaseSpace
        /// </summary>
        public double ComputeCrossSection(Diagram diagram, double s, double mFinal)
        {
            if (s <= 0) throw new ArgumentException("s must be positive.");
            double t = -s / 2.0;
            double u = -s / 2.0;
            double m2 = ComputeSquaredAmplitude(diagram, s, t, u);
            double ps = ComputePhaseSpace(s, mFinal);
            return (1.0 / (2.0 * s)) * m2 * ps;
        }

        /// <summary>
        /// Validates the model: checks for duplicate particles, valid vertices, and diagram consistency.
        /// </summary>
        public bool ValidateModel()
        {
            var particleNames = new HashSet<string>();
            foreach (var p in _particles)
            {
                if (!particleNames.Add(p.Name)) return false;
            }

            var particleLookup = _particles.ToDictionary(p => p.Name);
            foreach (var v in _vertices)
            {
                if (v.Particles.Length < 2) return false;
                foreach (var p in v.Particles)
                {
                    if (!particleLookup.ContainsKey(p.Name)) return false;
                }
            }

            foreach (var d in _diagrams)
            {
                if (d.Vertices.Length == 0) return false;
                if (d.ExternalLegs < 2) return false;
            }

            return true;
        }

        /// <summary>
        /// Computes the decay width for a particle into a given final state.
        /// Gamma = (1/(2m)) * |M|^2 * PhaseSpace
        /// </summary>
        public double ComputeDecayWidth(Particle parent, Diagram diagram, double mFinal)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            double s = parent.Mass * parent.Mass;
            double t = -s / 2.0;
            double u = -s / 2.0;
            double m2 = ComputeSquaredAmplitude(diagram, s, t, u);
            double ps = ComputePhaseSpace(s, mFinal);
            return (1.0 / (2.0 * parent.Mass)) * m2 * ps;
        }
    }
}
