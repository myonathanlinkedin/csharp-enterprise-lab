using System;
using System.Collections.Generic;

namespace IBFTSimulation
{
    internal static class Program
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException($"Assertion failed: {message}");
        }

        private static void TestHonestConsensus()
        {
            // n = 4, f = 1 (n >= 3f + 1)
            var config = new IBFTConfig(validatorCount: 4, faultTolerance: 1);
            var engine = new IBFTEngine(config);

            var validators = new List<Validator>
            {
                new Validator(0),
                new Validator(1),
                new Validator(2),
                new Validator(3)
            };

            var block = new Block(42, "Genesis");
            var result = engine.RunConsensus(validators, block, round: 0);
            Assert(result != null, "Honest consensus should finalize a block.");
            Assert(result!.Equals(block), "Finalized block must equal the proposed block.");
        }

        private static void TestByzantineProposer()
        {
            // n = 4, f = 1, proposer is Byzantine
            var config = new IBFTConfig(validatorCount: 4, faultTolerance: 1);
            var engine = new IBFTEngine(config);

            var validators = new List<Validator>
            {
                new Validator(0, isByzantine: true), // proposer (byzantine)
                new Validator(1),
                new Validator(2),
                new Validator(3)
            };

            var honestBlock = new Block(100, "HonestPayload");
            var result = engine.RunConsensus(validators, honestBlock, round: 0);
            // Honest validators (ids 1,2,3) will receive the honest block (even ids get honest, odd get malicious)
            // Since we have 3 honest validators, prepare quorum (2f+1 = 3) is reachable.
            Assert(result != null, "Consensus should succeed despite Byzantine proposer.");
            Assert(result!.Equals(honestBlock), "Finalized block must be the honest block.");
        }

        private static void TestTooManyByzantine()
        {
            // n = 4, f = 1, but 2 Byzantine validators -> safety not guaranteed
            var config = new IBFTConfig(validatorCount: 4, faultTolerance: 1);
            var engine = new IBFTEngine(config);

            var validators = new List<Validator>
            {
                new Validator(0, isByzantine: true),
                new Validator(1, isByzantine: true),
                new Validator(2),
                new Validator(3)
            };

            var block = new Block(200, "Critical");
            var result = engine.RunConsensus(validators, block, round: 0);
            // Only two honest validators exist; quorum = 3, cannot be reached.
            Assert(result == null, "Consensus must fail when honest validators are insufficient.");
        }

        private static void RunAllTests()
        {
            TestHonestConsensus();
            TestByzantineProposer();
            TestTooManyByzantine();
            Console.WriteLine("All IBFT simulation tests passed.");
        }

        static void Main()
        {
            RunAllTests();
        }
    }
}
