namespace A3_Temperature_Monitoring_System.Models
{
    public record SensorAnalysis(
        int SensorId,
        string Name,
        string Location,
        bool IsRunning,
        int StoredReadings,
        int InMemoryReadings,
        double? SmoothedTemperature,
        double? Minimum,
        double? Maximum,
        double? Average,
        int WarningCount,
        int CriticalCount,
        int AnomalyCount);
}