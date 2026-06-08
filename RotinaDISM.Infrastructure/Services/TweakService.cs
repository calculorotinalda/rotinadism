using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;

namespace RotinaDISM.Infrastructure.Services
{
    public class TweakService : ITweakService
    {
        private readonly List<TweakDefinition> _definitions;

        public TweakService()
        {
            _definitions = new List<TweakDefinition>
            {
                new(
                    "disable_telemetry",
                    "Telemetria",
                    "Desativar Telemetria do Windows",
                    "Bloqueia o envio de relatórios de uso e dados de diagnóstico para a Microsoft.",
                    "Low", "Low", true,
                    RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, 1
                ),
                new(
                    "disable_cortana",
                    "Cortana",
                    "Desativar Assistente Cortana",
                    "Desativa a assistente virtual Cortana e remove a integração no menu de busca.",
                    "Low", "Low", true,
                    RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0, 1
                ),
                new(
                    "disable_widgets",
                    "Widgets",
                    "Desativar Painel de Widgets (Windows 11)",
                    "Oculta e desativa o serviço de Widgets da barra de tarefas, economizando RAM.",
                    "Medium", "Low", true,
                    RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, 1
                ),
                new(
                    "disable_copilot",
                    "Copilot",
                    "Desativar Integração Copilot",
                    "Remove o ícone e desativa o assistente inteligente Copilot integrado ao sistema.",
                    "Medium", "Low", true,
                    RegistryHive.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, 0
                ),
                new(
                    "disable_onedrive",
                    "OneDrive",
                    "Impedir uso do OneDrive para Armazenamento",
                    "Bloqueia a inicialização automática e integração do OneDrive com o Explorador de Arquivos.",
                    "Medium", "Low", true,
                    RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1, 0
                ),
                new(
                    "disable_suggestions",
                    "Privacidade",
                    "Desativar Sugestões e Experiências Personalizadas",
                    "Bloqueia sugestões, dicas de configurações e anúncios direcionados no menu iniciar.",
                    "Low", "Low", true,
                    RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", 0, 1
                )
            };
        }

        public Task<List<TweakItem>> GetTweaksAsync()
        {
            var list = new List<TweakItem>();
            foreach (var def in _definitions)
            {
                list.Add(new TweakItem
                {
                    Id = def.Id,
                    Category = def.Category,
                    Title = def.Title,
                    Description = def.Description,
                    Impact = def.Impact,
                    Risk = def.Risk,
                    Reversible = def.Reversible,
                    IsEnabled = CheckTweakState(def)
                });
            }
            return Task.FromResult(list);
        }

        public Task<bool> ApplyTweakAsync(TweakItem tweak, bool enable)
        {
            var def = _definitions.Find(d => d.Id == tweak.Id);
            if (def == null) return Task.FromResult(false);

            try
            {
                using var rootKey = RegistryKey.OpenBaseKey(def.Hive, RegistryView.Registry64);
                using var key = rootKey.CreateSubKey(def.SubKeyPath, true);

                if (enable)
                {
                    key.SetValue(def.ValueName, def.ActiveValue, RegistryValueKind.DWord);
                }
                else
                {
                    // Restore default or delete key
                    if (def.DefaultValue == null)
                    {
                        key.DeleteValue(def.ValueName, false);
                    }
                    else
                    {
                        key.SetValue(def.ValueName, def.DefaultValue, RegistryValueKind.DWord);
                    }
                }
                tweak.IsEnabled = enable;
                return Task.FromResult(true);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        private bool CheckTweakState(TweakDefinition def)
        {
            try
            {
                using var rootKey = RegistryKey.OpenBaseKey(def.Hive, RegistryView.Registry64);
                using var key = rootKey.OpenSubKey(def.SubKeyPath, false);
                if (key == null) return false;

                var val = key.GetValue(def.ValueName);
                if (val == null) return false;

                return Convert.ToInt32(val) == Convert.ToInt32(def.ActiveValue);
            }
            catch
            {
                return false;
            }
        }

        private class TweakDefinition
        {
            public string Id { get; }
            public string Category { get; }
            public string Title { get; }
            public string Description { get; }
            public string Impact { get; }
            public string Risk { get; }
            public bool Reversible { get; }
            public RegistryHive Hive { get; }
            public string SubKeyPath { get; }
            public string ValueName { get; }
            public object ActiveValue { get; }
            public object? DefaultValue { get; }

            public TweakDefinition(
                string id, string category, string title, string description, string impact, string risk, bool reversible,
                RegistryHive hive, string subKeyPath, string valueName, object activeValue, object? defaultValue)
            {
                Id = id;
                Category = category;
                Title = title;
                Description = description;
                Impact = impact;
                Risk = risk;
                Reversible = reversible;
                Hive = hive;
                SubKeyPath = subKeyPath;
                ValueName = valueName;
                ActiveValue = activeValue;
                DefaultValue = defaultValue;
            }
        }
    }
}
