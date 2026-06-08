using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Infrastructure.Services
{
    public class WindowsUpdateService : IWindowsUpdateService
    {
        public async Task<List<UpdateItem>> SearchUpdatesAsync(Action<string> onProgress, CancellationToken cancellationToken)
        {
            var updateItems = new List<UpdateItem>();
            onProgress?.Invoke("Conectando ao serviço Windows Update...");

            await Task.Run(() =>
            {
                try
                {
                    Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (sessionType == null) throw new Exception("COM type Microsoft.Update.Session not found.");
                    
                    dynamic session = Activator.CreateInstance(sessionType)!;
                    dynamic searcher = session.CreateUpdateSearcher();
                    
                    onProgress?.Invoke("Procurando atualizações pendentes (isso pode levar alguns minutos)...");
                    
                    // Filter: not installed, not hidden, software type
                    dynamic searchResult = searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");
                    dynamic updates = searchResult.Updates;
                    int count = updates.Count;
                    
                    onProgress?.Invoke($"Foram encontradas {count} atualizações.");

                    for (int i = 0; i < count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        dynamic update = updates.Item(i);
                        string title = update.Title ?? "Atualização Sem Título";
                        string desc = update.Description ?? "";
                        
                        string kbId = "";
                        try
                        {
                            dynamic kbArticles = update.KBArticleIDs;
                            if (kbArticles.Count > 0)
                            {
                                kbId = kbArticles.Item(0);
                            }
                        }
                        catch { }

                        updateItems.Add(new UpdateItem
                        {
                            Id = update.Identity.UpdateID,
                            Title = title,
                            Description = desc,
                            KBArticleId = kbId,
                            IsInstalled = false,
                            SupportUrl = update.SupportUrl ?? ""
                        });
                    }
                }
                catch (Exception ex)
                {
                    onProgress?.Invoke($"Erro ao buscar atualizações: {ex.Message}");
                }
            }, cancellationToken);

            return updateItems;
        }

        public async Task<bool> InstallUpdatesAsync(List<string> updateIds, Action<string, double> onProgress, CancellationToken cancellationToken)
        {
            onProgress?.Invoke("Iniciando processo de instalação das atualizações...", 5);

            return await Task.Run(() =>
            {
                try
                {
                    Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
                    if (sessionType == null) return false;
                    
                    dynamic session = Activator.CreateInstance(sessionType)!;
                    dynamic searcher = session.CreateUpdateSearcher();
                    
                    // 1. Search again to get the actual COM update objects
                    dynamic searchResult = searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");
                    dynamic updates = searchResult.Updates;
                    
                    Type? updateCollType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl");
                    dynamic updatesToDownload = Activator.CreateInstance(updateCollType!)!;

                    for (int i = 0; i < updates.Count; i++)
                    {
                        dynamic update = updates.Item(i);
                        string updateId = update.Identity.UpdateID;
                        if (updateIds.Contains(updateId))
                        {
                            updatesToDownload.Add(update);
                        }
                    }

                    if (updatesToDownload.Count == 0)
                    {
                        onProgress?.Invoke("Nenhuma atualização correspondente foi encontrada para instalar.", 100);
                        return true;
                    }

                    // 2. Download
                    onProgress?.Invoke($"Baixando {updatesToDownload.Count} atualizações...", 20);
                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = updatesToDownload;
                    downloader.Download();
                    
                    cancellationToken.ThrowIfCancellationRequested();

                    // 3. Install
                    onProgress?.Invoke("Instalando atualizações (por favor, não desligue o computador)...", 60);
                    dynamic installer = session.CreateUpdateInstaller();
                    installer.Updates = updatesToDownload;
                    dynamic installResult = installer.Install();
                    
                    int resultCode = installResult.ResultCode;
                    onProgress?.Invoke($"Concluído. Código de resultado: {resultCode}", 100);
                    return true;
                }
                catch (Exception ex)
                {
                    onProgress?.Invoke($"Erro durante a instalação: {ex.Message}", 100);
                    return false;
                }
            }, cancellationToken);
        }

        public async Task<bool> UninstallUpdateAsync(string kbId, Action<string> onProgress)
        {
            onProgress?.Invoke($"Iniciando a remoção da atualização KB{kbId}...");
            // wusa.exe /uninstall /kb:XXXXXXX /quiet /norestart
            string arguments = $"/uninstall /kb:{kbId} /quiet /norestart";
            string result = await CommandRunner.RunCommandAsync("wusa.exe", arguments, onProgress);
            onProgress?.Invoke("Processo de desinstalação finalizado.");
            return true;
        }
    }
}
