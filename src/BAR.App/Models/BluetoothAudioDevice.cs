using System;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BAR.App.Models;

public partial class BluetoothAudioDevice : ObservableObject
{
    private static readonly Regex BluetoothMacRegex = new(
        @"(?:Bluetooth#Bluetooth[0-9a-fA-F]{12}-|dev_|BTHENUM\\.*?_)([0-9a-fA-F]{2}(?:[:_-]?[0-9a-fA-F]{2}){5})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public BluetoothAudioDevice(string id, string name, string? bluetoothAddress = null)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Name = string.IsNullOrWhiteSpace(name) ? "Bluetooth Device" : name.Trim();
        BluetoothAddress = string.IsNullOrWhiteSpace(bluetoothAddress)
            ? ExtractBluetoothAddress(id)
            : NormalizeBluetoothAddress(bluetoothAddress);
        statusText = "Available";
    }

    public string Id { get; }

    public string Name { get; set; }

    public string BluetoothAddress { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected))]
    [NotifyPropertyChangedFor(nameof(IsConnecting))]
    [NotifyPropertyChangedFor(nameof(IsError))]
    [NotifyPropertyChangedFor(nameof(ActionButtonText))]
    [NotifyPropertyChangedFor(nameof(CanControlAudio))]
    private ConnectionStatus status = ConnectionStatus.Disconnected;

    [ObservableProperty]
    private string statusText;

    [ObservableProperty]
    private int volume = 100;

    [ObservableProperty]
    private bool isMuted;

    [ObservableProperty]
    private double peakLevel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanControlAudio))]
    private bool hasActiveAudioSession;

    public bool IsConnected => Status == ConnectionStatus.Connected;

    public bool IsConnecting => Status == ConnectionStatus.Connecting;

    public bool IsError => Status == ConnectionStatus.Error;

    public bool CanControlAudio => IsConnected || HasActiveAudioSession;

    public string ActionButtonText => Status switch
    {
        ConnectionStatus.Connected => "Disconnect",
        ConnectionStatus.Connecting => "Connecting...",
        _ => "Connect"
    };

    partial void OnVolumeChanged(int value)
    {
        var clamped = Math.Clamp(value, 0, 100);
        if (clamped != value)
        {
            Volume = clamped;
        }
    }

    public static string ExtractBluetoothAddress(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return string.Empty;
        }

        var match = BluetoothMacRegex.Match(deviceId);
        if (match.Success)
        {
            return NormalizeBluetoothAddress(match.Groups[1].Value);
        }

        return string.Empty;
    }

    public static string NormalizeBluetoothAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return string.Empty;
        }

        Span<char> hex = stackalloc char[12];
        var idx = 0;
        foreach (var ch in address)
        {
            if (Uri.IsHexDigit(ch) && idx < 12)
            {
                hex[idx++] = char.ToUpperInvariant(ch);
            }
        }

        return idx == 12 ? new string(hex) : string.Empty;
    }
}
