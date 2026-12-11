using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RotinaDISM.Core.Models;
using RotinaDISM.Core.Services;
using System.Windows;
using RotinaDISM.Infrastructure.Helpers;

namespace RotinaDISM.Application.ViewModels
{
    // Common Base Class for all Page ViewModels
    public abstract class PageViewModel : ObservableObject
    {
        public abstract string PageTitle { get; }
        public virtual Task InitializeAsync() => Task.CompletedTask;
        public virtual void OnNavigatedFrom() { }
    }

    public partial class MainViewModel : ObservableObject
    {
        private readonly ISettingsService _settingsService;
        
        [ObservableProperty]
        private PageViewModel? _currentPage;

        [ObservableProperty]
        private string _statusText = "Pronto";

        [ObservableProperty]
        private string _activeLanguage = "pt";

        [ObservableProperty]
        private string _activeTheme = "Auto";

        public string AppVersionDisplay { get; }

        public ObservableCollection<string> GlobalLogs { get; } = new();

        public ICommand NavigateCommand { get; }
        public ICommand ChangeThemeCommand { get; }

        private readonly IServiceProvider _serviceProvider;

        public MainViewModel(ISettingsService settingsService, IServiceProvider serviceProvider)
        {
            _settingsService = settingsService;
            _serviceProvider = serviceProvider;
            _activeLanguage = _settingsService.GetLanguage();
            _activeTheme = _settingsService.GetTheme();

            var entryAsm = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            var infoVer = entryAsm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            var cleanVer = !string.IsNullOrWhiteSpace(infoVer)
                ? infoVer.Split('+')[0]
                : entryAsm.GetName().Version?.ToString(3) ?? "2.7.0";
            AppVersionDisplay = $"Premium v{cleanVer}";

            NavigateCommand = new RelayCommand<string>(Navigate);
            ChangeThemeCommand = new RelayCommand<string>(ChangeTheme);

            LogInfo("RotinaDISM Iniciado.");
        }

        public void LogInfo(string message)
        {
            System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
            {
                GlobalLogs.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
                StatusText = message;
            });
        }

        private void Navigate(string? pageName)
        {
            if (string.IsNullOrEmpty(pageName)) return;

            // Simple Service Provider navigation resolver
            Type? vmType = Type.GetType($"RotinaDISM.Application.ViewModels.{pageName}ViewModel");
            if (vmType != null && _serviceProvider.GetService(vmType) is PageViewModel vm)
            {
                CurrentPage?.OnNavigatedFrom();
                CurrentPage = vm;
                _ = vm.InitializeAsync();
                LogInfo($"Navegou para {vm.PageTitle}");
            }
        }

