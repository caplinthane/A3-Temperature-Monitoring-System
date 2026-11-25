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

            var manager = new SensorManager(logger: new AppLogger(logPath), repository: new ReadingRepository(dbPath), configPath: configPath);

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

            Console.WriteLine($"Starting {manager.StartAllSensors()} sensors for 12 seconds...");
            Thread.Sleep(12000);

            manager.ResetSensor(2);
            Console.WriteLine($"Sensor 2 reset: history = {manager.GetHistoryCount(2)}, stored = {manager.RetrieveData(2).Count}");

            int before = manager.RetrieveData(3).Count;
            manager.DeleteSensor(3);
            Console.WriteLine($"Sensor 3 deleted: sensors left = {manager.GetSensors().Count}, readings kept = {manager.RetrieveData(3).Count} (was {before})");

            Thread.Sleep(3000);

            manager.ExitApplication();
            Console.WriteLine($"Exited. Running sensors: {manager.GetSensors().Count(s => s.IsRunning)}");

            SensorConfigLoader.Save(configPath, loaded.Sensors);
        }
    }
}