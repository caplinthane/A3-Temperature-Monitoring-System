using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class ThresholdTests
    {
        private readonly SensorManager _manager = new SensorManager();
        private readonly List<string> _alerts = new List<string>();

        public ThresholdTests()
        {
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
            _manager.AlertRaised += _alerts.Add;
        }

        private static SensorReading MakeReading(int sensorId, double temperature) => new SensorReading
        {
            SensorId = sensorId,
            SensorName = "Sensor-" + sensorId,
            Location = "Test Room",
            Temperature = temperature,
            Timestamp = DateTime.Now
        };

        [Theory]
        [InlineData(23.9, ReadingStatus.Normal)]
        [InlineData(27.99, ReadingStatus.Normal)]
        [InlineData(28.0, ReadingStatus.Warning)]
        [InlineData(31.99, ReadingStatus.Warning)]
        [InlineData(32.0, ReadingStatus.Critical)]
        [InlineData(40.0, ReadingStatus.Critical)]
        public void CheckThreshold_AssignsTheCorrectStatus(double temperature, string expected)
        {
            var reading = MakeReading(1, temperature);

            string status = _manager.CheckThreshold(reading);

            Assert.Equal(expected, status);
            Assert.Equal(expected, reading.ThresholdStatus);
        }

        [Fact]
        public void EachSensorUsesItsOwnThresholds()
        {
            _manager.InitialiseSensor(new Sensor
            {
                Id = 2,
                Name = "Sensor-2",
                Location = "Test Room",
                MinTemp = 10,
                MaxTemp = 40,
                WarningThreshold = 20,
                CriticalThreshold = 25
            });

            Assert.Equal(ReadingStatus.Normal, _manager.CheckThreshold(MakeReading(1, 24)));
            Assert.Equal(ReadingStatus.Warning, _manager.CheckThreshold(MakeReading(2, 24)));
            Assert.Equal(ReadingStatus.Critical, _manager.CheckThreshold(MakeReading(2, 25)));
        }

        [Fact]
        public void WarningAndCriticalReadings_RaiseAlerts()
        {
            _manager.CheckThreshold(MakeReading(1, 29));
            _manager.CheckThreshold(MakeReading(1, 33));

            Assert.Equal(2, _alerts.Count);
            Assert.Contains("ALERT Warning", _alerts[0]);
            Assert.Contains("ALERT Critical", _alerts[1]);
        }

        [Fact]
        public void AlertMessage_NamesTheSensorAndTemperature()
        {
            _manager.CheckThreshold(MakeReading(1, 33.5));

            Assert.Contains("Sensor 1", _alerts[0]);
            Assert.Contains("Sensor-1", _alerts[0]);
            Assert.Contains("33.5", _alerts[0]);
        }

        [Fact]
        public void NormalReading_RaisesNoAlert()
        {
            _manager.CheckThreshold(MakeReading(1, 23));

            Assert.Empty(_alerts);
        }

        [Fact]
        public void UnregisteredSensor_IsNotEvaluated_AndRaisesNoAlert()
        {
            var reading = MakeReading(99, 35);

            string status = _manager.CheckThreshold(reading);

            Assert.Equal(ReadingStatus.NotEvaluated, status);
            Assert.Equal(ReadingStatus.NotEvaluated, reading.ThresholdStatus);
            Assert.Empty(_alerts);
        }

        [Fact]
        public void ControlledAbnormalReading_IsCritical()
        {
            _manager.QueueControlledReading(1, 36.0);
            var reading = _manager.SimulateData(1)!;

            Assert.Equal(ReadingStatus.Critical, _manager.CheckThreshold(reading));
            Assert.Single(_alerts);
        }

        [Fact]
        public void NormalSimulatedReadings_AreNormal()
        {
            for (int i = 0; i < 50; i++)
            {
                var reading = _manager.SimulateData(1)!;
                Assert.Equal(ReadingStatus.Normal, _manager.CheckThreshold(reading));
            }

            Assert.Empty(_alerts);
        }

        [Theory]
        [InlineData(20, 25, 19.9, ReadingStatus.Normal)]
        [InlineData(20, 25, 20.0, ReadingStatus.Warning)]
        [InlineData(20, 25, 24.9, ReadingStatus.Warning)]
        [InlineData(20, 25, 25.0, ReadingStatus.Critical)]
        public void Analyser_AppliesTheThresholdRule(double warning, double critical, double temperature, string expected)
        {
            Assert.Equal(expected, ReadingAnalyser.CheckThreshold(temperature, warning, critical));
        }
    }
}