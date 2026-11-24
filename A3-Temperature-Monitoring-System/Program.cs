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
            var manager = new SensorManager(logger: new AppLogger(logPath));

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

            manager.ReadingGenerated += r =>
                Console.WriteLine($"{r.Timestamp:HH:mm:ss} #{r.SensorId} {r.SensorName}: {r.Temperature:F2} C");

            Console.WriteLine($"Starting {manager.StartAllSensors()} sensors for 6 seconds.");
            Thread.Sleep(6000);

            manager.StopSensor(1);
            Console.WriteLine("Sensor 1 stopped.");
            Thread.Sleep(4000);

            manager.StopAllSensors();
            Console.WriteLine("All sensors stopped.");

            manager.AlertRaised += msg => Console.WriteLine(msg);

            foreach (double temp in new[] { 23.0, 28.0, 31.9, 32.0, 36.5 })
            {
                manager.QueueControlledReading(1, temp);
                var reading = manager.SimulateData(1)!;
                Console.WriteLine($"{temp:F1} C -> {manager.CheckThreshold(reading)}");
            }
        }
    }
}