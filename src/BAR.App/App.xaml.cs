using System;
using System.Windows;
using BAR.App.Services;
using BAR.App.ViewModels;
using BAR.App.Views;

namespace BAR.App;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private TrayIconService? _trayIconService;
    private MainWindow? _mainWindow;
    private bool _isShuttingDown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var bluetoothService = new BluetoothAudioService();
        var wasapiService = new WasapiVolumeService();

        _viewModel = new MainViewModel(bluetoothService, wasapiService);
        _trayIconService = new TrayIconService();
        _mainWindow = new MainWindow(_viewModel, _trayIconService);

        _trayIconService.OpenRequested += (_, _) => Dispatcher.Invoke(RestoreMainWindow);
        _trayIconService.DisconnectAllRequested += (_, _) => Dispatcher.Invoke(() => _viewModel.DisconnectAll());
        _trayIconService.ExitRequested += (_, _) => Dispatcher.Invoke(ExitApplication);

        MainWindow = _mainWindow;
        _mainWindow.Show();
        _viewModel.Initialize();
    }

    private void RestoreMainWindow()
    {
        if (_mainWindow == null)
        {
            return;
        }

        _mainWindow.ShowFromTray();
    }

    public void ExitApplication()
    {
        if (_isShuttingDown)
        {
            return;
        }

        _isShuttingDown = true;
        _mainWindow?.PrepareForExit();
        _viewModel?.DisconnectAll();
        _viewModel?.Dispose();
        _trayIconService?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!_isShuttingDown)
        {
            _viewModel?.DisconnectAll();
            _viewModel?.Dispose();
            _trayIconService?.Dispose();
        }

        base.OnExit(e);
    }
}
