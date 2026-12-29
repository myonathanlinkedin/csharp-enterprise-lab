using System.Collections.Generic;

namespace PredictionDemo
{
    public readonly struct DataPoint
    {
        public double X { get; }
        public double Y { get; }

        public DataPoint(double x, double y) => (X, Y) = (x, y);
    }

    public interface IPredictor
    {
        void Train(IEnumerable<DataPoint> data);
        double Predict(double x);
    }
}
