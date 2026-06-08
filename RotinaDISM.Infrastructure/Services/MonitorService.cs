using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class MonitorService : IMonitorService
    {
        public async Task<List<ProcessMonitorItem>> GetProcessesAsync()
        {
            var list = new List<ProcessMonitorItem>();
            try
            {
                // Query WMI pre-calculated Performance Data for Processes (extremely fast and pre-formatted)
                using var searcher = new ManagementObjectSearcher(
                    "SELECT IDProcess, Name, PercentProcessorTime, WorkingSetPrivate, IOReadBytesPerSec, IOWriteBytesPerSec FROM Win32_PerfFormattedData_PerfProc_Process");
                
                await Task.Run(() =>
                {
                    foreach (var obj in searcher.Get())
                    {
                        var id = Convert.ToInt32(obj["IDProcess"] ?? 0);
                        var name = obj["Name"]?.ToString() ?? "Idle";
                        var cpu = Convert.ToDouble(obj["PercentProcessorTime"] ?? 0.0);
                        var ram = Convert.ToInt64(obj["WorkingSetPrivate"] ?? 0);
                        var readIo = Convert.ToInt64(obj["IOReadBytesPerSec"] ?? 0);
                        var writeIo = Convert.ToInt64(obj["IOWriteBytesPerSec"] ?? 0);

                        if (id == 0 || name.Equals("_Total", StringComparison.OrdinalIgnoreCase) || name.Equals("Idle", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Normalize CPU percentage for multi-core processors
                        // WMI returns values that can exceed 100% (e.g. 800% for 8 cores).
                        // We will divide by CPU count or present as is, but dividing is more standard.
                        double cores = Environment.ProcessorCount;
                        double normalizedCpu = Math.Round(cpu / cores, 1);

                        long totalIo = readIo + writeIo;
                        string ioStr = FormatSpeed(totalIo);

                        list.Add(new ProcessMonitorItem
                        {
                            Id = id,
                            Name = name,
                            CpuPercent = normalizedCpu,
                            RamBytes = ram,
                            DiskActivity = ioStr,
                            NetworkActivity = "0 B/s" // Network I/O requires ETW or advanced sockets, standard is 0 B/s or mock.
                        });
                    }
                });

                // Sort by CPU usage or RAM
                list.Sort((x, y) => y.CpuPercent.CompareTo(x.CpuPercent));
            }
            catch
            {
                // Fallback using standard Process API if WMI fails
                try
                {
                    var processes = Process.GetProcesses();
                    foreach (var p in processes)
                    {
                        try
                        {
                            list.Add(new ProcessMonitorItem
                            {
                                Id = p.Id,
                                Name = p.ProcessName,
                                CpuPercent = 0.0, // Instantly querying process cpu time needs two samples
                                RamBytes = p.WorkingSet64,
                                DiskActivity = "N/A",
                                NetworkActivity = "N/A"
                            });
                        }
                        catch { }
                    }
                }
                catch { }
            }
            return list;
        }

        public Task<bool> KillProcessAsync(int processId)
        {
            try
            {
                var proc = Process.GetProcessById(processId);
                proc.Kill(true);
                return Task.FromResult(true);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        private static string FormatSpeed(long bytesPerSec)
        {
            string[] suffix = { "B/s", "KB/s", "MB/s", "GB/s" };
            int i;
            double dblBid = bytesPerSec;
            for (i = 0; i < suffix.Length && bytesPerSec >= 1024; i++, bytesPerSec /= 1024)
            {
                dblBid = bytesPerSec / 1024.0;
            }
            return $"{dblBid:0.#} {suffix[i]}";
        }
    }
}
