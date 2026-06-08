using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class AppService : IAppService
    {
        public async Task<List<AppItem>> GetInstalledAppsAsync()
        {
            var apps = new List<AppItem>();

            // 1. Scan Desktop Apps from Registry (HKLM, HKLM 32-bit, and HKCU)
            await Task.Run(() =>
            {
                ScanRegistryUninstall(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", apps);
                ScanRegistryUninstall(Registry.LocalMachine, @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall", apps);
                ScanRegistryUninstall(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", apps);
            });

            // 2. Scan UWP Apps via PowerShell Get-AppxPackage
            try
            {
                string psCommand = "Get-AppxPackage -AllUsers | Select-Object Name, PackageFullName, Version, PublisherId | ConvertTo-Json -Compress";
                string json = await CommandRunner.RunCommandAsync("powershell.exe", $"-NoProfile -NonInteractive -Command \"{psCommand}\"");
                
                // Let's parse this JSON manually or via a quick string search to avoid serializer issues
                // A quick line-by-line parsing is very robust
                var lines = json.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    if (line.StartsWith("[") || line.StartsWith("]")) continue;
                    
                    // JSON format: {"Name":"...","PackageFullName":"...","Version":"...","PublisherId":"..."}
                    // A simple regex or string parsing works perfectly
                    if (line.Contains("\"Name\":") && line.Contains("\"PackageFullName\":"))
                    {
                        var name = ExtractJsonValue(line, "Name");
                        var pkgFullName = ExtractJsonValue(line, "PackageFullName");
                        var version = ExtractJsonValue(line, "Version");
                        var publisher = ExtractJsonValue(line, "PublisherId");

                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(pkgFullName))
                        {
                            apps.Add(new AppItem
                            {
                                Name = name,
                                PackageFullName = pkgFullName,
                                Version = version,
                                Publisher = publisher,
                                IsUWP = true
                            });
                        }
                    }
                }
            }
            catch { }

            return apps;
        }

        public async Task<bool> UninstallAppAsync(AppItem app, Action<string> onProgress)
        {
            if (app.IsUWP)
            {
                onProgress?.Invoke($"Desinstalando aplicativo UWP: {app.Name}...");
                // Remove-AppxPackage -AllUsers -Package pkgFullName
                string psCommand = $"Remove-AppxPackage -AllUsers -Package {app.PackageFullName}";
                string result = await CommandRunner.RunCommandAsync("powershell.exe", $"-NoProfile -NonInteractive -Command \"{psCommand}\"", onProgress);
                return !result.Contains("[ERROR]");
            }
            else
            {
                // Desktop app: locate UninstallString and run it
                onProgress?.Invoke($"Desinstalando aplicativo Desktop: {app.Name}...");
                string uninstallString = await Task.Run(() => GetDesktopUninstallString(app.Name));
                
                if (string.IsNullOrEmpty(uninstallString))
                {
                    onProgress?.Invoke("Erro: String de desinstalação não encontrada no registro.");
                    return false;
                }

                onProgress?.Invoke($"Executando: {uninstallString}");
                // Execute uninstall command
                // Standard command parsing (handle quotes, arguments)
                string exec = uninstallString;
                string args = "";
                if (uninstallString.StartsWith("\""))
                {
                    var endQuoteIdx = uninstallString.IndexOf('"', 1);
                    if (endQuoteIdx > 0)
                    {
                        exec = uninstallString.Substring(1, endQuoteIdx - 1);
                        args = uninstallString.Substring(endQuoteIdx + 1).Trim();
                    }
                }
                else
                {
                    var spaceIdx = uninstallString.IndexOf(' ');
                    if (spaceIdx > 0)
                    {
                        exec = uninstallString.Substring(0, spaceIdx);
                        args = uninstallString.Substring(spaceIdx + 1).Trim();
                    }
                }

                // Add silent flags if it's MSI (MsiExec /X{GUID} /qn)
                if (exec.ToLower().Contains("msiexec.exe") && !args.ToLower().Contains("/qn"))
                {
                    args += " /qn /norestart";
                }

                await CommandRunner.RunCommandAsync(exec, args, onProgress);
                return true;
            }
        }

        public async Task<bool> ReinstallUwpAppAsync(string name, Action<string> onProgress)
        {
            onProgress?.Invoke($"Reinstalando aplicativo padrão UWP: {name}...");
            // PowerShell to reinstall default app
            string psCommand = $"Get-AppxPackage -allusers *{name}* | Foreach {{Add-AppxPackage -DisableDevelopmentMode -Register \\\"$($_.InstallLocation)\\AppXManifest.xml\\\"}}";
            string result = await CommandRunner.RunCommandAsync("powershell.exe", $"-NoProfile -NonInteractive -Command \"{psCommand}\"", onProgress);
            return !result.Contains("[ERROR]");
        }

        private void ScanRegistryUninstall(RegistryKey rootKey, string subKeyPath, List<AppItem> list)
        {
            try
            {
                using var key = rootKey.OpenSubKey(subKeyPath);
                if (key == null) return;

                foreach (var subkeyName in key.GetSubKeyNames())
                {
                    using var subkey = key.OpenSubKey(subkeyName);
                    if (subkey == null) continue;

                    var name = subkey.GetValue("DisplayName")?.ToString();
                    var ver = subkey.GetValue("DisplayVersion")?.ToString() ?? "";
                    var pub = subkey.GetValue("Publisher")?.ToString() ?? "";
                    var parent = subkey.GetValue("ParentKeyName")?.ToString();

                    // Skip system updates, components, and duplicates
                    if (string.IsNullOrEmpty(name) || !string.IsNullOrEmpty(parent)) continue;
                    var systemComponent = subkey.GetValue("SystemComponent");
                    if (systemComponent != null && Convert.ToInt32(systemComponent) == 1) continue;

                    list.Add(new AppItem
                    {
                        Name = name,
                        Version = ver,
                        Publisher = pub,
                        IsUWP = false
                    });
                }
            }
            catch { }
        }

        private string GetDesktopUninstallString(string displayName)
        {
            string searchReg(RegistryKey rootKey, string path)
            {
                using var key = rootKey.OpenSubKey(path);
                if (key == null) return "";
                foreach (var subkeyName in key.GetSubKeyNames())
                {
                    using var subkey = key.OpenSubKey(subkeyName);
                    if (subkey == null) continue;
                    var name = subkey.GetValue("DisplayName")?.ToString();
                    if (name == displayName)
                    {
                        return subkey.GetValue("UninstallString")?.ToString() ?? "";
                    }
                }
                return "";
            }

            var str = searchReg(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (!string.IsNullOrEmpty(str)) return str;

            str = searchReg(Registry.LocalMachine, @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            if (!string.IsNullOrEmpty(str)) return str;

            str = searchReg(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            return str;
        }

        private string ExtractJsonValue(string line, string key)
        {
            try
            {
                var search = $"\"{key}\":\"";
                var idx = line.IndexOf(search);
                if (idx < 0) return "";
                var start = idx + search.Length;
                var end = line.IndexOf("\"", start);
                if (end < 0) return "";
                return line.Substring(start, end - start);
            }
            catch
            {
                return "";
            }
        }
    }
}
