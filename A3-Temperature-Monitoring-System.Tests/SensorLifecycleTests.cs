using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SensorLifecycleTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _dbPath;
        private readonly string _configPath;
        private readonly AppLogger _logger;
        private readonly SensorManager _manager;

        public SensorLifecycleTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "a3-life-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _dbPath = Path.Combine(_dir, "test.db");
            _configPath = Path.Combine(_dir, "sensors.json");

            _logger = new AppLogger();
            _manager = new SensorManager(
                new SensorSimulator(seed: 3), intervalMs: 10, logger: _logger,
                repository: new ReadingRepository(_dbPath), configPath: _configPath);
        }

        public void Dispose()
        {
            _manager.StopAllSensors();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private void AddSensors(params int[] ids)
        {
            foreach (int id in ids)
            {
                Assert.Empty(_manager.InitialiseSensor(new Sensor { Id = id, Name = "Sensor-" + id, Location = "Test Room" }));
            }
        }

        private static SensorReading MakeReading(int sensorId, double temperature) => new SensorReading
        {
            SensorId = sensorId,
            SensorName = "Sensor-" + sensorId,
            Location = "Test Room",
            Temperature = temperature,
            Timestamp = DateTime.Now
        };

        private void Feed(int sensorId, params double[] temperatures)
        {
            foreach (double t in temperatures) _manager.ProcessReading(MakeReading(sensorId, t));
        }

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
        public void StartAndStop_AreLogged()
        {
            AddSensors(1);

            _manager.StartSensor(1);
            _manager.StopSensor(1);

            Assert.Contains(_logger.Entries, e => e.Contains("Sensor 1 started"));
            Assert.Contains(_logger.Entries, e => e.Contains("Sensor 1 stopped"));
        }

        [Fact]
        public void ResetSensor_StopsTheSensor_ClearsHistory_KeepsConfigurationAndStoredReadings()
        {
            AddSensors(1);
            Feed(1, 23, 24, 25);
            _manager.StartSensor(1);

            Assert.True(_manager.ResetSensor(1));

            Assert.False(_manager.IsRunning(1));
            Assert.Equal(0, _manager.GetHistoryCount(1));
            Assert.Null(_manager.SmoothData(1));
            Assert.Single(_manager.GetSensors());
            Assert.Equal("Sensor-1", _manager.GetSensors()[0].Name);
            Assert.True(_manager.RetrieveData(1).Count >= 3);
        }

        [Fact]
        public void ResetSensor_DoesNotAffectOtherSensors()
        {
            AddSensors(1, 2);
            Feed(1, 23, 23);
            Feed(2, 23, 23, 23);
            _manager.StartSensor(2);

            _manager.ResetSensor(1);

            Assert.True(_manager.IsRunning(2));
            Assert.True(_manager.GetHistoryCount(2) >= 3);
            Assert.Equal(0, _manager.GetHistoryCount(1));
        }

        [Fact]
        public void ResetSensor_UnknownSensor_ReturnsFalse()
        {
            Assert.False(_manager.ResetSensor(99));
        }

        [Fact]
        public void ResetSensor_AnomalyDetectionStartsAgainFromScratch()
        {
            AddSensors(1);
            Feed(1, 23, 23, 23, 23, 23);
            _manager.ResetSensor(1);

            var result = _manager.ProcessReading(MakeReading(1, 36));

            Assert.Equal(ReadingStatus.NotEvaluated, result.Reading!.AnomalyStatus);
        }

        [Fact]
        public void ResetSensor_DropsQueuedControlledReadings()
        {
            AddSensors(1);
            _manager.QueueControlledReading(1, 37.5);

            _manager.ResetSensor(1);

            Assert.InRange(_manager.SimulateData(1)!.Temperature, 22.0, 24.0);
        }

        [Fact]
        public void ResetSensor_SensorCanBeStartedAgain()
        {
            AddSensors(1);
            _manager.StartSensor(1);
            _manager.ResetSensor(1);

            Assert.True(_manager.StartSensor(1));
        }

        [Fact]
        public void ResetSensor_IsLogged()
        {
            AddSensors(1);

            _manager.ResetSensor(1);

            Assert.Contains(_logger.Entries, e => e.Contains("Sensor 1 reset"));
        }

        [Fact]
        public void ResetAllSensors_ResetsEverySensor()
        {
            AddSensors(1, 2);
            Feed(1, 23);
            Feed(2, 23);
            _manager.StartAllSensors();

            Assert.Equal(2, _manager.ResetAllSensors());

            Assert.All(_manager.GetSensors(), s => Assert.False(s.IsRunning));
            Assert.Equal(0, _manager.GetHistoryCount(1));
            Assert.Equal(0, _manager.GetHistoryCount(2));
            Assert.Equal(2, _manager.GetSensors().Count);
        }


        [Fact]
        public void DeleteSensor_StopsAndRemovesTheSensor_ButKeepsItsReadings()
        {
            AddSensors(1);
            Feed(1, 23, 24);
            _manager.StartSensor(1);

            Assert.True(_manager.DeleteSensor(1));

            Assert.Empty(_manager.GetSensors());
            Assert.False(_manager.IsRunning(1));
            Assert.False(_manager.StartSensor(1));
            Assert.True(_manager.RetrieveData(1).Count >= 2);
        }

        [Fact]
        public void DeleteSensor_DoesNotAffectOtherSensors()
        {
            AddSensors(1, 2);
            Feed(2, 23);
            _manager.StartSensor(2);

            _manager.DeleteSensor(1);

            Assert.True(_manager.IsRunning(2));
            Assert.Equal(2, _manager.GetSensors().Single().Id);
            Assert.True(_manager.GetHistoryCount(2) > 0);
        }

        [Fact]
        public void DeleteSensor_UnknownSensor_ReturnsFalse()
        {
            Assert.False(_manager.DeleteSensor(99));
        }

        [Fact]
        public void DeleteSensor_ReadingsOfDeletedSensorAreStillInTheAllSensorsResults()
        {
            AddSensors(1, 2);
            Feed(1, 23);
            Feed(2, 23);

            _manager.DeleteSensor(1);

            var all = _manager.RetrieveData();
            Assert.Contains(all, r => r.SensorId == 1);
            Assert.Contains(all, r => r.SensorId == 2);
        }

        [Fact]
        public void DeleteSensor_IsRemovedFromTheSavedConfiguration()
        {
            AddSensors(1, 2);

            _manager.DeleteSensor(1);

            var saved = SensorConfigLoader.Load(_configPath);
            Assert.Equal(2, saved.Sensors.Single().Id);
        }

        [Fact]
        public void DeleteSensor_ReadingsSurviveARestart()
        {
            AddSensors(1);
            Feed(1, 23, 24);
            _manager.DeleteSensor(1);

            var restarted = new SensorManager(repository: new ReadingRepository(_dbPath));

            Assert.Equal(2, restarted.RetrieveData(1).Count);
            Assert.Empty(restarted.GetSensors());
        }

        [Fact]
        public void DeleteSensor_IdCanBeRegisteredAgain()
        {
            AddSensors(1);
            _manager.DeleteSensor(1);

            Assert.Empty(_manager.InitialiseSensor(new Sensor { Id = 1, Name = "New", Location = "Room" }));
        }

        [Fact]
        public void DeleteSensor_IsLogged()
        {
            AddSensors(1);

            _manager.DeleteSensor(1);

            Assert.Contains(_logger.Entries, e => e.Contains("Sensor 1 deleted"));
        }

        [Fact]
        public void DeleteSensor_WorksOnASensorThatIsNotRunning()
        {
            AddSensors(1);

            Assert.True(_manager.DeleteSensor(1));
            Assert.Empty(_manager.GetSensors());
        }


        [Fact]
        public void ExitApplication_StopsEveryRunningSensor_AndLogsTheShutdown()
        {
            AddSensors(1, 2, 3);
            _manager.StartAllSensors();

            _manager.ExitApplication();

            Assert.True(_manager.IsShutDown);
            Assert.All(_manager.GetSensors(), s => Assert.False(s.IsRunning));
            Assert.Contains(_logger.Entries, e => e.Contains("shutting down") && e.Contains("3 running"));
        }

        [Fact]
        public void ExitApplication_WithNothingRunning_LogsZero()
        {
            AddSensors(1);

            _manager.ExitApplication();

            Assert.Contains(_logger.Entries, e => e.Contains("0 running"));
        }

        [Fact]
        public void ExitApplication_KeepsStoredData()
        {
            AddSensors(1);
            Feed(1, 23, 24);

            _manager.ExitApplication();

            Assert.Equal(2, _manager.RetrieveData(1).Count);
        }

        [Fact]
        public void ExitApplication_StopsReadingsBeingStored()
        {
            AddSensors(1);
            _manager.StartSensor(1);
            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count >= 2));

            _manager.ExitApplication();
            int stored = _manager.RetrieveData(1).Count;
            Thread.Sleep(100);

            Assert.Equal(stored, _manager.RetrieveData(1).Count);
        }

        [Fact]
        public void ExitApplication_CanBeCalledTwiceSafely()
        {
            AddSensors(1);

            _manager.ExitApplication();
            _manager.ExitApplication();

            Assert.Single(_logger.Entries, e => e.Contains("shutting down"));
        }

        [Fact]
        public void AfterExit_SensorsCannotBeStarted()
        {
            AddSensors(1, 2);
            _manager.ExitApplication();

            Assert.False(_manager.StartSensor(1));
            Assert.Equal(0, _manager.StartAllSensors());
        }

        [Fact]
        public void ExitApplication_LeavesTheDatabaseFileFree()
        {
            AddSensors(1);
            _manager.StartAllSensors();
            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count >= 1));

            _manager.ExitApplication();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

            File.Delete(_dbPath);
            Assert.False(File.Exists(_dbPath));
        }

        [Fact]
        public void SaveConfiguration_WritesTheCurrentSensors()
        {
            AddSensors(1, 2);

            Assert.True(_manager.SaveConfiguration());

            Assert.Equal(2, SensorConfigLoader.Load(_configPath).Sensors.Count);
        }

        [Fact]
        public void SaveConfiguration_WithoutAConfigPath_ReturnsFalse()
        {
            Assert.False(new SensorManager().SaveConfiguration());
        }
    }
}

