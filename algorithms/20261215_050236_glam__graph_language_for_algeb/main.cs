using System;
using System.Collections.Generic;
using Glam;

namespace GlamDemo
{
    internal static class Tests
    {
        private static void Assert(bool condition, string message = "Assertion failed.")
        {
            if (!condition)
                throw new Exception(message);
        }

        // Test 1: Simple evaluation with variables
        public static void TestEvaluation()
        {
            // Build expression: (x + 3) * (y - 2)
            ExprNode expr =
                new OperationNode(OpType.Mul,
                    new OperationNode(OpType.Add,
                        new VariableNode("x"),
                        new ConstantNode(3)),
                    new OperationNode(OpType.Sub,
                        new VariableNode("y"),
                        new ConstantNode(2)));

            var graph = new ExpressionGraph(expr);

            var vars = new Dictionary<string, double>
            {
                ["x"] = 5,
                ["y"] = 4
            };

            double result = graph.Evaluate(vars);
            Assert(Math.Abs(result - 16.0) < 1e-9, $"Expected 16, got {result}");
        }

        // Test 2: Constant folding (simplification)
        public static void TestSimplify()
        {
            // Build expression: ((2 + 3) * 4) + z
            ExprNode expr =
                new OperationNode(OpType.Add,
                    new OperationNode(OpType.Mul,
                        new OperationNode(OpType.Add,
                            new ConstantNode(2),
                            new ConstantNode(3)),
                        new ConstantNode(4)),
                    new VariableNode("z"));

            var graph = new ExpressionGraph(expr);
            graph.Simplify();

            // After simplification, left side should be constant 20
            // Expected structure: (20 + z)
            if (graph.Root is OperationNode addNode &&
                addNode.Left is ConstantNode leftConst &&
                Math.Abs(leftConst.Value - 20.0) < 1e-9)
            {
                // ok
            }
            else
            {
                throw new Exception("Simplification did not produce expected constant folding.");
            }

            // Evaluate with z = 5 => 25
            var vars = new Dictionary<string, double> { ["z"] = 5 };
            double result = graph.Evaluate(vars);
            Assert(Math.Abs(result - 25.0) < 1e-9, $"Expected 25 after simplification, got {result}");
        }

        // Test 3: Division by zero handling
        public static void TestDivisionByZero()
        {
            ExprNode expr = new OperationNode(OpType.Div,
                new ConstantNode(10),
                new ConstantNode(0));

            var graph = new ExpressionGraph(expr);
            bool threw = false;
            try
            {
                graph.Evaluate(new Dictionary<string, double>());
            }
            catch (DivideByZeroException)
            {
                threw = true;
            }

            Assert(threw, "Division by zero should throw DivideByZeroException.");
        }

        // Test 4: Power operation and associativity
        public static void TestPower()
        {
            // Build expression: (2 ^ 3) ^ 2  =>  (8) ^ 2 = 64
            ExprNode expr = new OperationNode(OpType.Pow,
                new OperationNode(OpType.Pow,
                    new ConstantNode(2),
                    new ConstantNode(3)),
                new ConstantNode(2));

            var graph = new ExpressionGraph(expr);
            double result = graph.Evaluate(new Dictionary<string, double>());
            Assert(Math.Abs(result - 64.0) < 1e-9, $"Expected 64, got {result}");
        }

        // Run all tests
        public static void RunAll()
        {
            TestEvaluation();
            TestSimplify();
            TestDivisionByZero();
            TestPower();
            Console.WriteLine("All GLAM tests passed.");
        }
    }

    internal class Program
    {
        private static void Main()
        {
            Tests.RunAll();
        }
    }
}
