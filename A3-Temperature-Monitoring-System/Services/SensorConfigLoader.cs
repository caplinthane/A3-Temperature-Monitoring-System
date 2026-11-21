using System.Text.Json;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public record LoadResult(List<Sensor> Sensors, List<string> Errors);

    public static class SensorConfigLoader
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        public static LoadResult Load(string path)
        {
            var sensors = new List<Sensor>();
            var errors = new List<String>();

            if (!File.Exists(path))
            {
                errors.Add($"Configuration file not found: {path}");
                return new LoadResult(sensors, errors);
            }

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add($"Configuration file could not be read: {ex.Message}");
                return new LoadResult(sensors, errors);
            }

            try
            {
                using var document = JsonDocument.Parse(json);

                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    errors.Add("Configuration file must contain a JSON array of sensors.");
                    return new LoadResult(sensors, errors);
                }

                int index = 0;
                foreach (var element in document.RootElement.EnumerateArray())
                {
                    index++;
                    try
                    {
                        var sensor = element.Deserialize<Sensor>(Options);
                        if (sensor == null)
                        {
                            errors.Add($"Sensor entry #{index} is empty.");
                        }
                        else
                        {
                            sensors.Add(sensor);
                        }
                    }
                    catch (JsonException ex)
                    {
                        errors.Add($"Sensor entry #{index} could not be read: {ex.Message}");
                    }
                }
            }
            catch (JsonException ex)
            {
                errors.Add($"Configuration file is not valid JSON: {ex.Message}");
            }

            return new LoadResult(sensors, errors);
        }

        public static void Save(string path, IEnumerable<Sensor> sensors)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, JsonSerializer.Serialize(sensors.ToList(), Options));
        }

        public static List<Sensor> CreateDefaultSensors()
        {
            return new List<Sensor>
            {
                new Sensor { Id = 1, Name = "Rack-A", Location = "Server Room - Row 1"},
                new Sensor { Id = 2, Name = "Rack-B", Location = "Server Room - Row 2"},
                new Sensor { Id = 3, Name = "Cooling-Unit", Location = "Cooling Zone", WarningThreshold = 27, CriticalThreshold = 30},
                new Sensor { Id = 4, Name = "Rack-C", Location = "Server Room - Row 3"},
            };
        }
    }
}