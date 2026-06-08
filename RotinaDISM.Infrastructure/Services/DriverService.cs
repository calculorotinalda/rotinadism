using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class DriverService : IDriverService
    {
        public async Task<List<DriverInfo>> ListDriversAsync(CancellationToken cancellationToken)
        {
            var drivers = new List<DriverInfo>();
            string output = await CommandRunner.RunCommandAsync("pnputil.exe", "/enum-drivers", null, cancellationToken);
            
            var lines = output.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            DriverInfo? current = null;

            foreach (var line in lines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                var idx = trimmed.IndexOf(':');
                if (idx < 0) continue;

                var key = trimmed.Substring(0, idx).Trim();
                var val = trimmed.Substring(idx + 1).Trim();

                if (key.Equals("Published Name", StringComparison.OrdinalIgnoreCase))
                {
                    if (current != null) drivers.Add(current);
                    current = new DriverInfo { PublishedName = val };
                }
                else if (current != null)
                {
                    if (key.Equals("Original Name", StringComparison.OrdinalIgnoreCase))
                    {
                        current.OriginalName = val;
                    }
                    else if (key.Equals("Provider Name", StringComparison.OrdinalIgnoreCase))
                    {
                        current.ProviderName = val;
                    }
                    else if (key.Equals("Class Name", StringComparison.OrdinalIgnoreCase))
                    {
                        current.ClassName = val;
                    }
                    else if (key.Equals("Driver Date", StringComparison.OrdinalIgnoreCase))
                    {
                        current.DriverDate = val;
                    }
                    else if (key.Equals("Driver Version", StringComparison.OrdinalIgnoreCase))
                    {
                        current.DriverVersion = val;
                    }
                    else if (key.Equals("Signer Name", StringComparison.OrdinalIgnoreCase) || key.Equals("Driver Description", StringComparison.OrdinalIgnoreCase))
                    {
                        current.Description = val;
                    }
                }
            }

            if (current != null) drivers.Add(current);
            return drivers;
        }

        public async Task<string> BackupDriversAsync(string destinationFolder, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            if (!Directory.Exists(destinationFolder))
            {
                Directory.CreateDirectory(destinationFolder);
            }

            onProgress?.Invoke("Iniciando exportação de drivers pelo DISM...", 10);
            
            // dism.exe /Online /Export-Driver /Destination:"destinationFolder"
            string arguments = $"/Online /Export-Driver /Destination:\"{destinationFolder}\"";
            double progress = 10;
            string result = await CommandRunner.RunCommandAsync("dism.exe", arguments, line =>
            {
                if (line.Contains("Exportando") || line.Contains("Exporting"))
                {
                    progress = Math.Min(95, progress + 2);
                }
                onProgress?.Invoke(line, progress);
            }, cancellationToken);

            onProgress?.Invoke("Exportação de drivers concluída!", 100);
            return result;
        }

        public async Task<string> RestoreDriversAsync(string sourceFolder, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            if (!Directory.Exists(sourceFolder))
            {
                return "Erro: Pasta de origem não encontrada.";
            }

            onProgress?.Invoke("Iniciando restauração de drivers via pnputil...", 10);
            // pnputil /add-driver "sourceFolder\*.inf" /subdirs /install
            string arguments = $"/add-driver \"{Path.Combine(sourceFolder, "*.inf")}\" /subdirs /install";
            double progress = 10;
            string result = await CommandRunner.RunCommandAsync("pnputil.exe", arguments, line =>
            {
                if (line.Contains("adicionado") || line.Contains("added") || line.Contains("instalar") || line.Contains("installing"))
                {
                    progress = Math.Min(95, progress + 3);
                }
                onProgress?.Invoke(line, progress);
            }, cancellationToken);

            onProgress?.Invoke("Restauração de drivers concluída!", 100);
            return result;
        }

        public async Task<string> AddDriverAsync(string infPath, Action<string> onProgress)
        {
            // pnputil /add-driver "infPath" /install
            string arguments = $"/add-driver \"{infPath}\" /install";
            return await CommandRunner.RunCommandAsync("pnputil.exe", arguments, onProgress);
        }

        public async Task<string> RemoveDriverAsync(string publishedName, Action<string> onProgress)
        {
            // pnputil /delete-driver publishedName /force
            string arguments = $"/delete-driver {publishedName} /force";
            return await CommandRunner.RunCommandAsync("pnputil.exe", arguments, onProgress);
        }

        public Task<List<DriverInfo>> DetectObsoleteDriversAsync(List<DriverInfo> drivers)
        {
            // Find drivers with the same provider name and class name, where there is a newer version
            var obsolete = new List<DriverInfo>();
            var groupDict = new Dictionary<string, DriverInfo>();

            foreach (var drv in drivers)
            {
                // Create a unique key for the driver description or original name
                string key = $"{drv.ProviderName}_{drv.ClassName}_{drv.OriginalName}";
                if (groupDict.TryGetValue(key, out var existing))
                {
                    // Compare dates / versions
                    if (CompareVersions(drv.DriverVersion, existing.DriverVersion) > 0)
                    {
                        existing.IsObsolete = true;
                        obsolete.Add(existing);
                        groupDict[key] = drv;
                    }
                    else
                    {
                        drv.IsObsolete = true;
                        obsolete.Add(drv);
                    }
                }
                else
                {
                    groupDict[key] = drv;
                }
            }

            return Task.FromResult(obsolete);
        }

        private int CompareVersions(string v1, string v2)
        {
            try
            {
                var cleanV1 = Regex.Replace(v1, @"[^\d\.]", "");
                var cleanV2 = Regex.Replace(v2, @"[^\d\.]", "");

                if (Version.TryParse(cleanV1, out Version? ver1) && Version.TryParse(cleanV2, out Version? ver2))
                {
                    return ver1.CompareTo(ver2);
                }
            }
            catch { }
            return string.Compare(v1, v2, StringComparison.Ordinal);
        }
    }
}
