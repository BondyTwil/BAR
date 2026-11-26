using BAR.App.Models;
using BAR.App.Services;
using Xunit;

namespace BAR.Tests;

public class SessionMatcherTests
{
    [Fact]
    public void MatchDevicesToSessions_MatchesByBluetoothMacAddress()
    {
        var devices = new List<(string DeviceId, string DeviceName, string BluetoothAddress)>
        {
            ("dev-1", "Pixel 8", "AA:BB:CC:11:22:33")
        };

        var sessions = new List<AudioSessionDescriptor>
        {
            new("s1", "Google Chrome", "chrome.exe", "inst-chrome", true),
            new("s2", "A2DP Sink", "BTHENUM\\Dev_AABBCC112233", "inst-a2dp", true)
        };

        var result = SessionMatcher.MatchDevicesToSessions(devices, sessions);

        Assert.Single(result);
        Assert.Equal("s2", result["dev-1"]);
    }

    [Fact]
    public void MatchDevicesToSessions_MatchesByDeviceNameCaseInsensitive()
    {
        var devices = new List<(string DeviceId, string DeviceName, string BluetoothAddress)>
        {
            ("dev-1", "Pixel 8", string.Empty)
        };

        var sessions = new List<AudioSessionDescriptor>
        {
            new("s1", "Spotify", "spotify.exe", "inst-spotify", true),
            new("s2", "pixel 8 (A2DP SNK)", "a2dp-sink", "inst-pixel", true)
        };

        var result = SessionMatcher.MatchDevicesToSessions(devices, sessions);

        Assert.Single(result);
        Assert.Equal("s2", result["dev-1"]);
    }

    [Fact]
    public void MatchDevicesToSessions_FallsBackToActiveA2dpSession()
    {
        var devices = new List<(string DeviceId, string DeviceName, string BluetoothAddress)>
        {
            ("dev-1", "Work Phone", string.Empty)
        };

        var sessions = new List<AudioSessionDescriptor>
        {
            new("s1", "Idle BT", "BthA2dpSink", "inst-1", false),
            new("s2", "Bluetooth Audio", "BthA2dpSink", "inst-2", true)
        };

        var result = SessionMatcher.MatchDevicesToSessions(devices, sessions);

        Assert.Single(result);
        Assert.Equal("s2", result["dev-1"]);
    }

    [Fact]
    public void MatchDevicesToSessions_AssignsDistinctSessionsForMultipleDevices()
    {
        var devices = new List<(string DeviceId, string DeviceName, string BluetoothAddress)>
        {
            ("dev-1", "Phone One", "112233445566"),
            ("dev-2", "Tablet Two", "AABBCCDDEEFF")
        };

        var sessions = new List<AudioSessionDescriptor>
        {
            new("s1", "Phone One (A2DP SNK)", "BTHENUM\\112233445566", "inst-1", true),
            new("s2", "Tablet Two (A2DP SNK)", "BTHENUM\\AABBCCDDEEFF", "inst-2", true)
        };

        var result = SessionMatcher.MatchDevicesToSessions(devices, sessions);

        Assert.Equal(2, result.Count);
        Assert.Equal("s1", result["dev-1"]);
        Assert.Equal("s2", result["dev-2"]);
    }

    [Fact]
    public void MatchDevicesToSessions_IgnoresUnrelatedSessions()
    {
        var devices = new List<(string DeviceId, string DeviceName, string BluetoothAddress)>
        {
            ("dev-1", "iPhone", "001122334455")
        };

        var sessions = new List<AudioSessionDescriptor>
        {
            new("s1", "Google Chrome", "chrome.exe", "inst-1", true),
            new("s2", "Spotify", "spotify.exe", "inst-2", true)
        };

        var result = SessionMatcher.MatchDevicesToSessions(devices, sessions);

        Assert.Empty(result);
    }
}
