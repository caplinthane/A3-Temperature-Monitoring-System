using System.Text.Json.Serialization;

namespace A3_Temperature_Monitoring_System.Models
{
    public class Sensor
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;

        [JsonIgnore]
        public bool IsRunning { get; set; }
        public double MinTemp { get; set; } = 10;
        public double MaxTemp { get; set; } = 40;
        public double WarningThreshold { get; set; } = 28;
        public double CriticalThreshold { get; set; } = 32;

        public Sensor Clone() => (Sensor)MemberwiseClone();
    }
}