using A3-Temperature - Monitoring - System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class SensorSimulator
    {
        private readonly Random _random;

        public SensorSimulator()
        {
            _random = new Random();
        }

        public SensorData GenerateSensorData()
        {
            return new SensorData
            {
                Temperature = GenerateRandomTemperature(),
                Humidity = GenerateRandomHumidity(),
                Timestamp = DateTime.Now
            };
        }

        private double GenerateRandomTemperature()
        {
            // temp between -10°C and 40°C
            return Math.Round(_random.NextDouble() * 50 - 10, 2);
        }

        private double GenerateRandomHumidity()
        {
            // humidity between 0% and 100%
            return Math.Round(_random.NextDouble() * 100, 2);
        }
    }
}