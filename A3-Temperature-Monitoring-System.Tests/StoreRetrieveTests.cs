using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class StoreRetrieveTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _dbPath;
        private readonly ReadingRepository _repository;
        private readonly AppLogger _logger;
        private readonly SensorManager _manager;

        public StoreRetrieveTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "a3-storeretrieve-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _dbPath = Path.Combine(_dir, "test.db");

            _repository = new ReadingRepository(_dbPath);
            _logger = new AppLogger();
            _manager = new SensorManager(new SensorSimulator(seed: 7), intervalMs: 10, logger: _logger, repository: _repository);

            AddSensors(_manager, 1, 2);
        }

        public void Dispose()
        {
            _manager.StopAllSensors();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private static void AddSensors(SensorManager manager, params int[] ids)
        {
            foreach (int id in ids)
            {
                Assert.Empty(manager.InitialiseSensor(new Sensor
                {
                    Id = id,
                    Name = "Sensor-" + id,
                    Location = "Test Room",
                    MinTemp = 10,
                    MaxTemp = 40,
                    WarningThreshold = 28,
                    CriticalThreshold = 32
                }));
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

        private ProcessResult Feed(int sensorId, params double[] temperatures)
        {
            ProcessResult? last = null;
            foreach (double t in temperatures)
            {
                last = _manager.ProcessReading(MakeReading(sensorId, t));
            }
            return last!;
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
        public void ValidReading_IsAcceptedStoredRecordedAndLogged()
        {
            var result = Feed(1, 23.5);

            Assert.True(result.Accepted);
            Assert.Empty(result.Errors);
            Assert.Single(_manager.RetrieveData(1));
            Assert.Equal(1, _manager.GetHistoryCount(1));
            Assert.Contains(_logger.Entries, e => e.Contains("Reading Accepted") && e.Contains("23.50 C"));
        }

        [Fact]
        public void StoredReading_HasEveryRequiredField()
        {
            Feed(1, 23.5);

            var stored = _manager.RetrieveData(1)[0];

            Assert.Equal(1, stored.SensorId);
            Assert.Equal("Sensor-1", stored.SensorName);
            Assert.Equal("Test Room", stored.Location);
            Assert.Equal(23.5, stored.Temperature);
            Assert.True(Math.Abs((DateTime.Now - stored.Timestamp).TotalSeconds) < 10);
            Assert.Equal(ReadingStatus.Normal, stored.ThresholdStatus);
            Assert.Equal(ReadingStatus.NotEvaluated, stored.AnomalyStatus);
        }

        [Fact]
        public void ThresholdAndAnomalyStatus_AreStoredWithTheReading()
        {
            Feed(1, 23, 23, 23, 23, 23, 33);

            var last = _manager.RetrieveData(1).Last();

            Assert.Equal(33, last.Temperature);
            Assert.Equal(ReadingStatus.Critical, last.ThresholdStatus);
            Assert.Equal(ReadingStatus.Anomaly, last.AnomalyStatus);
        }

        [Fact]
        public void WarningReading_IsStoredAsWarning()
        {
            Feed(1, 29);

            Assert.Equal(ReadingStatus.Warning, _manager.RetrieveData(1)[0].ThresholdStatus);
        }

        [Theory]
        [InlineData(9.99)]
        [InlineData(40.01)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void InvalidTemperature_IsRejected_NotStored_NotRecorded_AndLogged(double temperature)
        {
            var result = Feed(1, temperature);

            Assert.False(result.Accepted);
            Assert.NotEmpty(result.Errors);
            Assert.Empty(_manager.RetrieveData());
            Assert.Equal(0, _manager.GetHistoryCount(1));
            Assert.Contains(_logger.Entries, e => e.Contains("[WARN]") && e.Contains("Reading Rejected"));
        }

        [Fact]
        public void RejectedReading_LogsItsValidationErrors()
        {
            Feed(1, 85);

            Assert.Contains(_logger.Entries, e => e.Contains("Reading Rejected") && e.Contains("outside the sensor limits"));
        }

        [Fact]
        public void NullReading_IsRejectedWithoutCrashing()
        {
            var result = _manager.ProcessReading(null);

            Assert.False(result.Accepted);
            Assert.Empty(_manager.RetrieveData());
            Assert.Contains(_logger.Entries, e => e.Contains("Reading Rejected") && e.Contains("<no reading>"));
        }

        [Fact]
        public void ReadingFromUnregisteredSensor_IsRejected()
        {
            var result = _manager.ProcessReading(MakeReading(99, 23));

            Assert.False(result.Accepted);
            Assert.Contains(result.Errors, e => e.Contains("not registered"));
            Assert.Empty(_manager.RetrieveData());
        }

        [Fact]
        public void RejectedReadings_DoNotDisturbTheAnomalyHistory()
        {
            Feed(1, 23, 23, 23, 23, 23);
            Feed(1, 99);

            var result = Feed(1, 23.5);

            Assert.Equal(ReadingStatus.Normal, result.Reading!.AnomalyStatus);
            Assert.Equal(6, _manager.GetHistoryCount(1));
        }

        [Fact]
        public void RejectedReadings_AreNotIncludedInSmoothing()
        {
            Feed(1, 22, 99, 24);

            Assert.Equal(23.0, _manager.SmoothData(1));
        }

        [Fact]
        public void StoreData_ValidReading_IsStored()
        {
            Assert.True(_manager.StoreData(MakeReading(1, 23)));

            Assert.Single(_manager.RetrieveData(1));
        }

        [Fact]
        public void StoreData_InvalidReading_ReturnsFalse_AndStoresNothing()
        {
            Assert.False(_manager.StoreData(MakeReading(1, 500)));

            Assert.Empty(_manager.RetrieveData());
        }

        [Fact]
        public void StoreData_WithoutARepository_Throws()
        {
            var memoryOnly = new SensorManager();
            AddSensors(memoryOnly, 1);

            Assert.Throws<InvalidOperationException>(() => memoryOnly.StoreData(MakeReading(1, 23)));
        }

        [Fact]
        public void RetrieveData_ForOneSensor_ReturnsOnlyThatSensor()
        {
            Feed(1, 23, 24);
            Feed(2, 25);

            var readings = _manager.RetrieveData(1);

            Assert.Equal(2, readings.Count);
            Assert.All(readings, r => Assert.Equal(1, r.SensorId));
        }

        [Fact]
        public void RetrieveData_ForAllSensors_ReturnsEverything()
        {
            Feed(1, 23, 24);
            Feed(2, 25);

            Assert.Equal(3, _manager.RetrieveData().Count);
        }

        [Fact]
        public void RetrieveData_UnknownSensor_ReturnsAnEmptyList()
        {
            Feed(1, 23);

            Assert.Empty(_manager.RetrieveData(404));
        }

        [Fact]
        public void RetrieveData_WithoutARepository_ReturnsAnEmptyList()
        {
            Assert.Empty(new SensorManager().RetrieveData());
        }

        [Fact]
        public void StoredReadingsAndStatuses_SurviveARestart()
        {
            Feed(1, 23, 23, 23, 23, 23, 33);

            var restarted = new SensorManager(repository: new ReadingRepository(_dbPath));
            var stored = restarted.RetrieveData(1);

            Assert.Equal(6, stored.Count);
            Assert.Equal(ReadingStatus.Critical, stored.Last().ThresholdStatus);
            Assert.Equal(ReadingStatus.Anomaly, stored.Last().AnomalyStatus);
        }

        [Fact]
        public void InMemoryHistory_IsNotRestoredAfterARestart()
        {
            Feed(1, 23, 23, 23);

            var restarted = new SensorManager(repository: new ReadingRepository(_dbPath));
            AddSensors(restarted, 1);

            Assert.Equal(0, restarted.GetHistoryCount(1));
            Assert.Null(restarted.SmoothData(1));
        }

        [Fact]
        public void RunningSensor_StoresItsReadings()
        {
            _manager.StartSensor(1);

            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count >= 3), "A running sensor should store readings");
            _manager.StopSensor(1);

            Assert.All(_manager.RetrieveData(1), r => Assert.InRange(r.Temperature, 22.0, 24.0));
        }

        [Fact]
        public void StoppedSensor_KeepsItsStoredData_AndStopsScoring()
        {
            _manager.StartSensor(1);
            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count >= 2));

            _manager.StopSensor(1);
            int stored = _manager.RetrieveData(1).Count;
            Thread.Sleep(100);

            Assert.True(stored >= 2);
            Assert.Equal(stored, _manager.RetrieveData(1).Count);
        }

        [Fact]
        public void RestartedSensor_ContinuesStoringAfterItsEarlierData()
        {
            _manager.StartSensor(1);
            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count >= 1));
            _manager.StopSensor(1);
            int before = _manager.RetrieveData(1).Count;

            _manager.StartSensor(1);

            Assert.True(WaitFor(() => _manager.RetrieveData(1).Count > before));
        }

        [Fact]
        public void SeveralSensorsRunningTogether_EachStoreTheirOwnReadings()
        {
            AddSensors(_manager, 3, 4);
            _manager.StartAllSensors();

            Assert.True(WaitFor(() => Enumerable.Range(1, 4).All(id => _manager.RetrieveData(id).Count >= 3)));
            _manager.StopAllSensors();

            foreach (int id in Enumerable.Range(1, 4))
            {
                Assert.All(_manager.RetrieveData(id), r => Assert.Equal(id, r.SensorId));
            }
        }

        [Fact]
        public void NormalSimulagtedReadings_AreNormalWithNoAnomalies()
        {
            for (int i = 0; i < 20; i++)
            {
                var result = _manager.RunSingleCycle(1)!;

                Assert.True(result.Accepted);
                Assert.Equal(ReadingStatus.Normal, result.Reading!.ThresholdStatus);
                Assert.NotEqual(ReadingStatus.Anomaly, result.Reading.AnomalyStatus);
            }
        }

        [Fact]
        public void RunSingleCycle_UnknownSensor_ReturnsNull()
        {
            Assert.Null(_manager.RunSingleCycle(99));
        }

        [Fact]
        public void ControlledHighReading_IsStoredAsCriticalAnomaly_AndLogged()
        {
            for (int i = 0; i < 5; i++)
            {
                _manager.QueueControlledReading(1, 23.0);
                _manager.RunSingleCycle(1);
            }

            _manager.QueueControlledReading(1, 36.0);
            var result = _manager.RunSingleCycle(1)!;

            Assert.True(result.Accepted);
            var stored = _manager.RetrieveData(1).Last();
            Assert.Equal(36.0, stored.Temperature);
            Assert.Equal(ReadingStatus.Critical, stored.ThresholdStatus);
            Assert.Equal(ReadingStatus.Anomaly, stored.AnomalyStatus);
            Assert.Contains(_logger.Entries, e => e.Contains("ALERT Critical"));
            Assert.Contains(_logger.Entries, e => e.Contains("ALERT Anomaly"));
        }

        [Fact]
        public void ControlledReadingOutsideTheSensorLimits_IsRejectedAndNotStored()
        {
            _manager.QueueControlledReading(1, 85.0);

            var result = _manager.RunSingleCycle(1)!;

            Assert.False(result.Accepted);
            Assert.Empty(_manager.RetrieveData(1));
        }

        [Fact]
        public void AbnormalReadingOnOneSensor_DoesNotAffectAnotherSensor()
        {
            for (int i = 0; i < 5; i++)
            {
                _manager.QueueControlledReading(1, 23.0);
                _manager.RunSingleCycle(1);
                _manager.QueueControlledReading(2, 23.0);
                _manager.RunSingleCycle(2);
            }

            _manager.QueueControlledReading(1, 36.0);
            _manager.RunSingleCycle(1);
            var other = _manager.RunSingleCycle(2)!;

            Assert.Equal(ReadingStatus.Normal, other.Reading!.ThresholdStatus);
            Assert.Equal(ReadingStatus.Normal, other.Reading.AnomalyStatus);
        }
    }
}