using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Models
{
    public class Sensor
    {
        public int SensorId { get; set; }

        public string SensorName { get; set; }

        public string Location { get; set; }

        public bool IsRunning { get; set; }
    }
}