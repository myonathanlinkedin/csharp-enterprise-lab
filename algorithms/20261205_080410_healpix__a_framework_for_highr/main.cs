using System;
using System.Collections.Generic;
using System.Diagnostics;
using HealpixFramework;

namespace HealpixDemo
{
    internal static class Program
    {
        private const double Tolerance = 1e-10;

        private static void Main()
        {
            // Basic sanity checks
            TestTotalPixels();
            TestKnownPositions();
            TestRoundTripRandomPoints(1000);
            Console.WriteLine("All HEALPix tests passed.");
        }

        private static void TestTotalPixels()
        {
            // Nside must be a power of two; verify total pixel count formula.
            for (int n = 1; n <= 64; n <<= 1)
            {
                long expected = 12L * n * n;
                long actual = HealpixEngine.TotalPixels(n);
                Debug.Assert(expected == actual, $"TotalPixels failed for Nside={n}");
            }
        }

        private static void TestKnownPositions()
        {
            // North pole (theta = 0) should map to ring 0, longitudinal 0.
            var north = HealpixEngine.AnglesToPixel(0.0, 0.0, 8);
            Debug.Assert(north.Index == 0, "North pole pixel index should be 0.");

            // South pole (theta = π) should map to the last ring.
            var south = HealpixEngine.AnglesToPixel(Math.PI, 0.0, 8);
            long maxIndex = HealpixEngine.TotalPixels(8) - 1;
            Debug.Assert(south.Index == maxIndex, "South pole pixel index should be the last index.");

            // Equator at phi = 0 should map to longitudinal = 0 in the middle ring.
            var equator = HealpixEngine.AnglesToPixel(Math.PI / 2, 0.0, 8);
            long expectedRing = 8; // because (1 - cos(π/2)) * Nside = Nside
            long expectedIndex = expectedRing * (4 * 8) + 0;
            Debug.Assert(equator.Index == expectedIndex, "Equator pixel index mismatch.");
        }

        private static void TestRoundTripRandomPoints(int count)
        {
            var rnd = new Random(0xC0FFEE);
            for (int i = 0; i < count; i++)
            {
                double theta = rnd.NextDouble() * Math.PI;          // [0, π]
                double phi = rnd.NextDouble() * 2.0 * Math.PI;      // [0, 2π)
                int nside = 1 << (rnd.Next(1, 7));                 // random power of two between 2 and 64

                var pixel = HealpixEngine.AnglesToPixel(theta, phi, nside);
                var (theta2, phi2) = HealpixEngine.PixelToAngles(pixel);

                // Because we store the centre of each pixel, the round‑trip will not
                // reproduce the original coordinates exactly.  However, the original
                // point must lie within the pixel's angular extent.
                double maxDeltaTheta = Math.PI / nside;            // half‑ring height
                double maxDeltaPhi = (2.0 * Math.PI) / (4 * nside); // half‑cell width

                Debug.Assert(Math.Abs(theta - theta2) <= maxDeltaTheta + Tolerance,
                    $"Theta deviation too large (nside={nside}).");
                double dPhi = Math.Abs(phi - phi2);
                if (dPhi > Math.PI) dPhi = 2.0 * Math.PI - dPhi; // wrap‑around
                Debug.Assert(dPhi <= maxDeltaPhi + Tolerance,
                    $"Phi deviation too large (nside={nside}).");
            }
        }
    }
}
