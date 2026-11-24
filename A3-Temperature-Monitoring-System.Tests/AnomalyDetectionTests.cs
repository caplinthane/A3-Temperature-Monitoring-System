using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class AnomalyDetectionTests
    {
        private readonly SensorManager _manager = new SensorManager();
        private readonly List<string> _alerts = new List<string>();

        public AnomalyDetectionTests()
        {
            foreach (int id in new[] { 1, 2 })
            {
                _manager.InitialiseSensor(new Sensor { Id = id, Name = "Sensor-" + id, Location = "Test Room" });
            }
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

        private SensorReading Feed(int sensorId, params double[] temperatures)
        {
            SensorReading? last = null;
            foreach (double t in temperatures)
            {
                last = MakeReading(sensorId, t);
                _manager.DetectAnomaly(last);
                _manager.RecordReading(last);
            }
            return last!;
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(4)]
        public void FewerThanFivePreviousReadings_IsNotEvaluated(int previousCount)
        {
            for (int i = 0; i < previousCount; i++) Feed(1, 23);

            var reading = Feed(1, 38);

            Assert.Equal(ReadingStatus.NotEvaluated, reading.AnomalyStatus);
            Assert.Empty(_alerts);
        }

        [Fact]
        public void ExactlyFivePreviousReadings_AreEnoughToEvaluate()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Normal, Feed(1, 23.5).AnomalyStatus);
        }

        [Fact]
        public void SmallChange_IsNormal()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Normal, Feed(1, 24).AnomalyStatus);
        }

        [Fact]
        public void DifferenceOfExactlyThreeDegrees_IsAnAnomaly()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Anomaly, Feed(1, 26).AnomalyStatus);
        }

        [Fact]
        public void DifferenceJustUnderThreeDegrees_IsNormal()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Normal, Feed(1, 25.9).AnomalyStatus);
        }

        [Fact]
        public void DropOfThreeDegrees_IsAlsoAnAnomaly()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Anomaly, Feed(1, 20).AnomalyStatus);
        }

        [Fact]
        public void OnlyTheLatestFivePreviousReadingsAreUsed()
        {
            Feed(1, 30, 30, 30, 30, 30);
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.Normal, Feed(1, 23.5).AnomalyStatus);
        }

        [Fact]
        public void AnomalyIsDetectedPerSensor_NotAcrossSensors()
        {
            Feed(1, 23, 23, 23, 23, 23);

            Assert.Equal(ReadingStatus.NotEvaluated, Feed(2, 30).AnomalyStatus);
            Assert.Equal(ReadingStatus.Anomaly, Feed(1, 30).AnomalyStatus);
        }

        [Fact]
        public void Anomaly_RaisesAnAlert()
        {
            Feed(1, 23, 23, 23, 23, 23, 30);

            Assert.Single(_alerts);
            Assert.Contains("ALERT Anomaly", _alerts[0]);
            Assert.Contains("Sensor-1", _alerts[0]);
        }

        [Fact]
        public void NormalReadings_RaiseNoAlert()
        {
            Feed(1, 23, 23, 23, 23, 23, 23.4, 22.8);

            Assert.Empty(_alerts);
        }

        [Fact]
        public void UnregisteredSensor_IsNotEvaluated()
        {
            var reading = MakeReading(99, 30);

            Assert.Equal(ReadingStatus.NotEvaluated, _manager.DetectAnomaly(reading));
            Assert.Equal(ReadingStatus.NotEvaluated, reading.AnomalyStatus);
        }

        [Fact]
        public void RecordReading_UnregisteredSensor_ReturnsFalse()
        {
            Assert.False(_manager.RecordReading(MakeReading(99, 23)));
        }

        [Fact]
        public void History_IsKeptSeparatelyForEachSensor()
        {
            Feed(1, 23, 23, 23);
            Feed(2, 25);

            Assert.Equal(3, _manager.GetHistoryCount(1));
            Assert.Equal(1, _manager.GetHistoryCount(2));
            Assert.Equal(0, _manager.GetHistoryCount(99));
        }

        [Fact]
        public void History_StaysBounded()
        {
            for (int i = 0; i < SensorManager.HistoryLimit + 20; i++) Feed(1, 23);

            Assert.Equal(SensorManager.HistoryLimit, _manager.GetHistoryCount(1));
        }

        [Fact]
        public void ControlledAbnormalReading_IsAnAnomalyAfterWarmUp()
        {
            for (int i = 0; i < 5; i++)
            {
                _manager.QueueControlledReading(1, 23.0);
                var warm = _manager.SimulateData(1)!;
                _manager.DetectAnomaly(warm);
                _manager.RecordReading(warm);
            }

            _manager.QueueControlledReading(1, 36.0);
            var abnormal = _manager.SimulateData(1)!;

            Assert.Equal(ReadingStatus.Anomaly, _manager.DetectAnomaly(abnormal));
            Assert.Equal(ReadingStatus.Critical, _manager.CheckThreshold(abnormal));
        }

        [Fact]
        public void Analyser_NeedsFivePreviousReadings()
        {
            Assert.Equal(ReadingStatus.NotEvaluated, ReadingAnalyser.DetectAnomaly(30, new List<double> { 23, 23, 23, 23 }));
            Assert.Equal(ReadingStatus.Anomaly, ReadingAnalyser.DetectAnomaly(30, new List<double> { 23, 23, 23, 23, 23 }));
        }

        [Fact]
        public void Analyser_ComparesWithTheAverageOfTheFive()
        {
            var previous = new List<double> { 20, 22, 24, 26, 28 };

            Assert.Equal(ReadingStatus.Normal, ReadingAnalyser.DetectAnomaly(26.9, previous));
            Assert.Equal(ReadingStatus.Anomaly, ReadingAnalyser.DetectAnomaly(27.0, previous));
        }
    }

}