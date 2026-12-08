using System;
using System.Collections.Generic;

namespace CryptoDemo
{
    public static class AesCore
    {
        // Simplified S-Box (identity for demonstration)
        public static readonly byte[] SBox = new byte[256];
        // Simplified T-Table (identity mapping for demonstration)
        public static readonly uint[] T0 = new uint[256];

        static AesCore()
        {
            for (int i = 0; i < 256; i++)
            {
                SBox[i] = (byte)i;
                // Each entry encodes the byte in all four positions of a uint
                T0[i] = ((uint)i << 24) | ((uint)i << 16) | ((uint)i << 8) | (uint)i;
            }
        }

        // Public API ---------------------------------------------------------

        public static byte[] EncryptVulnerable(byte[] plaintext, byte[] key, List<int> accessLog)
        {
            if (plaintext == null) throw new ArgumentNullException(nameof(plaintext));
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (plaintext.Length != 16) throw new ArgumentException("Plaintext must be 16 bytes.");
            if (key.Length != 16) throw new ArgumentException("Key must be 16 bytes.");

            byte[] state = new byte[16];
            Array.Copy(plaintext, state, 16);

            // AddRoundKey
            for (int i = 0; i < 16; i++) state[i] ^= key[i];

            // SubBytes (identity SBox)
            for (int i = 0; i < 16; i++) state[i] = SBox[state[i]];

            // ShiftRows (AES standard)
            ShiftRows(state);

            // MixColumns using vulnerable table look‑up
            MixColumnsVulnerable(state, accessLog);

            return state;
        }

        public static byte[] EncryptConstantTime(byte[] plaintext, byte[] key, List<int> accessLog)
        {
            if (plaintext == null) throw new ArgumentNullException(nameof(plaintext));
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (plaintext.Length != 16) throw new ArgumentException("Plaintext must be 16 bytes.");
            if (key.Length != 16) throw new ArgumentException("Key must be 16 bytes.");

            byte[] state = new byte[16];
            Array.Copy(plaintext, state, 16);

            // AddRoundKey
            for (int i = 0; i < 16; i++) state[i] ^= key[i];

            // SubBytes (identity SBox)
            for (int i = 0; i < 16; i++) state[i] = SBox[state[i]];

            // ShiftRows (AES standard)
            ShiftRows(state);

            // MixColumns using constant‑time table look‑up
            MixColumnsConstantTime(state, accessLog);

            return state;
        }

        // --------------------------------------------------------------------
        // Helper methods (pure, no side effects except optional logging)

        private static void ShiftRows(byte[] state)
        {
            // State is column‑major: index = row + 4*column
            // Row 0: no shift
            // Row 1: shift left by 1
            // Row 2: shift left by 2
            // Row 3: shift left by 3
            byte[] tmp = new byte[16];
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int src = r + 4 * ((c + r) % 4);
                    int dst = r + 4 * c;
                    tmp[dst] = state[src];
                }
            }
            Array.Copy(tmp, state, 16);
        }

        private static void MixColumnsVulnerable(byte[] state, List<int> accessLog)
        {
            // For each column, replace each byte with the low byte of T0[byte]
            for (int col = 0; col < 4; col++)
            {
                for (int row = 0; row < 4; row++)
                {
                    int idx = row + 4 * col;
                    int index = state[idx];
                    accessLog.Add(index);               // key‑dependent access
                    uint tableValue = T0[index];
                    state[idx] = (byte)(tableValue & 0xFF);
                }
            }
        }

        private static void MixColumnsConstantTime(byte[] state, List<int> accessLog)
        {
            // For each column, perform a constant‑time lookup into T0
            for (int col = 0; col < 4; col++)
            {
                for (int row = 0; row < 4; row++)
                {
                    int idx = row + 4 * col;
                    int index = state[idx];
                    uint tableValue = ConstantTimeLookup(T0, index, accessLog);
                    state[idx] = (byte)(tableValue & 0xFF);
                }
            }
        }

        private static uint ConstantTimeLookup(uint[] table, int index, List<int> accessLog)
        {
            uint result = 0;
            // Iterate over the whole table; log each iteration to prove constant‑time behaviour
            for (int i = 0; i < table.Length; i++)
            {
                accessLog.Add(i);
                // mask = 0xFFFFFFFF if i == index else 0x00000000
                int maskInt = ((i ^ index) - 1) >> 31; // arithmetic shift
                uint mask = (uint)maskInt;
                result ^= table[i] & mask;
            }
            return result;
        }
    }
}
