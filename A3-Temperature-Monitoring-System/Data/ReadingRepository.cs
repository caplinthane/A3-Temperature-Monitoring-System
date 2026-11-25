using Microsoft.Data.Sqlite;
using A3_Temperature_Monitoring_System.Models;

namespace A3_Temperature_Monitoring_System.Data
{
    public class ReadingRepository
    {
        private readonly string _connectionString;


        public ReadingRepository(string dbPath = "temperature_monitor.db")
        {
            _connectionString = $"Data Source={dbPath}";
            InitialiseDatabase();
        }

        private void InitialiseDatabase()
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText =
                "CREATE TABLE IF NOT EXISTS Readings (" +
                "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
                "SensorId INTEGER NOT NULL, " +
                "SensorName TEXT NOT NULL, " +
                "Location TEXT NOT NULL, " +
                "Temperature REAL NOT NULL, " +
                "Timestamp TEXT NOT NULL, " +
                "ThresholdStatus TEXT NOT NULL, " +
                "AnomalyStatus TEXT NOT NULL);";
            command.ExecuteNonQuery();
        }

        public void StoreData(SensorReading reading)
        {
            // opens a new connection for each method 
            // values are passed as params for sql injection
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO Readings " +
                "(SensorId, SensorName, Location, Temperature, Timestamp, ThresholdStatus, AnomalyStatus) " +
                "VALUES ($sensorId, $sensorName, $location, $temperature, $timestamp, $thresholdStatus, $anomalyStatus);";

            command.Parameters.AddWithValue("$sensorId", reading.SensorId);
            command.Parameters.AddWithValue("$sensorName", reading.SensorName);
            command.Parameters.AddWithValue("$location", reading.Location);
            command.Parameters.AddWithValue("$temperature", reading.Temperature);
            command.Parameters.AddWithValue("$timestamp", reading.Timestamp.ToString("o"));
            command.Parameters.AddWithValue("$thresholdStatus", reading.ThresholdStatus);
            command.Parameters.AddWithValue("$anomalyStatus", reading.AnomalyStatus);
            command.ExecuteNonQuery();
        }

        public List<SensorReading> RetrieveData(int? sensorId = null)
        {
            var reading = new List<SensorReading>();

            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var command = connection.CreateCommand();

            if (sensorId.HasValue)
            {
                command.CommandText =
                    "SELECT Id, SensorId, SensorName, Location, Temperature, Timestamp, ThresholdStatus, AnomalyStatus " +
                    "FROM Readings WHERE SensorId = $sensorId ORDER BY Timestamp, Id;";
                command.Parameters.AddWithValue("$sensorId", sensorId.Value);
            }
            else
            {
                command.CommandText =
                    "SELECT Id, SensorId, SensorName, Location, Temperature, Timestamp, ThresholdStatus, AnomalyStatus " +
                    "FROM Readings ORDER BY SensorId, Timestamp;";
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                reading.Add(new SensorReading
                {
                    Id = reader.GetInt32(0),
                    SensorId = reader.GetInt32(1),
                    SensorName = reader.GetString(2),
                    Location = reader.GetString(3),
                    Temperature = reader.GetDouble(4),
                    Timestamp = DateTime.Parse(reader.GetString(5)),
                    ThresholdStatus = reader.GetString(6),
                    AnomalyStatus = reader.GetString(7)
                });
            }

            return reading;
        }
    }
}