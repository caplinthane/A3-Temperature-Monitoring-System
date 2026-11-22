using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Temperature Monitoring System");

            string configPath = Path.Combine(AppContext.BaseDirectory, "sensors.json");
            var manager = new SensorManager();

            var loaded = SensorConfigLoader.Load(configPath);
            foreach (string error in loaded.Errors)
            {
                Console.WriteLine("Configuration warning: " + error);
            }

            foreach (var sensor in loaded.Sensors)
            {
                var errors = manager.InitialiseSensor(sensor);
                if (errors.Count > 0)
                {
                    Console.WriteLine($"Sensor {sensor.Id} skipped: {string.Join("; ", errors)}");
                }
            }

            foreach (var s in manager.GetSensors())
            {
                Console.WriteLine($"{s.Id}: {s.Name} ({s.Location}) warning {s.WarningThreshold} C, critical {s.CriticalThreshold} C");
            }
        }
    }
}