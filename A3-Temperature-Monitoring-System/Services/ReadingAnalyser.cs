using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public static class ReadingAnalyser
    {
        public static string CheckThreshold(double temperature, double warningThreshold, double criticalThreshold)
        {
            if (temperature >= criticalThreshold) return ReadingStatus.Critical;
            if (temperature >= warningThreshold) return ReadingStatus.Warning;
            return ReadingStatus.Normal;
        }
    }
}