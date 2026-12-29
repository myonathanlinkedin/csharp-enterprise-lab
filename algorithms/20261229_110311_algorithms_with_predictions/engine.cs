using System;
using System.Collections.Generic;
using System.Linq;

namespace PredictionDemo
{
    public sealed class LinearRegressionPredictor : IPredictor
    {
        private double _slope;
        private double _intercept;
        private bool _trained;

        public void Train(IEnumerable<DataPoint> data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            var points = data as IList<DataPoint> ?? data.ToList();
            if (points.Count < 2) throw new InvalidOperationException("At least two data points are required.");

            double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
            foreach (var p in points)
            {
                sumX += p.X;
                sumY += p.Y;
                sumXY += p.X * p.Y;
                sumX2 += p.X * p.X;
            }

            double n = points.Count;
            double denominator = n * sumX2 - sumX * sumX;
            if (Math.Abs(denominator) < 1e-12) throw new InvalidOperationException("Denominator too small; cannot compute regression.");

            _slope = (n * sumXY - sumX * sumY) / denominator;
            _intercept = (sumY - _slope * sumX) / n;
            _trained = true;
        }

        public double Predict(double x)
        {
            if (!_trained) throw new InvalidOperationException("Predictor has not been trained.");
            return _slope * x + _intercept;
        }

        // Expose parameters for testing
        public double Slope => _trained ? _slope : throw new InvalidOperationException("Not trained");
        public double Intercept => _trained ? _intercept : throw new InvalidOperationException("Not trained");
    }
}
