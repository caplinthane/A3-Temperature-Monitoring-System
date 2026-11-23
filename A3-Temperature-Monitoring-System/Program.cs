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

            foreach (var sensor in SensorConfigLoader.Load(configPath).Sensors)
            {
                var errors = manager.InitialiseSensor(sensor);
                if (errors.Count > 0)
                {
                    Console.WriteLine($"Sensor {sensor.Id} skipped: {string.Join("; ", errors)}");
                }
            }

            manager.ReadingGenerated += r =>
                Console.WriteLine($"{r.Timestamp:HH:mm:ss} #{r.SensorId} {r.SensorName}: {r.Temperature:F2} C");

            Console.WriteLine($"Starting {manager.StartAllSensors()} sensors for 6 seconds.");
            Thread.Sleep(6000);

            manager.StopSensor(1);
            Console.WriteLine("Sensor 1 stopped.");
            Thread.Sleep(4000);

            manager.StopAllSensors();
            Console.WriteLine("All sensors stopped.");
        }
    }
}