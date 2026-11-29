using System;

namespace BytecodeVM
{
    // Enumeration of supported operation codes.
    public enum OpCode : byte
    {
        PushConst = 0, // Operand: 64‑bit signed integer constant.
        Add = 1,       // Pops two values, pushes a + b.
        Sub = 2,       // Pops two values, pushes a - b.
        Mul = 3,       // Pops two values, pushes a * b.
        Div = 4,       // Pops two values, pushes a / b (integer division). Throws on division by zero.
        Neg = 5,       // Pops one value, pushes -a.
        Dup = 6,       // Duplicates the top of stack.
        Swap = 7,      // Swaps the top two stack elements.
        Pop = 8,       // Pops and discards the top element.
        Halt = 255     // Terminates execution.
    }

    // Immutable representation of a single bytecode instruction.
    public readonly struct Instruction : IEquatable<Instruction>
    {
        public OpCode Code { get; }
        public long Operand { get; }

        public Instruction(OpCode code, long operand = 0)
        {
            Code = code;
            Operand = operand;
        }

        public bool Equals(Instruction other) => Code == other.Code && Operand == other.Operand;
        public override bool Equals(object? obj) => obj is Instruction other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Code, Operand);
        public override string ToString() => Code == OpCode.PushConst ? $"{Code} {Operand}" : Code.ToString();
    }

    // Simple exception hierarchy for VM errors.
    public class VmException : Exception
    {
        public VmException(string message) : base(message) { }
    }

    public class StackUnderflowException : VmException
    {
        public StackUnderflowException(string operation)
            : base($"Stack underflow during '{operation}'.") { }
    }

    public class DivisionByZeroException : VmException
    {
        public DivisionByZeroException()
            : base("Division by zero.") { }
    }

    public class InvalidOpcodeException : VmException
    {
        public InvalidOpcodeException(byte opcode)
            : base($"Invalid opcode 0x{opcode:X2}.") { }
    }
}
