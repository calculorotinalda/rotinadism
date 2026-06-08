using System;
using System.Collections.Generic;

namespace RotinaDISM.Core.Models
{
    public class SystemInfo
    {
        public string ComputerName { get; set; } = string.Empty;
        public string OsName { get; set; } = string.Empty;
        public string OsVersion { get; set; } = string.Empty;
        public string BuildNumber { get; set; } = string.Empty;
        public double CpuUsagePercent { get; set; }
        public double RamTotalGb { get; set; }
        public double RamUsedGb { get; set; }
        public double RamUsagePercent => RamTotalGb > 0 ? (RamUsedGb / RamTotalGb) * 100 : 0;
        public List<DiskInfo> Disks { get; set; } = new();
        public string CpuTemperature { get; set; } = "N/A";
        public string WindowsUpdateStatus { get; set; } = "Unknown";
        public string DefenderStatus { get; set; } = "Unknown";
        public string TpmStatus { get; set; } = "Unknown";
        public string SecureBootStatus { get; set; } = "Unknown";
    }

    public class DiskInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long FreeBytes { get; set; }
        public double UsedPercent => TotalBytes > 0 ? ((double)(TotalBytes - FreeBytes) / TotalBytes) * 100 : 0;
    }

    public class CleanerCategory
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public long RecoverableBytes { get; set; }
        public bool IsSelected { get; set; } = true;
    }

    public class DriverInfo
    {
        public string ClassName { get; set; } = string.Empty;
        public string DeviceId { get; set; } = string.Empty;
        public string OriginalName { get; set; } = string.Empty; // e.g. oem12.inf
        public string PublishedName { get; set; } = string.Empty;
        public string ProviderName { get; set; } = string.Empty;
        public string DriverDate { get; set; } = string.Empty;
        public string DriverVersion { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsObsolete { get; set; }
    }

    public class StartupItem
    {
        public string Name { get; set; } = string.Empty;
        public string Command { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty; // Registry run path or Startup folder
        public bool IsEnabled { get; set; }
        public string Type { get; set; } = "Registry"; // Registry, Task, StartupFolder
    }

    public class ServiceInfo
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Status { get; set; } = "Stopped"; // Running, Stopped, Paused, etc.
        public string StartType { get; set; } = "Manual"; // Automatic, Manual, Disabled
        public bool IsMicrosoft { get; set; }
    }

    public class UpdateItem
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string KBArticleId { get; set; } = string.Empty;
        public bool IsInstalled { get; set; }
        public string SupportUrl { get; set; } = string.Empty;
        public string InstallDate { get; set; } = string.Empty;
    }

    public class TweakItem
    {
        public string Id { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty; // Telemetria, Interface, etc.
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Impact { get; set; } = "Low"; // Low, Medium, High
        public string Risk { get; set; } = "Low"; // Low, Medium, High
        public bool Reversible { get; set; } = true;
        public bool IsEnabled { get; set; } // Current state of the system
    }

    public class AppItem
    {
        public string Name { get; set; } = string.Empty;
        public string PackageFullName { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public bool IsUWP { get; set; }
    }

    public class ProcessMonitorItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public double CpuPercent { get; set; }
        public long RamBytes { get; set; }
        public double RamMb => (double)RamBytes / (1024 * 1024);
        public string DiskActivity { get; set; } = "0 B/s";
        public string NetworkActivity { get; set; } = "0 B/s";
    }

    public class BenchmarkResult
    {
        public string TestName { get; set; } = string.Empty;
        public double Score { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTime TestedAt { get; set; } = DateTime.Now;
    }

    public class MaintenanceSchedule
    {
        public int Id { get; set; }
        public string TaskType { get; set; } = "Cleanup"; // Cleanup, Backup, Update
        public string Frequency { get; set; } = "Weekly"; // Daily, Weekly, Monthly
        public int Hour { get; set; } = 12;
        public int Minute { get; set; } = 0;
        public bool IsEnabled { get; set; }
        public string LastRun { get; set; } = "Never";
    }
}
