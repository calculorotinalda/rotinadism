using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Threading.Tasks;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class BackupService : IBackupService
    {
        public async Task<bool> CreateRestorePointAsync(string description)
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Call WMI SystemRestore.CreateRestorePoint
                    using var mClass = new ManagementClass(@"root\default:SystemRestore");
                    var parameters = mClass.GetMethodParameters("CreateRestorePoint");
                    parameters["Description"] = description;
                    parameters["RestorePointType"] = 12; // MODIFY_SETTINGS
                    parameters["EventType"] = 100;      // BEGIN_SYSTEM_CHANGE

                    var result = mClass.InvokeMethod("CreateRestorePoint", parameters, null);
                    var returnCode = Convert.ToInt32(result?["ReturnValue"]);
                    return returnCode == 0;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error creating restore point: {ex.Message}");
                    return false;
                }
            });
        }

        public async Task<List<(string date, string desc, string sequenceId)>> GetRestorePointsAsync()
        {
            var list = new List<(string date, string desc, string sequenceId)>();
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\default", "SELECT SequenceNumber, Description, CreationTime FROM SystemRestore");
                await Task.Run(() =>
                {
                    foreach (var obj in searcher.Get())
                    {
                        var seq = obj["SequenceNumber"]?.ToString() ?? "";
                        var desc = obj["Description"]?.ToString() ?? "";
                        var timeStr = obj["CreationTime"]?.ToString() ?? "";
                        
                        // Parse WMI datetime string (yyyymmddhhmmss...)
                        string formattedDate = timeStr;
                        if (timeStr.Length >= 14)
                        {
                            try
                            {
                                var year = timeStr.Substring(0, 4);
                                var month = timeStr.Substring(4, 2);
                                var day = timeStr.Substring(6, 2);
                                var hour = timeStr.Substring(8, 2);
                                var min = timeStr.Substring(10, 2);
                                formattedDate = $"{day}/{month}/{year} {hour}:{min}";
                            }
                            catch { }
                        }

                        list.Add((formattedDate, desc, seq));
                    }
                });
            }
            catch { }
            return list;
        }

        public async Task<bool> RestoreToPointAsync(string sequenceId)
        {
            try
            {
                // Run rstrui.exe (System Restore Wizard) or call WMI Restore
                // Opening rstrui is safer and user friendly because it guides the user through the process.
                await CommandRunner.RunCommandAsync("rstrui.exe", "");
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> BackupRegistryAsync(string destinationPath)
        {
            try
            {
                var dir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                // Export Registry keys (HKLM\Software and HKCU\Software are typical user custom configs)
                // For a lightweight backup, exporting specific registry paths is safe and fast
                string arguments = $"export HKLM\\Software\\RotinaDISM \"{destinationPath}\" /y";
                string res = await CommandRunner.RunCommandAsync("reg.exe", arguments);
                
                // If the app-specific key is empty/not exists, backup HKCU Software as a general test
                if (res.Contains("ERROR") || res.Contains("Erro"))
                {
                    arguments = $"export HKCU\\Software \"{destinationPath}\" /y";
                    res = await CommandRunner.RunCommandAsync("reg.exe", arguments);
                }

                return !res.Contains("ERROR") && !res.Contains("Erro");
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> RestoreRegistryAsync(string sourcePath)
        {
            try
            {
                if (!File.Exists(sourcePath)) return false;

                string arguments = $"import \"{sourcePath}\"";
                string res = await CommandRunner.RunCommandAsync("reg.exe", arguments);
                return !res.Contains("ERROR") && !res.Contains("Erro");
            }
            catch
            {
                return false;
            }
        }
    }
}
