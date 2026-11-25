using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Temperature Monitoring System");

            string configPath = Path.Combine(AppContext.BaseDirectory, "sensors.json");
            string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "temperature_monitor.log");
            string dbPath = Path.Combine(AppContext.BaseDirectory, "temperature_monitor.db");

            var manager = new SensorManager(logger: new AppLogger(logPath), repository: new ReadingRepository(dbPath));

            var loaded = SensorConfigLoader.Load(configPath);
            foreach (string error in loaded.Errors)
            {
                Console.WriteLine($"Configuration warning: {error}");
            }

            foreach (var sensor in loaded.Sensors)
            {
                var errors = manager.InitialiseSensor(sensor);
                if (errors.Count > 0)
                {
                    Console.WriteLine($"Sensor {sensor.Id} skipped: {string.Join("; ", errors)}");
                }
            }

            Console.WriteLine($"Stored readings from earlier runs: {manager.RetrieveData().Count}");

            manager.AlertRaised += msg => Console.WriteLine(msg);
            manager.ReadingGenerated += r =>
                Console.WriteLine($"{r.Timestamp:HH:mm:ss} #{r.SensorId} {r.SensorName}: {r.Temperature:F2} C");

            Console.WriteLine($"Starting {manager.StartAllSensors()} sensors for 12 seconds.");
            Thread.Sleep(12000);

            manager.QueueControlledReading(1, 36.0);
            Thread.Sleep(3000);

            manager.StopAllSensors();
            Console.WriteLine($"All sensors stopped. Stopped readings now: {manager.RetrieveData().Count}");
        }
    }
}