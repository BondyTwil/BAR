using System;
using System.Collections.Generic;
using System.Linq;
using BAR.App.Models;

namespace BAR.App.Services;

public static class SessionMatcher
{
    public static Dictionary<string, string> MatchDevicesToSessions(
        IReadOnlyList<(string DeviceId, string DeviceName, string BluetoothAddress)> connectedDevices,
        IReadOnlyList<AudioSessionDescriptor> sessions)
    {
        var matches = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (connectedDevices.Count == 0 || sessions.Count == 0)
        {
            return matches;
        }

        var usedSessionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Pass 1: Match by normalized 12-hex Bluetooth MAC address in session identifiers
        foreach (var device in connectedDevices)
        {
            var normalizedMac = BluetoothAudioDevice.NormalizeBluetoothAddress(device.BluetoothAddress);
            if (string.IsNullOrEmpty(normalizedMac))
            {
                continue;
            }

            var match = FindFirstSession(sessions, usedSessionKeys, s =>
                ContainsNormalizedHex(s.SessionIdentifier, normalizedMac) ||
                ContainsNormalizedHex(s.SessionInstanceIdentifier, normalizedMac));

            if (match != null)
            {
                matches[device.DeviceId] = match.SessionKey;
                usedSessionKeys.Add(match.SessionKey);
            }
        }

        // Pass 2: Match by device display name (preferring active sessions)
        foreach (var device in connectedDevices)
        {
            if (matches.ContainsKey(device.DeviceId))
            {
                continue;
            }

            var trimmedName = device.DeviceName?.Trim() ?? string.Empty;
            if (trimmedName.Length < 2)
            {
                continue;
            }

            var match = FindFirstSession(sessions, usedSessionKeys, s =>
                ContainsIgnoreCase(s.DisplayName, trimmedName) ||
                ContainsIgnoreCase(s.SessionIdentifier, trimmedName) ||
                ContainsIgnoreCase(s.SessionInstanceIdentifier, trimmedName));

            if (match != null)
            {
                matches[device.DeviceId] = match.SessionKey;
                usedSessionKeys.Add(match.SessionKey);
            }
        }

        // Pass 3: Fallback to any unmatched A2DP / Bluetooth session
        foreach (var device in connectedDevices)
        {
            if (matches.ContainsKey(device.DeviceId))
            {
                continue;
            }

            var match = FindFirstSession(sessions, usedSessionKeys, IsBluetoothA2dpSession);
            if (match != null)
            {
                matches[device.DeviceId] = match.SessionKey;
                usedSessionKeys.Add(match.SessionKey);
            }
        }

        return matches;
    }

    private static AudioSessionDescriptor? FindFirstSession(
        IReadOnlyList<AudioSessionDescriptor> sessions,
        HashSet<string> usedSessionKeys,
        Func<AudioSessionDescriptor, bool> predicate)
    {
        // Prefer active sessions over inactive ones
        return sessions
            .Where(s => !usedSessionKeys.Contains(s.SessionKey) && predicate(s))
            .OrderByDescending(s => s.IsActive)
            .FirstOrDefault();
    }

    private static bool IsBluetoothA2dpSession(AudioSessionDescriptor session)
    {
        return ContainsIgnoreCase(session.DisplayName, "A2DP") ||
               ContainsIgnoreCase(session.DisplayName, "Bluetooth") ||
               ContainsIgnoreCase(session.SessionIdentifier, "BthA2dp") ||
               ContainsIgnoreCase(session.SessionIdentifier, "A2DP") ||
               ContainsIgnoreCase(session.SessionInstanceIdentifier, "BthA2dp") ||
               ContainsIgnoreCase(session.SessionInstanceIdentifier, "A2DP");
    }

    private static bool ContainsIgnoreCase(string? source, string value)
    {
        return !string.IsNullOrEmpty(source) &&
               source.Contains(value, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsNormalizedHex(string? source, string normalizedMac)
    {
        if (string.IsNullOrEmpty(source))
        {
            return false;
        }

        var buffer = new char[source.Length];
        var idx = 0;
        foreach (var ch in source)
        {
            if (Uri.IsHexDigit(ch))
            {
                buffer[idx++] = char.ToUpperInvariant(ch);
            }
        }

        return idx >= normalizedMac.Length &&
               new string(buffer, 0, idx).Contains(normalizedMac, StringComparison.Ordinal);
    }
}
