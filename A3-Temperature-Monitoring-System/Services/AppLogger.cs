using System.Globalization;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class AppLogger
    {
        private const int MaxEntriesInMemory = 1000;

        private readonly string? _filePath;
        private readonly object _lock = new object();
        private readonly List<string> _entries = new List<string>();

        public AppLogger(string? filePath = null)
        {
            _filePath = filePath;

            if (_filePath != null)
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(_filePath));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }
        }

        public string? FilePath => _filePath;

        public IReadOnlyList<string> Entries
        {
            get
            {
                lock (_lock)
                {
                    return _entries.ToList();
                }
            }
        }

        public void Info(string message) => Write("INFO", message);
        public void Warning(string message) => Write("WARN", message);
        public void Error(string message) => Write("ERROR", message);

        public void LogData(SensorReading? reading, string outcome, IEnumerable<string>? errors = null)
        {
            string details = reading == null
                ? "<no reading>"
                    : $"Sensor {reading.SensorId} ({reading.SensorName}) @ {reading.Location} | " +
                    $"{reading.Temperature.ToString("F2", CultureInfo.InvariantCulture)} C | " +
                    $"{reading.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} | " +
                    $"Threshold={reading.ThresholdStatus} | Anomaly={reading.AnomalyStatus}";

            string message = $"Reading {outcome}: {details}";

            var errorList = errors?.ToList();
            if (errorList != null && errorList.Count > 0)
            {
                message += " | Validation errors:" + string.Join(";", errorList);
            }

            Write(outcome == "Rejected" ? "WARN" : "INFO", message);
        }

        private void Write(string level, string message)
        {
            string line = $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{level}] {message}";

            lock (_lock)
            {
                _entries.Add(line);
                if (_entries.Count > MaxEntriesInMemory)
                {
                    _entries.RemoveAt(0);
                }

                if (_filePath != null)
                {
                    try
                    {
                        File.AppendAllText(_filePath, line + Environment.NewLine);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {

                    }
                }
            }
        }
    }
}