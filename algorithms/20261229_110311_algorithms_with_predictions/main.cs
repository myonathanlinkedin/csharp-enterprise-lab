using System;
using System.Collections.Generic;

namespace PredictionDemo
{
    internal static class TestHelper
    {
        public static void Assert(bool condition, string message = "")
        {
            if (!condition)
                throw new InvalidOperationException("Assertion failed. " + message);
        }

        public static void ApproxEqual(double expected, double actual, double tolerance = 1e-6, string? message = null)
        {
            if (Math.Abs(expected - actual) > tolerance)
                throw new InvalidOperationException($"ApproxEqual failed. Expected: {expected}, Actual: {actual}. {message}");
        }
    }

    public static class Program
    {
        public static void Main()
        {
            // Test 1: Simple linear relationship y = 2x + 3
            var data1 = new List<DataPoint>
            {
                new DataPoint(0, 3),
                new DataPoint(1, 5),
                new DataPoint(2, 7),
                new DataPoint(3, 9),
                new DataPoint(4, 11)
            };

            var predictor = new LinearRegressionPredictor();
            predictor.Train(data1);

            TestHelper.Assert(Math.Abs(predictor.Slope - 2.0) < 1e-9, "Slope should be 2");
            TestHelper.Assert(Math.Abs(predictor.Intercept - 3.0) < 1e-9, "Intercept should be 3");

            for (int i = -5; i <= 5; i++)
            {
                double expected = 2 * i + 3;
                double actual = predictor.Predict(i);
                TestHelper.ApproxEqual(expected, actual, 1e-9, $"Prediction mismatch at x={i}");
            }

            // Test 2: Horizontal line y = 5
            var data2 = new List<DataPoint>
            {
                new DataPoint(-10, 5),
                new DataPoint(0, 5),
                new DataPoint(10, 5)
            };
            var predictor2 = new LinearRegressionPredictor();
            predictor2.Train(data2);
            TestHelper.Assert(Math.Abs(predictor2.Slope) < 1e-12, "Slope should be 0");
            TestHelper.Assert(Math.Abs(predictor2.Intercept - 5) < 1e-12, "Intercept should be 5");
            TestHelper.ApproxEqual(5, predictor2.Predict(12345), 1e-12, "Horizontal line prediction");

            // Test 3: Edge case - insufficient data
            var predictor3 = new LinearRegressionPredictor();
            bool caught = false;
            try
            {
                predictor3.Train(new List<DataPoint> { new DataPoint(1, 2) });
            }
            catch (InvalidOperationException)
            {
                caught = true;
            }
            TestHelper.Assert(caught, "Training with insufficient data should throw");

            // Test 4: Edge case - vertical line (all X equal) should throw
            var predictor4 = new LinearRegressionPredictor();
            caught = false;
            try
            {
                predictor4.Train(new List<DataPoint>
                {
                    new DataPoint(2, 1),
                    new DataPoint(2, 3),
                    new DataPoint(2, 5)
                });
            }
            catch (InvalidOperationException)
            {
                caught = true;
            }
            TestHelper.Assert(caught, "Training with zero variance in X should throw");

            Console.WriteLine("All tests passed.");
        }
    }
}
