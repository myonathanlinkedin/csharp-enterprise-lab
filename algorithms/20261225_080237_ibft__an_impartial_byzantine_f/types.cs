using System;
using System.Collections.Generic;

namespace IBFTSimulation
{
    public enum MessageType
    {
        Proposal,
        Prepare,
        Commit
    }

    public sealed class Block : IEquatable<Block>
    {
        public int Id { get; }
        public string Data { get; }

        public Block(int id, string data)
        {
            Id = id;
            Data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public bool Equals(Block? other)
        {
            if (other is null) return false;
            return Id == other.Id && Data == other.Data;
        }

        public override bool Equals(object? obj) => Equals(obj as Block);
        public override int GetHashCode() => HashCode.Combine(Id, Data);
        public override string ToString() => $"Block(Id={Id}, Data={Data})";
    }

    public sealed class IBFTMessage
    {
        public int FromValidatorId { get; }
        public MessageType Type { get; }
        public Block Block { get; }
        public int Round { get; }

        public IBFTMessage(int fromValidatorId, MessageType type, Block block, int round)
        {
            FromValidatorId = fromValidatorId;
            Type = type;
            Block = block ?? throw new ArgumentNullException(nameof(block));
            Round = round;
        }
    }

    public sealed class Validator
    {
        public int Id { get; }
        public bool IsByzantine { get; }

        // Private backing field for sequence numbers (example of safe Interlocked usage)
        private long _messageSequence;

        public Validator(int id, bool isByzantine = false)
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));
            Id = id;
            IsByzantine = isByzantine;
            _messageSequence = 0;
        }

        // Generates a proposal message (honest or Byzantine)
        public IEnumerable<IBFTMessage> GenerateProposal(Block block, int round, List<Validator> allValidators)
        {
            if (IsByzantine)
            {
                // Byzantine proposer sends two conflicting proposals to split the network.
                var altBlock = new Block(block.Id + 1000, block.Data + "_malicious");
                foreach (var v in allValidators)
                {
                    var targetBlock = (v.Id % 2 == 0) ? block : altBlock;
                    yield return new IBFTMessage(Id, MessageType.Proposal, targetBlock, round);
                }
            }
            else
            {
                foreach (var v in allValidators)
                {
                    yield return new IBFTMessage(Id, MessageType.Proposal, block, round);
                }
            }
        }

        // Generates a prepare message for a given block (honest validators always prepare the block they received)
        public IBFTMessage GeneratePrepare(Block block, int round)
        {
            return new IBFTMessage(Id, MessageType.Prepare, block, round);
        }

        // Generates a commit message for a given block
        public IBFTMessage GenerateCommit(Block block, int round)
        {
            return new IBFTMessage(Id, MessageType.Commit, block, round);
        }
    }

    public sealed class IBFTConfig
    {
        public int ValidatorCount { get; }
        public int FaultTolerance { get; }

        public IBFTConfig(int validatorCount, int faultTolerance)
        {
            if (validatorCount <= 0) throw new ArgumentOutOfRangeException(nameof(validatorCount));
            if (faultTolerance < 0) throw new ArgumentOutOfRangeException(nameof(faultTolerance));
            if (validatorCount < 3 * faultTolerance + 1)
                throw new ArgumentException("Validator count must satisfy n >= 3f + 1 for IBFT safety.");

            ValidatorCount = validatorCount;
            FaultTolerance = faultTolerance;
        }

        public int Quorum => 2 * FaultTolerance + 1;
    }
}
