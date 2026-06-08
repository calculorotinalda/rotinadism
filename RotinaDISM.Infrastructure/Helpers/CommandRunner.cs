using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RotinaDISM.Infrastructure.Helpers
{
    public static class CommandRunner
    {
        public static async Task<string> RunCommandAsync(
            string filename, 
            string arguments, 
            Action<string>? onLineRead = null, 
            CancellationToken cancellationToken = default)
        {
            var outputBuilder = new StringBuilder();
            var startInfo = new ProcessStartInfo
            {
                FileName = filename,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var process = new Process { StartInfo = startInfo };

            process.OutputDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                {
                    outputBuilder.AppendLine(e.Data);
                    onLineRead?.Invoke(e.Data);
                }
            };

            process.ErrorDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                {
                    outputBuilder.AppendLine($"[ERROR] {e.Data}");
                    onLineRead?.Invoke($"[ERROR] {e.Data}");
                }
            };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var tcs = new TaskCompletionSource<bool>();
                
                using (cancellationToken.Register(() =>
                {
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill(true);
                        }
                    }
                    catch { }
                    tcs.TrySetCanceled();
                }))
                {
                    // Task to wait for process exit
                    var processExitTask = Task.Run(() =>
                    {
                        process.WaitForExit();
                        return true;
                    });

                    await Task.WhenAny(processExitTask, tcs.Task);
                }

                return outputBuilder.ToString();
            }
            catch (Exception ex)
            {
                return $"Exception running process: {ex.Message}";
            }
        }
    }
}
