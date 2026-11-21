using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Models
{
    public class SensorReading
    {
        public int Id { get; set; }
        public int SensorId { get; set; }
        public string SensorName { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public double Temperature { get; set; }
        public DateTime Timestamp { get; set; }
        public string ThresholdStatus { get; set; } = "Normal";
        public string AnomalyStatus { get; set; } = "NotEvaluated";
    }
}