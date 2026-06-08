using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class ReportService : IReportService
    {
        public Task<string> GenerateReportHtmlAsync(SystemInfo info, List<DriverInfo> drivers, List<UpdateItem> updates, string securitySummary)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang='pt-BR'>");
            sb.AppendLine("<head>");
            sb.AppendLine("    <meta charset='UTF-8'>");
            sb.AppendLine("    <title>Relatório de Saúde do Sistema - RotinaDISM</title>");
            sb.AppendLine("    <style>");
            sb.AppendLine("        body { font-family: 'Segoe UI', Arial, sans-serif; background-color: #f3f4f6; color: #1f2937; margin: 0; padding: 20px; }");
            sb.AppendLine("        .container { max-width: 1000px; margin: 0 auto; background-color: #ffffff; padding: 30px; border-radius: 12px; box-shadow: 0 4px 6px -1px rgba(0,0,0,0.1); }");
            sb.AppendLine("        header { display: flex; justify-content: space-between; align-items: center; border-bottom: 2px solid #e5e7eb; padding-bottom: 15px; margin-bottom: 25px; }");
            sb.AppendLine("        h1 { color: #2563eb; margin: 0; font-size: 26px; }");
            sb.AppendLine("        .timestamp { color: #6b7280; font-size: 14px; }");
            sb.AppendLine("        .section { margin-bottom: 30px; }");
            sb.AppendLine("        h2 { color: #1e3a8a; border-left: 4px solid #2563eb; padding-left: 10px; font-size: 20px; margin-top: 0; }");
            sb.AppendLine("        .grid { display: grid; grid-template-columns: repeat(2, 1fr); gap: 15px; margin-bottom: 20px; }");
            sb.AppendLine("        .card { background-color: #f9fafb; padding: 15px; border-radius: 8px; border: 1px solid #f3f4f6; }");
            sb.AppendLine("        .card-title { font-weight: bold; color: #4b5563; font-size: 13px; margin-bottom: 5px; text-transform: uppercase; }");
            sb.AppendLine("        .card-value { font-size: 16px; color: #111827; }");
            sb.AppendLine("        table { width: 100%; border-collapse: collapse; margin-top: 10px; }");
            sb.AppendLine("        th, td { text-align: left; padding: 12px; border-bottom: 1px solid #e5e7eb; }");
            sb.AppendLine("        th { background-color: #f3f4f6; color: #374151; font-weight: 600; }");
            sb.AppendLine("        .badge { display: inline-block; padding: 4px 8px; font-size: 12px; font-weight: bold; border-radius: 4px; }");
            sb.AppendLine("        .badge-ok { background-color: #d1fae5; color: #065f46; }");
            sb.AppendLine("        .badge-warn { background-color: #fef3c7; color: #92400e; }");
            sb.AppendLine("    </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("    <div class='container'>");
            sb.AppendLine("        <header>");
            sb.AppendLine("            <div>");
            sb.AppendLine("                <h1>RotinaDISM - Relatório de Suporte Técnico</h1>");
            sb.AppendLine("                <span class='timestamp'>Gerado em: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "</span>");
            sb.AppendLine("            </div>");
            sb.AppendLine("            <div style='text-align: right;'>");
            sb.AppendLine("                <span style='font-weight: bold; color: #2563eb;'>RotinaDISM Premium</span>");
            sb.AppendLine("            </div>");
            sb.AppendLine("        </header>");

            // 1. System Info
            sb.AppendLine("        <div class='section'>");
            sb.AppendLine("            <h2>Informações Básicas do Sistema</h2>");
            sb.AppendLine("            <div class='grid'>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Nome do Computador</div><div class='card-value'>{info.ComputerName}</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Sistema Operacional</div><div class='card-value'>{info.OsName} ({info.OsVersion})</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Build Instalada</div><div class='card-value'>{info.BuildNumber}</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Memória RAM Instalada</div><div class='card-value'>{info.RamTotalGb:0.##} GB</div></div>");
            sb.AppendLine("            </div>");
            sb.AppendLine("        </div>");

            // 2. Hardware Resource & Health Status
            sb.AppendLine("        <div class='section'>");
            sb.AppendLine("            <h2>Saúde e Status de Segurança</h2>");
            sb.AppendLine("            <div class='grid'>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Microsoft Defender</div><div class='card-value'>{info.DefenderStatus}</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Secure Boot</div><div class='card-value'>{info.SecureBootStatus}</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Chip TPM</div><div class='card-value'>{info.TpmStatus}</div></div>");
            sb.AppendLine($"                <div class='card'><div class='card-title'>Segurança Geral</div><div class='card-value'>{securitySummary}</div></div>");
            sb.AppendLine("            </div>");
            sb.AppendLine("        </div>");

            // 3. Drive Status
            sb.AppendLine("        <div class='section'>");
            sb.AppendLine("            <h2>Uso de Disco</h2>");
            sb.AppendLine("            <table>");
            sb.AppendLine("                <thead><tr><th>Unidade</th><th>Rótulo</th><th>Capacidade</th><th>Espaço Livre</th><th>Uso (%)</th></tr></thead>");
            sb.AppendLine("                <tbody>");
            foreach (var d in info.Disks)
            {
                var totalGb = d.TotalBytes / (1024.0 * 1024 * 1024);
                var freeGb = d.FreeBytes / (1024.0 * 1024 * 1024);
                sb.AppendLine($"                    <tr><td>{d.Name}</td><td>{d.Label}</td><td>{totalGb:0.##} GB</td><td>{freeGb:0.##} GB</td><td>{d.UsedPercent:0.##}%</td></tr>");
            }
            sb.AppendLine("                </tbody>");
            sb.AppendLine("            </table>");
            sb.AppendLine("        </div>");

            // 4. Drivers Info (obsolete or backup count)
            sb.AppendLine("        <div class='section'>");
            sb.AppendLine("            <h2>Drivers Instalados (Amostra / Status)</h2>");
            sb.AppendLine($"            <p>Total de drivers listados no sistema: <strong>{drivers.Count}</strong></p>");
            if (drivers.Count > 0)
            {
                sb.AppendLine("            <table>");
                sb.AppendLine("                <thead><tr><th>Nome Publicado</th><th>Classe</th><th>Provedor</th><th>Data</th><th>Versão</th></tr></thead>");
                sb.AppendLine("                <tbody>");
                // Take a sample of 10 drivers to avoid bloated report size
                int count = 0;
                foreach (var drv in drivers)
                {
                    if (count++ >= 15) break;
                    sb.AppendLine($"                    <tr><td>{drv.PublishedName}</td><td>{drv.ClassName}</td><td>{drv.ProviderName}</td><td>{drv.DriverDate}</td><td>{drv.DriverVersion}</td></tr>");
                }
                sb.AppendLine("                </tbody>");
                sb.AppendLine("            </table>");
            }
            sb.AppendLine("        </div>");

            // 5. Windows Updates
            sb.AppendLine("        <div class='section'>");
            sb.AppendLine("            <h2>Atualizações do Windows</h2>");
            sb.AppendLine($"            <p>Estado do Serviço: <strong>{info.WindowsUpdateStatus}</strong></p>");
            if (updates.Count > 0)
            {
                sb.AppendLine("            <table>");
                sb.AppendLine("                <thead><tr><th>KB Artigo</th><th>Título</th><th>Status</th></tr></thead>");
                sb.AppendLine("                <tbody>");
                foreach (var up in updates)
                {
                    sb.AppendLine($"                    <tr><td>KB{up.KBArticleId}</td><td>{up.Title}</td><td><span class='badge badge-warn'>Pendente</span></td></tr>");
                }
                sb.AppendLine("                </tbody>");
                sb.AppendLine("            </table>");
            }
            else
            {
                sb.AppendLine("            <p>Nenhuma atualização crítica pendente detectada no momento.</p>");
            }
            sb.AppendLine("        </div>");

            sb.AppendLine("    </div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            return Task.FromResult(sb.ToString());
        }
    }
}
