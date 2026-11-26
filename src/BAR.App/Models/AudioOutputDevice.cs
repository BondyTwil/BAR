using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BAR.App.Models;

public partial class AudioOutputDevice : ObservableObject
{
    [ObservableProperty]
    private string id = string.Empty;

    [ObservableProperty]
    private string name = "Default Windows Output";

    [ObservableProperty]
    private int masterVolume = 100;

    [ObservableProperty]
    private bool isMuted;

    partial void OnMasterVolumeChanged(int value)
    {
        var clamped = Math.Clamp(value, 0, 100);
        if (clamped != value)
        {
            MasterVolume = clamped;
        }
    }
}
