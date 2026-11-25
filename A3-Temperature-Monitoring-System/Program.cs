using System.Diagnostics.CodeAnalysis;
using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System
{
    [ExcludeFromCodeCoverage]
    internal class Program
    {
        private const int ReadingIntervalMs = 2000;
        static void Main(string[] args)
        {
            Console.WriteLine("Temperature Monitoring System");

            string configPath = Path.Combine(AppContext.BaseDirectory, "sensors.json");
            string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "temperature_monitor.log");
            string dbPath = Path.Combine(AppContext.BaseDirectory, "temperature_monitor.db");

            var logger = new AppLogger(logPath);
            var manager = new SensorManager(logger: new AppLogger(logPath), repository: new ReadingRepository(dbPath), configPath: configPath);

            manager.AlertRaised += message => Console.WriteLine($"\n[!] {message}");

            if (!File.Exists(configPath))
            {
                SensorConfigLoader.Save(configPath, SensorConfigLoader.CreateDefaultSensors());
                logger.Info("No sensors.json found - a default configuration was created.");
            }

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

            Console.WriteLine($"{manager.GetSensors().Count} sensor(s) ready.");
            Console.WriteLine($"Stored readings from earlier runs: {manager.RetrieveData().Count}");

            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                manager.ExitApplication();
                Environment.Exit(0);
            };

            new ConsoleMenu(manager, Console.In, Console.Out).Run();
        }
    }
}