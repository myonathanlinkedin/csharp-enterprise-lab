using System;
using System.Collections.Generic;

namespace Glam
{
    // Abstract base for all expression nodes
    public abstract class ExprNode
    {
        // Evaluate the expression given variable assignments
        public abstract double Evaluate(Dictionary<string, double> variableValues);

        // Return a simplified version of the expression (constant folding)
        public abstract ExprNode Simplify();
    }

    // Leaf node representing a constant numeric value
    public sealed class ConstantNode : ExprNode
    {
        public double Value { get; }

        public ConstantNode(double value)
        {
            Value = value;
        }

        public override double Evaluate(Dictionary<string, double> variableValues) => Value;

        public override ExprNode Simplify() => this;

        public override string ToString() => Value.ToString("G");
    }

    // Leaf node representing a variable identified by name
    public sealed class VariableNode : ExprNode
    {
        public string Name { get; }

        public VariableNode(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Variable name cannot be null or whitespace.", nameof(name));
            Name = name;
        }

        public override double Evaluate(Dictionary<string, double> variableValues)
        {
            if (variableValues == null)
                throw new ArgumentNullException(nameof(variableValues));

            if (!variableValues.TryGetValue(Name, out double value))
                throw new KeyNotFoundException($"Variable '{Name}' was not provided.");

            return value;
        }

        public override ExprNode Simplify() => this;

        public override string ToString() => Name;
    }

    // Supported binary operations
    public enum OpType
    {
        Add,
        Sub,
        Mul,
        Div,
        Pow
    }

    // Internal helper for operation semantics
    internal static class OpHelper
    {
        public static double Apply(OpType op, double left, double right)
        {
            return op switch
            {
                OpType.Add => left + right,
                OpType.Sub => left - right,
                OpType.Mul => left * right,
                OpType.Div => right == 0.0 ? throw new DivideByZeroException() : left / right,
                OpType.Pow => Math.Pow(left, right),
                _ => throw new InvalidOperationException($"Unsupported operation {op}.")
            };
        }

        public static string Symbol(OpType op) => op switch
        {
            OpType.Add => "+",
            OpType.Sub => "-",
            OpType.Mul => "*",
            OpType.Div => "/",
            OpType.Pow => "^",
            _ => "?"
        };
    }

    // Node representing a binary operation (always exactly two operands)
    public sealed class OperationNode : ExprNode
    {
        public OpType Op { get; }
        public ExprNode Left { get; }
        public ExprNode Right { get; }

        public OperationNode(OpType op, ExprNode left, ExprNode right)
        {
            Op = op;
            Left = left ?? throw new ArgumentNullException(nameof(left));
            Right = right ?? throw new ArgumentNullException(nameof(right));
        }

        public override double Evaluate(Dictionary<string, double> variableValues)
        {
            double l = Left.Evaluate(variableValues);
            double r = Right.Evaluate(variableValues);
            return OpHelper.Apply(Op, l, r);
        }

        public override ExprNode Simplify()
        {
            ExprNode lSimpl = Left.Simplify();
            ExprNode rSimpl = Right.Simplify();

            // If both sides are constants, compute the result now
            if (lSimpl is ConstantNode lc && rSimpl is ConstantNode rc)
            {
                double result = OpHelper.Apply(Op, lc.Value, rc.Value);
                return new ConstantNode(result);
            }

            // Otherwise keep the operation node with simplified children
            return new OperationNode(Op, lSimpl, rSimpl);
        }

        public override string ToString()
        {
            return $"({Left} {OpHelper.Symbol(Op)} {Right})";
        }
    }

    // A lightweight wrapper representing a full expression graph (DAG)
    public sealed class ExpressionGraph
    {
        public ExprNode Root { get; private set; }

        public ExpressionGraph(ExprNode root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
        }

        // Evaluate the whole graph
        public double Evaluate(Dictionary<string, double> variableValues) => Root.Evaluate(variableValues);

        // Simplify the graph in place (constant folding)
        public void Simplify()
        {
            Root = Root.Simplify();
        }

        public override string ToString() => Root.ToString();
    }
}
