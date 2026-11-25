using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public static class ReadingAnalyser
    {
        public const int WindowSize = 5;

        public const double AnomalyDifference = 3.0;

        public static string CheckThreshold(double temperature, double warningThreshold, double criticalThreshold)
        {
            if (temperature >= criticalThreshold) return ReadingStatus.Critical;
            if (temperature >= warningThreshold) return ReadingStatus.Warning;
            return ReadingStatus.Normal;
        }

        // decided to compare the previous five readings
        // outlined in the assignment with their average
        public static string DetectAnomaly(double latest, IReadOnlyList<double> previousReadings)
        {
            if (previousReadings.Count < WindowSize)
            {
                return ReadingStatus.NotEvaluated;
            }

            double average = previousReadings
                .Skip(previousReadings.Count - WindowSize)
                .Average();

            return Math.Abs(latest - average) >= AnomalyDifference - 1e-9
                ? ReadingStatus.Anomaly
                : ReadingStatus.Normal;
        }

        public static double? Smooth(IReadOnlyList<double> readings)
        {
            if (readings.Count == 0) return null;

            int skip = Math.Max(0, readings.Count - WindowSize);
            return Math.Round(readings.Skip(skip).Average(), 2);
        }
    }
}