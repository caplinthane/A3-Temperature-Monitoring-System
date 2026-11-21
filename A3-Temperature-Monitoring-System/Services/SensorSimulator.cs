using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class SensorSimulator
    {
        private readonly Random _random = new Random();

        /// <summary>
        /// Generates a temperature around 22-24 degrees celcius
        /// with small variations.
        /// </summary>
        public double GenerateNormalTemperature()
        {
            // Base temperatuee of 23 degrees
            // Varies between +1 and -1 degrees
            double temp = 23.0 + (_random.NextDouble() * 2.0 - 1.0);
            return Math.Round(temp, 2);
        }

        /// <summary>
        /// Generates a temperature out of normal ranges for testing
        /// </summary>
        public double GenerateAbnormalTemperature()
        {
            // Either a high temperature, or low temperature
            double temp = _random.Next(0, 2) == 0
                ? 35.0 + _random.NextDouble() * 5.0
                : 10.0 + _random.NextDouble() * 3.0;
            return Math.Round(temp, 2);
        }
    }
}
