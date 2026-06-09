using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class DismService : IDismService
    {
        private static readonly Regex ProgressRegex = new Regex(@"\[=*\s*(\d+(\.\d+)?)\s*%=*\]", RegexOptions.Compiled);

        public async Task<string> HealthCheckAsync(string mode, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            // Modes: CheckHealth, ScanHealth, RestoreHealth
            string arg = mode.ToLower() switch
            {
                "checkhealth" => "/CheckHealth",
                "scanhealth" => "/ScanHealth",
                "restorehealth" => "/RestoreHealth",
                _ => "/CheckHealth"
            };

            string arguments = $"/Online /Cleanup-Image {arg}";
            return await RunDismCommandAsync(arguments, onProgress, cancellationToken);
        }

        public async Task<string> CleanComponentStoreAsync(string mode, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            // Modes: Analyze, Cleanup, ResetBase
            string arg = mode.ToLower() switch
            {
                "analyze" => "/AnalyzeComponentStore",
                "cleanup" => "/StartComponentCleanup",
                "resetbase" => "/StartComponentCleanup /ResetBase",
                _ => "/AnalyzeComponentStore"
            };

            string arguments = $"/Online /Cleanup-Image {arg}";
            return await RunDismCommandAsync(arguments, onProgress, cancellationToken);
        }

        public async Task<string> MountWimAsync(string wimPath, int imageIndex, string mountDir, Action<string> onProgress)
        {
            string arguments = $"/Mount-Image /ImageFile:\"{wimPath}\" /Index:{imageIndex} /MountDir:\"{mountDir}\"";
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, onProgress);
        }

        public async Task<string> UnmountWimAsync(string mountDir, bool commitChanges, Action<string> onProgress)
        {
            string commitArg = commitChanges ? "/Commit" : "/Discard";
            string arguments = $"/Unmount-Image /MountDir:\"{mountDir}\" {commitArg}";
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, onProgress);
        }

        public async Task<string> CaptureImageAsync(string wimPath, string captureDir, string imageName, string description, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            string arguments = $"/Capture-Image /ImageFile:\"{wimPath}\" /CaptureDir:\"{captureDir}\" /Name:\"{imageName}\" /Description:\"{description}\"";
            return await RunDismCommandAsync(arguments, onProgress, cancellationToken);
        }

        public async Task<string> ApplyImageAsync(string wimPath, int imageIndex, string targetDir, Action<string> onProgress)
        {
            string arguments = $"/Apply-Image /ImageFile:\"{wimPath}\" /Index:{imageIndex} /ApplyDir:\"{targetDir}\"";
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, onProgress);
        }

        public async Task<string> ExportImageAsync(string srcWim, int index, string destWim, Action<string> onProgress)
        {
            string arguments = $"/Export-Image /SourceImageFile:\"{srcWim}\" /SourceIndex:{index} /DestinationImageFile:\"{destWim}\"";
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, onProgress);
        }

        public async Task<string> SplitImageAsync(string srcWim, string destSwm, long sizeMb, Action<string> onProgress)
        {
            string arguments = $"/Split-Image /ImageFile:\"{srcWim}\" /SWMFile:\"{destSwm}\" /FileSize:{sizeMb}";
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, onProgress);
        }

        private async Task<string> RunDismCommandAsync(string arguments, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            double lastPercent = 0;
            return await CommandRunner.RunCommandAsync("dism.exe", arguments, line =>
            {
                double percent = ParseProgress(line);
                if (percent > 0)
                {
                    lastPercent = percent;
                }
                onProgress?.Invoke(line, lastPercent);
            }, cancellationToken);
        }

        private double ParseProgress(string line)
        {
            if (string.IsNullOrEmpty(line)) return -1;
            
            var match = ProgressRegex.Match(line);
            if (match.Success && double.TryParse(match.Groups[1].Value, out double val))
            {
                return val;
            }

            // Simple percentage backup parser
            if (line.Contains("%"))
            {
                var idx = line.IndexOf('%');
                if (idx > 3)
                {
                    var sub = line.Substring(idx - 4, 4).Trim();
                    // Clean non-digit prefix characters
                    int start = 0;
                    while (start < sub.Length && !char.IsDigit(sub[start])) start++;
                    if (start < sub.Length)
                    {
                        var digitStr = sub.Substring(start);
                        if (double.TryParse(digitStr, out double fallbackVal))
                        {
                            return fallbackVal;
                        }
                    }
                }
            }

            return -1;
        }
    }
}
