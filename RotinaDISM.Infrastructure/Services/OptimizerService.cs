using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class OptimizerService : IOptimizerService
    {
        public async Task<bool> ApplyProfileAsync(string profileName, Action<string> onProgress)
        {
            try
            {
                onProgress?.Invoke($"Aplicando o perfil: {profileName}...");

                if (profileName.Equals("Gaming", StringComparison.OrdinalIgnoreCase))
                {
                    // 1. Activate High Performance Power Plan (SCHEME_MIN)
                    onProgress?.Invoke("Definindo plano de energia para Alto Desempenho...");
                    await CommandRunner.RunCommandAsync("powercfg.exe", "/setactive SCHEME_MIN");

                    // 2. Latency tweaks - TCP No Delay, TCP Ack Frequency
                    onProgress?.Invoke("Otimizando latência de rede TCP...");
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", true))
                    {
                        if (key != null)
                        {
                            foreach (var subkeyName in key.GetSubKeyNames())
                            {
                                using var subkey = key.OpenSubKey(subkeyName, true);
                                if (subkey != null)
                                {
                                    subkey.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                                    subkey.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                                }
                            }
                        }
                    }

                    // 3. Disable GameDVR
                    onProgress?.Invoke("Desativando Game DVR em segundo plano...");
                    using (var key = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore", true))
                    {
                        key?.SetValue("GameDVR_Enabled", 0, RegistryValueKind.DWord);
                    }
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", true) ?? 
                                     Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", true))
                    {
                        key?.SetValue("AllowGameDVR", 0, RegistryValueKind.DWord);
                    }
                }
                else if (profileName.Equals("SSD", StringComparison.OrdinalIgnoreCase))
                {
                    // 1. Run TRIM on C:
                    onProgress?.Invoke("Executando comando TRIM na unidade C:...");
                    await RunSsdTrimAsync("C");

                    // 2. Disable SysMain (Superfetch) service since SSDs don't need prefetching
                    onProgress?.Invoke("Desativando serviço SysMain (Superfetch) para SSD...");
                    await CommandRunner.RunCommandAsync("sc.exe", "config SysMain start= disabled");
                    await CommandRunner.RunCommandAsync("sc.exe", "stop SysMain");

                    // 3. Optimize NTFS Memory Usage
                    onProgress?.Invoke("Ajustando cache de memória NTFS...");
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem", true))
                    {
                        key?.SetValue("NtfsMemoryUsage", 2, RegistryValueKind.DWord);
                    }
                }
                else if (profileName.Equals("Performance", StringComparison.OrdinalIgnoreCase))
                {
                    // 1. Max performance power scheme (Ultimate Performance or High Performance)
                    onProgress?.Invoke("Ativando Alto Desempenho...");
                    // Try setting Ultimate Performance (e9a42b02-d5df-448d-aa00-03f14749eb61)
                    var res = await CommandRunner.RunCommandAsync("powercfg.exe", "/setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
                    if (res.Contains("não encontrado") || res.Contains("not found"))
                    {
                        await CommandRunner.RunCommandAsync("powercfg.exe", "/setactive SCHEME_MIN");
                    }

                    // 2. Disable Visual Animations for better responsiveness
                    onProgress?.Invoke("Desativando efeitos visuais supérfluos...");
                    using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", true))
                    {
                        key?.SetValue("VisualFXSetting", 2, RegistryValueKind.DWord); // 2 = Best Performance
                    }
                }
                else if (profileName.Equals("PowerSaver", StringComparison.OrdinalIgnoreCase))
                {
                    // 1. Maximize energy saving (SCHEME_MAX)
                    onProgress?.Invoke("Ativando plano de Economia de Energia...");
                    await CommandRunner.RunCommandAsync("powercfg.exe", "/setactive SCHEME_MAX");
                }

                onProgress?.Invoke($"Perfil {profileName} aplicado com sucesso!");
                return true;
            }
            catch (Exception ex)
            {
                onProgress?.Invoke($"Erro ao aplicar perfil: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RunSsdTrimAsync(string driveLetter)
        {
            var drive = driveLetter.Trim().TrimEnd(':');
            // Run defrag.exe C: /L (TRIM)
            string arguments = $"{drive}: /L";
            string output = await CommandRunner.RunCommandAsync("defrag.exe", arguments);
            return !output.Contains("[ERROR]");
        }
    }
}
