using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class CleanerService : ICleanerService
    {
        private readonly List<CleanerDefinition> _definitions;

        public CleanerService()
        {
            var userTemp = Path.GetTempPath();
            var winTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
            var prefetch = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
            var softDist = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");
            var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs");
            var winevt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "winevt", "Logs");
            var minidump = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
            var memoryDmp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "memory.dmp");
            var winOld = @"C:\Windows.old";
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var thumbCache = Path.Combine(localAppData, "Microsoft", "Windows", "Explorer");

            var edgeCache = Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache");
            var chromeCache = Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache");

            _definitions = new List<CleanerDefinition>
            {
                new("temp_user", "Arquivos Temporários de Usuário", "Arquivos criados por aplicativos em execução.", new[] { userTemp }),
                new("temp_sys", "Arquivos Temporários do Sistema", "Arquivos temporários criados pelo próprio Windows.", new[] { winTemp }),
                new("prefetch", "Prefetch", "Arquivos de pré-carregamento do Windows para otimizar inicializações.", new[] { prefetch }),
                new("update_cache", "Cache do Windows Update", "Instaladores baixados pelo Windows Update que já foram instalados.", new[] { softDist }),
                new("system_logs", "Logs do Sistema", "Logs gerais de aplicações e diagnósticos do sistema.", new[] { logPath, winevt }),
                new("dumps", "Dumps de Memória e Minidumps", "Relatórios gerados após travamentos ou erros graves (tela azul).", new[] { minidump }, new[] { memoryDmp }),
                new("win_old", "Pasta Windows.old", "Instalações anteriores do Windows preservadas após atualizações de versão.", new[] { winOld }),
                new("thumbnails", "Cache de Miniaturas (Thumbnails)", "Banco de dados de visualização de imagens do Explorer.", new[] { thumbCache }, null, "*.db"),
                new("edge_cache", "Cache do Microsoft Edge", "Arquivos temporários armazenados pelo navegador Edge.", new[] { edgeCache }),
                new("chrome_cache", "Cache do Google Chrome", "Arquivos temporários armazenados pelo navegador Chrome.", new[] { chromeCache })
            };
        }

        public async Task<List<CleanerCategory>> ScanAsync(Action<string> onProgress, CancellationToken cancellationToken)
        {
            var categories = new List<CleanerCategory>();

            foreach (var def in _definitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                onProgress?.Invoke($"Verificando {def.Name}...");

                long size = await Task.Run(() => GetCategorySize(def), cancellationToken);

                categories.Add(new CleanerCategory
                {
                    Id = def.Id,
                    Name = def.Name,
                    Description = def.Description,
                    RecoverableBytes = size,
                    IsSelected = size > 0
                });
            }

            onProgress?.Invoke("Análise concluída.");
            return categories;
        }

        public async Task<long> CleanAsync(List<string> categoryIds, Action<string> onProgress, CancellationToken cancellationToken)
        {
            long totalCleaned = 0;

            foreach (var def in _definitions)
            {
                if (!categoryIds.Contains(def.Id)) continue;
                cancellationToken.ThrowIfCancellationRequested();
                onProgress?.Invoke($"Limpando {def.Name}...");

                long cleaned = await Task.Run(() => ClearCategory(def, onProgress), cancellationToken);
                totalCleaned += cleaned;
            }

            onProgress?.Invoke($"Limpeza concluída! Total recuperado: {FormatBytes(totalCleaned)}");
            return totalCleaned;
        }

        private long GetCategorySize(CleanerDefinition def)
        {
            long size = 0;

            if (def.Directories != null)
            {
                foreach (var dir in def.Directories)
                {
                    if (Directory.Exists(dir))
                    {
                        try
                        {
                            var di = new DirectoryInfo(dir);
                            var searchPattern = def.SearchPattern ?? "*";
                            size += di.EnumerateFiles(searchPattern, SearchOption.AllDirectories)
                                      .Sum(f => f.Length);
                        }
                        catch { }
                    }
                }
            }

            if (def.Files != null)
            {
                foreach (var file in def.Files)
                {
                    if (File.Exists(file))
                    {
                        try
                        {
                            size += new FileInfo(file).Length;
                        }
                        catch { }
                    }
                }
            }

            return size;
        }

        private long ClearCategory(CleanerDefinition def, Action<string> onProgress)
        {
            long cleanedBytes = 0;

            if (def.Directories != null)
            {
                foreach (var dir in def.Directories)
                {
                    if (!Directory.Exists(dir)) continue;

                    try
                    {
                        var di = new DirectoryInfo(dir);
                        var searchPattern = def.SearchPattern ?? "*";
                        
                        foreach (var file in di.EnumerateFiles(searchPattern, SearchOption.AllDirectories))
                        {
                            try
                            {
                                long len = file.Length;
                                file.Delete();
                                cleanedBytes += len;
                            }
                            catch
                            {
                                // Skip files in use / locked
                            }
                        }

                        // Try to clean subdirectories if doing a full directory sweep
                        if (searchPattern == "*")
                        {
                            foreach (var subDir in di.EnumerateDirectories())
                            {
                                try
                                {
                                    subDir.Delete(true);
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }

            if (def.Files != null)
            {
                foreach (var file in def.Files)
                {
                    if (File.Exists(file))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.Delete(file);
                            cleanedBytes += len;
                        }
                        catch { }
                    }
                }
            }

            return cleanedBytes;
        }

        private string FormatBytes(long bytes)
        {
            string[] Suffix = { "B", "KB", "MB", "GB", "TB" };
            int i;
            double dblBid = bytes;
            for (i = 0; i < Suffix.Length && bytes >= 1024; i++, bytes /= 1024)
            {
                dblBid = bytes / 1024.0;
            }
            return $"{dblBid:0.##} {Suffix[i]}";
        }

        private class CleanerDefinition
        {
            public string Id { get; }
            public string Name { get; }
            public string Description { get; }
            public string[]? Directories { get; }
            public string[]? Files { get; }
            public string? SearchPattern { get; }

            public CleanerDefinition(string id, string name, string description, string[]? directories = null, string[]? files = null, string? searchPattern = null)
            {
                Id = id;
                Name = name;
                Description = description;
                Directories = directories;
                Files = files;
                SearchPattern = searchPattern;
            }
        }
    }
}
