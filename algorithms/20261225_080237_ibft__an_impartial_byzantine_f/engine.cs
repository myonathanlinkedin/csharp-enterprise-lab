using System;
using System.Collections.Generic;
using System.Linq;

namespace IBFTSimulation
{
    public sealed class IBFTEngine
    {
        private readonly IBFTConfig _config;

        public IBFTEngine(IBFTConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        // Runs a single consensus round. Returns the finalized block if consensus is reached; otherwise null.
        public Block? RunConsensus(List<Validator> validators, Block proposedBlock, int round = 0)
        {
            if (validators == null) throw new ArgumentNullException(nameof(validators));
            if (proposedBlock == null) throw new ArgumentNullException(nameof(proposedBlock));
            if (validators.Count != _config.ValidatorCount)
                throw new ArgumentException("Validator list size must match config.ValidatorCount.");

            // Determine proposer for this round (simple round-robin)
            var proposer = validators[round % validators.Count];

            // 1. Proposal phase
            var proposalMessages = proposer.GenerateProposal(proposedBlock, round, validators).ToList();

            // Deliver proposals to each validator (simulated deterministic delivery)
            var receivedProposals = new Dictionary<int, Block>(); // validatorId -> block they consider
            foreach (var vm in validators)
            {
                // Find the first proposal message addressed to this validator (in this simple model all messages are broadcast)
                var msg = proposalMessages.First(m => m.FromValidatorId == proposer.Id);
                // Byzantine proposer may have sent conflicting messages; we simulate by checking parity of validator id
                if (proposer.IsByzantine && vm.Id % 2 != 0)
                {
                    // odd validator receives the malicious block
                    var altBlock = new Block(proposedBlock.Id + 1000, proposedBlock.Data + "_malicious");
                    receivedProposals[vm.Id] = altBlock;
                }
                else
                {
                    receivedProposals[vm.Id] = msg.Block;
                }
            }

            // 2. Prepare phase
            var prepareMessages = new List<IBFTMessage>();
            foreach (var vm in validators)
            {
                var blockSeen = receivedProposals[vm.Id];
                // Honest validators always prepare the block they received.
                // Byzantine validators may skip or send multiple prepares; for simplicity they skip.
                if (!vm.IsByzantine)
                {
                    prepareMessages.Add(vm.GeneratePrepare(blockSeen, round));
                }
            }

            // Count prepares per block
            var prepareCounts = prepareMessages
                .GroupBy(m => m.Block)
                .ToDictionary(g => g.Key, g => g.Count());

            // Determine which block (if any) reached prepare quorum
            Block? preparedBlock = null;
            foreach (var kvp in prepareCounts)
            {
                if (kvp.Value >= _config.Quorum)
                {
                    preparedBlock = kvp.Key;
                    break;
                }
            }

            if (preparedBlock == null)
                return null; // No block reached prepare quorum

            // 3. Commit phase
            var commitMessages = new List<IBFTMessage>();
            foreach (var vm in validators)
            {
                // Honest validators commit the block that reached prepare quorum.
                // Byzantine validators may withhold commit messages.
                if (!vm.IsByzantine)
                {
                    commitMessages.Add(vm.GenerateCommit(preparedBlock, round));
                }
            }

            // Count commits per block
            var commitCounts = commitMessages
                .GroupBy(m => m.Block)
                .ToDictionary(g => g.Key, g => g.Count());

            // Finalization condition
            if (commitCounts.TryGetValue(preparedBlock, out int commitCount) && commitCount >= _config.Quorum)
            {
                return preparedBlock;
            }

            return null;
        }
    }
}
