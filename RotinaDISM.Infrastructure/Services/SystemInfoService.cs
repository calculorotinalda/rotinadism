using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class SystemInfoService : ISystemInfoService
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPhysicallyInstalledSystemMemory(out long totalMemoryInKilobytes);

        public async Task<SystemInfo> GetSystemInfoAsync()
        {
            var info = new SystemInfo
            {
                ComputerName = Environment.MachineName
            };

            var osTask = Task.Run(() =>
            {
                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber FROM Win32_OperatingSystem");
                    foreach (var obj in searcher.Get())
                    {
                        info.OsName = obj["Caption"]?.ToString() ?? "Windows";
                        info.OsVersion = obj["Version"]?.ToString() ?? string.Empty;
                        info.BuildNumber = obj["BuildNumber"]?.ToString() ?? string.Empty;
                        break;
                    }
                }
                catch
                {
                    info.OsName = "Windows (WMI Error)";
                }
            });

            var cpuTask = Task.Run(async () =>
            {
                try
                {
                    info.CpuUsagePercent = await GetCpuUsageAsync();
                }
                catch { }
            });

            var ramTask = Task.Run(async () =>
            {
                try
                {
                    var (totalGb, usedGb) = await GetRamUsageAsync();
                    info.RamTotalGb = totalGb;
                    info.RamUsedGb = usedGb;
                }
                catch { }
            });

            var diskTask = Task.Run(async () =>
            {
                try
                {
                    info.Disks = await GetDiskUsageAsync();
                }
                catch { }
            });

            var secureBootTask = Task.Run(() =>
            {
                try
                {
                    using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
                    if (key != null)
                    {
                        var secureBootValue = key.GetValue("UEFISecureBootEnabled");
                        info.SecureBootStatus = secureBootValue?.ToString() == "1" ? "Enabled" : "Disabled";
                    }
                    else
                    {
                        info.SecureBootStatus = "Unsupported / Legacy Boot";
                    }
                }
                catch
                {
                    info.SecureBootStatus = "Unknown";
                }
            });

            var tpmTask = Task.Run(async () =>
            {
                try
                {
                    info.TpmStatus = await GetTpmStatusAsync();
                }
                catch { }
            });

            var defenderTask = Task.Run(async () =>
            {
                try
                {
                    info.DefenderStatus = await GetDefenderStatusAsync();
                }
                catch { }
            });

            var updateTask = Task.Run(async () =>
            {
                try
                {
                    info.WindowsUpdateStatus = await GetWindowsUpdateStatusAsync();
                }
                catch { }
            });

            var tempTask = Task.Run(async () =>
            {
                try
                {
                    info.CpuTemperature = await GetCpuTemperatureAsync();
                }
                catch { }
            });

            var tasks = new List<Task>
            {
                osTask,
                cpuTask,
                ramTask,
                diskTask,
                secureBootTask,
                tpmTask,
                defenderTask,
                updateTask,
                tempTask
            };

            var completedAllTask = Task.WhenAll(tasks);
            var timeoutTask = Task.Delay(4000);

            var completedTask = await Task.WhenAny(completedAllTask, timeoutTask);
            if (completedTask == timeoutTask)
            {
                try { Serilog.Log.Warning("SystemInfoService.GetSystemInfoAsync query timed out after 4 seconds. Returning partial information."); } catch { }
            }

            return info;
        }

        public async Task<double> GetCpuUsageAsync()
        {
            try
            {
                using var cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                cpuCounter.NextValue();
                await Task.Delay(200); // Wait for sample
                return Math.Round(cpuCounter.NextValue(), 1);
            }
            catch
            {
                // Fallback WMI query
                try
                {
                    using var searcher = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor");
                    double totalLoad = 0;
                    int count = 0;
                    foreach (var obj in searcher.Get())
                    {
                        if (obj["LoadPercentage"] != null)
                        {
                            totalLoad += Convert.ToDouble(obj["LoadPercentage"]);
                            count++;
                        }
                    }
                    return count > 0 ? Math.Round(totalLoad / count, 1) : 0.0;
                }
                catch
                {
                    return 0.0;
                }
            }
        }

        public Task<(double totalGb, double usedGb)> GetRamUsageAsync()
        {
            try
            {
                double totalGb = 0.0;
                double freeGb = 0.0;

                // WMI Method for total visible and free physical memory
                using var searcher = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
                foreach (var obj in searcher.Get())
                {
                    if (obj["TotalVisibleMemorySize"] != null)
                    {
                        var totalKb = Convert.ToDouble(obj["TotalVisibleMemorySize"]);
                        totalGb = totalKb / (1024 * 1024);
                    }
                    if (obj["FreePhysicalMemory"] != null)
                    {
                        var freeKb = Convert.ToDouble(obj["FreePhysicalMemory"]);
                        freeGb = freeKb / (1024 * 1024);
                    }
                    break;
                }

                if (totalGb <= 0)
                {
                    // Alternate method using physical RAM API
                    if (GetPhysicallyInstalledSystemMemory(out long totalMemKb))
                    {
                        totalGb = (double)totalMemKb / (1024 * 1024);
                    }
                }

                double usedGb = Math.Max(0, totalGb - freeGb);
                return Task.FromResult((Math.Round(totalGb, 2), Math.Round(usedGb, 2)));
            }
            catch
            {
                return Task.FromResult((0.0, 0.0));
            }
        }

        public Task<List<DiskInfo>> GetDiskUsageAsync()
        {
            var diskList = new List<DiskInfo>();
            try
            {
                var drives = DriveInfo.GetDrives();
                foreach (var drive in drives)
                {
                    if (drive.IsReady && drive.DriveType == DriveType.Fixed)
                    {
                        diskList.Add(new DiskInfo
                        {
                            Name = drive.Name,
                            Label = drive.VolumeLabel,
                            TotalBytes = drive.TotalSize,
                            FreeBytes = drive.AvailableFreeSpace
                        });
                    }
                }
            }
            catch { }
            return Task.FromResult(diskList);
        }

        public Task<string> GetCpuTemperatureAsync()
        {
            try
            {
                // Querying thermal zone temperature in Kelvin * 10
                using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                foreach (var obj in searcher.Get())
                {
                    if (obj["CurrentTemperature"] != null)
                    {
                        double kelvinTen = Convert.ToDouble(obj["CurrentTemperature"]);
                        double celsius = (kelvinTen / 10.0) - 273.15;
                        return Task.FromResult($"{Math.Round(celsius, 1)} °C");
                    }
                }
            }
            catch { }

            return Task.FromResult("Unsupported");
        }

        private Task<string> GetTpmStatusAsync()
        {
            try
            {
                var searcher = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftTpm", "SELECT IsEnabled_InitialValue, IsActivated_InitialValue FROM Win32_Tpm");
                foreach (var obj in searcher.Get())
                {
                    var enabled = obj["IsEnabled_InitialValue"]?.ToString() ?? "Unknown";
                    var activated = obj["IsActivated_InitialValue"]?.ToString() ?? "Unknown";
                    if (enabled.Equals("true", StringComparison.OrdinalIgnoreCase))
                    {
                        return Task.FromResult("Active (v2.0 / 1.2)");
                    }
                }
            }
            catch { }

            return Task.FromResult("Not Detected / Disabled");
        }

        private Task<string> GetDefenderStatusAsync()
        {
            try
            {
                // In Windows 10/11 we can check using root\SecurityCenter2
                using var searcher = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct");
                foreach (var obj in searcher.Get())
                {
                    var name = obj["displayName"]?.ToString() ?? string.Empty;
                    if (name.Contains("Windows Defender") || name.Contains("Microsoft Defender"))
                    {
                        var stateVal = Convert.ToInt32(obj["productState"]);
                        // State bits: middle byte 0x10 means active. Let's do general check
                        var hexState = stateVal.ToString("X");
                        if (hexState.EndsWith("10") || hexState.EndsWith("110") || hexState.Contains("10"))
                        {
                            return Task.FromResult("Active");
                        }
                        return Task.FromResult("Disabled / Inactive");
                    }
                }
            }
            catch { }

            // Secondary check: is the service running
            try
            {
                using var sc = new System.ServiceProcess.ServiceController("WinDefend");
                if (sc.Status == System.ServiceProcess.ServiceControllerStatus.Running)
                {
                    return Task.FromResult("Active (Service)");
                }
            }
            catch { }

            return Task.FromResult("Disabled");
        }

        private Task<string> GetWindowsUpdateStatusAsync()
        {
            try
            {
                using var sc = new System.ServiceProcess.ServiceController("wuauserv");
                if (sc.Status == System.ServiceProcess.ServiceControllerStatus.Running)
                {
                    return Task.FromResult("Running");
                }
                return Task.FromResult("Stopped (Idle)");
            }
            catch
            {
                return Task.FromResult("Unknown");
            }
        }
    }
}
