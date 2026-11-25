namespace A3_Temperature_Monitoring_System.Models
{
    public record ProcessResult(bool Accepted, IReadOnlyList<string> Errors, SensorReading? Reading);
}