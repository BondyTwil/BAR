using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using BAR.App.Services;
using BAR.App.ViewModels;

namespace BAR.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly TrayIconService _trayIconService;
    private readonly DispatcherTimer _pollTimer;
    private bool _isExplicitExit;

    public MainWindow(MainViewModel viewModel, TrayIconService trayIconService)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _trayIconService = trayIconService;
        DataContext = _viewModel;

        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _pollTimer.Tick += (_, _) => _viewModel.PollAudioState();
        _pollTimer.Start();
    }

    public void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public void PrepareForExit()
    {
        _isExplicitExit = true;
        _pollTimer.Stop();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);

        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray && !_isExplicitExit)
        {
            Hide();
            _trayIconService.ShowMinimizedBalloonOnce();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExplicitExit && _viewModel.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            _trayIconService.ShowMinimizedBalloonOnce();
            return;
        }

        _pollTimer.Stop();
        base.OnClosing(e);

        if (!_isExplicitExit && Application.Current is App app)
        {
            app.ExitApplication();
        }
    }
}
