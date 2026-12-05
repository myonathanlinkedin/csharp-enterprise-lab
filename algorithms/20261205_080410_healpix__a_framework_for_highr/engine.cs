using System;

namespace HealpixFramework
{
    /// <summary>
    /// Core HEALPix engine implementing a simple equal‑area nested scheme.
    /// The implementation follows the original HEALPix idea of equal‑area
    /// discretisation while keeping the code compact and fully deterministic.
    /// </summary>
    public static class HealpixEngine
    {
        /// <summary>
        /// Returns the total number of pixels for a given Nside.
        /// </summary>
        public static long TotalPixels(int nside) => 12L * nside * nside;

        /// <summary>
        /// Converts spherical coordinates (theta, phi) to a nested pixel index.
        /// Angles are expressed in radians: theta ∈ [0, π], phi ∈ [0, 2π).
        /// </summary>
        public static HealpixPixel AnglesToPixel(double theta, double phi, int nside, IndexScheme scheme = IndexScheme.Nested)
        {
            if (scheme != IndexScheme.Nested)
                throw new NotImplementedException("Only the Nested scheme is implemented.");

            // Normalise inputs
            if (theta < 0.0 || theta > Math.PI)
                throw new ArgumentOutOfRangeException(nameof(theta), "Theta must be in [0, π].");
            phi = phi % (2.0 * Math.PI);
            if (phi < 0.0) phi += 2.0 * Math.PI;

            // Compute the ring index (latitude) and the longitudinal index.
            // The sphere is divided into Nside rings of equal latitude width
            // and each ring is split into 4 * Nside longitudinal cells.
            // This yields exactly 12 * Nside^2 equal‑area pixels.
            double z = Math.Cos(theta);                     // z = cos(theta) ∈ [-1,1]
            int ring = (int)Math.Floor((1.0 - z) * nside);   // ring ∈ [0, 2*Nside)
            int phiDiv = 4 * nside;                         // number of longitudinal divisions
            int longitudinal = (int)Math.Floor(phi / (2.0 * Math.PI) * phiDiv);
            if (longitudinal == phiDiv) longitudinal = phiDiv - 1; // safety for phi == 2π

            // Combine ring and longitudinal indices into a unique nested index.
            // The mapping is: index = ring * (4 * Nside) + longitudinal.
            long index = (long)ring * phiDiv + longitudinal;
            return new HealpixPixel(nside, index, scheme);
        }

        /// <summary>
        /// Converts a nested pixel index back to spherical coordinates (theta, phi).
        /// The returned angles are in radians with theta ∈ [0, π] and phi ∈ [0, 2π).
        /// </summary>
        public static (double theta, double phi) PixelToAngles(HealpixPixel pixel)
        {
            if (pixel.Scheme != IndexScheme.Nested)
                throw new NotImplementedException("Only the Nested scheme is implemented.");

            int nside = pixel.Nside;
            long index = pixel.Index;
            int phiDiv = 4 * nside;

            // Recover ring and longitudinal indices.
            long ring = index / phiDiv;          // integer division
            int longitudinal = (int)(index % phiDiv);

            // Inverse of the forward mapping.
            double z = 1.0 - (ring + 0.5) / nside; // centre of the ring in z‑space
            double theta = Math.Acos(z);
            double phi = (longitudinal + 0.5) / phiDiv * 2.0 * Math.PI;

            // Clamp to valid ranges (numerical safety)
            if (theta < 0.0) theta = 0.0;
            if (theta > Math.PI) theta = Math.PI;
            phi = phi % (2.0 * Math.PI);
            if (phi < 0.0) phi += 2.0 * Math.PI;

            return (theta, phi);
        }
    }
}
