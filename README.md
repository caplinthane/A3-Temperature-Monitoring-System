Project overview and prerequisites
- A C# console app designed to simulate sensors in a temperature monitoring system for a data centre.
Requires:
- .NET 10 SDK
- Git
- Visual Studio or VS Code


Installation, configuration, build and run instructions

From the terminal run:
- git clone <https://github.com/caplinthane/A3-Temperature-Monitoring-System>
- cd A3-Temperature-Monitoring-System
- dotnet restore
- dotnet build
- dotnet run --project A3-Temperature-Monitoring-System

Sensor Configuration:
- Sensors can be edited in sensors.json (Id, Name, Location, MinTemp, MaxTemp, Warning/Critical Threshold)

Application structure and usage
- A3-Temperature-Monitoring-System/          Console application
 - Program.cs                               Entry point
-  sensors.json                             Sensor configuration
-  Models/
    Sensor.cs, SensorReading.cs            Sensor configuration and a single reading
-    ReadingStatus.cs                       Normal / Warning / Critical / Anomaly / 
NotEvaluated
-    ProcessResult.cs, SensorAnalysis.cs    Results returned by the pipeline and the analysis
-  Services/
-    SensorManager.cs                       The 16 required operations and per-sensor state
-    ReadingAnalyser.cs                     Threshold, anomaly and smoothing rules
-    SensorSimulator.cs                     Normal and controlled abnormal temperatures
-    SensorConfigLoader.cs                  Loads and saves sensors.json
-    AppLogger.cs                           Log file and in-memory log
-    ConsoleMenu.cs                         Numeric menu
-  Data/ReadingRepository.cs                SQLite storage and retrieval

- A3-Temperature-Monitoring-System.Tests/    xUnit test project
-evidence/                                  Code coverage and test evidence
- .github/workflows/ci.yml                   GitHub Actions: build, test, coverage check
- coverlet.runsettings                       Code coverage settings

Method locations:
- InitialiseSensor -> SensorManager.InitialiseSensor and InitialiseSensors
- StartSensor, StartAllSensors -> SensorManager.StartSensor, StartAllSensors
- StopSensor, StopAllSensors -> SensorManager.StopSensor, StopAllSensors
- SimulateData -> SensorManager.SimulateData
- ValidateData -> SensorManager.ValidateData
- CheckThreshold -> SensorManager.CheckThreshold
- DetectAnomaly -> SensorManager.DetectAnomaly
- SmoothData -> SensorManager.SmoothData
- LogData -> SensorManager.LogData, which calls AppLogger.LogData
- StoreData -> SensorManager.StoreData, which calls ReadingRepository.StoreData
- RetrieveData -> SensorManager.RetrieveData, which calls ReadingRepository.
- ResetSensor -> SensorManager.ResetSensor
- DeleteSensor -> SensorManager.DeleteSensor
- ExitApplication -> SensorManager.ExitApplication

Usage:
After typing dotnet run in the terminal, type a number from the menu:
- 1 (Start a sensor)
- 2 (Start all sensors)
- 3 (Stop a sensor)
- 4 (Stop all sensors)
- 5 (View stored readings)
- 6 (Analyse temperatures)
- 7 (Configure alert thresholds)
- 8 (Reset a sensor)
- 9 (Delete a sensor)
- 10 (Inject an abnormal reading)
- 11 (List sensors)
- 0 (Exit)


Main features and temperature-processing rules
- Sensor simulation
- Sensor validation
- Threshold checking
- Anomaly detecting
- Smoothing
- Sensor independence
- Sensor resetting and deleting
- App exiting

Each sensor hovers around 23 degrees celcius every two seconds for each running sensor.

SQLite database and logging details
- temperature._monitor.db is where the Sqlite database lives
- The db includes Id, SensorId, SensorName, Location, Temperature, Timestamp, ThresholdStatus, and AnomalyStatus
- Logs are placed in the logs/temperature_monitor.log locatiom. This file records both accepted and rejected temperature readings, as well as any alerts, sensor starting stopping resetting and deleting, and exiting from the app.


Testing instructions, code coverage results and evidence
- To test the project, use the dotnet test command in the terminal
- The total number of tests is 224, and covers almost every class in the project
- The code coverage result is 97.7% line coverage, and can be located in evidence/coverage-summary.txt
- The evidence/ folder also includes the full coverage report (cobertura-report.xml) as well as the output of dotnet test (text-results.txt)



GitHub development process, Kanban board link and known limitations
- Repository: https://github.com/caplinthane/A3-Temperature-Monitoring-System
- Kanban board:  https://github.com/users/caplinthane/projects/5
- Branches: main for stable code, develop for integration, and feature/ for individual tasks

Limitations:
- Anomaly detection only compares with the average of the previous five readings
- Only high-temperature thresholds exist
- The log file has no limit on it's size
- Settings are saved to sensors.json in build output
