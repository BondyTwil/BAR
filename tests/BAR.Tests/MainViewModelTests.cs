using BAR.App.Models;
using BAR.App.Services;
using BAR.App.ViewModels;
using Xunit;

namespace BAR.Tests;

public class MainViewModelTests
{
    private sealed class FakeBluetoothAudioService : IBluetoothAudioService
    {
        public event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceAdded;
        public event EventHandler<BluetoothDeviceDiscoveredEventArgs>? DeviceUpdated { add { } remove { } }
        public event EventHandler<string>? DeviceRemoved { add { } remove { } }
        public event EventHandler<BluetoothConnectionStateChangedEventArgs>? ConnectionStateChanged { add { } remove { } }

        public bool NextConnectSuccess { get; set; } = true;
        public string NextConnectMessage { get; set; } = "Connected";
        public List<string> DisconnectedIds { get; } = new();
        public int DisconnectAllCalls { get; private set; }

        public void RaiseDeviceAdded(string id, string name, string address = "") =>
            DeviceAdded?.Invoke(this, new BluetoothDeviceDiscoveredEventArgs(id, name, address));

        public void StartWatching() { }

        public Task<(bool Success, string Message)> ConnectAsync(string deviceId) =>
            Task.FromResult((NextConnectSuccess, NextConnectMessage));

        public void Disconnect(string deviceId) => DisconnectedIds.Add(deviceId);

        public void DisconnectAll() => DisconnectAllCalls++;

        public Task RefreshAsync() => Task.CompletedTask;

        public void Dispose() { }
    }

    private sealed class FakeWasapiVolumeService : IWasapiVolumeService
    {
        public AudioOutputDevice OutputDevice { get; set; } = new()
        {
            Id = "out-1",
            Name = "Speakers",
            MasterVolume = 80,
            IsMuted = false
        };

        public Dictionary<string, SessionAudioState> PolledStates { get; } = new();
        public Dictionary<string, int> LastSetDeviceVolumes { get; } = new();
        public Dictionary<string, bool> LastSetDeviceMutes { get; } = new();
        public int LastSetMasterVolume { get; private set; } = -1;
        public bool? LastSetMasterMute { get; private set; }

        public AudioOutputDevice GetDefaultOutputDevice() => OutputDevice;

        public void SetMasterVolume(int volumePercent) => LastSetMasterVolume = volumePercent;

        public void SetMasterMute(bool isMuted) => LastSetMasterMute = isMuted;

        public IReadOnlyDictionary<string, SessionAudioState> PollDeviceSessions(
            IReadOnlyList<(string DeviceId, string DeviceName, string BluetoothAddress)> connectedDevices) =>
            PolledStates;

        public bool SetDeviceVolume(string deviceId, int volumePercent)
        {
            LastSetDeviceVolumes[deviceId] = volumePercent;
            return true;
        }

        public bool SetDeviceMute(string deviceId, bool isMuted)
        {
            LastSetDeviceMutes[deviceId] = isMuted;
            return true;
        }

        public void Dispose() { }
    }

    [Fact]
    public async Task ToggleConnectionCommand_ConnectsAndDisconnectsDevice()
    {
        var bt = new FakeBluetoothAudioService();
        var wasapi = new FakeWasapiVolumeService();
        using var vm = new MainViewModel(bt, wasapi);

        bt.RaiseDeviceAdded("dev-1", "Pixel 8", "112233445566");
        var device = Assert.Single(vm.Devices);

        await vm.ToggleConnectionCommand.ExecuteAsync(device);

        Assert.Equal(ConnectionStatus.Connected, device.Status);
        Assert.Equal("Connected", device.StatusText);
        Assert.Equal(1, vm.ConnectedCount);
        Assert.Equal("1 active", vm.ConnectedSummary);

        await vm.ToggleConnectionCommand.ExecuteAsync(device);

        Assert.Equal(ConnectionStatus.Disconnected, device.Status);
        Assert.Equal("Available", device.StatusText);
        Assert.Equal(0, vm.ConnectedCount);
        Assert.Contains("dev-1", bt.DisconnectedIds);
    }

    [Fact]
    public async Task ToggleConnectionCommand_SetsErrorStateWhenConnectionFails()
    {
        var bt = new FakeBluetoothAudioService
        {
            NextConnectSuccess = false,
            NextConnectMessage = "Device out of range"
        };
        var wasapi = new FakeWasapiVolumeService();
        using var vm = new MainViewModel(bt, wasapi);

        bt.RaiseDeviceAdded("dev-1", "Pixel 8");
        var device = Assert.Single(vm.Devices);

        await vm.ToggleConnectionCommand.ExecuteAsync(device);

        Assert.Equal(ConnectionStatus.Error, device.Status);
        Assert.Equal("Device out of range", device.StatusText);
        Assert.Equal(0, vm.ConnectedCount);
    }

    [Fact]
    public void DeviceVolumeAndMute_ClampsAndForwardsToWasapiService()
    {
        var bt = new FakeBluetoothAudioService();
        var wasapi = new FakeWasapiVolumeService();
        using var vm = new MainViewModel(bt, wasapi);

        bt.RaiseDeviceAdded("dev-1", "iPhone");
        var device = Assert.Single(vm.Devices);

        device.Volume = 150;
        Assert.Equal(100, device.Volume);
        Assert.Equal(100, wasapi.LastSetDeviceVolumes["dev-1"]);

        device.Volume = -10;
        Assert.Equal(0, device.Volume);
        Assert.Equal(0, wasapi.LastSetDeviceVolumes["dev-1"]);

        device.Volume = 42;
        Assert.Equal(42, wasapi.LastSetDeviceVolumes["dev-1"]);

        vm.ToggleDeviceMuteCommand.Execute(device);
        Assert.True(device.IsMuted);
        Assert.True(wasapi.LastSetDeviceMutes["dev-1"]);
    }

    [Fact]
    public async Task DisconnectAllCommand_ResetsAllConnectedDevices()
    {
        var bt = new FakeBluetoothAudioService();
        var wasapi = new FakeWasapiVolumeService();
        using var vm = new MainViewModel(bt, wasapi);

        bt.RaiseDeviceAdded("dev-1", "Phone A");
        bt.RaiseDeviceAdded("dev-2", "Tablet B");

        await vm.ToggleConnectionCommand.ExecuteAsync(vm.Devices[0]);
        await vm.ToggleConnectionCommand.ExecuteAsync(vm.Devices[1]);
        Assert.Equal(2, vm.ConnectedCount);

        vm.DisconnectAllCommand.Execute(null);

        Assert.Equal(1, bt.DisconnectAllCalls);
        Assert.Equal(0, vm.ConnectedCount);
        Assert.All(vm.Devices, d => Assert.Equal(ConnectionStatus.Disconnected, d.Status));
    }
}
