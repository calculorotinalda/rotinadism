using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class SystemInfoService : ISystemInfoService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;

            public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TPM_DEVICE_INFO
        {
            public uint structVersion;
            public uint tpmVersion;
            public uint tpmInterfaceType;
            public uint tpmImpRevision;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("tbs.dll", ExactSpelling = true)]
        private static extern uint Tbsi_GetDeviceInfo(uint size, ref TPM_DEVICE_INFO info);

        private readonly object _cpuLock = new();
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private long _lastCpuSampleTicks;
        private bool _hasCpuBaseline;

        // Cached static OS / hardware values that never change during app lifetime
        private string? _cachedOsName;
        private string? _cachedOsVersion;
        private string? _cachedBuildNumber;
        private string? _cachedSecureBoot;
        private string? _cachedTpm;

        public SystemInfoService()
        {
            // Capture an initial CPU baseline right at service startup so the first Dashboard read is instantaneous
            CaptureCpuBaseline();
        }

        private void CaptureCpuBaseline()
        {
            try
            {
                if (GetSystemTimes(out var idle, out var kernel, out var user))
                {
                    lock (_cpuLock)
                    {
                        _prevIdle = idle.ToUInt64();
                        _prevKernel = kernel.ToUInt64();
                        _prevUser = user.ToUInt64();
                        _lastCpuSampleTicks = Environment.TickCount64;
                        _hasCpuBaseline = true;
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Ultra-fast snapshot using native Win32 APIs and Registry only (no WMI). Typically completes in under 50 ms.
        /// </summary>
        public Task<SystemInfo> GetFastSystemInfoAsync()
        {
            return Task.Run(async () =>
            {
                var (osName, osVersion, buildNumber) = GetOsInfoFast();
                var (totalGb, usedGb) = GetRamUsageFast();
                var disks = GetDiskUsageFast();
                var cpuPercent = await GetCpuUsageAsync();

                return new SystemInfo
                {
                    ComputerName = Environment.MachineName,
                    OsName = osName,
                    OsVersion = osVersion,
                    BuildNumber = buildNumber,
                    CpuUsagePercent = cpuPercent,
                    RamTotalGb = totalGb,
                    RamUsedGb = usedGb,
                    Disks = disks,
                    SecureBootStatus = GetSecureBootStatusFast(),
                    TpmStatus = GetTpmStatusFast(),
                    DefenderStatus = GetDefenderStatusFast(),
                    WindowsUpdateStatus = GetWindowsUpdateStatusFast(),
                    CpuTemperature = "A ler..."
                };
            });
        }

        /// <summary>
        /// Complete system info snapshot (fast native queries + bounded CPU temperature probe).
        /// </summary>
        public async Task<SystemInfo> GetSystemInfoAsync()
        {
            var info = await GetFastSystemInfoAsync();

            try
            {
                var tempTask = GetCpuTemperatureAsync();
                var completed = await Task.WhenAny(tempTask, Task.Delay(1500));
                info.CpuTemperature = completed == tempTask ? await tempTask : "Unsupported";
            }
            catch
            {
                info.CpuTemperature = "Unsupported";
            }

            return info;
        }

        public async Task<double> GetCpuUsageAsync()
        {
            try
            {
                bool needsWait;
                lock (_cpuLock)
                {
                    needsWait = !_hasCpuBaseline || (Environment.TickCount64 - _lastCpuSampleTicks) < 80;
                }

                if (needsWait)
                {
                    if (!_hasCpuBaseline)
                    {
                        CaptureCpuBaseline();
                    }
                    await Task.Delay(120);
                }

                if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
                {
                    ulong idle = idleFt.ToUInt64();
                    ulong kernel = kernelFt.ToUInt64();
                    ulong user = userFt.ToUInt64();

                    lock (_cpuLock)
                    {
                        ulong idleDelta = idle >= _prevIdle ? idle - _prevIdle : 0;
                        ulong kernelDelta = kernel >= _prevKernel ? kernel - _prevKernel : 0;
                        ulong userDelta = user >= _prevUser ? user - _prevUser : 0;

                        _prevIdle = idle;
                        _prevKernel = kernel;
                        _prevUser = user;
                        _lastCpuSampleTicks = Environment.TickCount64;
                        _hasCpuBaseline = true;

                        ulong totalDelta = kernelDelta + userDelta;
                        if (totalDelta == 0)
                            return 0.0;

                        double busy = totalDelta >= idleDelta ? (totalDelta - idleDelta) : 0;
                        double percent = (busy / totalDelta) * 100.0;
                        return Math.Round(Math.Clamp(percent, 0.0, 100.0), 1);
                    }
                }
            }
            catch { }

            return 0.0;
        }

        public Task<(double totalGb, double usedGb)> GetRamUsageAsync()
        {
            return Task.FromResult(GetRamUsageFast());
        }

        private static (double totalGb, double usedGb) GetRamUsageFast()
        {
            try
            {
                var memStatus = new MEMORYSTATUSEX
                {
                    dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
                };

                if (GlobalMemoryStatusEx(ref memStatus) && memStatus.ullTotalPhys > 0)
                {
                    const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
                    double totalGb = memStatus.ullTotalPhys / bytesPerGb;
                    double availGb = memStatus.ullAvailPhys / bytesPerGb;
                    double usedGb = Math.Max(0.0, totalGb - availGb);
                    return (Math.Round(totalGb, 2), Math.Round(usedGb, 2));
                }
            }
            catch { }

            return (0.0, 0.0);
        }

        public Task<List<DiskInfo>> GetDiskUsageAsync()
        {
            return Task.FromResult(GetDiskUsageFast());
        }

        private static List<DiskInfo> GetDiskUsageFast()
        {
            var diskList = new List<DiskInfo>();
            try
            {
                string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
                var drives = DriveInfo.GetDrives();
                foreach (var drive in drives)
                {
                    try
                    {
                        if (drive.DriveType == DriveType.Fixed && drive.IsReady)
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
                    catch { }
                }

                // Ensure the OS system drive (usually C:\) is always first
                diskList = diskList
                    .OrderByDescending(d => d.Name.Equals(systemRoot, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch { }
            return diskList;
        }

        private (string osName, string osVersion, string buildNumber) GetOsInfoFast()
        {
            if (_cachedOsName != null && _cachedOsVersion != null && _cachedBuildNumber != null)
            {
                return (_cachedOsName, _cachedOsVersion, _cachedBuildNumber);
            }

            string osName = "Windows";
            string osVersion = Environment.OSVersion.Version.ToString();
            string buildNumber = Environment.OSVersion.Version.Build.ToString();

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key != null)
                {
                    string productName = key.GetValue("ProductName")?.ToString() ?? "Windows";
                    string currentBuild = key.GetValue("CurrentBuildNumber")?.ToString() ?? buildNumber;
                    string displayVersion = key.GetValue("DisplayVersion")?.ToString() ?? string.Empty;
                    object? majorObj = key.GetValue("CurrentMajorVersionNumber");
                    object? minorObj = key.GetValue("CurrentMinorVersionNumber");
                    object? ubrObj = key.GetValue("UBR");

                    // Windows 11 keeps "Windows 10" in Registry ProductName for app-compat; build >= 22000 is Windows 11
                    if (int.TryParse(currentBuild, out int buildInt) && buildInt >= 22000 &&
                        productName.Contains("Windows 10", StringComparison.OrdinalIgnoreCase))
                    {
                        productName = productName.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
                    }

                    osName = productName;

                    string major = majorObj?.ToString() ?? "10";
                    string minor = minorObj?.ToString() ?? "0";
                    osVersion = string.IsNullOrWhiteSpace(displayVersion)
                        ? $"{major}.{minor}.{currentBuild}"
                        : $"{displayVersion} ({major}.{minor}.{currentBuild})";

                    buildNumber = ubrObj != null ? $"{currentBuild}.{ubrObj}" : currentBuild;
                }
            }
            catch { }

            _cachedOsName = osName;
            _cachedOsVersion = osVersion;
            _cachedBuildNumber = buildNumber;
            return (osName, osVersion, buildNumber);
        }

        private string GetSecureBootStatusFast()
        {
            if (_cachedSecureBoot != null)
                return _cachedSecureBoot;

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
                if (key != null)
                {
                    var secureBootValue = key.GetValue("UEFISecureBootEnabled");
                    _cachedSecureBoot = secureBootValue?.ToString() == "1" ? "Enabled" : "Disabled";
                    return _cachedSecureBoot;
                }

                _cachedSecureBoot = "Unsupported / Legacy Boot";
                return _cachedSecureBoot;
            }
            catch
            {
                return "Unknown";
            }
        }

        private string GetTpmStatusFast()
        {
            if (_cachedTpm != null)
                return _cachedTpm;

            try
            {
                var devInfo = new TPM_DEVICE_INFO { structVersion = 1 };
                uint size = (uint)Marshal.SizeOf<TPM_DEVICE_INFO>();
                uint result = Tbsi_GetDeviceInfo(size, ref devInfo);
                if (result == 0)
                {
                    _cachedTpm = devInfo.tpmVersion switch
                    {
                        2 => "Active (v2.0)",
                        1 => "Active (v1.2)",
                        _ => "Active"
                    };
                    return _cachedTpm;
                }
            }
            catch { }

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\TPM\WMI");
                if (key != null)
                {
                    _cachedTpm = "Active (Detected)";
                    return _cachedTpm;
                }
            }
            catch { }

            _cachedTpm = "Not Detected / Disabled";
            return _cachedTpm;
        }

        private static string GetDefenderStatusFast()
        {
            try
            {
                using var sc = new ServiceController("WinDefend");
                if (sc.Status == ServiceControllerStatus.Running)
                {
                    try
                    {
                        using var rtpKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows Defender\Real-Time Protection");
                        var disabled = rtpKey?.GetValue("DisableRealtimeMonitoring");
                        if (disabled != null && disabled.ToString() == "1")
                        {
                            return "Paused (Real-Time Off)";
                        }
                    }
                    catch { }

                    return "Active";
                }

                return "Disabled / Inactive";
            }
            catch
            {
                return "Unknown";
            }
        }

        private static string GetWindowsUpdateStatusFast()
        {
            try
            {
                using var sc = new ServiceController("wuauserv");
                return sc.Status == ServiceControllerStatus.Running ? "Running" : "Stopped (Idle)";
            }
            catch
            {
                return "Unknown";
            }
        }

        public Task<string> GetCpuTemperatureAsync()
        {
            return Task.Run(() =>
            {
                try
                {
                    var options = new System.Management.EnumerationOptions
                    {
                        Timeout = TimeSpan.FromMilliseconds(1200),
                        ReturnImmediately = true
                    };
                    using var searcher = new ManagementObjectSearcher(
                        new ManagementScope(@"root\WMI"),
                        new ObjectQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"),
                        options);

                    foreach (var obj in searcher.Get())
                    {
                        if (obj["CurrentTemperature"] != null)
                        {
                            double kelvinTen = Convert.ToDouble(obj["CurrentTemperature"]);
                            double celsius = (kelvinTen / 10.0) - 273.15;
                            if (celsius > 0 && celsius < 150)
                            {
                                return $"{Math.Round(celsius, 1)} °C";
                            }
                        }
                    }
                }
                catch { }

                return "Unsupported";
            });
        }
    }
}
