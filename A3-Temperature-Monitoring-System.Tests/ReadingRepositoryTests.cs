using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;
using Microsoft.Data.Sqlite;


namespace A3_Temperature_Monitoring_System.Tests
{
    public class ReadingRepositoryTests : IDisposable
    {
        private readonly string _dbPath;
        private readonly ReadingRepository _repo;

        public ReadingRepositoryTests()
        {
            // Makes a new db file so tests don't affect readings
            _dbPath = Path.Combine(Path.GetTempPath(), "test-" + Guid.NewGuid().ToString("N") + ".db");
            _repo = new ReadingRepository(_dbPath);
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private static SensorReading MakeReading(int sensorId, double temperature) => new SensorReading
        {
            SensorId = sensorId,
            SensorName = "Sensor-" + sensorId,
            Location = "Test Room",
            Temperature = temperature,
            Timestamp = DateTime.Now,
            ThresholdStatus = "Normal",
            AnomalyStatus = "NotEvaluated"
        };

        [Fact]
        public void StoreData_ThenRetrieveData_ReturnsTheSameValues()
        {
            var reading = MakeReading(1, 23.45);
            reading.ThresholdStatus = "Warning";
            reading.AnomalyStatus = "Anomaly";

            _repo.StoreData(reading);
            var stored = Assert.Single(_repo.RetrieveData(1));

            Assert.True(stored.Id > 0);
            Assert.Equal(1, stored.SensorId);
            Assert.Equal("Sensor-1", stored.SensorName);
            Assert.Equal("Test Room", stored.Location);
            Assert.Equal(23, 45, stored.Temperature);
            Assert.Equal("Warning", stored.ThresholdStatus);
            Assert.Equal("Anomaly", stored.AnomalyStatus);
        }

        [Fact]
        public void RetrieveData_ForOneSensor_ReturnsOnlyThatSensor()
        {
            _repo.StoreData(MakeReading(1, 23));
            _repo.StoreData(MakeReading(2, 24));
            _repo.StoreData(MakeReading(1, 25));

            var readings = _repo.RetrieveData(1);

            Assert.Equal(2, readings.Count);
            Assert.All(readings, r => Assert.Equal(1, r.SensorId));
        }

        [Fact]
        public void RetrieveData_WithNoSensorId_ReturnsAllSensors()
        {
            _repo.StoreData(MakeReading(1, 23));
            _repo.StoreData(MakeReading(2, 24));
            _repo.StoreData(MakeReading(3, 25));

            Assert.Equal(3, _repo.RetrieveData().Count);
        }

        [Fact]
        public void RetrieveData_ForUnknownSensor_ReturnsEmptyList()
        {
            _repo.StoreData(MakeReading(1, 23));

            Assert.Empty(_repo.RetrieveData(404));
        }

        [Fact]
        public void RetrieveData_OnEmptyDatabase_ReturnsEmptyList()
        {
            Assert.Empty(_repo.RetrieveData());
        }

        [Fact]
        public void Readings_PersistWhenTheRepositoryIsCreatedAgain()
        {
            _repo.StoreData(MakeReading(1, 23.1));
            _repo.StoreData(MakeReading(1, 33.3));

            var restarted = new ReadingRepository(_dbPath);
            var readings = restarted.RetrieveData(1);

            Assert.Equal(2, readings.Count);
            Assert.Equal(33.3, readings[1].Temperature);
        }
    }
}
