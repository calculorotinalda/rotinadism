using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class StartupService : IStartupService
    {
        private static readonly string[] RegistryPaths = new[]
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"
        };

        private const string BackupKeySuffix = @"_BackupRotina";

        public async Task<List<StartupItem>> GetStartupItemsAsync()
        {
            var items = new List<StartupItem>();

            // 1. Scan HKCU Run
            ScanRegistryRun(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false, items);
            ScanRegistryRun(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run" + BackupKeySuffix, true, items);

            // 2. Scan HKLM Run
            foreach (var path in RegistryPaths)
            {
                ScanRegistryRun(Registry.LocalMachine, path, false, items);
                ScanRegistryRun(Registry.LocalMachine, path + BackupKeySuffix, true, items);
            }

            // 3. Scan Startup Folders
            var userStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs\Startup");
            var commonStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs\Startup");
            
            ScanStartupFolder(userStartup, "User Startup Folder", items);
            ScanStartupFolder(commonStartup, "Common Startup Folder", items);

            // 4. Scan Scheduled Tasks (using schtasks.exe)
            await ScanScheduledTasksAsync(items);

            return items;
        }

        public Task<bool> SetStartupItemStateAsync(StartupItem item, bool enable)
        {
            try
            {
                if (item.Type == "Registry")
                {
                    // Find the registry Hive and Key path
                    RegistryKey hiveKey = item.Location.StartsWith("HKCU") ? Registry.CurrentUser : Registry.LocalMachine;
                    string basePath = item.Location.Replace("HKCU\\", "").Replace("HKLM\\", "");
                    
                    if (enable)
                    {
                        // Enable: Move from BackupKey to base Key
                        if (basePath.EndsWith(BackupKeySuffix))
                        {
                            string activePath = basePath.Substring(0, basePath.Length - BackupKeySuffix.Length);
                            MoveRegistryValue(hiveKey, basePath, activePath, item.Name);
                            item.Location = (item.Location.StartsWith("HKCU") ? "HKCU\\" : "HKLM\\") + activePath;
                            item.IsEnabled = true;
                        }
                    }
                    else
                    {
                        // Disable: Move from base Key to BackupKey
                        if (!basePath.EndsWith(BackupKeySuffix))
                        {
                            string backupPath = basePath + BackupKeySuffix;
                            MoveRegistryValue(hiveKey, basePath, backupPath, item.Name);
                            item.Location = (item.Location.StartsWith("HKCU") ? "HKCU\\" : "HKLM\\") + backupPath;
                            item.IsEnabled = false;
                        }
                    }
                    return Task.FromResult(true);
                }
                else if (item.Type == "StartupFolder")
                {
                    // If disabling, rename shortcut to .disabled, if enabling rename to .lnk
                    if (File.Exists(item.Location))
                    {
                        string ext = Path.GetExtension(item.Location).ToLower();
                        if (!enable && ext == ".lnk")
                        {
                            string newPath = item.Location + ".disabled";
                            File.Move(item.Location, newPath);
                            item.Location = newPath;
                            item.IsEnabled = false;
                        }
                        else if (enable && ext == ".disabled")
                        {
                            string newPath = item.Location.Substring(0, item.Location.Length - ".disabled".Length);
                            File.Move(item.Location, newPath);
                            item.Location = newPath;
                            item.IsEnabled = true;
                        }
                        return Task.FromResult(true);
                    }
                }
                else if (item.Type == "Task")
                {
                    // Disable/Enable via schtasks.exe /change /tn "taskname" /disable or /enable
                    string cmdArg = enable ? "/enable" : "/disable";
                    string arguments = $"/change /tn \"{item.Name}\" {cmdArg}";
                    CommandRunner.RunCommandAsync("schtasks.exe", arguments).Wait();
                    item.IsEnabled = enable;
                    return Task.FromResult(true);
                }
            }
            catch { }
            return Task.FromResult(false);
        }

        private void ScanRegistryRun(RegistryKey root, string subKeyPath, bool isBackup, List<StartupItem> list)
        {
            try
            {
                using var key = root.OpenSubKey(subKeyPath, false);
                if (key == null) return;

                var hiveStr = root == Registry.CurrentUser ? "HKCU" : "HKLM";
                foreach (var valueName in key.GetValueNames())
                {
                    var val = key.GetValue(valueName)?.ToString() ?? string.Empty;
                    list.Add(new StartupItem
                    {
                        Name = valueName,
                        Command = val,
                        Location = $"{hiveStr}\\{subKeyPath}",
                        IsEnabled = !isBackup,
                        Type = "Registry"
                    });
                }
            }
            catch { }
        }

        private void ScanStartupFolder(string folder, string locName, List<StartupItem> list)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                
                var files = Directory.GetFiles(folder, "*.*");
                foreach (var file in files)
                {
                    var ext = Path.GetExtension(file).ToLower();
                    if (ext == ".lnk" || ext == ".disabled")
                    {
                        list.Add(new StartupItem
                        {
                            Name = Path.GetFileNameWithoutExtension(file),
                            Command = file,
                            Location = file,
                            IsEnabled = ext == ".lnk",
                            Type = "StartupFolder"
                        });
                    }
                }
            }
            catch { }
        }

        private async Task ScanScheduledTasksAsync(List<StartupItem> list)
        {
            try
            {
                // Run schtasks /query /fo csv /v
                string csv = await CommandRunner.RunCommandAsync("schtasks.exe", "/query /fo csv /nh");
                var lines = csv.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    // CSV values are quoted: "TaskName","Next Run Time","Status"
                    var parts = line.Split(',');
                    if (parts.Length >= 3)
                    {
                        var taskName = parts[0].Trim('"');
                        var status = parts[2].Trim('"');
                        
                        // We only care about user-defined or common startups, but for simple display, filtering Microsoft core tasks is good
                        if (taskName.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase)) continue;
                        if (taskName == @"\") continue;

                        list.Add(new StartupItem
                        {
                            Name = taskName,
                            Command = "Agendador de Tarefas",
                            Location = taskName,
                            IsEnabled = status != "Disabled",
                            Type = "Task"
                        });
                    }
                }
            }
            catch { }
        }

        private void MoveRegistryValue(RegistryKey root, string srcPath, string destPath, string valueName)
        {
            try
            {
                using var srcKey = root.OpenSubKey(srcPath, true);
                if (srcKey == null) return;
                
                var value = srcKey.GetValue(valueName);
                var valKind = srcKey.GetValueKind(valueName);
                if (value == null) return;

                using var destKey = root.CreateSubKey(destPath, true);
                destKey.SetValue(valueName, value, valKind);
                
                srcKey.DeleteValue(valueName);
            }
            catch { }
        }
    }
}
