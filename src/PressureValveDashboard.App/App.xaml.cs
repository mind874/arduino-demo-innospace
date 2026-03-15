using System.Windows;
using PressureValveDashboard.App.Services;
using PressureValveDashboard.App.ViewModels;

namespace PressureValveDashboard.App;

public partial class App : Application
{
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mainViewModel = new MainViewModel(new SerialDeviceService(), new FirmwareUpdateService());

        var mainWindow = new MainWindow
        {
            DataContext = _mainViewModel
        };

        mainWindow.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_mainViewModel is not null)
        {
            await _mainViewModel.DisposeAsync();
        }

        base.OnExit(e);
    }
}
