using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class SettingsService : ISettingsService
    {
        private readonly string _dbPath;
        private readonly string _connectionString;

        public SettingsService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var appDir = Path.Combine(appData, "RotinaDISM");
            if (!Directory.Exists(appDir))
            {
                Directory.CreateDirectory(appDir);
            }
            _dbPath = Path.Combine(appDir, "settings.db");
            _connectionString = $"Data Source={_dbPath}";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            // Create settings table
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Settings (
                        Key TEXT PRIMARY KEY,
                        Value TEXT
                    );";
                cmd.ExecuteNonQuery();
            }

            // Create schedules table
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Schedules (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        TaskType TEXT,
                        Frequency TEXT,
                        Hour INTEGER,
                        Minute INTEGER,
                        IsEnabled INTEGER,
                        LastRun TEXT
                    );";
                cmd.ExecuteNonQuery();
            }

            // Create applied tweaks table
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS AppliedTweaks (
                        TweakId TEXT PRIMARY KEY,
                        IsApplied INTEGER
                    );";
                cmd.ExecuteNonQuery();
            }

            // Seed default settings if not exists
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "INSERT OR IGNORE INTO Settings (Key, Value) VALUES ('Language', 'pt');";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "INSERT OR IGNORE INTO Settings (Key, Value) VALUES ('Theme', 'Auto');";
                cmd.ExecuteNonQuery();
            }
        }

        public string GetLanguage()
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT Value FROM Settings WHERE Key = 'Language';";
                var val = cmd.ExecuteScalar();
                return val?.ToString() ?? "pt";
            }
            catch
            {
                return "pt";
            }
        }

        public void SetLanguage(string lang)
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT OR REPLACE INTO Settings (Key, Value) VALUES ('Language', @lang);";
                cmd.Parameters.AddWithValue("@lang", lang);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        public string GetTheme()
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT Value FROM Settings WHERE Key = 'Theme';";
                var val = cmd.ExecuteScalar();
                return val?.ToString() ?? "Auto";
            }
            catch
            {
                return "Auto";
            }
        }

        public void SetTheme(string theme)
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT OR REPLACE INTO Settings (Key, Value) VALUES ('Theme', @theme);";
                cmd.Parameters.AddWithValue("@theme", theme);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        public async Task<List<MaintenanceSchedule>> GetSchedulesAsync()
        {
            var list = new List<MaintenanceSchedule>();
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT Id, TaskType, Frequency, Hour, Minute, IsEnabled, LastRun FROM Schedules;";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new MaintenanceSchedule
                    {
                        Id = reader.GetInt32(0),
                        TaskType = reader.GetString(1),
                        Frequency = reader.GetString(2),
                        Hour = reader.GetInt32(3),
                        Minute = reader.GetInt32(4),
                        IsEnabled = reader.GetInt32(5) == 1,
                        LastRun = reader.GetString(6)
                    });
                }
            }
            catch { }
            return list;
        }

        public async Task SaveScheduleAsync(MaintenanceSchedule schedule)
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                if (schedule.Id == 0)
                {
                    cmd.CommandText = @"
                        INSERT INTO Schedules (TaskType, Frequency, Hour, Minute, IsEnabled, LastRun) 
                        VALUES (@type, @freq, @hour, @min, @enabled, @lastrun);";
                }
                else
                {
                    cmd.CommandText = @"
                        UPDATE Schedules 
                        SET TaskType=@type, Frequency=@freq, Hour=@hour, Minute=@min, IsEnabled=@enabled, LastRun=@lastrun 
                        WHERE Id=@id;";
                    cmd.Parameters.AddWithValue("@id", schedule.Id);
                }
                cmd.Parameters.AddWithValue("@type", schedule.TaskType);
                cmd.Parameters.AddWithValue("@freq", schedule.Frequency);
                cmd.Parameters.AddWithValue("@hour", schedule.Hour);
                cmd.Parameters.AddWithValue("@min", schedule.Minute);
                cmd.Parameters.AddWithValue("@enabled", schedule.IsEnabled ? 1 : 0);
                cmd.Parameters.AddWithValue("@lastrun", schedule.LastRun);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        public async Task DeleteScheduleAsync(int id)
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "DELETE FROM Schedules WHERE Id = @id;";
                cmd.Parameters.AddWithValue("@id", id);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        public async Task<List<string>> GetAppliedTweaksAsync()
        {
            var list = new List<string>();
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT TweakId FROM AppliedTweaks WHERE IsApplied = 1;";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(reader.GetString(0));
                }
            }
            catch { }
            return list;
        }

        public async Task SaveAppliedTweakAsync(string tweakId, bool isApplied)
        {
            try
            {
                using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT OR REPLACE INTO AppliedTweaks (TweakId, IsApplied) VALUES (@tweakId, @applied);";
                cmd.Parameters.AddWithValue("@tweakId", tweakId);
                cmd.Parameters.AddWithValue("@applied", isApplied ? 1 : 0);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }
    }
}
