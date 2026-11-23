using A3_Temperature_Monitoring_System.Services;
using Xunit.Sdk;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SensorSimulatorTests
    {
        [Fact]
        public void NormalTemperatures_StayBetween22And24()
        {
            var simulator = new SensorSimulator(seed: 1);

            for (int i = 0; i < 2000; i++)
            {
                Assert.InRange(simulator.GenerateNormalTemperature(), 22.0, 24.0);
            }
        }

        [Fact]
        public void NormalTemperatures_ShowSmallVariation()
        {
            var simulator = new SensorSimulator(seed: 1);

            var readings = new List<double>();
            for (int i = 0; i < 200; i++)
            {
                readings.Add(simulator.GenerateNormalTemperature());
            }

            int distinctCount = readings.Distinct().Count();

            Assert.True(distinctCount > 10);
        }

        [Fact]
        public void AbnormalTemperatures_AreClearlyOutsideTheNormalBand()
        {
            var simulator = new SensorSimulator(seed: 1);

            for (int i = 0; i < 500; i++)
            {
                double t = simulator.GenerateAbnormalTemperature();
                Assert.True(t >= 35.0 || t <= 13.0, $"{t} should be clearly abnormal");
            }
        }

        [Fact]
        public void ControlledTemperatures_AreReturnedInOrder_ThenNormalResumes()
        {
            var simulator = new SensorSimulator(seed: 1);
            simulator.QueueControlledTemperature(1, 36.5);
            simulator.QueueControlledTemperature(1, 12.0);

            Assert.Equal(36.5, simulator.NextTemperature(1));
            Assert.Equal(12.0, simulator.NextTemperature(1));
            Assert.InRange(simulator.NextTemperature(1), 22.0, 24.0);
        }

        [Fact]
        public void ControlledTemperatures_AreSeparatePerSensor()
        {
            var simulator = new SensorSimulator(seed: 1);
            simulator.QueueControlledTemperature(1, 36.5);

            Assert.InRange(simulator.NextTemperature(2), 22.0, 24.0);
            Assert.Equal(36.5, simulator.NextTemperature(1));
        }

        [Fact]
        public void ClearControlledTemperatures_DropsQueuedValues()
        {
            var simulator = new SensorSimulator(seed: 1);
            simulator.QueueControlledTemperature(1, 36.5);

            simulator.ClearControlledTemperatures(1);

            Assert.InRange(simulator.NextTemperature(1), 22.0, 24.0);
        }

        [Fact]
        public void UnseededSimulator_StillWorks()
        {
            Assert.InRange(new SensorSimulator().GenerateNormalTemperature(), 22.0, 24.0);
        }
    }
}