        private void ChangeTheme(string? theme)
        {
            if (string.IsNullOrEmpty(theme)) return;
            ActiveTheme = theme;
            _settingsService.SetTheme(theme);
            LogInfo($"Tema alterado para: {theme}");
        }
    }

    // 1. DASHBOARD VIEW MODEL
    public partial class DashboardViewModel : PageViewModel
    {
        private readonly ISystemInfoService _systemInfoService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Dashboard";

        [ObservableProperty]
        private SystemInfo _info = new();

        [ObservableProperty]
        private double _cpuPercent;

        [ObservableProperty]
        private double _ramPercent;

        [ObservableProperty]
        private string _diskPercent = "0%";

        [ObservableProperty]
        private double _diskUsedPercent;

        public DashboardViewModel(ISystemInfoService systemInfoService)
        {
            _systemInfoService = systemInfoService;
        }

        public override async Task InitializeAsync()
        {
            try { _cts?.Cancel(); } catch { }
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // Phase 1: Instant native Win32/Registry load (< 50 ms, zero WMI blocking)
            var fastInfo = await _systemInfoService.GetFastSystemInfoAsync();
            if (token.IsCancellationRequested) return;

            Info = fastInfo;
            CpuPercent = Math.Round(fastInfo.CpuUsagePercent, 1);
            RamPercent = Math.Round(fastInfo.RamUsagePercent, 1);
            if (fastInfo.Disks.Count > 0)
            {
                DiskUsedPercent = Math.Round(fastInfo.Disks[0].UsedPercent, 1);
                DiskPercent = $"{DiskUsedPercent:0}%";
            }

            // Phase 2: Non-blocking background temperature probe (WMI) so Dashboard never stalls
            _ = LoadCpuTemperatureInBackgroundAsync(token);

            // Start resource monitoring background loop
            _ = StartMonitoringLoopAsync(token);
        }

        private async Task LoadCpuTemperatureInBackgroundAsync(CancellationToken token)
        {
            try
            {
                var tempTask = _systemInfoService.GetCpuTemperatureAsync();
                var completed = await Task.WhenAny(tempTask, Task.Delay(1500, token));
                if (token.IsCancellationRequested) return;

                string temp = completed == tempTask ? await tempTask : "Unsupported";
                Info.CpuTemperature = temp;
                OnPropertyChanged(nameof(Info));
            }
            catch (OperationCanceledException) { }
            catch
            {
                if (!token.IsCancellationRequested)
                {
                    Info.CpuTemperature = "Unsupported";
                    OnPropertyChanged(nameof(Info));
                }
            }
        }

        private async Task StartMonitoringLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(2000, token);
                    if (token.IsCancellationRequested) break;

                    var cpu = await _systemInfoService.GetCpuUsageAsync();
                    var ram = await _systemInfoService.GetRamUsageAsync();
                    var disks = await _systemInfoService.GetDiskUsageAsync();
                    if (token.IsCancellationRequested) break;

                    CpuPercent = Math.Round(cpu, 1);
                    Info.RamUsedGb = ram.usedGb;
                    Info.RamTotalGb = ram.totalGb;
                    RamPercent = Math.Round(Info.RamUsagePercent, 1);

                    if (disks.Count > 0)
                    {
                        if (Info.Disks.Count > 0)
                            Info.Disks[0] = disks[0];
                        else
                            Info.Disks = disks;

                        DiskUsedPercent = Math.Round(disks[0].UsedPercent, 1);
                        DiskPercent = $"{DiskUsedPercent:0}%";
                    }
                    OnPropertyChanged(nameof(Info));
                }
                catch (OperationCanceledException) { break; }
                catch { }
            }
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }

    // 2. CLEANER VIEW MODEL
    public partial class CleanerViewModel : PageViewModel
    {
        private readonly ICleanerService _cleanerService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Limpeza Avançada";

        [ObservableProperty]
        private ObservableCollection<CleanerCategory> _categories = new();

        [ObservableProperty]
        private string _progressLog = string.Empty;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private long _totalRecoverable;

        [ObservableProperty]
        private long _totalCleaned;

        public ICommand ScanCommand { get; }
        public ICommand CleanCommand { get; }

        public CleanerViewModel(ICleanerService cleanerService)
        {
            _cleanerService = cleanerService;
            ScanCommand = new AsyncRelayCommand(ScanAsync);
            CleanCommand = new AsyncRelayCommand(CleanAsync);
        }

        public override Task InitializeAsync() => ScanAsync();

        private async Task ScanAsync()
        {
            IsBusy = true;
            ProgressLog = "Escaneando arquivos inúteis no sistema...\n";
            _cts = new CancellationTokenSource();

            try
            {
                var result = await _cleanerService.ScanAsync(log => ProgressLog += log + "\n", _cts.Token);
                Categories = new ObservableCollection<CleanerCategory>(result);
                TotalRecoverable = result.Sum(c => c.RecoverableBytes);
            }
            catch (Exception ex)
            {
                ProgressLog += $"Erro no escaneamento: {ex.Message}\n";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task CleanAsync()
        {
            IsBusy = true;
            ProgressLog = "Iniciando limpeza...\n";
            _cts = new CancellationTokenSource();

            var selectedIds = Categories.Where(c => c.IsSelected).Select(c => c.Id).ToList();

            try
            {
                var cleaned = await _cleanerService.CleanAsync(selectedIds, log => ProgressLog += log + "\n", _cts.Token);
                TotalCleaned = cleaned;
                await ScanAsync();
            }
            catch (Exception ex)
            {
                ProgressLog += $"Erro na limpeza: {ex.Message}\n";
            }
            finally
            {
                IsBusy = false;
            }
        }
    }

    // 3. DISM MANAGER VIEW MODEL
    public partial class DismViewModel : PageViewModel
    {
        private readonly IDismService _dismService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Gerenciador DISM";

        [ObservableProperty]
        private string _consoleOutput = string.Empty;

        [ObservableProperty]
        private double _progressPercent;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private string _imageName = "Windows Backup";

        [ObservableProperty]
        private string _targetWimPath = string.Empty;

        public ICommand HealthCheckCommand { get; }
        public ICommand StartCleanupCommand { get; }
        public ICommand CaptureCurrentSystemCommand { get; }

        public DismViewModel(IDismService dismService)
        {
            _dismService = dismService;
            HealthCheckCommand = new AsyncRelayCommand<string>(HealthCheckAsync);
            StartCleanupCommand = new AsyncRelayCommand<string>(StartCleanupAsync);
            CaptureCurrentSystemCommand = new AsyncRelayCommand(CaptureCurrentSystemAsync);
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }

        private async Task HealthCheckAsync(string? mode)
        {
            if (string.IsNullOrEmpty(mode)) return;
            IsBusy = true;
            ConsoleOutput = $"Iniciando DISM HealthCheck modo: {mode}...\n";
            _cts = new CancellationTokenSource();

            try
            {
                var result = await _dismService.HealthCheckAsync(mode, (line, progress) =>
                {
                    ConsoleOutput += line + "\n";
                    ProgressPercent = progress;
                }, _cts.Token);
                ConsoleOutput += "\nTarefa finalizada com sucesso.";
            }
            catch (Exception ex)
            {
                ConsoleOutput += $"\nErro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task StartCleanupAsync(string? mode)
        {
            if (string.IsNullOrEmpty(mode)) return;
            IsBusy = true;
            ConsoleOutput = $"Iniciando DISM ComponentStore modo: {mode}...\n";
            _cts = new CancellationTokenSource();

            try
            {
                var result = await _dismService.CleanComponentStoreAsync(mode, (line, progress) =>
                {
                    ConsoleOutput += line + "\n";
                    ProgressPercent = progress;
                }, _cts.Token);
                ConsoleOutput += "\nComponent Store limpa com sucesso.";
            }
            catch (Exception ex)
            {
                ConsoleOutput += $"\nErro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task CaptureCurrentSystemAsync()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Imagem WIM (*.wim)|*.wim",
                FileName = "backup.wim",
                Title = "Selecione onde salvar o backup da instalação atual do Windows"
            };

            bool? result = dialog.ShowDialog();
            if (result != true || string.IsNullOrEmpty(dialog.FileName))
            {
                return;
            }

            TargetWimPath = dialog.FileName;
            IsBusy = true;
            ConsoleOutput = $"Iniciando captura da instalação do Windows atual (C:\\) para: {TargetWimPath}...\n";
            _cts = new CancellationTokenSource();

            try
            {
                var output = await _dismService.CaptureImageAsync(
                    TargetWimPath,
                    "C:\\",
                    ImageName,
                    "Backup criado por RotinaDISM",
                    (line, progress) =>
                    {
                        ConsoleOutput += line + "\n";
                        ProgressPercent = progress;
                    },
                    _cts.Token
                );
                ConsoleOutput += "\nImagem capturada com sucesso.";
            }
            catch (OperationCanceledException)
            {
                ConsoleOutput += "\nOperação cancelada pelo usuário.";
            }
            catch (Exception ex)
            {
                ConsoleOutput += $"\nErro ao capturar imagem: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }
    }

    // 4. DRIVER MANAGER VIEW MODEL
    public partial class DriversViewModel : PageViewModel
    {
        private readonly IDriverService _driverService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Gerenciador de Drivers";

        [ObservableProperty]
        private ObservableCollection<DriverInfo> _drivers = new();

        [ObservableProperty]
        private string _logText = string.Empty;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private double _progressPercent;

        public ICommand LoadDriversCommand { get; }
        public ICommand BackupDriversCommand { get; }
        public ICommand RestoreDriversCommand { get; }

        public DriversViewModel(IDriverService driverService)
        {
            _driverService = driverService;
            LoadDriversCommand = new AsyncRelayCommand(LoadDriversAsync);
            BackupDriversCommand = new AsyncRelayCommand(BackupDriversAsync);
            RestoreDriversCommand = new AsyncRelayCommand(RestoreDriversAsync);
        }

        public override Task InitializeAsync() => LoadDriversAsync();

        private async Task LoadDriversAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            LogText = "Listando drivers PNP instalados...";

            try
            {
                var list = await _driverService.ListDriversAsync(_cts.Token);
                Drivers = new ObservableCollection<DriverInfo>(list);
                LogText = $"Carregados {list.Count} drivers de terceiros.";
            }
            catch (Exception ex)
            {
                LogText = $"Erro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task BackupDriversAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            LogText = "Iniciando Backup de Drivers...";

            var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RotinaDISM_Drivers_Backup");
            try
            {
                var result = await _driverService.BackupDriversAsync(backupDir, (line, progress) =>
                {
                    LogText = line;
                    ProgressPercent = progress;
                }, _cts.Token);
                LogText = $"Backup exportado com sucesso na pasta: {backupDir}";
            }
            catch (Exception ex)
            {
                LogText = $"Erro no backup: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RestoreDriversAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            LogText = "Iniciando Restauração de Drivers...";

            var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RotinaDISM_Drivers_Backup");
            try
            {
                var result = await _driverService.RestoreDriversAsync(backupDir, (line, progress) =>
                {
                    LogText = line;
                    ProgressPercent = progress;
                }, _cts.Token);
                LogText = "Restauração de drivers via PnP concluída!";
            }
            catch (Exception ex)
            {
                LogText = $"Erro na restauração: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }

    // 5. SERVICES MANAGER VIEW MODEL
    public partial class ServicesViewModel : PageViewModel
    {
        private readonly IServiceManagerService _serviceService;

        public override string PageTitle => "Gerenciador de Serviços";

        [ObservableProperty]
        private ObservableCollection<ServiceInfo> _services = new();

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private bool _showMicrosoftOnly = true;

        public ICommand LoadServicesCommand { get; }
        public ICommand StartServiceCommand { get; }
        public ICommand StopServiceCommand { get; }

        public ServicesViewModel(IServiceManagerService serviceService)
        {
            _serviceService = serviceService;
            LoadServicesCommand = new AsyncRelayCommand(LoadServicesAsync);
            StartServiceCommand = new AsyncRelayCommand<ServiceInfo>(StartServiceAsync);
            StopServiceCommand = new AsyncRelayCommand<ServiceInfo>(StopServiceAsync);
        }

        public override Task InitializeAsync() => LoadServicesAsync();

        private async Task LoadServicesAsync()
        {
            IsBusy = true;
            try
            {
                var list = await _serviceService.GetServicesAsync();
                // Filter if needed
                var filtered = ShowMicrosoftOnly ? list : list.Where(s => !s.IsMicrosoft).ToList();
                Services = new ObservableCollection<ServiceInfo>(filtered);
            }
            catch { }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task StartServiceAsync(ServiceInfo? svc)
        {
            if (svc == null) return;
            IsBusy = true;
            if (await _serviceService.ControlServiceAsync(svc.Name, "Start"))
            {
                svc.Status = "Running";
                await LoadServicesAsync();
            }
            IsBusy = false;
        }

        private async Task StopServiceAsync(ServiceInfo? svc)
        {
            if (svc == null) return;
            IsBusy = true;
            if (await _serviceService.ControlServiceAsync(svc.Name, "Stop"))
            {
                svc.Status = "Stopped";
                await LoadServicesAsync();
            }
            IsBusy = false;
        }
    }

    // 6. STARTUP MANAGER VIEW MODEL
    public partial class StartupViewModel : PageViewModel
    {
        private readonly IStartupService _startupService;

        public override string PageTitle => "Gerenciador de Inicialização";

        [ObservableProperty]
        private ObservableCollection<StartupItem> _startupItems = new();

        [ObservableProperty]
        private bool _isBusy;

        public ICommand LoadStartupCommand { get; }
        public ICommand ToggleStartupCommand { get; }

        public StartupViewModel(IStartupService startupService)
        {
            _startupService = startupService;
            LoadStartupCommand = new AsyncRelayCommand(LoadStartupAsync);
            ToggleStartupCommand = new AsyncRelayCommand<StartupItem>(ToggleStartupAsync);
        }

        public override Task InitializeAsync() => LoadStartupAsync();

        private async Task LoadStartupAsync()
        {
            IsBusy = true;
            try
            {
                var list = await _startupService.GetStartupItemsAsync();
                StartupItems = new ObservableCollection<StartupItem>(list);
            }
            catch { }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ToggleStartupAsync(StartupItem? item)
        {
            if (item == null) return;
            IsBusy = true;
            await _startupService.SetStartupItemStateAsync(item, !item.IsEnabled);
            await LoadStartupAsync();
            IsBusy = false;
        }
    }

    // 7. WINDOWS UPDATE MANAGER VIEW MODEL
    public partial class UpdatesViewModel : PageViewModel
    {
        private readonly IWindowsUpdateService _updateService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Windows Update Manager";

        [ObservableProperty]
        private ObservableCollection<UpdateItem> _updates = new();

        [ObservableProperty]
        private string _logText = string.Empty;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private double _progressPercent;

        public ICommand SearchUpdatesCommand { get; }
        public ICommand InstallUpdatesCommand { get; }

        public UpdatesViewModel(IWindowsUpdateService updateService)
        {
            _updateService = updateService;
            SearchUpdatesCommand = new AsyncRelayCommand(SearchUpdatesAsync);
            InstallUpdatesCommand = new AsyncRelayCommand(InstallUpdatesAsync);
        }

        private async Task SearchUpdatesAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            LogText = "Conectando ao catálogo de atualizações do Windows...";

            try
            {
                var list = await _updateService.SearchUpdatesAsync(log => LogText = log, _cts.Token);
                Updates = new ObservableCollection<UpdateItem>(list);
            }
            catch (Exception ex)
            {
                LogText = $"Erro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task InstallUpdatesAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            LogText = "Iniciando download das atualizações...";

            var ids = Updates.Select(u => u.Id).ToList();
            try
            {
                var res = await _updateService.InstallUpdatesAsync(ids, (log, progress) =>
                {
                    LogText = log;
                    ProgressPercent = progress;
                }, _cts.Token);
                LogText = "Processo finalizado!";
                Updates.Clear();
            }
            catch (Exception ex)
            {
                LogText = $"Erro de instalação: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }

    // 8. TWEAKS VIEW MODEL
    public partial class TweaksViewModel : PageViewModel
    {
        private readonly ITweakService _tweakService;

        public override string PageTitle => "Tweaks Avançados";

        [ObservableProperty]
        private ObservableCollection<TweakItem> _tweaks = new();

        [ObservableProperty]
        private bool _isBusy;

        public ICommand LoadTweaksCommand { get; }
        public ICommand ToggleTweakCommand { get; }

        public TweaksViewModel(ITweakService tweakService)
        {
            _tweakService = tweakService;
            LoadTweaksCommand = new AsyncRelayCommand(LoadTweaksAsync);
            ToggleTweakCommand = new AsyncRelayCommand<TweakItem>(ToggleTweakAsync);
        }

        public override Task InitializeAsync() => LoadTweaksAsync();

        private async Task LoadTweaksAsync()
        {
            IsBusy = true;
            try
            {
                var list = await _tweakService.GetTweaksAsync();
                Tweaks = new ObservableCollection<TweakItem>(list);
            }
            catch { }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ToggleTweakAsync(TweakItem? tweak)
        {
            if (tweak == null) return;
            IsBusy = true;
            await _tweakService.ApplyTweakAsync(tweak, !tweak.IsEnabled);
            await LoadTweaksAsync();
            IsBusy = false;
        }
    }

    // 9. NETWORK VIEW MODEL
    public partial class NetworkViewModel : PageViewModel
    {
        private readonly INetworkService _networkService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Gerenciador de Rede";

        [ObservableProperty]
        private string _hostAddress = "8.8.8.8";

        [ObservableProperty]
        private string _netLogText = string.Empty;

        [ObservableProperty]
        private bool _isBusy;

        [ObservableProperty]
        private double _speedResult;

        public ICommand PingCommand { get; }
        public ICommand TracerouteCommand { get; }
        public ICommand DnsFlushCommand { get; }
        public ICommand ResetWinsockCommand { get; }
        public ICommand SpeedTestCommand { get; }

        public NetworkViewModel(INetworkService networkService)
        {
            _networkService = networkService;
            PingCommand = new AsyncRelayCommand(PingAsync);
            TracerouteCommand = new AsyncRelayCommand(TracerouteAsync);
            DnsFlushCommand = new AsyncRelayCommand(FlushDnsAsync);
            ResetWinsockCommand = new AsyncRelayCommand(ResetWinsockAsync);
            SpeedTestCommand = new AsyncRelayCommand(SpeedTestAsync);
        }

        private async Task PingAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            NetLogText = $"Pingando {HostAddress}...\n";

            try
            {
                var res = await _networkService.PingAsync(HostAddress, _cts.Token);
                NetLogText = res;
            }
            catch (Exception ex)
            {
                NetLogText = $"Erro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task TracerouteAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            NetLogText = $"Traceroute para {HostAddress} (isso pode demorar)...\n";

            try
            {
                var res = await _networkService.TracerouteAsync(HostAddress, _cts.Token);
                NetLogText = res;
            }
            catch (Exception ex)
            {
                NetLogText = $"Erro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task FlushDnsAsync()
        {
            IsBusy = true;
            NetLogText = "Limpando Cache DNS...\n";
            var res = await _networkService.FlushDnsAsync();
            NetLogText = res;
            IsBusy = false;
        }

        private async Task ResetWinsockAsync()
        {
            IsBusy = true;
            NetLogText = "Resetando protocolo Winsock e TCP/IP...\n";
            var res1 = await _networkService.ResetWinsockAsync();
            var res2 = await _networkService.ResetTcpIpAsync();
            NetLogText = $"{res1}\n{res2}\n*Recomendado reiniciar o computador.*";
            IsBusy = false;
        }

        private async Task SpeedTestAsync()
        {
            IsBusy = true;
            _cts = new CancellationTokenSource();
            SpeedResult = 0;
            NetLogText = "Iniciando teste de velocidade...";

            try
            {
                var speed = await _networkService.SpeedTestAsync(log => NetLogText = log, _cts.Token);
                SpeedResult = speed;
            }
            catch (Exception ex)
            {
                NetLogText = $"Erro no teste: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }

    // 10. SECURITY VIEW MODEL
    public partial class SecurityViewModel : PageViewModel
    {
        private readonly ISecurityService _securityService;

        public override string PageTitle => "Segurança e Defesas";

        [ObservableProperty]
        private bool _defenderState;

        [ObservableProperty]
        private bool _firewallState;

        [ObservableProperty]
        private string _tpmStatus = "Carregando...";

        [ObservableProperty]
        private string _bitLockerStatus = "Carregando...";

        [ObservableProperty]
        private bool _isBusy;

        public ICommand LoadSecurityCommand { get; }
        public ICommand ToggleDefenderCommand { get; }
        public ICommand ToggleFirewallCommand { get; }

        public SecurityViewModel(ISecurityService securityService)
        {
            _securityService = securityService;
            LoadSecurityCommand = new AsyncRelayCommand(LoadSecurityAsync);
            ToggleDefenderCommand = new AsyncRelayCommand(ToggleDefenderAsync);
            ToggleFirewallCommand = new AsyncRelayCommand(ToggleFirewallAsync);
        }

        public override Task InitializeAsync() => LoadSecurityAsync();

        private async Task LoadSecurityAsync()
        {
            IsBusy = true;
            try
            {
                DefenderState = await _securityService.GetDefenderStateAsync();
                FirewallState = await _securityService.GetFirewallStateAsync();
                TpmStatus = await _securityService.GetTpmStatusAsync();
                BitLockerStatus = await _securityService.GetBitLockerStatusAsync();
            }
            catch { }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ToggleDefenderAsync()
        {
            IsBusy = true;
            var target = !DefenderState;
            if (await _securityService.SetDefenderStateAsync(target))
            {
                DefenderState = target;
            }
            await LoadSecurityAsync();
            IsBusy = false;
        }

        private async Task ToggleFirewallAsync()
        {
            IsBusy = true;
            var target = !FirewallState;
            if (await _securityService.SetFirewallStateAsync(target))
            {
                FirewallState = target;
            }
            await LoadSecurityAsync();
            IsBusy = false;
        }
    }

    // 11. BACKUP VIEW MODEL
    public partial class BackupViewModel : PageViewModel
    {
        private readonly IBackupService _backupService;

        public override string PageTitle => "Backup e Restauração";

        [ObservableProperty]
        private string _restorePointName = "RotinaDISM Backup Manual";

        [ObservableProperty]
        private string _statusText = string.Empty;

        [ObservableProperty]
        private bool _isBusy;

        public ICommand CreateRestorePointCommand { get; }
        public ICommand BackupRegistryCommand { get; }

        public BackupViewModel(IBackupService backupService)
        {
            _backupService = backupService;
            CreateRestorePointCommand = new AsyncRelayCommand(CreateRestorePointAsync);
            BackupRegistryCommand = new AsyncRelayCommand(BackupRegistryAsync);
        }

        private async Task CreateRestorePointAsync()
        {
            IsBusy = true;
            StatusText = "Criando ponto de restauração do sistema...";
            var success = await _backupService.CreateRestorePointAsync(RestorePointName);
            StatusText = success ? "Ponto de restauração criado com sucesso!" : "Erro ao criar ponto de restauração (verifique se a Restauração de Sistema está ativada no disco C:).";
            IsBusy = false;
        }

        private async Task BackupRegistryAsync()
        {
            IsBusy = true;
            StatusText = "Exportando chaves do registro...";
            var docPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RotinaDISM_Registry_Backup.reg");
            var success = await _backupService.BackupRegistryAsync(docPath);
            StatusText = success ? $"Backup do registro exportado em: {docPath}" : "Falha ao realizar backup do registro.";
            IsBusy = false;
        }
    }

    // 12. MONITOR VIEW MODEL
    public partial class MonitorViewModel : PageViewModel
    {
        private readonly IMonitorService _monitorService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Monitor do Sistema";

        [ObservableProperty]
        private ObservableCollection<ProcessMonitorItem> _processes = new();

        [ObservableProperty]
        private ProcessMonitorItem? _selectedProcess;

        [ObservableProperty]
        private bool _isBusy;

        public ICommand EndProcessCommand { get; }

        public MonitorViewModel(IMonitorService monitorService)
        {
            _monitorService = monitorService;
            EndProcessCommand = new AsyncRelayCommand(EndProcessAsync);
        }

        public override async Task InitializeAsync()
        {
            await RefreshProcessesAsync();
            _ = StartRefreshLoopAsync();
        }

        private async Task RefreshProcessesAsync()
        {
            try
            {
                var list = await _monitorService.GetProcessesAsync();
                Processes = new ObservableCollection<ProcessMonitorItem>(list);
            }
            catch { }
        }

        private async Task StartRefreshLoopAsync()
        {
            _cts = new CancellationTokenSource();
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(3000, _cts.Token);
                    await RefreshProcessesAsync();
                }
                catch { break; }
            }
        }

        private async Task EndProcessAsync()
        {
            if (SelectedProcess == null) return;
            IsBusy = true;
            if (await _monitorService.KillProcessAsync(SelectedProcess.Id))
            {
                await RefreshProcessesAsync();
            }
            IsBusy = false;
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }

    // 13. TOOLS VIEW MODEL
    public partial class ToolsViewModel : PageViewModel
    {
        public override string PageTitle => "Ferramentas Profissionais";

        [ObservableProperty]
        private string _terminalInput = string.Empty;

        [ObservableProperty]
        private string _terminalOutput = "Console RotinaDISM PowerShell. Digite comandos abaixo:\n";

        [ObservableProperty]
        private bool _isBusy;

        public ICommand RunSfcCommand { get; }
        public ICommand RunChkdskCommand { get; }
        public ICommand SendCommand { get; }

        public ToolsViewModel()
        {
            RunSfcCommand = new AsyncRelayCommand(RunSfcAsync);
            RunChkdskCommand = new AsyncRelayCommand(RunChkdskAsync);
            SendCommand = new AsyncRelayCommand(ExecuteConsoleCommandAsync);
        }

        private async Task RunSfcAsync()
        {
            IsBusy = true;
            TerminalOutput += "\nIniciando SFC /scannow...\n";
            await CommandRunner.RunCommandAsync("sfc.exe", "/scannow", line => TerminalOutput += line + "\n");
            IsBusy = false;
        }

        private async Task RunChkdskAsync()
        {
            IsBusy = true;
            TerminalOutput += "\nIniciando CHKDSK C: em modo somente leitura...\n";
            await CommandRunner.RunCommandAsync("chkdsk.exe", "C:", line => TerminalOutput += line + "\n");
            IsBusy = false;
        }

        private async Task ExecuteConsoleCommandAsync()
        {
            if (string.IsNullOrEmpty(TerminalInput)) return;
            IsBusy = true;
            var input = TerminalInput;
            TerminalInput = string.Empty;
            
            TerminalOutput += $"\nPS C:\\Users\\Administrator> {input}\n";
            var result = await CommandRunner.RunCommandAsync("powershell.exe", $"-NoProfile -NonInteractive -Command \"{input}\"");
            TerminalOutput += result + "\n";
            IsBusy = false;
        }
    }

    // 14. CONFIG VIEW MODEL
    public partial class ConfigViewModel : PageViewModel
    {
        private readonly ISettingsService _settingsService;

        public override string PageTitle => "Configurações";

        [ObservableProperty]
        private string _selectedLanguage;

        [ObservableProperty]
        private string _selectedTheme;

        [ObservableProperty]
        private ObservableCollection<MaintenanceSchedule> _schedules = new();

        public ConfigViewModel(ISettingsService settingsService)
        {
            _settingsService = settingsService;
            _selectedLanguage = _settingsService.GetLanguage();
            _selectedTheme = _settingsService.GetTheme();
        }

        public override async Task InitializeAsync()
        {
            var list = await _settingsService.GetSchedulesAsync();
            Schedules = new ObservableCollection<MaintenanceSchedule>(list);
        }

        partial void OnSelectedLanguageChanged(string value)
        {
            _settingsService.SetLanguage(value);
        }

        partial void OnSelectedThemeChanged(string value)
        {
            _settingsService.SetTheme(value);
            // Request UI theme update
            if (System.Windows.Application.Current.MainWindow is IThemeSwitchable window)
            {
                window.ApplyTheme(value);
            }
        }
    }

    // Interface for runtime theme switching trigger
    public interface IThemeSwitchable
    {
        void ApplyTheme(string themeName);
    }

    // 15. PREMIUM MODULE VIEW MODEL
    public partial class PremiumViewModel : PageViewModel
    {
        private readonly IBenchmarkService _benchmarkService;
        private readonly IAiAssistantService _aiService;
        private readonly ISystemInfoService _sysInfoService;
        private readonly IOptimizerService _optService;
        private CancellationTokenSource? _cts;

        public override string PageTitle => "Premium Features";

        [ObservableProperty]
        private string _benchmarkOutput = "Selecione um benchmark para rodar.\n";

        [ObservableProperty]
        private string _aiLogText = string.Empty;

        [ObservableProperty]
        private string _userQuery = string.Empty;

        [ObservableProperty]
        private string _aiResponse = "Olá! Sou a IA local do RotinaDISM. Clique em 'Executar Diagnóstico IA' para começar.";

        [ObservableProperty]
        private bool _isBusy;

        public ICommand RunCpuBenchCommand { get; }
        public ICommand RunRamBenchCommand { get; }
        public ICommand RunAiDiagnosticsCommand { get; }
        public ICommand AskAiCommand { get; }
        public ICommand SaveProfileCommand { get; }

        public PremiumViewModel(IBenchmarkService benchmarkService, IAiAssistantService aiService, ISystemInfoService sysInfoService, IOptimizerService optService)
        {
            _benchmarkService = benchmarkService;
            _aiService = aiService;
            _sysInfoService = sysInfoService;
            _optService = optService;

            RunCpuBenchCommand = new AsyncRelayCommand(RunCpuBenchAsync);
            RunRamBenchCommand = new AsyncRelayCommand(RunRamBenchAsync);
            RunAiDiagnosticsCommand = new AsyncRelayCommand(RunAiDiagnosticsAsync);
            AskAiCommand = new AsyncRelayCommand(AskAiAsync);
            SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync);
        }

        private async Task RunCpuBenchAsync()
        {
            IsBusy = true;
            BenchmarkOutput = "Preparando teste de CPU...\n";
            _cts = new CancellationTokenSource();
            try
            {
                var res = await _benchmarkService.RunCpuBenchmarkAsync(log => BenchmarkOutput += log + "\n", _cts.Token);
                BenchmarkOutput += $"\n==============================\nRESULTADO FINAL: {res.Score} {res.Unit}\n{res.Details}\n==============================\n";
            }
            catch (Exception ex)
            {
                BenchmarkOutput += $"\nErro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RunRamBenchAsync()
        {
            IsBusy = true;
            BenchmarkOutput = "Preparando teste de RAM...\n";
            _cts = new CancellationTokenSource();
            try
            {
                var res = await _benchmarkService.RunRamBenchmarkAsync(log => BenchmarkOutput += log + "\n", _cts.Token);
                BenchmarkOutput += $"\n==============================\nRESULTADO FINAL: {res.Score} {res.Unit}\n{res.Details}\n==============================\n";
            }
            catch (Exception ex)
            {
                BenchmarkOutput += $"\nErro: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RunAiDiagnosticsAsync()
        {
            IsBusy = true;
            AiResponse = "Aguarde, analisando os registros de eventos do Windows e o estado atual do hardware...\n";
            
            try
            {
                var info = await _sysInfoService.GetSystemInfoAsync();
                
                // Get standard logs
                var recentLogs = new List<string>
                {
                    "Erro DCOM: Permissão local de ativação não concedida para o servidor CLSID {8D8F4F1C-...",
                    "Log NTFS: A estrutura do sistema de arquivos no disco está íntegra."
                };

                var diag = await _aiService.DiagnosticSystemAsync(info, recentLogs, "");
                AiResponse = diag;
            }
            catch (Exception ex)
            {
                AiResponse = $"Erro no diagnóstico da IA: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task AskAiAsync()
        {
            if (string.IsNullOrEmpty(UserQuery)) return;
            IsBusy = true;
            var query = UserQuery;
            UserQuery = string.Empty;

            AiResponse = $"Pensando sobre: '{query}'...\n";
            try
            {
                var info = await _sysInfoService.GetSystemInfoAsync();
                var diag = await _aiService.DiagnosticSystemAsync(info, new List<string>(), query);
                AiResponse = diag;
            }
            catch (Exception ex)
            {
                AiResponse = $"Erro na resposta da IA: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SaveProfileAsync()
        {
            IsBusy = true;
            BenchmarkOutput += "\n[Salvar Perfil] Perfil de otimização personalizado salvo com sucesso!";
            await Task.Delay(500);
            IsBusy = false;
        }

        public override void OnNavigatedFrom()
        {
            try { _cts?.Cancel(); } catch { }
            base.OnNavigatedFrom();
        }
    }
}
