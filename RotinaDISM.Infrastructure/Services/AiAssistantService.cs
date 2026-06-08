using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class AiAssistantService : IAiAssistantService
    {
        private readonly HttpClient _httpClient;

        public AiAssistantService()
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        }

        public async Task<string> DiagnosticSystemAsync(SystemInfo sysInfo, List<string> recentLogs, string extraContext)
        {
            // First check if Ollama is running locally on port 11434
            bool ollamaAvailable = await CheckOllamaAvailabilityAsync();

            var promptBuilder = new StringBuilder();
            promptBuilder.AppendLine("Você é o assistente técnico local do RotinaDISM.");
            promptBuilder.AppendLine("Com base nas informações do sistema abaixo, faça um diagnóstico rápido e sugira otimizações ou correções:");
            promptBuilder.AppendLine($"- Nome: {sysInfo.ComputerName}");
            promptBuilder.AppendLine($"- OS: {sysInfo.OsName} ({sysInfo.OsVersion}) Build {sysInfo.BuildNumber}");
            promptBuilder.AppendLine($"- Uso de CPU: {sysInfo.CpuUsagePercent}%");
            promptBuilder.AppendLine($"- Uso de RAM: {sysInfo.RamUsedGb:0.##} GB / {sysInfo.RamTotalGb:0.##} GB");
            promptBuilder.AppendLine($"- Secure Boot: {sysInfo.SecureBootStatus}");
            promptBuilder.AppendLine($"- Defender: {sysInfo.DefenderStatus}");
            promptBuilder.AppendLine($"- TPM: {sysInfo.TpmStatus}");

            if (recentLogs.Count > 0)
            {
                promptBuilder.AppendLine("- Logs de erro recentes:");
                foreach (var log in recentLogs)
                {
                    promptBuilder.AppendLine($"  * {log}");
                }
            }

            if (!string.IsNullOrEmpty(extraContext))
            {
                promptBuilder.AppendLine($"- Mensagem do usuário: {extraContext}");
            }

            if (ollamaAvailable)
            {
                try
                {
                    return await CallOllamaGenerateAsync(promptBuilder.ToString());
                }
                catch (Exception ex)
                {
                    return GetOfflineRuleDiagnostic(sysInfo, recentLogs, extraContext) + $"\n\n*(Nota: Ocorreu um erro ao conectar à IA local: {ex.Message})*";
                }
            }
            else
            {
                return GetOfflineRuleDiagnostic(sysInfo, recentLogs, extraContext);
            }
        }

        public async Task<string> AnalyzeLogAsync(string logContent)
        {
            bool ollamaAvailable = await CheckOllamaAvailabilityAsync();
            if (ollamaAvailable)
            {
                try
                {
                    string prompt = $"Analise detalhadamente o log de erro a seguir e sugira uma solução técnica passo a passo:\n\n{logContent}";
                    return await CallOllamaGenerateAsync(prompt);
                }
                catch
                {
                    return GetOfflineLogAnalysis(logContent);
                }
            }
            return GetOfflineLogAnalysis(logContent);
        }

        private async Task<bool> CheckOllamaAvailabilityAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("http://127.0.0.1:11434/api/tags");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        private async Task<string> CallOllamaGenerateAsync(string prompt)
        {
            // Call local Ollama API
            var payload = new
            {
                model = "llama3", // Fallback model or default
                prompt = prompt,
                stream = false
            };

            string jsonPayload = System.Text.Json.JsonSerializer.Serialize(payload);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("http://127.0.0.1:11434/api/generate", content);
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                // Parse "response" field
                using var doc = System.Text.Json.JsonDocument.Parse(jsonResponse);
                if (doc.RootElement.TryGetProperty("response", out var respProp))
                {
                    return respProp.GetString() ?? "IA local retornou resposta vazia.";
                }
            }

            throw new Exception("Local LLM response failed.");
        }

        private string GetOfflineRuleDiagnostic(SystemInfo sysInfo, List<string> recentLogs, string extraContext)
        {
            var sb = new StringBuilder();
            sb.AppendLine("### 🛠️ Diagnóstico Técnico Local (Modo Offline)");
            sb.AppendLine("O assistente local da IA analisou seu sistema e gerou as seguintes recomendações:\n");

            bool warnings = false;

            // 1. Check RAM
            if (sysInfo.RamUsagePercent > 80)
            {
                sb.AppendLine("* **⚠️ Alta Utilização de RAM:** O seu consumo de memória está acima de 80%.");
                sb.AppendLine("  * *Ação:* Vá ao módulo **Inicialização** e desative programas desnecessários de terceiro, ou aplique o **Perfil Gamer/Performance** no Otimizador.");
                warnings = true;
            }

            // 2. Check Secure Boot
            if (sysInfo.SecureBootStatus.Contains("Disabled"))
            {
                sb.AppendLine("* **🛡️ Secure Boot Desativado:** A inicialização segura impede que malwares interfiram na inicialização.");
                sb.AppendLine("  * *Ação:* Reinicie o computador, acesse a BIOS/UEFI e ative o Secure Boot.");
                warnings = true;
            }

            // 3. Check TPM
            if (sysInfo.TpmStatus.Contains("Disabled") || sysInfo.TpmStatus.Contains("Not Detected"))
            {
                sb.AppendLine("* **🔑 TPM Desativado/Não Encontrado:** O chip TPM 2.0 é essencial para recursos de segurança avançados e requisitos do Windows 11.");
                sb.AppendLine("  * *Ação:* Ative o TPM (PTT no Intel ou fTPM na AMD) através da tela de configurações da BIOS.");
                warnings = true;
            }

            // 4. Log checks
            foreach (var log in recentLogs)
            {
                var lowerLog = log.ToLower();
                if (lowerLog.Contains("ntfs") || lowerLog.Contains("disk"))
                {
                    sb.AppendLine("* **💾 Erro de Disco Detectado:** Há registros de erros do driver de armazenamento ou NTFS.");
                    sb.AppendLine("  * *Ação:* Execute a ferramenta **CHKDSK** no módulo **Ferramentas** para verificar integridade física.");
                    warnings = true;
                    break;
                }
                if (lowerLog.Contains("windowsupdate") || lowerLog.Contains("wuauserv"))
                {
                    sb.AppendLine("* **🔄 Erro no Windows Update:** Foram detectados erros nas atualizações em segundo plano.");
                    sb.AppendLine("  * *Ação:* Execute o **RestoreHealth** no módulo **DISM** para reparar os arquivos corrompidos.");
                    warnings = true;
                    break;
                }
            }

            if (!warnings)
            {
                sb.AppendLine("* **✅ Sistema Saudável:** O assistente não encontrou anormalidades críticas nos parâmetros analisados!");
                sb.AppendLine("  * *Ação:* Mantenha o sistema atualizado e execute a **Limpeza Avançada** mensalmente.");
            }

            sb.AppendLine("\n*(Para diagnósticos avançados com IA generativa, instale e execute o Ollama localmente com o modelo Llama3)*");
            return sb.ToString();
        }

        private string GetOfflineLogAnalysis(string logContent)
        {
            var sb = new StringBuilder();
            sb.AppendLine("### 🔍 Análise Offline de Log");
            sb.AppendLine("Aqui está a interpretação padrão baseada nas regras locais:\n");

            var lowerLog = logContent.ToLower();
            if (lowerLog.Contains("0x8007") || lowerLog.Contains("0x8024"))
            {
                sb.AppendLine("* **Tipo de Erro:** Falha no Windows Update / Instalação de pacotes.");
                sb.AppendLine("* **Causa Comum:** Arquivos temporários de download do Windows Update corrompidos.");
                sb.AppendLine("* **Resolução sugerida:**");
                sb.AppendLine("  1. Vá ao módulo **Limpeza**, selecione 'Cache do Windows Update' e limpe.");
                sb.AppendLine("  2. Vá ao módulo **DISM**, e execute o 'RestoreHealth'.");
                sb.AppendLine("  3. Abra os serviços e reinicie o 'Windows Update'.");
            }
            else if (lowerLog.Contains("dcom") || lowerLog.Contains("10016"))
            {
                sb.AppendLine("* **Tipo de Erro:** DCOM Event ID 10016.");
                sb.AppendLine("* **Causa Comum:** Erro comum de permissões que não causa instabilidade real no sistema.");
                sb.AppendLine("* **Resolução sugerida:** Pode ser ignorado com segurança. Esse erro é comum em todas as instalações padrão do Windows.");
            }
            else
            {
                sb.AppendLine("* **Tipo de Erro:** Não catalogado nas regras estáticas.");
                sb.AppendLine("* **Resolução geral:** Recomendamos rodar o comando SFC /Scannow via módulo **Ferramentas** e verificar se há atualizações pendentes.");
            }

            return sb.ToString();
        }
    }
}
