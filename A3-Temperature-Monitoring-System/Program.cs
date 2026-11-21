using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Temperature Monitoring System");

            var repo = new ReadingRepository();

            var sample = new SensorReading
            {
                SensorId = 1,
                SensorName = "Rack-A",
                Location = "Line 1",
                Temperature = 23.4,
                Timestamp = DateTime.Now,
                ThresholdStatus = "Normal",
                AnomalyStatus = "NotEvaluated"
            };

            repo.StoreData(sample);

            var all = repo.RetrieveData();
            Console.WriteLine("Stored readings: " + all.Count);

            foreach (var r in all)
            {
                Console.WriteLine(
                    r.Timestamp.ToString("HH:mm:ss")
                    + " | Sensor " + r.SensorId
                    + " (" + r.SensorName + ") | "
                    + r.Temperature + " C | "
                    + r.ThresholdStatus + " | "
                    + r.AnomalyStatus);
            }
        }
    }
}