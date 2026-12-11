using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;

namespace RotinaDISM.Core.Services
{
    public interface ISettingsService
    {
        string GetLanguage();
        void SetLanguage(string lang);
        string GetTheme();
        void SetTheme(string theme);
        Task<List<MaintenanceSchedule>> GetSchedulesAsync();
        Task SaveScheduleAsync(MaintenanceSchedule schedule);
        Task DeleteScheduleAsync(int id);
        Task<List<string>> GetAppliedTweaksAsync();
        Task SaveAppliedTweakAsync(string tweakId, bool isApplied);
    }

    public interface ISystemInfoService
    {
        Task<SystemInfo> GetSystemInfoAsync();
        Task<SystemInfo> GetFastSystemInfoAsync();
        Task<double> GetCpuUsageAsync();
        Task<(double totalGb, double usedGb)> GetRamUsageAsync();
        Task<List<DiskInfo>> GetDiskUsageAsync();
        Task<string> GetCpuTemperatureAsync();
    }

    public interface ICleanerService
    {
        Task<List<CleanerCategory>> ScanAsync(Action<string> onProgress, CancellationToken cancellationToken);
        Task<long> CleanAsync(List<string> categoryIds, Action<string> onProgress, CancellationToken cancellationToken);
    }

    public interface IDismService
    {
        Task<string> HealthCheckAsync(string mode, Action<string, double> onProgress, CancellationToken cancellationToken); // CheckHealth, ScanHealth, RestoreHealth
        Task<string> CleanComponentStoreAsync(string mode, Action<string, double> onProgress, CancellationToken cancellationToken); // Analyze, Cleanup, ResetBase
        Task<string> MountWimAsync(string wimPath, int imageIndex, string mountDir, Action<string> onProgress);
        Task<string> UnmountWimAsync(string mountDir, bool commitChanges, Action<string> onProgress);
        Task<string> CaptureImageAsync(string wimPath, string captureDir, string imageName, string description, Action<string, double> onProgress, CancellationToken cancellationToken);
        Task<string> ApplyImageAsync(string wimPath, int imageIndex, string targetDir, Action<string> onProgress);
        Task<string> ExportImageAsync(string srcWim, int index, string destWim, Action<string> onProgress);
        Task<string> SplitImageAsync(string srcWim, string destSwm, long sizeMb, Action<string> onProgress);
    }

    public interface IDriverService
    {
        Task<List<DriverInfo>> ListDriversAsync(CancellationToken cancellationToken);
        Task<string> BackupDriversAsync(string destinationFolder, Action<string, double> onProgress, CancellationToken cancellationToken);
        Task<string> RestoreDriversAsync(string sourceFolder, Action<string, double> onProgress, CancellationToken cancellationToken);
        Task<string> AddDriverAsync(string infPath, Action<string> onProgress);
        Task<string> RemoveDriverAsync(string publishedName, Action<string> onProgress);
        Task<List<DriverInfo>> DetectObsoleteDriversAsync(List<DriverInfo> drivers);
    }

    public interface IStartupService
    {
        Task<List<StartupItem>> GetStartupItemsAsync();
        Task<bool> SetStartupItemStateAsync(StartupItem item, bool enable);
    }

    public interface IServiceManagerService
    {
        Task<List<ServiceInfo>> GetServicesAsync();
        Task<bool> ControlServiceAsync(string serviceName, string action); // Start, Stop, Restart
        Task<bool> ChangeStartTypeAsync(string serviceName, string startType); // Automatic, Manual, Disabled
    }

    public interface IWindowsUpdateService
    {
        Task<List<UpdateItem>> SearchUpdatesAsync(Action<string> onProgress, CancellationToken cancellationToken);
        Task<bool> InstallUpdatesAsync(List<string> updateIds, Action<string, double> onProgress, CancellationToken cancellationToken);
        Task<bool> UninstallUpdateAsync(string kbId, Action<string> onProgress);
    }

    public interface IOptimizerService
    {
        Task<bool> ApplyProfileAsync(string profileName, Action<string> onProgress); // Gaming, SSD, Performance, PowerSaver
        Task<bool> RunSsdTrimAsync(string driveLetter);
    }

    public interface ITweakService
    {
        Task<List<TweakItem>> GetTweaksAsync();
        Task<bool> ApplyTweakAsync(TweakItem tweak, bool enable);
    }

    public interface IAppService
    {
        Task<List<AppItem>> GetInstalledAppsAsync();
        Task<bool> UninstallAppAsync(AppItem app, Action<string> onProgress);
        Task<bool> ReinstallUwpAppAsync(string name, Action<string> onProgress);
    }

    public interface INetworkService
    {
        Task<string> FlushDnsAsync();
        Task<string> ResetWinsockAsync();
        Task<string> ResetTcpIpAsync();
        Task<string> PingAsync(string host, CancellationToken cancellationToken);
        Task<string> TracerouteAsync(string host, CancellationToken cancellationToken);
        Task<List<int>> ScanLocalPortsAsync(string host, int startPort, int endPort, Action<int> onProgress, CancellationToken cancellationToken);
        Task<double> SpeedTestAsync(Action<string> onProgress, CancellationToken cancellationToken);
    }

    public interface ISecurityService
    {
        Task<bool> GetDefenderStateAsync();
        Task<bool> SetDefenderStateAsync(bool enable);
        Task<bool> GetFirewallStateAsync();
        Task<bool> SetFirewallStateAsync(bool enable);
        Task<string> GetBitLockerStatusAsync();
        Task<string> GetTpmStatusAsync();
    }

    public interface IBackupService
    {
        Task<bool> CreateRestorePointAsync(string description);
        Task<List<(string date, string desc, string sequenceId)>> GetRestorePointsAsync();
        Task<bool> RestoreToPointAsync(string sequenceId);
        Task<bool> BackupRegistryAsync(string destinationPath);
        Task<bool> RestoreRegistryAsync(string sourcePath);
    }

    public interface IMonitorService
    {
        Task<List<ProcessMonitorItem>> GetProcessesAsync();
        Task<bool> KillProcessAsync(int processId);
    }

    public interface IBenchmarkService
    {
        Task<BenchmarkResult> RunCpuBenchmarkAsync(Action<string> onProgress, CancellationToken cancellationToken);
        Task<BenchmarkResult> RunRamBenchmarkAsync(Action<string> onProgress, CancellationToken cancellationToken);
        Task<BenchmarkResult> RunDiskBenchmarkAsync(string driveLetter, Action<string> onProgress, CancellationToken cancellationToken);
    }

    public interface IAiAssistantService
    {
        Task<string> DiagnosticSystemAsync(SystemInfo sysInfo, List<string> recentLogs, string extraContext);
        Task<string> AnalyzeLogAsync(string logContent);
    }

    public interface IReportService
    {
        Task<string> GenerateReportHtmlAsync(SystemInfo info, List<DriverInfo> drivers, List<UpdateItem> updates, string securitySummary);
    }

    public interface IToolsService
    {
        Task RunCommandAsync(string filename, string arguments, Action<string> onLineRead);
    }

    public static class ThemeManager
    {
        public static Action<string>? OnThemeChanged;
    }
}
