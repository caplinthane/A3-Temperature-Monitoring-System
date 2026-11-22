using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SensorConfigurationTests
    {
        private readonly SensorManager _manager = new SensorManager();

        private static Sensor MakeSensor(int id = 1) => new Sensor
        {
            Id = id,
            Name = "Sensor-" + id,
            Location = "Test Room",
            MinTemp = 10,
            MaxTemp = 40,
            WarningThreshold = 28,
            CriticalThreshold = 32
        };

        [Fact]
        public void ValidConfiguration_IsAccepted()
        {
            var errors = _manager.InitialiseSensor(MakeSensor(1));

            Assert.Empty(errors);
            Assert.Single(_manager.GetSensors());
        }

        [Fact]
        public void NullConfiguration_IsRejected()
        {
            var errors = _manager.InitialiseSensor(null);

            Assert.NotEmpty(errors);
            Assert.Empty(_manager.GetSensors());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void NonPositiveId_IsRejected(int id)
        {
            var sensor = MakeSensor(1);
            sensor.Id = id;

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("ID"));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void MissingName_IsRejected(string name)
        {
            var sensor = MakeSensor(1);
            sensor.Name = name;

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("name"));
        }

        [Fact]
        public void MissingLocation_IsRejected()
        {
            var sensor = MakeSensor(1);
            sensor.Location = "";

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("location"));
        }

        [Fact]
        public void MinNotBelowMax_IsRejected()
        {
            var sensor = MakeSensor(1);
            sensor.MinTemp = 40;
            sensor.MaxTemp = 40;

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("Minimum"));
        }

        [Fact]
        public void WarningNotBelowCritical_IsRejected()
        {
            var sensor = MakeSensor(1);
            sensor.WarningThreshold = 32;
            sensor.CriticalThreshold = 32;

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("Warning threshold"));
        }

        [Fact]
        public void ThresholdsOutsideLimits_AreRejected()
        {
            var sensor = MakeSensor(1);
            sensor.CriticalThreshold = 50;

            Assert.Contains(_manager.InitialiseSensor(sensor), e => e.Contains("within"));
        }

        [Fact]
        public void NaNValues_AreRejected()
        {
            var sensor = MakeSensor(1);
            sensor.WarningThreshold = double.NaN;

            Assert.NotEmpty(_manager.InitialiseSensor(sensor));
        }

        [Fact]
        public void DuplicateId_IsRejected()
        {
            _manager.InitialiseSensor(MakeSensor(1));

            var errors = _manager.InitialiseSensor(MakeSensor(1));

            Assert.Contains(errors, e => e.Contains("already registered"));
            Assert.Single(_manager.GetSensors());
        }

        [Fact]
        public void InvalidSensor_DoesNotPreventValidSensorsFromLoading()
        {
            var invalid = MakeSensor(2);
            invalid.Name = "";

            int valid = _manager.InitialiseSensors(new[] { MakeSensor(1), invalid, MakeSensor(3) });

            Assert.Equal(2, valid);
            Assert.Equal(new[] { 1, 3 }, _manager.GetSensors().Select(s => s.Id).ToArray());
        }

        [Fact]
        public void ConfigurationIsCopied_SoLaterChangesDoNotLeakIn()
        {
            var sensor = MakeSensor(1);
            _manager.InitialiseSensor(sensor);

            sensor.Name = "Changed";

            Assert.Equal("Sensor-1", _manager.GetSensors()[0].Name);
        }

        [Fact]
        public void GetSensors_ReturnSensorsOrderedById()
        {
            _manager.InitialiseSensors(new[] { MakeSensor(3), MakeSensor(1), MakeSensor(2) });

            Assert.Equal(new[] { 1, 2, 3 }, _manager.GetSensors().Select(s => s.Id).ToArray());
        }


    }
}