using A3-Temperature - Monitoring - System.Services;

namespace A3_Temperature_Monitoring_System.Models
{
    public class SensorReading
    {
        public double Temperature { get; set; }
        public double Humidity { get; set; }
        public DateTime Timestamp { get; set; }
    }
}