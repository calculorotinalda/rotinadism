using System;
using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using RotinaDISM.Core.Services;
using RotinaDISM.Infrastructure.Services;
using RotinaDISM.Application.ViewModels;

namespace RotinaDISM.UI
{
    public partial class App : System.Windows.Application
    {
        public static IServiceProvider ServiceProvider { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                base.OnStartup(e);

                // Register global exception handlers
                AppDomain.CurrentDomain.UnhandledException += (s, args) =>
                {
                    ShowFatalException(args.ExceptionObject as Exception, "AppDomain Unhandled");
                };

                DispatcherUnhandledException += (s, args) =>
                {
                    ShowFatalException(args.Exception, "Dispatcher Unhandled");
                    args.Handled = true; // Prevent app shutdown, allow displaying error
                };

                TaskScheduler.UnobservedTaskException += (s, args) =>
                {
                    ShowFatalException(args.Exception, "Unobserved Task Exception");
                    args.SetObserved();
                };

                // Configure Serilog
                var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                var appDataLog = Path.Combine(appData, "RotinaDISM", "logs", "log.txt");
                var appDataRootLog = Path.Combine(appData, "RotinaDISM", "log.txt");
                var projectRootLog = "C:\\Users\\alll\\Downloads\\rotinadism\\log.txt";
                var baseDirLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log.txt");

                var loggerConfig = new LoggerConfiguration()
                    .MinimumLevel.Debug()
                    .WriteTo.File(appDataLog, rollingInterval: RollingInterval.Day);

                try
                {
                    loggerConfig = loggerConfig.WriteTo.File(appDataRootLog);
                }
                catch { }

                try
                {
                    loggerConfig = loggerConfig.WriteTo.File(projectRootLog);
                }
                catch { }

                try
                {
                    loggerConfig = loggerConfig.WriteTo.File(baseDirLog);
                }
                catch { }

                Log.Logger = loggerConfig.CreateLogger();

                Log.Information("Aplicacao RotinaDISM iniciando...");

                // Set up dependency injection
                var serviceCollection = new ServiceCollection();
                ConfigureServices(serviceCollection);

                ServiceProvider = serviceCollection.BuildServiceProvider();

                // Run initial migrations / initialization if needed
                var settings = ServiceProvider.GetRequiredService<ISettingsService>();
                ApplyAppLanguage(settings.GetLanguage());

                var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                ShowFatalException(ex, "Startup Init Exception");
                Shutdown(-1);
            }
        }

        private void ShowFatalException(Exception? ex, string source)
        {
            if (ex == null) return;
            try { Log.Error(ex, $"Fatal error from {source}"); } catch { }

            System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
            {
                MessageBox.Show(
                    $"Erro fatal capturado ({source}):\n\n{ex.Message}\n\nDetalhes:\n{ex}",
                    "Erro Critico - RotinaDISM",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            });
        }

        private void ConfigureServices(IServiceCollection services)
        {
            // Register infrastructure services
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<ISystemInfoService, SystemInfoService>();
            services.AddSingleton<ICleanerService, CleanerService>();
            services.AddSingleton<IDismService, DismService>();
            services.AddSingleton<IDriverService, DriverService>();
            services.AddSingleton<IStartupService, StartupService>();
            services.AddSingleton<IServiceManagerService, ServiceManagerService>();
            services.AddSingleton<IWindowsUpdateService, WindowsUpdateService>();
            services.AddSingleton<IOptimizerService, OptimizerService>();
            services.AddSingleton<ITweakService, TweakService>();
            services.AddSingleton<IAppService, AppService>();
            services.AddSingleton<INetworkService, NetworkService>();
            services.AddSingleton<ISecurityService, SecurityService>();
            services.AddSingleton<IBackupService, BackupService>();
            services.AddSingleton<IMonitorService, MonitorService>();
            services.AddSingleton<IBenchmarkService, BenchmarkService>();
            services.AddSingleton<IAiAssistantService, AiAssistantService>();
            services.AddSingleton<IReportService, ReportService>();

            // Register ViewModels
            services.AddSingleton<MainViewModel>();
            services.AddTransient<DashboardViewModel>();
            services.AddTransient<CleanerViewModel>();
            services.AddTransient<DismViewModel>();
            services.AddTransient<DriversViewModel>();
            services.AddTransient<ServicesViewModel>();
            services.AddTransient<StartupViewModel>();
            services.AddTransient<UpdatesViewModel>();
            services.AddTransient<TweaksViewModel>();
            services.AddTransient<NetworkViewModel>();
            services.AddTransient<SecurityViewModel>();
            services.AddTransient<BackupViewModel>();
            services.AddTransient<MonitorViewModel>();
            services.AddTransient<ToolsViewModel>();
            services.AddTransient<ConfigViewModel>();
            services.AddTransient<PremiumViewModel>();

            // Register View
            services.AddSingleton<MainWindow>();
        }

        public void ApplyAppLanguage(string lang)
        {
            try
            {
                var dictionary = new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/RotinaDISM.UI;component/Localization/Resources.{lang}.xaml")
                };

                // Remove previous localization dictionaries
                for (int i = Resources.MergedDictionaries.Count - 1; i >= 0; i--)
                {
                    var dict = Resources.MergedDictionaries[i];
                    if (dict.Source != null && dict.Source.OriginalString.Contains("/Localization/Resources."))
                    {
                        Resources.MergedDictionaries.RemoveAt(i);
                    }
                }

                Resources.MergedDictionaries.Add(dictionary);
                Log.Information($"Idioma alterado no app para: {lang}");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Erro ao carregar dicionário de recursos de idioma.");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("Aplicação RotinaDISM encerrando.");
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }
}
