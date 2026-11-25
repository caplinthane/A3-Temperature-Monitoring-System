using A3_Temperature_Monitoring_System.Data;
using A3_Temperature_Monitoring_System.Models;
using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class ConsoleMenuTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _configPath;
        private readonly SensorManager _manager;

        public ConsoleMenuTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "a3-menu" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _configPath = Path.Combine(_dir, "sensors.json");

            _manager = new SensorManager(
                new SensorSimulator(seed: 9), intervalMs: 10,
                repository: new ReadingRepository(Path.Combine(_dir, "test.db")),
                configPath: _configPath);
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
                Assert.Empty(_manager.InitialiseSensor(new Sensor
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

        private void Feed(int sensorId, params double[] temperatures)
        {
            foreach (double t in temperatures)
            {
                _manager.ProcessReading(new SensorReading
                {
                    SensorId = sensorId,
                    SensorName = "Sensor-" + sensorId,
                    Location = "Test Room",
                    Temperature = t,
                    Timestamp = DateTime.Now
                });
            }
        }

        private string RunMenu(params string[] inputLines)
        {
            var input = new StringReader(string.Join(Environment.NewLine, inputLines) + Environment.NewLine);
            var output = new StringWriter();

            new ConsoleMenu(_manager, input, output).Run();

            return output.ToString();
        }

        [Fact]
        public void Exit_StopsAllSensorsAndShutsDown()
        {
            AddSensors(1, 2);
            _manager.StartAllSensors();

            string output = RunMenu("0");

            Assert.Contains("Goodbye", output);
            Assert.True(_manager.IsShutDown);
            Assert.All(_manager.GetSensors(), s => Assert.False(s.IsRunning));
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("1.5")]
        [InlineData("999999999999999999999")]
        public void NonNumericMenuInput_IsHandledWithoutCrashing(string bad)
        {
            string output = RunMenu(bad, "0");

            Assert.Contains("Invalid input", output);
            Assert.Contains("Goodbye", output);
        }

        [Theory]
        [InlineData("-1")]
        [InlineData("12")]
        [InlineData("99")]
        public void OutOfRangeMenuChpice_IsHandledWithoutCrashing(string bad)
        {
            string output = RunMenu(bad, "0");

            Assert.Contains("Invalid option", output);
            Assert.Contains("Goodbye", output);
        }

        [Fact]
        public void EndOfInput_ExitsSafely()
        {
            AddSensors(1);
            _manager.StartSensor(1);

            RunMenu();

            Assert.True(_manager.IsShutDown);
            Assert.False(_manager.IsRunning(1));
        }

        [Fact]
        public void InvalidSensorId_IsReported_AndTheMenuContinues()
        {
            AddSensors(1);

            string output = RunMenu("1", "abc", "1", "0", "3", "-4", "0");

            Assert.Equal(3, output.Split("Invalid sensor ID").Length - 1);
            Assert.Contains("Goodbye", output);
        }

        [Fact]
        public void StartAndStopSensor_ThroughTheMenu()
        {
            AddSensors(1);

            string output = RunMenu("1", "1", "3", "1", "0");

            Assert.Contains("Sensor 1 started", output);
            Assert.Contains("Sensor 1 stopped", output);
        }

        [Fact]
        public void StartAllAndStopAll_ThroughTheMenu()
        {
            AddSensors(1, 2);

            string output = RunMenu("2", "4", "0");

            Assert.Contains("Started 2 sensor(s)", output);
            Assert.Contains("Stopped 2 sensor(s)", output);
        }

        [Fact]
        public void StartingAnUnknownSensor_IsReported()
        {
            Assert.Contains("could not be started", RunMenu("1", "55", "0"));
        }

        [Fact]
        public void StoppingASensorThatIsNotRunning_IsReported()
        {
            AddSensors(1);

            Assert.Contains("not running or does not exist", RunMenu("3", "1", "0"));
        }

        [Fact]
        public void ViewReadings_ShowsStoredReadings_ForOneAndAllSensors()
        {
            AddSensors(1, 2);
            Feed(1, 23.45);
            Feed(2, 24.55);

            string output = RunMenu("5", "1", "5", "0", "0");

            Assert.Contains("23.45", output);
            Assert.Contains("24.55", output);
        }

        [Fact]
        public void ViewReadings_WorksForADeletedSensor()
        {
            AddSensors(1);
            Feed(1, 23.45);
            _manager.DeleteSensor(1);

            Assert.Contains("23.45", RunMenu("5", "1", "0"));
        }

        [Fact]
        public void ViewReadings_WithNoData_SaysSo()
        {
            AddSensors(1);

            Assert.Contains("No stored readings", RunMenu("5", "1", "0"));
        }

        [Fact]
        public void ViewReadings_InvalidId_IsReported()
        {
            Assert.Contains("Invalid sensor ID", RunMenu("5", "abc", "0"));
        }

        [Fact]
        public void ViewReadings_ShowsOnlyTheLatestTwenty()
        {
            AddSensors(1);
            for (int i = 0; i < 30; i++) Feed(1, 23);

            Assert.Contains("latest 20 of 30", RunMenu("5", "1", "0"));
        }

        [Fact]
        public void Analyse_ShowsStatistics_ForOneAndAllSensors()
        {
            AddSensors(1, 2);
            Feed(1, 22, 24);
            Feed(2, 29);

            string output = RunMenu("6", "1", "6", "0", "0");

            Assert.Contains("Smoothed (latest 5): 23.00", output);
            Assert.Contains("Warnings: 1", output);
        }

        [Fact]
        public void Analyse_UnknownSensor_SaysThereIsNothingToAnalyse()
        {
            Assert.Contains("No sensors to analyse", RunMenu("6", "77", "0"));
        }

        [Fact]
        public void ConfigureThresholds_ThroughTheMenu_UpdatesAndSaves()
        {
            AddSensors(1);

            string output = RunMenu("7", "1", "20", "25", "0");

            Assert.Contains("thresholds updated and saved", output);
            Assert.Equal(20, _manager.GetSensors()[0].WarningThreshold);
            Assert.Equal(25, SensorConfigLoader.Load(_configPath).Sensors[0].CriticalThreshold);
        }

        [Fact]
        public void ConfigureThresholds_ForAllSensors()
        {
            AddSensors(1, 2);

            RunMenu("7", "0", "20", "25", "0");

            Assert.All(_manager.GetSensors(), s => Assert.Equal(25, s.CriticalThreshold));
        }

        [Fact]
        public void ConfigureThresholds_InvalidValues_AreRefused()
        {
            AddSensors(1);

            string output = RunMenu("7", "1", "30", "20", "0");

            Assert.Contains("not changed", output);
            Assert.Equal(28, _manager.GetSensors()[0].WarningThreshold);
        }

        [Theory]
        [InlineData("hot", "30")]
        [InlineData("20", "cold")]
        public void ConfigureThresholds_NonNumericInput_IsRefused(string warning, string critical)
        {
            AddSensors(1);

            Assert.Contains("Invalid number", RunMenu("7", "1", warning, critical, "0"));
        }

        [Fact]
        public void ResetSensor_ThroughtheMenu_KeepsStoredReadings()
        {
            AddSensors(1);
            Feed(1, 23, 24);

            string output = RunMenu("8", "1", "0");

            Assert.Contains("Stored readings were kept", output);
            Assert.Equal(0, _manager.GetHistoryCount(1));
            Assert.Equal(2, _manager.RetrieveData(1).Count);
        }

        [Fact]
        public void ResetAll_ThroughTheMenu()
        {
            AddSensors(1, 2);

            Assert.Contains("Reset 2 sensor(s)", RunMenu("8", "0", "0"));
        }

        [Fact]
        public void ResetUnknownSensor_IsReported()
        {
            Assert.Contains("does not exist", RunMenu("8", "5", "0"));
        }

        [Fact]
        public void DeleteSensor_RequiresConfirmation()
        {
            AddSensors(1);

            string output = RunMenu("9", "1", "n", "0");

            Assert.Contains("Delete cancelled", output);
            Assert.Single(_manager.GetSensors());
        }

        [Fact]
        public void DeleteSensor_WithConfirmation_RemovesItButKeepsItsReadings()
        {
            AddSensors(1);
            Feed(1, 23);

            string output = RunMenu("9", "1", "y", "0");

            Assert.Contains("Sensor 1 deleted", output);
            Assert.Empty(_manager.GetSensors());
            Assert.Single(_manager.RetrieveData(1));
        }

        [Fact]
        public void DeleteSensor_ZeroIsNotAllowed()
        {
            AddSensors(1);

            string output = RunMenu("9", "0", "0");

            Assert.Contains("Invalid sensor ID", output);
            Assert.Single(_manager.GetSensors());
        }

        [Fact]
        public void DeleteUnknownSensor_IsReported()
        {
            Assert.Contains("does not exist", RunMenu("9", "8", "y", "0"));
        }

        [Fact]
        public void InjectAbnormalReading_WithATemperature_IsQueued()
        {
            AddSensors(1);

            string output = RunMenu("10", "1", "37.5", "0");

            Assert.Contains("queued", output);
            Assert.Equal(37.5, _manager.SimulateData(1)!.Temperature);
        }

        [Fact]
        public void InjectAbnormalReading_Blank_QueuesARandomAbnormalValue()
        {
            AddSensors(1);

            RunMenu("10", "1", "", "0");

            double t = _manager.SimulateData(1)!.Temperature;
            Assert.True(t >= 35.0 || t <= 13.0);
        }

        [Fact]
        public void InjectAbnormalReading_InvalidTemperature_IsRefused()
        {
            AddSensors(1);

            Assert.Contains("Invalid temperature", RunMenu("10", "1", "warm", "0"));
        }

        [Fact]
        public void InjectAbnormalReading_UnknownSensor_IsReported()
        {
            Assert.Contains("does not exist", RunMenu("10", "9", "30", "0"));
        }

        [Fact]
        public void ListSensors_ShowsNamesAndState()
        {
            AddSensors(1);
            _manager.StartSensor(1);

            string output = RunMenu("11", "0");

            Assert.Contains("Sensor-1", output);
            Assert.Contains("running", output);
        }

        [Fact]
        public void ListSensors_WhenNoneAreRegistered()
        {
            Assert.Contains("No sensors are registered", RunMenu("11", "0"));
        }

    }
}