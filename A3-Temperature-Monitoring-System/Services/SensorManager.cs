using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Services
{
    public class SensorManager
    {
        // each sensor has a gate (lock), loop, and history so sensors don't share state
        // unnecessarily and can't slow down or interfere with another
        private sealed class SensorState
        {
            public SensorState(Sensor config) { Config = config; }

            public Sensor Config { get; }
            public object Gate { get; } = new object();
            public CancellationTokenSource? Cts { get; set; }
            public Task? Loop { get; set; }
            public List<double> History { get; } = new List<double>();
        }

        public const int HistoryLimit = 50;
        private readonly Dictionary<int, SensorState> _sensors = new Dictionary<int, SensorState>();
        private readonly object _registryLock = new object();
        private readonly SensorSimulator _simulator;
        private readonly int _intervalMs;
        private readonly AppLogger _logger;
        private readonly ReadingRepository? _repository;
        private readonly string? _configPath;

        public SensorManager(SensorSimulator? simulator = null, int intervalMs = 2000, AppLogger? logger = null, ReadingRepository? repository = null, string? configPath = null)
        {
            _simulator = simulator ?? new SensorSimulator();
            _intervalMs = Math.Max(1, intervalMs);
            _logger = logger ?? new AppLogger();
            _repository = repository;
            _configPath = configPath;
        }

        public AppLogger Logger => _logger;

        public bool IsShutDown { get; private set; }

        public event Action<SensorReading>? ReadingGenerated;

        public event Action<string>? AlertRaised;

        public static List<string> ValidateConfiguration(Sensor? sensor)
        {
            var errors = new List<string>();

            if (sensor == null)
            {
                errors.Add("Sensor configuration is missing.");
                return errors;
            }

            if (sensor.Id <= 0) errors.Add("Sensor ID must be a positive number.");
            if (string.IsNullOrWhiteSpace(sensor.Name)) errors.Add("Sensor name is required.");
            if (string.IsNullOrWhiteSpace(sensor.Location)) errors.Add("Sensor location is required.");

            double[] numbers = { sensor.MinTemp, sensor.MaxTemp, sensor.WarningThreshold, sensor.CriticalThreshold };
            if (numbers.Any(n => double.IsNaN(n) || double.IsInfinity(n)))
            {
                errors.Add("Temperature limits and thresholds must be valid numbers.");
                return errors;
            }

            if (sensor.MinTemp >= sensor.MaxTemp)
                errors.Add("Minimum temperature must be lower than maximum temperature.");
            if (sensor.WarningThreshold >= sensor.CriticalThreshold)
                errors.Add("Warning threshold must be lower than critical threshold.");
            if (sensor.WarningThreshold < sensor.MinTemp || sensor.CriticalThreshold > sensor.MaxTemp)
                errors.Add("Threshold must lie within the sensor's temperature limits.");

            return errors;
        }

        public List<string> InitialiseSensor(Sensor? configuration)
        {
            var errors = ValidateConfiguration(configuration);

            if (errors.Count == 0)
            {
                var copy = configuration!.Clone();
                copy.IsRunning = false;

                lock (_registryLock)
                {
                    if (_sensors.ContainsKey(copy.Id))
                    {
                        errors.Add($"A sensor with ID {copy.Id} is already registered.");
                    }
                    else
                    {
                        _sensors[copy.Id] = new SensorState(copy);
                    }
                }
            }

            if (errors.Count > 0)
            {
                string id = configuration == null ? "?" : configuration.Id.ToString();
                _logger.Warning($"Sensor configuration rejected (ID {id}): {string.Join(";", errors)}");
            }
            else
            {
                _logger.Info($"Sensor {configuration!.Id} ({configuration.Name}) initialised.");
            }

            return errors;
        }

        public int InitialiseSensors(IEnumerable<Sensor> configurations)
        {
            int valid = 0;
            foreach (var configuration in configurations)
            {
                if (InitialiseSensor(configuration).Count == 0) valid++;
            }
            return valid;
        }

        private SensorState? GetState(int sensorId)
        {
            lock (_registryLock)
            {
                return _sensors.TryGetValue(sensorId, out var state) ? state : null;
            }
        }


        public IReadOnlyList<Sensor> GetSensors()
        {
            List<SensorState> states;
            lock (_registryLock)
            {
                states = _sensors.Values.ToList();
            }

            return states
                .Select(s => { lock (s.Gate) { return s.Config.Clone(); } })
                .OrderBy(s => s.Id)
                .ToList();
        }

        public bool IsRunning(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return false;

            lock (state.Gate)
            {
                return state.Config.IsRunning;
            }
        }


        public bool StartSensor(int sensorId)
        {
            if (IsShutDown) return false;

            var state = GetState(sensorId);
            if (state == null) return false;

            lock (state.Gate)
            {
                // stops a second start to avoid duplicate temp readings in the database
                if (state.Config.IsRunning) return false;

                state.Cts = new CancellationTokenSource();
                var token = state.Cts.Token;
                state.Config.IsRunning = true;
                state.Loop = Task.Run(() => RunLoop(sensorId, token));
            }

            _logger.Info($"Sensor {sensorId} started.");
            return true;
        }

        public int StartAllSensors()
        {
            int started = 0;
            // getsensors returns copies of the sensors rather than their real objects
            // avoids calling being able to change a sensor's settings
            foreach (var sensor in GetSensors())
            {
                if (StartSensor(sensor.Id)) started++;
            }
            return started;
        }

        public bool StopSensor(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return false;

            CancellationTokenSource? cts;
            Task? loop;

            lock (state.Gate)
            {
                if (!state.Config.IsRunning) return false;

                state.Config.IsRunning = false;
                cts = state.Cts;
                loop = state.Loop;
                state.Cts = null;
                state.Loop = null;
            }

            // placed outside the lock to avoid error with sensor state
            cts?.Cancel();
            try
            {
                loop?.Wait(TimeSpan.FromSeconds(5));
            }
            catch (AggregateException)
            {

            }
            cts?.Dispose();

            _logger.Info($"Sensor {sensorId} stopped.");
            return true;
        }

        public int StopAllSensors()
        {
            int stopped = 0;
            foreach (var sensor in GetSensors())
            {
                if (StopSensor(sensor.Id)) stopped++;
            }
            return stopped;
        }

        // loops once per running sensor
        // exceptions are caught after the delay so bad readings can't kill the sensor
        private async Task RunLoop(int sensorId, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    RunSingleCycle(sensorId);
                }
                catch (Exception ex)
                {
                    _logger.Error($"Sensor {sensorId} reading failed: {ex.Message}");
                }

                try
                {
                    await Task.Delay(_intervalMs, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        public SensorReading? SimulateData(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return null;

            lock (state.Gate)
            {
                return new SensorReading
                {
                    SensorId = state.Config.Id,
                    SensorName = state.Config.Name,
                    Location = state.Config.Location,
                    Temperature = _simulator.NextTemperature(sensorId),
                    Timestamp = DateTime.Now
                };
            }
        }

        public ProcessResult? RunSingleCycle(int sensorId)
        {
            var reading = SimulateData(sensorId);
            if (reading == null) return null;

            var result = ProcessReading(reading);
            ReadingGenerated?.Invoke(reading);
            return result;
        }

        public List<string> ValidateData(SensorReading? reading)
        {
            var errors = new List<string>();

            if (reading == null)
            {
                errors.Add("Reading is missing.");
                return errors;
            }

            if (reading.SensorId <= 0) errors.Add("Sensor ID is required.");
            if (string.IsNullOrWhiteSpace(reading.SensorName)) errors.Add("Sensor name is required.");
            if (string.IsNullOrWhiteSpace(reading.Location)) errors.Add("Location is required.");
            if (reading.Timestamp == default) errors.Add("Timestamp is required.");

            if (double.IsNaN(reading.Temperature) || double.IsInfinity(reading.Temperature))
            {
                errors.Add("Temperature must be a valid number.");
                return errors;
            }

            var state = GetState(reading.SensorId);
            if (state == null)
            {
                if (reading.SensorId > 0) errors.Add($"Sensor {reading.SensorId} is not registered.");
                return errors;
            }

            double min, max;
            lock (state.Gate)
            {
                min = state.Config.MinTemp;
                max = state.Config.MaxTemp;
            }

            if (reading.Temperature < min || reading.Temperature > max)
            {
                errors.Add($"Temperature {reading.Temperature:F2} is outside the sensor limits {{min:F1}} to {{max:F1}}.");
            }

            return errors;
        }

        public string CheckThreshold(SensorReading reading)
        {
            var state = GetState(reading.SensorId);
            if (state == null)
            {
                reading.ThresholdStatus = ReadingStatus.NotEvaluated;
                return reading.ThresholdStatus;
            }

            double warning, critical;
            lock (state.Gate)
            {
                warning = state.Config.WarningThreshold;
                critical = state.Config.CriticalThreshold;
            }

            string status = ReadingAnalyser.CheckThreshold(reading.Temperature, warning, critical);
            reading.ThresholdStatus = status;

            if (status != ReadingStatus.Normal)
            {
                string message = $"ALERT {status}: Sensor {reading.SensorId} ({reading.SensorName}) reads {reading.Temperature:F2} C";
                _logger.Warning(message);
                AlertRaised?.Invoke(message);
            }

            return status;
        }

        public bool RecordReading(SensorReading reading)
        {
            var state = GetState(reading.SensorId);
            if (state == null) return false;

            lock (state.Gate)
            {
                state.History.Add(reading.Temperature);
                if (state.History.Count > HistoryLimit)
                {
                    state.History.RemoveAt(0);
                }
            }

            return true;
        }

        public int GetHistoryCount(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return 0;

            lock (state.Gate)
            {
                return state.History.Count;
            }
        }

        public string DetectAnomaly(SensorReading reading)
        {
            var state = GetState(reading.SensorId);
            if (state == null)
            {
                reading.AnomalyStatus = ReadingStatus.NotEvaluated;
                return reading.AnomalyStatus;
            }

            List<double> previous;
            lock (state.Gate)
            {
                int skip = Math.Max(0, state.History.Count - ReadingAnalyser.WindowSize);
                previous = state.History.Skip(skip).ToList();
            }

            string status = ReadingAnalyser.DetectAnomaly(reading.Temperature, previous);
            reading.AnomalyStatus = status;

            if (status == ReadingStatus.Anomaly)
            {
                string message = $"ALERT Anomaly: Sensor {reading.SensorId} ({reading.SensorName}) reads " +
                    $"{reading.Temperature:F2} C, at least {ReadingAnalyser.AnomalyDifference:F0} C away from its recent readings";
                _logger.Warning(message);
                AlertRaised?.Invoke(message);
            }

            return status;
        }

        public double? SmoothData(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return null;

            lock (state.Gate)
            {
                return ReadingAnalyser.Smooth(state.History);
            }
        }

        public void LogData(SensorReading? reading, bool accepted, IEnumerable<string>? errors = null)
        {
            _logger.LogData(reading, accepted ? "Accepted" : "Rejected", errors);
        }

        public bool StoreData(SensorReading reading)
        {
            if (_repository == null)
            {
                throw new InvalidOperationException("No repository is configured, so readings cannot be stored.");
            }

            if (ValidateData(reading).Count > 0) return false;

            _repository.StoreData(reading);
            return true;
        }

        public List<SensorReading> RetrieveData(int? sensorId = null)
        {
            return _repository == null
                ? new List<SensorReading>()
                : _repository.RetrieveData(sensorId);
        }

        // validating is placed first to catch incorrect temperature readings
        // runs detectanomaly before recordreading so readings are never compared
        // with themselves
        public ProcessResult ProcessReading(SensorReading? reading)
        {
            var errors = ValidateData(reading);
            var state = reading == null ? null : GetState(reading.SensorId);

            if (reading == null || state == null || errors.Count > 0)
            {
                if (reading != null && state == null && errors.Count == 0)
                {
                    errors.Add($"Sensor {reading.SensorId} is not registered");
                }

                LogData(reading, false, errors);
                return new ProcessResult(false, errors, reading);
            }

            lock (state.Gate)
            {
                CheckThreshold(reading);
                DetectAnomaly(reading);

                if (_repository != null)
                {
                    StoreData(reading);
                }

                RecordReading(reading);
            }

            LogData(reading, true);
            return new ProcessResult(true, errors, reading);
        }

        public bool ResetSensor(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return false;

            StopSensor(sensorId);

            lock (state.Gate)
            {
                state.History.Clear();
            }
            _simulator.ClearControlledTemperatures(sensorId);

            _logger.Info($"Sensor {sensorId} reset: in-memory history cleared, stored readings kept.");
            return true;
        }

        public int ResetAllSensors()
        {
            int count = 0;
            foreach (var sensor in GetSensors())
            {
                if (ResetSensor(sensor.Id)) count++;
            }
            return count;
        }

        public bool DeleteSensor(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return false;

            StopSensor(sensorId);

            lock (_registryLock)
            {
                _sensors.Remove(sensorId);
            }
            _simulator.ClearControlledTemperatures(sensorId);

            _logger.Info($"Sensor {sensorId} deleted: stored readings kept.");
            SaveConfiguration();
            return true;
        }

        public void ExitApplication()
        {
            if (IsShutDown) return;

            int stopped = StopAllSensors();
            IsShutDown = true;

            _logger.Info($"Application shutting down: {stopped} running sensor(s) stopped, resources closed.");
        }

        public bool SaveConfiguration()
        {
            if (_configPath == null) return false;

            try
            {
                SensorConfigLoader.Save(_configPath, GetSensors());
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _logger.Error($"Could not save configuration: {ex.Message}");
                return false;
            }
        }

        public List<string> ConfigureThresholds(int sensorId, double warning, double critical)
        {
            var state = GetState(sensorId);
            if (state == null) return new List<string> { $"Sensor {sensorId} is not registered." };

            lock (state.Gate)
            {
                var candidate = state.Config.Clone();
                candidate.WarningThreshold = warning;
                candidate.CriticalThreshold = critical;

                var errors = ValidateConfiguration(candidate);
                if (errors.Count > 0) return errors;

                state.Config.WarningThreshold = warning;
                state.Config.CriticalThreshold = critical;
            }

            _logger.Info($"Sensor {sensorId} thresholds set to warning {warning:F1} C, critical {critical:F1} C.");
            SaveConfiguration();
            return new List<string>();
        }

        public SensorAnalysis? AnalyseSensor(int sensorId)
        {
            var state = GetState(sensorId);
            if (state == null) return null;

            var stored = RetrieveData(sensorId);
            var temperatures = stored.Select(r => r.Temperature).ToList();

            bool running;
            int inMemory;
            lock (state.Gate)
            {
                running = state.Config.IsRunning;
                inMemory = state.History.Count;
            }

            return new SensorAnalysis(
                state.Config.Id,
                state.Config.Name,
                state.Config.Location,
                running,
                stored.Count,
                inMemory,
                SmoothData(sensorId),
                temperatures.Count > 0 ? temperatures.Min() : null,
                temperatures.Count > 0 ? temperatures.Max() : null,
                temperatures.Count > 0 ? Math.Round(temperatures.Average(), 2) : null,
                stored.Count(r => r.ThresholdStatus == ReadingStatus.Warning),
                stored.Count(r => r.ThresholdStatus == ReadingStatus.Critical),
                stored.Count(r => r.AnomalyStatus == ReadingStatus.Anomaly));
        }

        public List<SensorAnalysis> AnalyseAllSensors()
        {
            var results = new List<SensorAnalysis>();
            foreach (var sensor in GetSensors())
            {
                var analysis = AnalyseSensor(sensor.Id);
                if (analysis != null) results.Add(analysis);
            }
            return results;
        }

        public bool QueueRandomAbnormalReading(int sensorId)
        {
            return QueueControlledReading(sensorId, _simulator.GenerateAbnormalTemperature());
        }

        public bool QueueControlledReading(int sensorId, double temperature)
        {
            if (GetState(sensorId) == null) return false;

            _simulator.QueueControlledTemperature(sensorId, temperature);
            return true;
        }
    }
}
