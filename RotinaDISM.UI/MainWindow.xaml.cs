using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using RotinaDISM.Application.ViewModels;

namespace RotinaDISM.UI
{
    public partial class MainWindow : Window, IThemeSwitchable
    {
        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            // Set default navigation page on startup
            viewModel.NavigateCommand.Execute("Dashboard");
        }

        public void ApplyTheme(string themeName)
        {
            if (themeName.Equals("Dark", System.StringComparison.OrdinalIgnoreCase))
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica);
            }
            else if (themeName.Equals("Light", System.StringComparison.OrdinalIgnoreCase))
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica);
            }
            else
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica); // Auto defaults to Dark
            }
        }
    }
}
