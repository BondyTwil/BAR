using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using BAR.App.Models;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;

namespace BAR.App.Services;

public sealed class BluetoothAudioService : IBluetoothAudioService
{
    private readonly ConcurrentDictionary<string, AudioPlaybackConnection> _connections = new();
    private readonly object _watcherLock = new();
    private DeviceWatcher? _deviceWatcher;
    private bool _disposed;

    public event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceAdded;
    public event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceUpdated;
    public event EventHandler<string>? DeviceRemoved;
    public event EventHandler<BluetoothConnectionStateChangedEventArgs>? ConnectionStateChanged;

    public void StartWatching()
    {
        if (_disposed)
        {
            return;
        }

        lock (_watcherLock)
        {
            if (_deviceWatcher != null)
            {
                return;
            }

            var selector = AudioPlaybackConnection.GetDeviceSelector();
            _deviceWatcher = DeviceInformation.CreateWatcher(selector);
            _deviceWatcher.Added += OnWatcherDeviceAdded;
            _deviceWatcher.Updated += OnWatcherDeviceUpdated;
            _deviceWatcher.Removed += OnWatcherDeviceRemoved;
            _deviceWatcher.Start();
        }
    }

    public async Task RefreshAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var selector = AudioPlaybackConnection.GetDeviceSelector();
            var devices = await DeviceInformation.FindAllAsync(selector);
            foreach (var device in devices)
            {
                var address = BluetoothAudioDevice.ExtractBluetoothAddress(device.Id);
                DeviceAdded?.Invoke(this, new BluetoothDeviceDiscoveredEventArgs(device.Id, device.Name, address));
            }
        }
        catch
        {
            // Ignore transient enumeration errors
        }
    }

    public async Task<(bool Success, string Message)> ConnectAsync(string deviceId)
    {
        if (_disposed || string.IsNullOrWhiteSpace(deviceId))
        {
            return (false, "Invalid device");
        }

        Disconnect(deviceId);

        AudioPlaybackConnection? connection = null;
        try
        {
            connection = AudioPlaybackConnection.TryCreateFromId(deviceId);
            if (connection == null)
            {
                return (false, "Bluetooth audio sink unavailable for this device");
            }

            connection.StateChanged += OnConnectionStateChanged;
            await connection.StartAsync();

            var openResult = await connection.OpenAsync();
            if (openResult.Status == AudioPlaybackConnectionOpenResultStatus.Success)
            {
                _connections[deviceId] = connection;
                return (true, "Connected");
            }

            var message = openResult.Status switch
            {
                AudioPlaybackConnectionOpenResultStatus.RequestTimedOut => "Connection timed out",
                AudioPlaybackConnectionOpenResultStatus.DeniedBySystem => "Connection denied by Windows",
                _ => openResult.ExtendedError?.Message ?? "Could not open Bluetooth audio stream"
            };

            CleanupConnection(connection);
            return (false, message);
        }
        catch (Exception ex)
        {
            if (connection != null)
            {
                CleanupConnection(connection);
            }

            return (false, string.IsNullOrWhiteSpace(ex.Message) ? "Connection failed" : ex.Message);
        }
    }

    public void Disconnect(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return;
        }

        if (_connections.TryRemove(deviceId, out var connection))
        {
            CleanupConnection(connection);
        }
    }

    public void DisconnectAll()
    {
        foreach (var deviceId in _connections.Keys)
        {
            Disconnect(deviceId);
        }
    }

    private void OnWatcherDeviceAdded(DeviceWatcher sender, DeviceInformation args)
    {
        var address = BluetoothAudioDevice.ExtractBluetoothAddress(args.Id);
        DeviceAdded?.Invoke(this, new BluetoothDeviceDiscoveredEventArgs(args.Id, args.Name, address));
    }

    private void OnWatcherDeviceUpdated(DeviceWatcher sender, DeviceInformationUpdate args)
    {
        if (args.Properties.TryGetValue("System.ItemNameDisplay", out var nameObj) &&
            nameObj is string name &&
            !string.IsNullOrWhiteSpace(name))
        {
            var address = BluetoothAudioDevice.ExtractBluetoothAddress(args.Id);
            DeviceUpdated?.Invoke(this, new BluetoothDeviceDiscoveredEventArgs(args.Id, name, address));
        }
    }

    private void OnWatcherDeviceRemoved(DeviceWatcher sender, DeviceInformationUpdate args)
    {
        Disconnect(args.Id);
        DeviceRemoved?.Invoke(this, args.Id);
    }

    private void OnConnectionStateChanged(AudioPlaybackConnection sender, object args)
    {
        var isOpened = sender.State == AudioPlaybackConnectionState.Opened;
        var status = isOpened ? ConnectionStatus.Connected : ConnectionStatus.Disconnected;
        var text = isOpened ? "Connected" : "Available";

        if (!isOpened)
        {
            _connections.TryRemove(sender.DeviceId, out _);
            CleanupConnection(sender);
        }

        ConnectionStateChanged?.Invoke(
            this,
            new BluetoothConnectionStateChangedEventArgs(sender.DeviceId, status, text));
    }

    private static void CleanupConnection(AudioPlaybackConnection connection)
    {
        try
        {
            connection.Dispose();
        }
        catch
        {
            // Ignore disposal errors when device is already gone
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisconnectAll();

        lock (_watcherLock)
        {
            if (_deviceWatcher != null)
            {
                try
                {
                    if (_deviceWatcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                    {
                        _deviceWatcher.Stop();
                    }
                }
                catch
                {
                    // Ignore stop failures during shutdown
                }

                _deviceWatcher.Added -= OnWatcherDeviceAdded;
                _deviceWatcher.Updated -= OnWatcherDeviceUpdated;
                _deviceWatcher.Removed -= OnWatcherDeviceRemoved;
                _deviceWatcher = null;
            }
        }
    }
}
