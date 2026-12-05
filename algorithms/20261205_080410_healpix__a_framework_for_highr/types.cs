using System;

namespace HealpixFramework
{
    /// <summary>
    /// Supported indexing schemes. Only Nested is implemented in this reference version.
    /// </summary>
    public enum IndexScheme
    {
        Nested,
        Ring // Reserved for future extensions
    }

    /// <summary>
    /// Represents a HEALPix pixel identifier.
    /// </summary>
    public readonly struct HealpixPixel : IEquatable<HealpixPixel>
    {
        public int Nside { get; }
        public long Index { get; }
        public IndexScheme Scheme { get; }

        public HealpixPixel(int nside, long index, IndexScheme scheme = IndexScheme.Nested)
        {
            if (nside <= 0 || (nside & (nside - 1)) != 0)
                throw new ArgumentException("Nside must be a positive power of two.", nameof(nside));
            long max = HealpixEngine.TotalPixels(nside);
            if (index < 0 || index >= max)
                throw new ArgumentOutOfRangeException(nameof(index), $"Index must be in [0, {max}).");
            Nside = nside;
            Index = index;
            Scheme = scheme;
        }

        public bool Equals(HealpixPixel other) => Nside == other.Nside && Index == other.Index && Scheme == other.Scheme;
        public override bool Equals(object obj) => obj is HealpixPixel other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Nside, Index, Scheme);
        public static bool operator ==(HealpixPixel left, HealpixPixel right) => left.Equals(right);
        public static bool operator !=(HealpixPixel left, HealpixPixel right) => !(left == right);
        public override string ToString() => $"HealpixPixel(Nside={Nside}, Index={Index}, Scheme={Scheme})";
    }
}
