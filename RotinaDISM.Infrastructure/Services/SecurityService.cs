using System;
using System.Management;
using System.ServiceProcess;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class SecurityService : ISecurityService
    {
        public async Task<bool> GetDefenderStateAsync()
        {
            try
            {
                using var sc = new ServiceController("WinDefend");
                if (sc.Status == ServiceControllerStatus.Running)
                {
                    // Secondary check: real-time protection policy
                    using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection");
                    if (key != null)
                    {
                        var disableRt = key.GetValue("DisableRealtimeMonitoring");
                        if (disableRt != null && Convert.ToInt32(disableRt) == 1)
                        {
                            return false;
                        }
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        public async Task<bool> SetDefenderStateAsync(bool enable)
        {
            try
            {
                // Disable/Enable using powershell Set-MpPreference
                int val = enable ? 0 : 1;
                string psCommand = $"Set-MpPreference -DisableRealtimeMonitoring ${(!enable).ToString().ToLower()}";
                await CommandRunner.RunCommandAsync("powershell.exe", $"-NoProfile -NonInteractive -Command \"{psCommand}\"");

                // Toggle via policy registry keys
                using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", true))
                {
                    key.SetValue("DisableRealtimeMonitoring", val, RegistryValueKind.DWord);
                }
                using (var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows Defender", true))
                {
                    key.SetValue("DisableAntiSpyware", val, RegistryValueKind.DWord);
                }
                
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> GetFirewallStateAsync()
        {
            try
            {
                string output = await CommandRunner.RunCommandAsync("netsh.exe", "advfirewall show allprofiles state");
                return output.Contains("ON") || output.Contains("Ativo");
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> SetFirewallStateAsync(bool enable)
        {
            try
            {
                string state = enable ? "on" : "off";
                string output = await CommandRunner.RunCommandAsync("netsh.exe", $"advfirewall set allprofiles state {state}");
                return output.Contains("Ok") || output.Contains("OK");
            }
            catch
            {
                return false;
            }
        }

        public async Task<string> GetBitLockerStatusAsync()
        {
            try
            {
                // Query Win32_EncryptableVolume via WMI
                using var searcher = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftVolumeEncryption", "SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume");
                string status = "";
                foreach (var obj in searcher.Get())
                {
                    var drive = obj["DriveLetter"]?.ToString() ?? "";
                    var prot = obj["ProtectionStatus"]?.ToString() ?? "0";
                    
                    string protStr = prot == "1" ? "Protegido (BitLocker Ativo)" : "Não Protegido";
                    status += $"{drive} {protStr}; ";
                }

                if (string.IsNullOrEmpty(status))
                {
                    return "Inativo ou Não Suportado nesta edição";
                }
                return status.TrimEnd(' ', ';');
            }
            catch
            {
                return "Inativo ou Não Suportado";
            }
        }

        public async Task<string> GetTpmStatusAsync()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftTpm", "SELECT IsEnabled_InitialValue, IsActivated_InitialValue, SpecVersion FROM Win32_Tpm");
                foreach (var obj in searcher.Get())
                {
                    var enabled = obj["IsEnabled_InitialValue"]?.ToString() ?? "false";
                    var version = obj["SpecVersion"]?.ToString() ?? "2.0";
                    if (enabled.Equals("true", StringComparison.OrdinalIgnoreCase))
                    {
                        return $"Ativo (Versão {version})";
                    }
                }
            }
            catch { }
            return "Desativado ou Não Encontrado";
        }
    }
}
