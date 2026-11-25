using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class LoggingTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _logPath;
        private readonly AppLogger _logger;
        private readonly SensorManager _manager;

        public LoggingTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "a3-log-" + Guid.NewGuid().ToString("N"));
            _logPath = Path.Combine(_dir, "logs", "test.log");
            _logger = new AppLogger(_logPath);
            _manager = new SensorManager(new SensorSimulator(seed: 1), intervalMs: 10, logger: _logger);

            _manager.InitialiseSensor(new Sensor
            {
                Id = 1,
                Name = "Sensor-1",
                Location = "Test Room",
                MinTemp = 10,
                MaxTemp = 40,
                WarningThreshold = 28,
                CriticalThreshold = 32
            });
        }

        public void Dispose()
        {
            _manager.StopAllSensors();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private static SensorReading MakeReading(double temperature, string status = ReadingStatus.Normal, string anomaly = ReadingStatus.NotEvaluated) => new SensorReading
        {
            SensorId = 1,
            SensorName = "Sensor-1",
            Location = "Test Room",
            Temperature = temperature,
            Timestamp = DateTime.Now,
            ThresholdStatus = status,
            AnomalyStatus = anomaly
        };

        private static bool WaitFor(Func<bool> condition, int timeoutMs = 5000)
        {
            var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < end)
            {
                if (condition()) return true;
                Thread.Sleep(10);
            }
            return condition();
        }

        [Fact]
        public void Logger_CreatesTheLogFolderAndWritesEntries()
        {
            _logger.Info("hello");

            Assert.True(File.Exists(_logPath));
            Assert.Contains("[INFO] hello", File.ReadAllText(_logPath));
        }

        [Fact]
        public void Logger_LevelsAreShownInTheEntry()
        {
            _logger.Info("a");
            _logger.Warning("b");
            _logger.Error("c");

            var entries = _logger.Entries;
            Assert.Contains(entries, e => e.Contains("[INFO] a"));
            Assert.Contains(entries, e => e.Contains("[WARN] b"));
            Assert.Contains(entries, e => e.Contains("[ERROR]"));
        }

        [Fact]
        public void Logger_AppendsRatherThanOverwrites()
        {
            _logger.Info("first");
            new AppLogger(_logPath).Info("second");

            string text = File.ReadAllText(_logPath);
            Assert.Contains("first", text);
            Assert.Contains("second", text);
        }

        [Fact]
        public void Logger_WithoutAFile_StillKeepsEntriesInMemory()
        {
            var logger = new AppLogger();

            logger.Warning("hello");

            Assert.Contains(logger.Entries, e => e.Contains("[WARN] hello"));
            Assert.Null(logger.FilePath);
        }

        [Fact]
        public void Logger_KeepsOnlyTheMostRecentEntriesInMemory()
        {
            for (int i = 0; i < 1100; i++) _logger.Info("entry " + i);

            Assert.Equal(1000, _logger.Entries.Count);
            Assert.Contains(_logger.Entries, e => e.Contains("entry 1099"));
            Assert.DoesNotContain(_logger.Entries, e => e.EndsWith("entry 0"));
        }

        [Fact]
        public void Logger_WhenTheFileCannotBeWritten_DoesNotCrash()
        {
            var logger = new AppLogger(_dir);

            logger.Info("this must not throw");

            Assert.Single(logger.Entries);
        }

        [Fact]
        public void LogData_Accepted_ShowsReadingAndStatuses()
        {
            _manager.LogData(MakeReading(29.5, ReadingStatus.Warning, ReadingStatus.Anomaly), accepted: true);

            Assert.Contains(_logger.Entries, e =>
                e.Contains("[INFO]") && e.Contains("Reading Accepted") &&
                e.Contains("Sensor 1 (Sensor-1) @ Test Room") && e.Contains("29.50 C") &&
                e.Contains("Threshold=Warning") && e.Contains("Anomaly=Anomaly"));
        }

        [Fact]
        public void LogData_Rejected_ShowsEveryValidationError()
        {
            var errors = new[] { "Temperature 99.0 is outside the sensor limits", "Location is required." };

            _manager.LogData(MakeReading(99), accepted: false, errors);

            Assert.Contains(_logger.Entries, e =>
                e.Contains("[WARN]") && e.Contains("Reading Rejected") &&
                e.Contains("outside the sensor limits") && e.Contains("Location is required."));
        }

        [Fact]
        public void LogData_NullReading_DoesNotThrow()
        {
            _manager.LogData(null, accepted: false, new[] { "Reading is missing." });
        }

        [Fact]
        public void LogData_WritesToTheFile()
        {
            _manager.LogData(MakeReading(23), accepted: true);

            Assert.Contains("Reading Accepted", File.ReadAllText(_logPath));
        }

        [Fact]
        public void WarningAndCriticalReadings_AreLoggedAsAlerts()
        {
            _manager.CheckThreshold(MakeReading(29));
            _manager.CheckThreshold(MakeReading(33));

            Assert.Contains(_logger.Entries, e => e.Contains("[WARN]") && e.Contains("ALERT Warning"));
            Assert.Contains(_logger.Entries, e => e.Contains("[WARN]") && e.Contains("ALERT Critical"));
        }

        [Fact]
        public void NormalReading_IsNotLoggedAsAnAlert()
        {
            _manager.CheckThreshold(MakeReading(23));

            Assert.DoesNotContain(_logger.Entries, e => e.Contains("ALERT"));
        }

        [Fact]
        public void Anomaly_IsLoggedAsAnAlert()
        {
            for (int i = 0; i < 5; i++) _manager.RecordReading(MakeReading(23));

            _manager.DetectAnomaly(MakeReading(30));

            Assert.Contains(_logger.Entries, e => e.Contains("ALERT Anomaly") && e.Contains("Sensor-1"));
        }

        [Fact]
        public void NotEvaluatedAnomaly_IsNotLogged()
        {
            _manager.DetectAnomaly(MakeReading(38));

            Assert.DoesNotContain(_logger.Entries, e => e.Contains("ALERT"));
        }

        [Fact]
        public void InitialisedSensor_IsLogged()
        {
            Assert.Contains(_logger.Entries, e => e.Contains("Sensor 1 (Sensor-1) initialised."));
        }

        [Fact]
        public void RejectedConfiguration_IsLoggedWithTheReasons()
        {
            _manager.InitialiseSensor(new Sensor { Id = 7, Name = "", Location = "Room" });

            Assert.Contains(_logger.Entries, e =>
                e.Contains("[WARN]") && e.Contains("configuration rejected") && e.Contains("ID 7") && e.Contains("name"));
        }

        [Fact]
        public void Manager_ExposesItsLogger()
        {
            Assert.Same(_logger, _manager.Logger);
        }

        [Fact]
        public void ManagerWithoutALogger_StillWorks()
        {
            var manager = new SensorManager();

            manager.InitialiseSensor(new Sensor { Id = 1, Name = "S", Location = "L" });

            Assert.Contains(manager.Logger.Entries, e => e.Contains("initialised"));
        }

        [Fact]
        public void FailingReadingCycle_IsLogged_AndTheSensorKeepsRunning()
        {
            int calls = 0;
            _manager.ReadingGenerated += _ =>
            {
                calls++;
                throw new InvalidOperationException("boom");
            };

            _manager.StartSensor(1);

            Assert.True(WaitFor(() => calls >= 3), "The loop should keep going after an error");
            Assert.True(_manager.IsRunning(1));
            Assert.Contains(_logger.Entries, e => e.Contains("[ERROR]") && e.Contains("boom"));
        }
    }
}
