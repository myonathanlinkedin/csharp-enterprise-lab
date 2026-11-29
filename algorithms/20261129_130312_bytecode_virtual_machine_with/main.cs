using System;
using System.Collections.Generic;

namespace BytecodeVM
{
    internal static class Program
    {
        // Simple assertion helper that throws on failure.
        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException($"Assertion failed: {message}");
        }

        private static void RunAllTests()
        {
            TestSimpleArithmetic();
            TestDivisionByZero();
            TestStackUnderflow();
            TestInvalidOpcode();
            TestDupSwapPop();
            TestNoHaltProgram();
            Console.WriteLine("All tests passed.");
        }

        private static void TestSimpleArithmetic()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.PushConst, 10),
                new Instruction(OpCode.PushConst, 20),
                new Instruction(OpCode.Add),          // 30
                new Instruction(OpCode.PushConst, 5),
                new Instruction(OpCode.Mul),          // 150
                new Instruction(OpCode.PushConst, 2),
                new Instruction(OpCode.Sub),          // 148
                new Instruction(OpCode.Neg),          // -148
                new Instruction(OpCode.Halt)
            };

            var result = vm.Execute(program);
            Assert(result.Count == 1, "Result stack should contain exactly one element.");
            Assert(result[0] == -148, "Arithmetic result mismatch.");
        }

        private static void TestDivisionByZero()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.PushConst, 42),
                new Instruction(OpCode.PushConst, 0),
                new Instruction(OpCode.Div),
                new Instruction(OpCode.Halt)
            };

            bool caught = false;
            try
            {
                vm.Execute(program);
            }
            catch (DivisionByZeroException)
            {
                caught = true;
            }

            Assert(caught, "Division by zero should raise DivisionByZeroException.");
        }

        private static void TestStackUnderflow()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.Add), // No operands on stack.
                new Instruction(OpCode.Halt)
            };

            bool caught = false;
            try
            {
                vm.Execute(program);
            }
            catch (StackUnderflowException)
            {
                caught = true;
            }

            Assert(caught, "Stack underflow should raise StackUnderflowException.");
        }

        private static void TestInvalidOpcode()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                // Cast an undefined byte value to OpCode.
                new Instruction((OpCode)123, 0),
                new Instruction(OpCode.Halt)
            };

            bool caught = false;
            try
            {
                vm.Execute(program);
            }
            catch (InvalidOpcodeException)
            {
                caught = true;
            }

            Assert(caught, "Invalid opcode should raise InvalidOpcodeException.");
        }

        private static void TestDupSwapPop()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.PushConst, 1), // [1]
                new Instruction(OpCode.Dup),          // [1,1]
                new Instruction(OpCode.PushConst, 2), // [1,1,2]
                new Instruction(OpCode.Swap),         // [1,2,1]
                new Instruction(OpCode.Pop),          // [1,2]
                new Instruction(OpCode.Halt)
            };

            var result = vm.Execute(program);
            Assert(result.Count == 2, "Stack should contain two elements after Dup/Swap/Pop.");
            Assert(result[0] == 1 && result[1] == 2, "Stack contents mismatch after Dup/Swap/Pop.");
        }

        private static void TestNoHaltProgram()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.PushConst, 7),
                new Instruction(OpCode.PushConst, 3),
                new Instruction(OpCode.Sub) // Leaves result on stack, no Halt.
            };

            var result = vm.Execute(program);
            Assert(result.Count == 1, "Program without Halt should still return final stack.");
            Assert(result[0] == 4, "Result of 7 - 3 should be 4.");
        }

        private static void Demo()
        {
            var vm = new VirtualMachine();
            var program = new List<Instruction>
            {
                new Instruction(OpCode.PushConst, 5),
                new Instruction(OpCode.PushConst, 10),
                new Instruction(OpCode.Add),
                new Instruction(OpCode.PushConst, 2),
                new Instruction(OpCode.Mul),
                new Instruction(OpCode.Halt)
            };

            var stack = vm.Execute(program);
            Console.WriteLine("Demo program final stack:");
            foreach (var value in stack)
                Console.WriteLine(value);
        }

        public static void Main()
        {
            RunAllTests();
            Demo();
        }
    }
}
