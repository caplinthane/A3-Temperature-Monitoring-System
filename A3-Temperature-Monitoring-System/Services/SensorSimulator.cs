using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class SensorSimulator
    {
        private readonly Random _random;
        private readonly object _lock = new object();
        private readonly Dictionary<int, Queue<double>> _controlled = new Dictionary<int, Queue<double>>();

        public SensorSimulator(int? seed = null)
        {
            _random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        /// <summary>
        /// Generates a temperature around 22-24 degrees celcius
        /// with small variations.
        /// </summary>
        public double GenerateNormalTemperature()
        {
            // locks calls to stop sensors being corrupted
            // since Random isn't threadsafe
            lock (_lock)
            {
                // Base temperatuee of 23 degrees
                // Varies between +1 and -1 degrees
                double temp = 23.0 + (_random.NextDouble() * 2.0 - 1.0);
                return Math.Round(temp, 2);
            }
        }

        /// <summary>
        /// Generates a temperature out of normal ranges for testing
        /// </summary>
        public double GenerateAbnormalTemperature()
        {
            lock (_lock)
            {
                // Either a high temperature, or low temperature
                double temp = _random.Next(0, 2) == 0
                    ? 35.0 + _random.NextDouble() * 5.0
                    : 10.0 + _random.NextDouble() * 3.0;
                return Math.Round(temp, 2);
            }
        }

        public void QueueControlledTemperature(int sensorId, double temperature)
        {
            lock (_lock)
            {
                if (!_controlled.TryGetValue(sensorId, out var queue))
                {
                    queue = new Queue<double>();
                    _controlled[sensorId] = queue;
                }
                queue.Enqueue(temperature);
            }
        }

        public void ClearControlledTemperatures(int sensorId)
        {
            lock (_lock)
            {
                _controlled.Remove(sensorId);
            }
        }

        public double NextTemperature(int sensorId)
        {
            lock (_lock)
            {
                if (_controlled.TryGetValue(sensorId, out var queue) && queue.Count > 0)
                {
                    return queue.Dequeue();
                }
            }

            return GenerateNormalTemperature();
        }
    }
}
