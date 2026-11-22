using System.Runtime.CompilerServices;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class SensorManager
    {
        private readonly Dictionary<int, Sensor> _sensors = new Dictionary<int, Sensor>();
        private readonly object _registryLock = new object();

        public static List<string> ValidateConfiguration(Sensor? sensor)
        {
            var errors = new List<string>();

            if (sensor == null)
            {
                errors.Add("Sensor configuration is missing.");
                return errors;
            }

            if (sensor.Id <= 0) errors.Add("Sensor ID must be a positive number.");
            if (string.IsNullOrWhiteSpace(sensor.Name)) errors.Add("Sensor name is required");
            if (string.IsNullOrWhiteSpace(sensor.Location)) errors.Add("Sensor location is required.");

            double[] numbers = { sensor.MinTemp, sensor.MaxTemp, sensor.WarningThreshold, sensor.CriticalThreshold };
            if (numbers.Any(n => double.IsNaN(n) || double.IsInfinity(n)))
            {
                errors.Add("Temperature limits and thresholds must be valid numbers.");
                return errors;
            }

            if (sensor.MinTemp >= sensor.MaxTemp)
                errors.Add("Minimum temperature must be lower than maximum temperature.");
            if (sensor.WarningThreshold >= sensor.CriticalThreshold)
                errors.Add("Warning threshold must be lower than critical threshold.");
            if (sensor.WarningThreshold < sensor.MinTemp || sensor.CriticalThreshold > sensor.MaxTemp)
                errors.Add("Thresholds must lie within the sensor's temperature limits.");

            return errors;
        }

        public List<string> InitialiseSensor(Sensor? configuration)
        {
            var errors = ValidateConfiguration(configuration);

            if (errors.Count == 0)
            {
                var copy = configuration!.Clone();
                copy.IsRunning = false;

                lock (_registryLock)
                {
                    if (_sensors.ContainsKey(copy.Id))
                    {
                        errors.Add($"A sensor with ID {copy.Id} is already registered");
                    }
                    else
                    {
                        _sensors[copy.Id] = copy;
                    }

                }
            }

            return errors;
        }

        public int InitialiseSensors(IEnumerable<Sensor> configurations)
        {
            int valid = 0;
            foreach (var configuration in configurations)
            {
                if (InitialiseSensor(configuration).Count == 0) valid++;
            }
            return valid;
        }

        public IReadOnlyList<Sensor> GetSensors()
        {
            lock (_registryLock)
            {
                return _sensors.Values.Select(s => s.Clone()).OrderBy(s => s.Id).ToList();
            }
        }
    }
}