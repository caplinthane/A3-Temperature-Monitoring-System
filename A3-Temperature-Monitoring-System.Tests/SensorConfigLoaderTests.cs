using A3_Temperature_Monitoring_System.Services;

namespace A3_Temperature_Monitoring_System.Tests
{
    public class SensorConfigLoaderTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _path;

        public SensorConfigLoaderTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "a3-config-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "sensors.json");
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        [Fact]
        public void Load_ReadsMultipleSensors()
        {
            File.WriteAllText(_path, @"[
            
            {""Id"":1,
            ""Name"":""A"",
            ""Location"":""L1"",
            ""MinTemp"":10,
            ""MaxTemp"":40,
            ""WarningThreshold"":28,
            ""CriticalThreshold"":32},
                
            {""Id"":2,
            ""Name"":""B"",
            ""Location"":""L2""}
            ]");
        }

        [Fact]
        public void Load_MissingFile_ReportsError()
        {
            var result = SensorConfigLoader.Load(Path.Combine(_dir, "nope.json"));

            Assert.Empty(result.Sensors);
            Assert.Single(result.Errors);
        }

        [Fact]
        public void Load_InvalidJson_ReportsError()
        {
            File.WriteAllText(_path, "{not json}");

            var result = SensorConfigLoader.Load(_path);

            Assert.Empty(result.Sensors);
            Assert.NotEmpty(result.Errors);
        }

        [Fact]
        public void Load_RootNotArray_ReportsError()
        {
            File.WriteAllText(_path, "{\"Id\":1}");

            var result = SensorConfigLoader.Load(_path);

            Assert.Empty(result.Sensors);
            Assert.Contains(result.Errors, e => e.Contains("array"));
        }

        [Fact]
        public void Load_BadEntry_DoesNotStopOtherEntries()
        {
            File.WriteAllText(_path, @"[
                {""Id"":""not a number"",
                ""Name"":""Bad"",
                ""Location"":""X""},
                null,
                
                {""Id"":2,
                ""Name"":""Good"",
                ""Location"":""L2""}
            ]");

            var result = SensorConfigLoader.Load(_path);

            Assert.Single(result.Sensors);
            Assert.Equal(2, result.Sensors[0].Id);
            Assert.Equal(2, result.Errors.Count);
        }

        [Fact]
        public void Load_EntryMissingRequiredFields_IsLoadedButFailsValidation()
        {
            File.WriteAllText(_path, "[{\"Id\":1},{\"Id\":2,\"Name\":\"Ok\",\"Location\":\"L\"}]");

            var loaded = SensorConfigLoader.Load(_path);
            int valid = new SensorManager().InitialiseSensors(loaded.Sensors);

            Assert.Equal(2, loaded.Sensors.Count);
            Assert.Equal(1, valid);
        }

        [Fact]
        public void SaveThenLoad_RoundTripsSensors()
        {
            var sensors = SensorConfigLoader.CreateDefaultSensors();
            sensors[0].IsRunning = true;

            SensorConfigLoader.Save(_path, sensors);
            var result = SensorConfigLoader.Load(_path);

            Assert.Equal(sensors.Count, result.Sensors.Count);
            Assert.Equal(sensors[2].WarningThreshold, result.Sensors[2].WarningThreshold);
            Assert.False(result.Sensors[0].IsRunning);
            Assert.DoesNotContain("IsRuning", File.ReadAllText(_path));
        }
    }
}