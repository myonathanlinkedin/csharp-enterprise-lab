using System;
using System.Collections.Generic;

namespace BytecodeVM
{
    // Core stack‑based virtual machine.
    public sealed class VirtualMachine
    {
        // Execution stack. Using List<long> for deterministic growth without exposing capacity.
        private readonly List<long> _stack = new List<long>();

        // Public read‑only snapshot of the stack after execution (top of stack is last element).
        public IReadOnlyList<long> StackSnapshot => _stack.AsReadOnly();

        // Executes a program and returns the stack snapshot.
        // The program must contain at most one Halt; execution stops at the first Halt.
        public IReadOnlyList<long> Execute(IReadOnlyList<Instruction> program)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));

            // Reset stack for each execution.
            _stack.Clear();

            for (int ip = 0; ip < program.Count; ip++)
            {
                var instr = program[ip];
                switch (instr.Code)
                {
                    case OpCode.PushConst:
                        _stack.Add(instr.Operand);
                        break;

                    case OpCode.Add:
                        BinaryOp((a, b) => checked(a + b), "Add");
                        break;

                    case OpCode.Sub:
                        BinaryOp((a, b) => checked(a - b), "Sub");
                        break;

                    case OpCode.Mul:
                        BinaryOp((a, b) => checked(a * b), "Mul");
                        break;

                    case OpCode.Div:
                        {
                            EnsureStackDepth(2, "Div");
                            long divisor = Pop();
                            if (divisor == 0) throw new DivisionByZeroException();
                            long dividend = Pop();
                            _stack.Add(dividend / divisor);
                            break;
                        }

                    case OpCode.Neg:
                        {
                            EnsureStackDepth(1, "Neg");
                            long value = Pop();
                            _stack.Add(checked(-value));
                            break;
                        }

                    case OpCode.Dup:
                        {
                            EnsureStackDepth(1, "Dup");
                            _stack.Add(_stack[^1]);
                            break;
                        }

                    case OpCode.Swap:
                        {
                            EnsureStackDepth(2, "Swap");
                            int top = _stack.Count - 1;
                            long a = _stack[top];
                            long b = _stack[top - 1];
                            _stack[top] = b;
                            _stack[top - 1] = a;
                            break;
                        }

                    case OpCode.Pop:
                        {
                            EnsureStackDepth(1, "Pop");
                            _stack.RemoveAt(_stack.Count - 1);
                            break;
                        }

                    case OpCode.Halt:
                        // Immediate termination.
                        return StackSnapshot;

                    default:
                        // Any undefined opcode is an error.
                        throw new InvalidOpcodeException((byte)instr.Code);
                }
            }

            // If we exit the loop without a Halt, treat it as successful termination.
            return StackSnapshot;
        }

        // Helper: pop the top value, assuming stack is non‑empty.
        private long Pop()
        {
            int top = _stack.Count - 1;
            long value = _stack[top];
            _stack.RemoveAt(top);
            return value;
        }

        // Helper: ensure the stack has at least 'required' elements.
        private void EnsureStackDepth(int required, string operation)
        {
            if (_stack.Count < required)
                throw new StackUnderflowException(operation);
        }

        // Helper: perform a binary operation with overflow checking.
        private void BinaryOp(Func<long, long, long> op, string name)
        {
            EnsureStackDepth(2, name);
            long right = Pop();
            long left = Pop();
            _stack.Add(op(left, right));
        }
    }
}
