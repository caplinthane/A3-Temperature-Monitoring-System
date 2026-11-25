using System.Globalization;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class ConsoleMenu
    {
        private const int ReadingsToShow = 20;

        private readonly SensorManager _manager;
        private readonly TextReader _input;
        private readonly TextWriter _output;

        public ConsoleMenu(SensorManager manager, TextReader input, TextWriter output)
        {
            _manager = manager;
            _input = input;
            _output = output;
        }

        // doesn't use console directly (textreader/writer) 
        // so testing can type input into the consolemenu 
        // then read back what was printed
        public void Run()
        {
            while (true)
            {
                ShowMenu();

                string? line = _input.ReadLine();
                // null means input has ended
                // exits safely to stop all the sensors
                // instead of looping them forever
                if (line == null)
                {
                    _manager.ExitApplication();
                    return;
                }

                if (!int.TryParse(line.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int choice))
                {
                    _output.WriteLine("Invalid input. Please enter a number from the menu.");
                    continue;
                }

                try
                {
                    if (HandleChoice(choice)) return;
                }
                catch (Exception ex)
                {
                    _output.WriteLine($"Something went wrong: {ex.Message}");
                    _manager.Logger.Error($"Menu action failed: {ex}");
                }
            }
        }

        private void ShowMenu()
        {
            _output.WriteLine();
            _output.WriteLine("=== Temperature Monitoring System ===");
            _output.WriteLine(" 1. Start a sensor");
            _output.WriteLine(" 2. Start all sensors");
            _output.WriteLine(" 3. Stop a sensor");
            _output.WriteLine(" 4. Stop all sensors");
            _output.WriteLine(" 5. View stored readings");
            _output.WriteLine(" 6. Analyse temperatures");
            _output.WriteLine(" 7. Configure alert thresholds");
            _output.WriteLine(" 8. Reset a sensor");
            _output.WriteLine(" 9. Delete a sensor");
            _output.WriteLine(" 10. Inject abnormal reading");
            _output.WriteLine(" 11. List sensors");
            _output.WriteLine(" 0. Exit");
            _output.Write("Choose an option: ");
        }

        private bool HandleChoice(int choice)
        {
            switch (choice)
            {
                case 1: StartOne(); break;
                case 2: _output.WriteLine($"Started {_manager.StartAllSensors()} sensor(s)."); break;
                case 3: StopOne(); break;
                case 4: _output.WriteLine($"Stopped {_manager.StopAllSensors()} sensor(s)."); break;
                case 5: ViewReadings(); break;
                case 6: Analyse(); break;
                case 7: ConfigureThresholds(); break;
                case 8: Reset(); break;
                case 9: Delete(); break;
                case 10: InjectAbnormal(); break;
                case 11: ListSensors(); break;
                case 0:
                    _manager.ExitApplication();
                    _output.WriteLine("All sensors stopped. Goodbye.");
                    return true;
                default:
                    _output.WriteLine("Invalid option. Please choose a number from the menu.");
                    break;
            }

            return false;
        }

        private void StartOne()
        {
            int? id = AskSensorId("Sensor ID to start", allowAll: false);
            if (id == null) return;

            if (_manager.StartSensor(id.Value))
                _output.WriteLine($"Sensor {id} started.");
            else
                _output.WriteLine($"Sensor {id} could not be started (unknown or already running).");
        }

        private void StopOne()
        {
            int? id = AskSensorId("Sensor ID to stop", allowAll: false);
            if (id == null) return;

            if (_manager.StopSensor(id.Value))
                _output.WriteLine($"Sensor {id} stopped.");
            else
                _output.WriteLine($"Sensor {id} is not running or does not exist.");
        }

        private void ViewReadings()
        {
            _output.Write("Sensor ID to view (0 for all sensors): ");
            if (!TryReadInt(out int id) || id < 0)
            {
                _output.WriteLine("Invalid sensor ID.");
                return;
            }

            var readings = _manager.RetrieveData(id == 0 ? (int?)null : id);
            if (readings.Count == 0)
            {
                _output.WriteLine("No stored readings found.");
                return;
            }

            var latest = readings.OrderBy(r => r.Timestamp).ThenBy(r => r.Id).TakeLast(ReadingsToShow).ToList();
            _output.WriteLine($"Showing the latest {latest.Count} of {readings.Count} stored reading(s):");
            foreach (var r in latest)
            {
                _output.WriteLine(
                    $"{r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} | " +
                    $"#{r.SensorId} {r.SensorName} ({r.Location}) | " +
                    $"{F(r.Temperature)} C | {r.ThresholdStatus} | {r.AnomalyStatus}");
            }
        }

        private void Analyse()
        {
            int? id = AskSensorId("Sensor ID to analyse", allowAll: true);
            if (id == null) return;

            var results = new List<SensorAnalysis>();
            if (id == 0)
            {
                results = _manager.AnalyseAllSensors();
            }
            else
            {
                var single = _manager.AnalyseSensor(id.Value);
                if (single != null) results.Add(single);
            }

            if (results.Count == 0)
            {
                _output.WriteLine("No sensors to analyse.");
                return;
            }

            foreach (var a in results)
            {
                _output.WriteLine($"Sensor {a.SensorId} - {a.Name} ({a.Location}) [{(a.IsRunning ? "running" : "stopped")}]");
                _output.WriteLine($"  Stored readings: {a.StoredReadings} | In-memory history: {a.InMemoryReadings}");
                _output.WriteLine($"  Smoothed (latest 5): {F(a.SmoothedTemperature)} C");
                _output.WriteLine($"  Min / Max / Average: {F(a.Minimum)} / {F(a.Maximum)} / {F(a.Average)} C");
                _output.WriteLine($"  Warnings: {a.WarningCount} | Critical: {a.CriticalCount} | Anomalies: {a.AnomalyCount}");
            }
        }

        private void ConfigureThresholds()
        {
            int? id = AskSensorId("Sensor ID to configure", allowAll: true);
            if (id == null) return;

            _output.Write("New warning threshold (C): ");
            if (!TryReadDouble(out double warning))
            {
                _output.WriteLine("Invalid number.");
                return;
            }

            _output.Write("New critical threshold (C): ");
            if (!TryReadDouble(out double critical))
            {
                _output.WriteLine("Invalid number.");
                return;
            }

            var targets = id == 0
                ? _manager.GetSensors().Select(s => s.Id).ToList()
                : new List<int> { id.Value };

            foreach (int target in targets)
            {
                var errors = _manager.ConfigureThresholds(target, warning, critical);
                if (errors.Count == 0)
                    _output.WriteLine($"Sensor {target}: thresholds updated and saved.");
                else
                    _output.WriteLine($"Sensor {target}: not changed - {string.Join(";", errors)}");
            }
        }

        private void Reset()
        {
            int? id = AskSensorId("Sensor ID to reset", allowAll: true);
            if (id == null) return;

            if (id == 0)
            {
                _output.WriteLine($"Reset {_manager.ResetAllSensors()} sensor(s). Stored readings were kept.");
            }
            else if (_manager.ResetSensor(id.Value))
            {
                _output.WriteLine($"Sensor {id} reset. Stored readings were kept.");
            }
            else
            {
                _output.WriteLine($"Sensor {id} does not exist.");
            }
        }

        private void Delete()
        {
            int? id = AskSensorId("Sensor ID to delete", allowAll: false);
            if (id == null) return;

            _output.Write($"Delete sensor {id}? It's stored readings will be kept. Type Y to confirm:");
            string? answer = _input.ReadLine();
            if (answer == null || !answer.Trim().Equals("Y", StringComparison.OrdinalIgnoreCase))
            {
                _output.WriteLine("Delete cancelled.");
                return;
            }

            if (_manager.DeleteSensor(id.Value))
                _output.WriteLine($"Sensor {id} deleted. Stored readings were kept.");
            else
                _output.WriteLine($"Sensor {id} does not exist.");
        }

        private void InjectAbnormal()
        {
            int? id = AskSensorId("Sensor ID to inject into", allowAll: false);
            if (id == null) return;

            _output.WriteLine("Temperature to inject in C (blank for a random abnormal value): ");
            string? text = _input.ReadLine();

            bool queued;
            if (string.IsNullOrWhiteSpace(text))
            {
                queued = _manager.QueueRandomAbnormalReading(id.Value);
            }
            else if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double temp))
            {
                queued = _manager.QueueControlledReading(id.Value, temp);
            }
            else
            {
                _output.WriteLine("Invalid temperature.");
                return;
            }

            _output.WriteLine(queued
                ? "Abnormal reading queued. It will be the sensor's next reading (start the sensor if it is stopped)."
                : $"Sensor {id} does not exist.");
        }

        private void ListSensors()
        {
            var sensors = _manager.GetSensors();
            if (sensors.Count == 0)
            {
                _output.WriteLine("No sensors are registered.");
                return;
            }

            foreach (var s in sensors)
            {
                _output.WriteLine(
                    $" {s.Id}: {s.Name} ({s.Location}) - {(s.IsRunning ? "running" : "stopped")} |" +
                    $"warning {F(s.WarningThreshold)} C, critical {F(s.CriticalThreshold)} C");
            }
        }

        private int? AskSensorId(string prompt, bool allowAll)
        {
            ListSensors();
            _output.Write(allowAll ? $"{prompt} (0 for all sensors): " : $"{prompt}: ");

            if (!TryReadInt(out int id) || id < 0 || (id == 0 && !allowAll))
            {
                _output.WriteLine("Invalid sensor ID.");
                return null;
            }

            return id;
        }

        private bool TryReadInt(out int value)
        {
            string? line = _input.ReadLine();
            value = 0;
            return line != null && int.TryParse(line.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private bool TryReadDouble(out double value)
        {
            string? line = _input.ReadLine();
            value = 0;
            return line != null && double.TryParse(line.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static string F(double? value) =>
            value.HasValue ? value.Value.ToString("F2", CultureInfo.InvariantCulture) : "n/a";
    }
}