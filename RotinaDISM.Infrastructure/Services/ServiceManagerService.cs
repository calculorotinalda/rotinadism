using System;
using System.Collections.Generic;
using System.Management;
using System.ServiceProcess;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class ServiceManagerService : IServiceManagerService
    {
        public async Task<List<ServiceInfo>> GetServicesAsync()
        {
            var list = new List<ServiceInfo>();
            try
            {
                // Query WMI to get Name, DisplayName, StartMode, State, and PathName (to identify third-party)
                using var searcher = new ManagementObjectSearcher("SELECT Name, DisplayName, StartMode, State, PathName FROM Win32_Service");
                
                await Task.Run(() =>
                {
                    foreach (var obj in searcher.Get())
                    {
                        var name = obj["Name"]?.ToString() ?? string.Empty;
                        var disp = obj["DisplayName"]?.ToString() ?? string.Empty;
                        var mode = obj["StartMode"]?.ToString() ?? "Manual";
                        var state = obj["State"]?.ToString() ?? "Stopped";
                        var path = obj["PathName"]?.ToString() ?? string.Empty;

                        bool isMicrosoft = true;
                        if (!string.IsNullOrEmpty(path))
                        {
                            var lowerPath = path.ToLower();
                            // Check if path is NOT in system folders
                            if (lowerPath.Contains("program files") || 
                                lowerPath.Contains("programfiles") || 
                                lowerPath.Contains("users\\") || 
                                lowerPath.Contains("appdata") ||
                                (!lowerPath.Contains("system32") && !lowerPath.Contains("syswow64") && !lowerPath.Contains("windows\\") && !lowerPath.Contains("microsoft")))
                            {
                                isMicrosoft = false;
                            }
                        }

                        list.Add(new ServiceInfo
                        {
                            Name = name,
                            DisplayName = disp,
                            Status = state,
                            StartType = mode,
                            IsMicrosoft = isMicrosoft
                        });
                    }
                });
            }
            catch { }
            return list;
        }

        public async Task<bool> ControlServiceAsync(string serviceName, string action)
        {
            try
            {
                using var sc = new ServiceController(serviceName);
                if (action.Equals("Start", StringComparison.OrdinalIgnoreCase))
                {
                    if (sc.Status != ServiceControllerStatus.Running)
                    {
                        sc.Start();
                        await Task.Run(() => sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10)));
                    }
                }
                else if (action.Equals("Stop", StringComparison.OrdinalIgnoreCase))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.CanStop)
                    {
                        sc.Stop();
                        await Task.Run(() => sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)));
                    }
                }
                else if (action.Equals("Restart", StringComparison.OrdinalIgnoreCase))
                {
                    if (sc.Status == ServiceControllerStatus.Running && sc.CanStop)
                    {
                        sc.Stop();
                        await Task.Run(() => sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)));
                        sc.Start();
                        await Task.Run(() => sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10)));
                    }
                    else
                    {
                        sc.Start();
                        await Task.Run(() => sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10)));
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> ChangeStartTypeAsync(string serviceName, string startType)
        {
            // startType can be: Automatic, Manual, Disabled
            string scArg = startType.ToLower() switch
            {
                "automatic" => "auto",
                "manual" => "demand",
                "disabled" => "disabled",
                _ => "demand"
            };

            // sc.exe config "serviceName" start= demand|auto|disabled
            string arguments = $"config \"{serviceName}\" start= {scArg}";
            string result = await CommandRunner.RunCommandAsync("sc.exe", arguments);
            return result.Contains("SUCCESS");
        }
    }
}
