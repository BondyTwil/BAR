using System;
using System.Collections.Generic;
using BAR.App.Models;

namespace BAR.App.Services;

public sealed record SessionAudioState(int VolumePercent, bool IsMuted, double PeakLevel);

public interface IWasapiVolumeService : IDisposable
{
    AudioOutputDevice GetDefaultOutputDevice();
    void SetMasterVolume(int volumePercent);
    void SetMasterMute(bool isMuted);
    IReadOnlyDictionary<string, SessionAudioState> PollDeviceSessions(
        IReadOnlyList<(string DeviceId, string DeviceName, string BluetoothAddress)> connectedDevices);
    bool SetDeviceVolume(string deviceId, int volumePercent);
    bool SetDeviceMute(string deviceId, bool isMuted);
}
