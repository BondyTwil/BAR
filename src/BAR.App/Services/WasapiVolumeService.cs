using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BAR.App.Models;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace BAR.App.Services;

public sealed class WasapiVolumeService : IWasapiVolumeService
{
    private readonly object _lock = new();
    private readonly MMDeviceEnumerator _enumerator = new();
    private MMDevice? _defaultDevice;
    private readonly Dictionary<string, AudioSessionControl> _matchedSessions = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastSessionRefreshUtc = DateTime.MinValue;
    private bool _disposed;

    public AudioOutputDevice GetDefaultOutputDevice()
    {
        var result = new AudioOutputDevice();
        lock (_lock)
        {
            if (_disposed)
            {
                return result;
            }

            try
            {
                var device = EnsureDefaultDevice();
                if (device != null)
                {
                    result.Id = device.ID;
                    result.Name = device.FriendlyName;
                    result.MasterVolume = (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100f);
                    result.IsMuted = device.AudioEndpointVolume.Mute;
                }
            }
            catch (COMException)
            {
                ResetDefaultDevice();
            }
            catch
            {
                // Ignore transient endpoint errors
            }
        }

        return result;
    }

    public void SetMasterVolume(int volumePercent)
    {
        var clamped = Math.Clamp(volumePercent, 0, 100);
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                var device = EnsureDefaultDevice();
                if (device != null)
                {
                    device.AudioEndpointVolume.MasterVolumeLevelScalar = clamped / 100f;
                }
            }
            catch (COMException)
            {
                ResetDefaultDevice();
            }
            catch
            {
                // Ignore transient endpoint errors
            }
        }
    }

    public void SetMasterMute(bool isMuted)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                var device = EnsureDefaultDevice();
                if (device != null)
                {
                    device.AudioEndpointVolume.Mute = isMuted;
                }
            }
            catch (COMException)
            {
                ResetDefaultDevice();
            }
            catch
            {
                // Ignore transient endpoint errors
            }
        }
    }

    public IReadOnlyDictionary<string, SessionAudioState> PollDeviceSessions(
        IReadOnlyList<(string DeviceId, string DeviceName, string BluetoothAddress)> connectedDevices)
    {
        var states = new Dictionary<string, SessionAudioState>(StringComparer.OrdinalIgnoreCase);

        lock (_lock)
        {
            if (_disposed || connectedDevices.Count == 0)
            {
                _matchedSessions.Clear();
                return states;
            }

            try
            {
                var device = EnsureDefaultDevice();
                if (device == null)
                {
                    _matchedSessions.Clear();
                    return states;
                }

                var sessionManager = device.AudioSessionManager;
                if ((DateTime.UtcNow - _lastSessionRefreshUtc).TotalMilliseconds >= 750)
                {
                    sessionManager.RefreshSessions();
                    _lastSessionRefreshUtc = DateTime.UtcNow;
                }

                var sessions = sessionManager.Sessions;
                var descriptors = new List<AudioSessionDescriptor>(sessions.Count);
                var sessionLookup = new Dictionary<string, AudioSessionControl>(StringComparer.OrdinalIgnoreCase);

                for (var i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    try
                    {
                        var instanceId = session.GetSessionInstanceIdentifier ?? string.Empty;
                        var identifier = session.GetSessionIdentifier ?? string.Empty;
                        var displayName = session.DisplayName ?? string.Empty;
                        var key = !string.IsNullOrEmpty(instanceId)
                            ? instanceId
                            : $"{identifier}#{i}";

                        if (sessionLookup.ContainsKey(key))
                        {
                            key = $"{key}#{i}";
                        }

                        var isActive = session.State == AudioSessionState.AudioSessionStateActive;
                        descriptors.Add(new AudioSessionDescriptor(key, displayName, identifier, instanceId, isActive));
                        sessionLookup[key] = session;
                    }
                    catch (COMException)
                    {
                        // Skip individual dead sessions
                    }
                }

                var matchedKeys = SessionMatcher.MatchDevicesToSessions(connectedDevices, descriptors);
                _matchedSessions.Clear();

                foreach (var kvp in matchedKeys)
                {
                    if (!sessionLookup.TryGetValue(kvp.Value, out var control))
                    {
                        continue;
                    }

                    _matchedSessions[kvp.Key] = control;

                    try
                    {
                        var volumePercent = (int)Math.Round(control.SimpleAudioVolume.Volume * 100f);
                        var isMuted = control.SimpleAudioVolume.Mute;
                        var peak = Math.Clamp((double)control.AudioMeterInformation.MasterPeakValue, 0.0, 1.0);
                        states[kvp.Key] = new SessionAudioState(volumePercent, isMuted, peak);
                    }
                    catch (COMException)
                    {
                        _matchedSessions.Remove(kvp.Key);
                    }
                }
            }
            catch (COMException)
            {
                ResetDefaultDevice();
            }
            catch
            {
                // Ignore transient WASAPI enumeration errors
            }
        }

        return states;
    }

    public bool SetDeviceVolume(string deviceId, int volumePercent)
    {
        var clamped = Math.Clamp(volumePercent, 0, 100);
        lock (_lock)
        {
            if (_disposed || !_matchedSessions.TryGetValue(deviceId, out var session))
            {
                return false;
            }

            try
            {
                session.SimpleAudioVolume.Volume = clamped / 100f;
                return true;
            }
            catch (COMException)
            {
                _matchedSessions.Remove(deviceId);
                return false;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool SetDeviceMute(string deviceId, bool isMuted)
    {
        lock (_lock)
        {
            if (_disposed || !_matchedSessions.TryGetValue(deviceId, out var session))
            {
                return false;
            }

            try
            {
                session.SimpleAudioVolume.Mute = isMuted;
                return true;
            }
            catch (COMException)
            {
                _matchedSessions.Remove(deviceId);
                return false;
            }
            catch
            {
                return false;
            }
        }
    }

    private MMDevice? EnsureDefaultDevice()
    {
        var currentDefault = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        if (_defaultDevice != null && string.Equals(_defaultDevice.ID, currentDefault.ID, StringComparison.OrdinalIgnoreCase))
        {
            currentDefault.Dispose();
            return _defaultDevice;
        }

        _defaultDevice?.Dispose();
        _defaultDevice = currentDefault;
        _matchedSessions.Clear();
        _lastSessionRefreshUtc = DateTime.MinValue;
        return _defaultDevice;
    }

    private void ResetDefaultDevice()
    {
        _matchedSessions.Clear();
        _defaultDevice?.Dispose();
        _defaultDevice = null;
        _lastSessionRefreshUtc = DateTime.MinValue;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ResetDefaultDevice();
            _enumerator.Dispose();
        }
    }
}
