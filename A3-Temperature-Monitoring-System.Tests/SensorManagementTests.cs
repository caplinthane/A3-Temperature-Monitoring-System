using System.Collections.Concurrent;
using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SensorManagementTests : IDisposable
    {
        private readonly SensorManager _manager = new SensorManager(new SensorSimulator(seed: 42), intervalMs: 10);
        private readonly ConcurrentBag<SensorReading> _readings = new ConcurrentBag<SensorReading>();

        public SensorManagementTests()
        {
            _manager.ReadingGenerated += _readings.Add;
        }

        public void Dispose()
        {
            _manager.StopAllSensors();
        }

        private static Sensor MakeSensor(int id) => new Sensor
        {
            Id = id,
            Name = "Sensor-" + id,
            Location = "Test Room"
        };

        private void AddSensors(params int[] ids)
        {
            foreach (int id in ids)
            {
                Assert.Empty(_manager.InitialiseSensor(MakeSensor(id)));
            }
        }

        private int CountFor(int sensorId) => _readings.Count(r => r.SensorId == sensorId);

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
        public void StartSensor_StartsTheSensorAndItProducesReadings()
        {
            AddSensors(1);

            Assert.True(_manager.StartSensor(1));

            Assert.True(_manager.IsRunning(1));
            Assert.True(WaitFor(() => CountFor(1) >= 3), "Expected the running sensor to produce readings");
        }

        [Fact]
        public void StartSensor_WhenAlreadyRunning_DoesNotStartADuplicateLoop()
        {
            AddSensors(1);

            Assert.True(_manager.StartSensor(1));
            Assert.False(_manager.StartSensor(1));
            Assert.True(_manager.IsRunning(1));
        }

        [Fact]
        public void StartingOneSensor_DoesNotStartTheOthers()
        {
            AddSensors(1, 2);

            _manager.StartSensor(1);

            Assert.False(_manager.IsRunning(2));
        }

        [Fact]
        public void StartAllSensors_StartsEverySensor()
        {
            AddSensors(1, 2, 3);

            Assert.Equal(3, _manager.StartAllSensors());

            Assert.All(_manager.GetSensors(), s => Assert.True(s.IsRunning));
        }

        [Fact]
        public void StartAllSensors_SkipsSensorsThatAreAlreadyRunning()
        {
            AddSensors(1, 2, 3);
            _manager.StartSensor(2);

            Assert.Equal(2, _manager.StartAllSensors());
        }

        [Fact]
        public void StartAllSensors_WithNoSensors_StartsNothing()
        {
            Assert.Equal(0, _manager.StartAllSensors());
        }

        [Fact]
        public void StopSensor_StopsOnlyThatSensor()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();

            Assert.True(_manager.StopSensor(1));

            Assert.False(_manager.IsRunning(1));
            Assert.True(_manager.IsRunning(2));
        }

        [Fact]
        public void StopSensor_NotRunningOrUnknown_ReturnsFalse()
        {
            AddSensors(1);

            Assert.False(_manager.StopSensor(1));
            Assert.False(_manager.StopSensor(99));
        }

        [Fact]
        public void StopSensor_StopsProducingReadings()
        {
            AddSensors(1);
            _manager.StartSensor(1);
            Assert.True(WaitFor(() => CountFor(1) >= 2));

            _manager.StopSensor(1);
            int countAfterStop = CountFor(1);
            Thread.Sleep(100);

            Assert.Equal(countAfterStop, CountFor(1));
        }

        [Fact]
        public void StoppingOneSensor_DoesNotStopTheOthersProducingReadings()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();
            Assert.True(WaitFor(() => CountFor(1) >= 1 && CountFor(2) >= 1));

            _manager.StopSensor(1);
            int before = CountFor(2);

            Assert.True(WaitFor(() => CountFor(2) > before), "Sensor 2 should keep producing readings.");
        }

        [Fact]
        public void StoppedSensor_CanBeRestarted()
        {
            AddSensors(1);
            _manager.StartSensor(1);
            Assert.True(WaitFor(() => CountFor(1) >= 1));
            _manager.StopSensor(1);
            int before = CountFor(1);

            Assert.True(_manager.StartSensor(1));

            Assert.True(WaitFor(() => CountFor(1) > before));
        }

        [Fact]
        public void StopAllSensors_StopsEverySensor()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();

            Assert.Equal(2, _manager.StopAllSensors());

            Assert.All(_manager.GetSensors(), s => Assert.False(s.IsRunning));
        }

        [Fact]
        public void StopAllSensors_WhenNothingIsRunning_StopsNothing()
        {
            AddSensors(1, 2);

            Assert.Equal(0, _manager.StopAllSensors());
        }

        [Fact]
        public void StopAllSensors_KeepsTheRegisteredSensors()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();

            _manager.StopAllSensors();

            Assert.Equal(2, _manager.GetSensors().Count);
        }

        [Fact]
        public void SimulateData_IncludesIdentityLocationTemperatureAndTimestamp()
        {
            AddSensors(1);

            var reading = _manager.SimulateData(1);

            Assert.NotNull(reading);
            Assert.Equal(1, reading!.SensorId);
            Assert.Equal("Sensor-1", reading.SensorName);
            Assert.Equal("Test Room", reading.Location);
            Assert.InRange(reading.Temperature, 22.0, 24.0);
            Assert.True(Math.Abs((DateTime.Now - reading.Timestamp).TotalSeconds) < 5);
        }

        [Fact]
        public void SimulateData_UnknownSensor_ReturnsNull()
        {
            Assert.Null(_manager.SimulateData(99));
            Assert.Null(_manager.RunSingleCycle(99));
        }

        [Fact]
        public void SimulateData_UsesQueuedControlledTemperature()
        {
            AddSensors(1);
            Assert.True(_manager.QueueControlledReading(1, 37.5));

            Assert.Equal(37.5, _manager.SimulateData(1)!.Temperature);
            Assert.InRange(_manager.SimulateData(1)!.Temperature, 22.0, 24.0);
        }

        [Fact]
        public void QueueControlledReading_UnknownSensor_ReturnsFalse()
        {
            Assert.False(_manager.QueueControlledReading(99, 30));
        }

        [Fact]
        public void ReadingsFromARunningSensor_BelongToThatSensor()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();
            Assert.True(WaitFor(() => CountFor(1) >= 2 && CountFor(2) >= 2));
            _manager.StopAllSensors();

            Assert.All(_readings.Where(r => r.SensorId == 1), r => Assert.Equal("Sensor-1", r.SensorName));
            Assert.All(_readings.Where(r => r.SensorId == 2), r => Assert.Equal("Sensor-2", r.SensorName));
        }
    }
}