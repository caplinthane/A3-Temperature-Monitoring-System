using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class ReadingValidationTests
    {
        private readonly SensorManager _manager = new SensorManager();

        public ReadingValidationTests()
        {
            _manager.InitialiseSensor(new Sensor { Id = 1, Name = "Sensor-1", Location = "Test Room", MinTemp = 10, MaxTemp = 40 });
        }

        private static SensorReading MakeReading(int sensorId, double temperature) => new SensorReading
        {
            SensorId = sensorId,
            SensorName = "Sensor-" + sensorId,
            Location = "Test Room",
            Temperature = temperature,
            Timestamp = DateTime.Now
        };

        [Fact]
        public void ValidReading_HasNoErrors()
        {
            Assert.Empty(_manager.ValidateData(MakeReading(1, 23)));
        }

        [Theory]
        [InlineData(10.0)]
        [InlineData(40.0)]
        [InlineData(10.01)]
        [InlineData(39.99)]
        public void TemperatureOnOrInsideTheLimits_IsValid(double temperature)
        {
            Assert.Empty(_manager.ValidateData(MakeReading(1, temperature)));
        }

        [Theory]
        [InlineData(9.99)]
        [InlineData(40.01)]
        [InlineData(-300)]
        [InlineData(1000)]
        public void TemperatureOutsideTheLimits_IsInvalid(double temperature)
        {
            var errors = _manager.ValidateData(MakeReading(1, temperature));

            Assert.Contains(errors, e => e.Contains("outside"));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void NonNumericTemperature_IsInvalid(double temperature)
        {
            var errors = _manager.ValidateData(MakeReading(1, temperature));

            Assert.Contains(errors, e => e.Contains("valid number"));
        }

        [Fact]
        public void MissingFields_AreAllReported()
        {
            var reading = new SensorReading { SensorId = 0, SensorName = "", Location = "", Temperature = 23 };

            var errors = _manager.ValidateData(reading);

            Assert.Contains(errors, e => e.Contains("Sensor ID"));
            Assert.Contains(errors, e => e.Contains("name"));
            Assert.Contains(errors, e => e.Contains("Location"));
            Assert.Contains(errors, e => e.Contains("Timestamp"));
        }

        [Fact]
        public void NullReading_IsInvalid()
        {
            Assert.NotEmpty(_manager.ValidateData(null));
        }

        [Fact]
        public void ReadingFromUnregisteredSensor_IsInvalid()
        {
            var errors = _manager.ValidateData(MakeReading(42, 23));

            Assert.Contains(errors, e => e.Contains("not registered"));
        }

        [Fact]
        public void EachSensorIsCheckedAgainstItsOwnLimit()
        {
            _manager.InitialiseSensor(new Sensor { Id = 2, Name = "Sensor-2", Location = "Test Room", MinTemp = 0, MaxTemp = 100, WarningThreshold = 80, CriticalThreshold = 90 });

            Assert.NotEmpty(_manager.ValidateData(MakeReading(1, 50)));
            Assert.Empty(_manager.ValidateData(MakeReading(2, 50)));
        }

        [Fact]
        public void ValidateData_DoesNotChangeTheReading()
        {
            var reading = MakeReading(1, 99);

            _manager.ValidateData(reading);

            Assert.Equal(99, reading.Temperature);
        }
    }
}