using System;
using System.Threading.Tasks;
using BAR.App.Models;

namespace BAR.App.Services;

public sealed record BluetoothDeviceDiscoveredEventArgs(string Id, string Name, string BluetoothAddress);

public sealed record BluetoothConnectionStateChangedEventArgs(string DeviceId, ConnectionStatus Status, string StatusText);

public interface IBluetoothAudioService : IDisposable
{
    event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceAdded;
    event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceUpdated;
    event EventHandler<string>? DeviceRemoved;
    event EventHandler<BluetoothConnectionStateChangedEventArgs>? ConnectionStateChanged;

    void StartWatching();
    Task<(bool Success, string Message)> ConnectAsync(string deviceId);
    void Disconnect(string deviceId);
    void DisconnectAll();
    Task RefreshAsync();
}
