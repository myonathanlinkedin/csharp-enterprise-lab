using System;
using System.Collections.Generic;
using System.Diagnostics;
using CryptoDemo;

class Program
{
    static void Main()
    {
        RunAllTests();
        Console.WriteLine("All tests passed.");
    }

    static void RunAllTests()
    {
        TestEncryptionEquality();
        TestVulnerableAccessPattern();
        TestConstantTimeAccessPattern();
        TestEdgeCases();
    }

    static void TestEncryptionEquality()
    {
        byte[] plaintext = new byte[16];
        byte[] key = new byte[16];
        for (int i = 0; i < 16; i++)
        {
            plaintext[i] = (byte)i;
            key[i] = (byte)(15 - i);
        }

        var logVul = new List<int>();
        var logConst = new List<int>();

        byte[] ctVul = AesCore.EncryptVulnerable(plaintext, key, logVul);
        byte[] ctConst = AesCore.EncryptConstantTime(plaintext, key, logConst);

        AssertEqual(ctVul, ctConst, "Ciphertexts must match between implementations.");
    }

    static void TestVulnerableAccessPattern()
    {
        byte[] plaintext = new byte[16];
        byte[] key = new byte[16];
        for (int i = 0; i < 16; i++) plaintext[i] = (byte)i;
        for (int i = 0; i < 16; i++) key[i] = (byte)(i * 3);

        var log = new List<int>();
        AesCore.EncryptVulnerable(plaintext, key, log);

        // Vulnerable version should log exactly 16 indices (one per MixColumns byte)
        Assert(log.Count == 16, "Vulnerable log must contain 16 entries.");

        // Changing the key must change at least one logged index
        byte[] key2 = new byte[16];
        for (int i = 0; i < 16; i++) key2[i] = (byte)(i * 7);
        var log2 = new List<int>();
        AesCore.EncryptVulnerable(plaintext, key2, log2);
        bool differs = false;
        for (int i = 0; i < 16; i++)
        {
            if (log[i] != log2[i]) { differs = true; break; }
        }
        Assert(differs, "Vulnerable logs must differ when the key changes.");
    }

    static void TestConstantTimeAccessPattern()
    {
        byte[] plaintext = new byte[16];
        byte[] key = new byte[16];
        for (int i = 0; i < 16; i++) plaintext[i] = (byte)i;
        for (int i = 0; i < 16; i++) key[i] = (byte)(i * 5);

        var log = new List<int>();
        AesCore.EncryptConstantTime(plaintext, key, log);

        // Constant‑time version logs 256 accesses per table lookup, 4 lookups per column, 4 columns = 1024
        Assert(log.Count == 1024, "Constant‑time log must contain 1024 entries.");

        // Verify that each block of 256 entries contains the full range 0..255
        for (int block = 0; block < 4; block++)
        {
            var seen = new bool[256];
            for (int i = 0; i < 256; i++)
            {
                int idx = block * 256 + i;
                seen[log[idx]] = true;
            }
            for (int v = 0; v < 256; v++) Assert(seen[v], $"All indices 0..255 must appear in block {block}.");
        }

        // Changing the key must NOT affect the pattern (still 0..255 per block)
        byte[] key2 = new byte[16];
        for (int i = 0; i < 16; i++) key2[i] = (byte)(i * 11);
        var log2 = new List<int>();
        AesCore.EncryptConstantTime(plaintext, key2, log2);
        Assert(log.Count == log2.Count, "Log lengths must stay equal.");
        for (int i = 0; i < log.Count; i++) Assert(log[i] == log2[i], "Constant‑time log must be key‑independent.");
    }

    static void TestEdgeCases()
    {
        // All‑zero inputs
        var zeroPlain = new byte[16];
        var zeroKey = new byte[16];
        var logV = new List<int>();
        var logC = new List<int>();
        var ctV = AesCore.EncryptVulnerable(zeroPlain, zeroKey, logV);
        var ctC = AesCore.EncryptConstantTime(zeroPlain, zeroKey, logC);
        AssertEqual(ctV, ctC, "Zero‑input ciphertexts must match.");

        // Random data (deterministic for test)
        var rndPlain = new byte[16];
        var rndKey = new byte[16];
        for (int i = 0; i < 16; i++)
        {
            rndPlain[i] = (byte)(i * 13 + 7);
            rndKey[i] = (byte)(i * 29 + 3);
        }
        var logV2 = new List<int>();
        var logC2 = new List<int>();
        var ctV2 = AesCore.EncryptVulnerable(rndPlain, rndKey, logV2);
        var ctC2 = AesCore.EncryptConstantTime(rndPlain, rndKey, logC2);
        AssertEqual(ctV2, ctC2, "Random input ciphertexts must match.");
    }

    // Simple assertion helpers ------------------------------------------------

    static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Assertion failed: " + message);
    }

    static void AssertEqual(byte[] a, byte[] b, string message)
    {
        if (a == null || b == null) throw new InvalidOperationException("Null array in equality check.");
        if (a.Length != b.Length) throw new InvalidOperationException(message + " Length mismatch.");
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i]) throw new InvalidOperationException(message + $" Byte {i} differs.");
        }
    }
}
