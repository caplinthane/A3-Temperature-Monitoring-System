using A3-Temperature - Monitoring - System.Services;

namespace A3_Temperature_Monitoring_System.Models
{
    public class Sensor
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public SensorData CurrentData { get; set; }
    }
}