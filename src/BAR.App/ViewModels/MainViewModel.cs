using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using BAR.App.Models;
using BAR.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BAR.App.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IBluetoothAudioService _bluetoothService;
    private readonly IWasapiVolumeService _wasapiService;
    private bool _isUpdatingFromPoll;
    private bool _disposed;

    public MainViewModel(IBluetoothAudioService bluetoothService, IWasapiVolumeService wasapiService)
    {
        _bluetoothService = bluetoothService ?? throw new ArgumentNullException(nameof(bluetoothService));
        _wasapiService = wasapiService ?? throw new ArgumentNullException(nameof(wasapiService));

        OutputDevice = new AudioOutputDevice();
        OutputDevice.PropertyChanged += OnOutputDevicePropertyChanged;

        _bluetoothService.DeviceAdded += OnDeviceAdded;
        _bluetoothService.DeviceUpdated += OnDeviceUpdated;
        _bluetoothService.DeviceRemoved += OnDeviceRemoved;
        _bluetoothService.ConnectionStateChanged += OnConnectionStateChanged;

        RefreshMasterOutput();
    }

    public ObservableCollection<BluetoothAudioDevice> Devices { get; } = new();

    public AudioOutputDevice OutputDevice { get; }

    [ObservableProperty]
    private bool minimizeToTray = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectedSummary))]
    [NotifyPropertyChangedFor(nameof(HasConnectedDevices))]
    private int connectedCount;

    [ObservableProperty]
    private bool hasDevices;

    [ObservableProperty]
    private bool isRefreshing;

    public bool HasConnectedDevices => ConnectedCount > 0;

    public string ConnectedSummary => ConnectedCount == 1 ? "1 active" : $"{ConnectedCount} active";

    public void Initialize()
    {
        _bluetoothService.StartWatching();
        PollAudioState();
    }

    public void PollAudioState()
    {
        if (_disposed)
        {
            return;
        }

        _isUpdatingFromPoll = true;
        try
        {
            RefreshMasterOutput();

            var connectedList = Devices
                .Where(d => d.IsConnected)
                .Select(d => (d.Id, d.Name, d.BluetoothAddress))
                .ToList();

            var sessionStates = _wasapiService.PollDeviceSessions(connectedList);

            foreach (var device in Devices)
            {
                if (device.IsConnected && sessionStates.TryGetValue(device.Id, out var state))
                {
                    device.HasActiveAudioSession = true;
                    device.Volume = state.VolumePercent;
                    device.IsMuted = state.IsMuted;
                    device.PeakLevel = state.IsMuted ? 0.0 : state.PeakLevel;
                }
                else
                {
                    device.HasActiveAudioSession = false;
                    device.PeakLevel = 0.0;
                }
            }
        }
        finally
        {
            _isUpdatingFromPoll = false;
        }
    }

    [RelayCommand]
    private async Task ToggleConnectionAsync(BluetoothAudioDevice? device)
    {
        if (device == null || device.IsConnecting)
        {
            return;
        }

        if (device.IsConnected)
        {
            _bluetoothService.Disconnect(device.Id);
            device.Status = ConnectionStatus.Disconnected;
            device.StatusText = "Available";
            device.HasActiveAudioSession = false;
            device.PeakLevel = 0.0;
            UpdateConnectedCount();
            return;
        }

        device.Status = ConnectionStatus.Connecting;
        device.StatusText = "Connecting";

        var (success, message) = await _bluetoothService.ConnectAsync(device.Id);
        if (success)
        {
            device.Status = ConnectionStatus.Connected;
            device.StatusText = "Connected";
            // Apply current UI volume/mute once session opens
            _wasapiService.SetDeviceVolume(device.Id, device.Volume);
            _wasapiService.SetDeviceMute(device.Id, device.IsMuted);
        }
        else
        {
            device.Status = ConnectionStatus.Error;
            device.StatusText = message;
            device.HasActiveAudioSession = false;
            device.PeakLevel = 0.0;
        }

        UpdateConnectedCount();
    }

    [RelayCommand]
    private void ToggleDeviceMute(BluetoothAudioDevice? device)
    {
        if (device == null)
        {
            return;
        }

        device.IsMuted = !device.IsMuted;
    }

    [RelayCommand]
    private void ToggleMasterMute()
    {
        OutputDevice.IsMuted = !OutputDevice.IsMuted;
    }

    [RelayCommand]
    public void DisconnectAll()
    {
        _bluetoothService.DisconnectAll();
        foreach (var device in Devices)
        {
            if (device.Status != ConnectionStatus.Disconnected)
            {
                device.Status = ConnectionStatus.Disconnected;
                device.StatusText = "Available";
                device.HasActiveAudioSession = false;
                device.PeakLevel = 0.0;
            }
        }

        UpdateConnectedCount();
    }

    [RelayCommand]
    private async Task RefreshDevicesAsync()
    {
        if (IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        try
        {
            await _bluetoothService.RefreshAsync();
            PollAudioState();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private static void OpenBluetoothSettings()
    {
        OpenWindowsSettings("ms-settings:bluetooth");
    }

    [RelayCommand]
    private static void OpenSoundSettings()
    {
        OpenWindowsSettings("ms-settings:sound");
    }

    private static void OpenWindowsSettings(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }

    private void RefreshMasterOutput()
    {
        var current = _wasapiService.GetDefaultOutputDevice();
        OutputDevice.Id = current.Id;
        OutputDevice.Name = current.Name;
        OutputDevice.MasterVolume = current.MasterVolume;
        OutputDevice.IsMuted = current.IsMuted;
    }

    private void OnOutputDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isUpdatingFromPoll)
        {
            return;
        }

        if (e.PropertyName == nameof(AudioOutputDevice.MasterVolume))
        {
            _wasapiService.SetMasterVolume(OutputDevice.MasterVolume);
        }
        else if (e.PropertyName == nameof(AudioOutputDevice.IsMuted))
        {
            _wasapiService.SetMasterMute(OutputDevice.IsMuted);
        }
    }

    private void OnDevicePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isUpdatingFromPoll || sender is not BluetoothAudioDevice device)
        {
            return;
        }

        if (e.PropertyName == nameof(BluetoothAudioDevice.Volume))
        {
            _wasapiService.SetDeviceVolume(device.Id, device.Volume);
        }
        else if (e.PropertyName == nameof(BluetoothAudioDevice.IsMuted))
        {
            _wasapiService.SetDeviceMute(device.Id, device.IsMuted);
            if (device.IsMuted)
            {
                device.PeakLevel = 0.0;
            }
        }
    }

    private void OnDeviceAdded(object? sender, BluetoothDeviceDiscoveredEventArgs e)
    {
        RunOnUiThread(() =>
        {
            var existing = Devices.FirstOrDefault(d => string.Equals(d.Id, e.Id, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(e.Name))
                {
                    existing.Name = e.Name;
                }
                return;
            }

            var device = new BluetoothAudioDevice(e.Id, e.Name, e.BluetoothAddress);
            device.PropertyChanged += OnDevicePropertyChanged;
            Devices.Add(device);
            HasDevices = Devices.Count > 0;
        });
    }

    private void OnDeviceUpdated(object? sender, BluetoothDeviceDiscoveredEventArgs e)
    {
        RunOnUiThread(() =>
        {
            var existing = Devices.FirstOrDefault(d => string.Equals(d.Id, e.Id, StringComparison.OrdinalIgnoreCase));
            if (existing != null && !string.IsNullOrWhiteSpace(e.Name))
            {
                existing.Name = e.Name;
            }
        });
    }

    private void OnDeviceRemoved(object? sender, string deviceId)
    {
        RunOnUiThread(() =>
        {
            var existing = Devices.FirstOrDefault(d => string.Equals(d.Id, deviceId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.PropertyChanged -= OnDevicePropertyChanged;
                Devices.Remove(existing);
                HasDevices = Devices.Count > 0;
                UpdateConnectedCount();
            }
        });
    }

    private void OnConnectionStateChanged(object? sender, BluetoothConnectionStateChangedEventArgs e)
    {
        RunOnUiThread(() =>
        {
            var existing = Devices.FirstOrDefault(d => string.Equals(d.Id, e.DeviceId, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                return;
            }

            existing.Status = e.Status;
            existing.StatusText = e.StatusText;
            if (e.Status != ConnectionStatus.Connected)
            {
                existing.HasActiveAudioSession = false;
                existing.PeakLevel = 0.0;
            }

            UpdateConnectedCount();
        });
    }

    private void UpdateConnectedCount()
    {
        ConnectedCount = Devices.Count(d => d.IsConnected);
    }

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.InvokeAsync(action);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        OutputDevice.PropertyChanged -= OnOutputDevicePropertyChanged;
        foreach (var device in Devices)
        {
            device.PropertyChanged -= OnDevicePropertyChanged;
        }

        _bluetoothService.DeviceAdded -= OnDeviceAdded;
        _bluetoothService.DeviceUpdated -= OnDeviceUpdated;
        _bluetoothService.DeviceRemoved -= OnDeviceRemoved;
        _bluetoothService.ConnectionStateChanged -= OnConnectionStateChanged;

        _bluetoothService.Dispose();
        _wasapiService.Dispose();
    }
}
