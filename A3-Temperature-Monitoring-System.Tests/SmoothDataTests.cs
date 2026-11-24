using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SmoothingTests
    {
        private readonly SensorManager _manager = new SensorManager();

        public SmoothingTests()
        {
            foreach (int id in new[] { 1, 2 })
            {
                _manager.InitialiseSensor(new Sensor { Id = id, Name = "Sensor-" + id, Location = "Test Room" });
            }
        }

        private void Record(int sensorId, params double[] temperatures)
        {
            foreach (double t in temperatures)
            {
                _manager.RecordReading(new SensorReading
                {
                    SensorId = sensorId,
                    SensorName = "Sensor-" + sensorId,
                    Location = "Test Room",
                    Temperature = t,
                    Timestamp = DateTime.Now
                });
            }
        }

        [Fact]
        public void NoReadings_ReturnsNull()
        {
            Assert.Null(_manager.SmoothData(1));
        }

        [Fact]
        public void UnknownSensor_ReturnsNull()
        {
            Assert.Null(_manager.SmoothData(99));
        }

        [Fact]
        public void OneReading_ReturnsThatReading()
        {
            Record(1, 23.4);

            Assert.Equal(23.4, _manager.SmoothData(1));
        }

        [Fact]
        public void FewerThanFiveReadings_AveragesAllOfThem()
        {
            Record(1, 22, 24, 26);

            Assert.Equal(24.0, _manager.SmoothData(1));
        }

        [Fact]
        public void ExactlyFiveReadings_AveragesAllFive()
        {
            Record(1, 20, 21, 22, 23, 24);

            Assert.Equal(22.0, _manager.SmoothData(1));
        }

        [Fact]
        public void MoreThanFiveReadings_AveragesOnlyTheLatestFive()
        {
            Record(1, 10, 10, 20, 21, 22, 23, 24);

            Assert.Equal(22.0, _manager.SmoothData(1));
        }

        [Fact]
        public void SmoothedValue_ChangesAsNewReadingsArrive()
        {
            Record(1, 20, 20, 20, 20, 20);
            Assert.Equal(20.0, _manager.SmoothData(1));

            Record(1, 25);

            Assert.Equal(21.0, _manager.SmoothData(1));
        }

        [Fact]
        public void Result_IsRoundedToTwoDecimalPlaces()
        {
            Record(1, 22, 22, 23);

            Assert.Equal(22.33, _manager.SmoothData(1));
        }

        [Fact]
        public void EachSensorIsSmoothedFromItsOwnHistory()
        {
            Record(1, 20, 20, 20);
            Record(2, 30);

            Assert.Equal(20.0, _manager.SmoothData(1));
            Assert.Equal(30.0, _manager.SmoothData(2));
        }

        [Fact]
        public void Analyser_ReturnsNullForNoReadings()
        {
            Assert.Null(ReadingAnalyser.Smooth(new List<double>()));
        }

        [Theory]
        [InlineData(1, 22.0)]
        [InlineData(3, 23.0)]
        [InlineData(5, 24.0)]
        [InlineData(8, 27.0)]
        public void Analyser_UsesAtMostTheLatestFive(int count, double expected)
        {
            var readings = Enumerable.Range(0, count).Select(i => 22.0 + i).ToList();

            Assert.Equal(expected, ReadingAnalyser.Smooth(readings));
        }
    }
}