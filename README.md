# BAR

**BAR** (Bluetooth Audio Receiver) is a native Windows 11 Bluetooth A2DP audio receiver. It turns your PC into a wireless speaker for paired phones, tablets, or handhelds, routes incoming audio to your active Windows playback device, and gives each connected device its own volume fader, mute control, and live peak level meter.

## Features

- **Bluetooth A2DP Sink:** Receive stereo audio wirelessly using Windows' built-in `AudioPlaybackConnection` API (no virtual audio drivers required).
- **Multi-Device Support:** Discover paired Bluetooth audio sources and connect one or multiple devices simultaneously.
- **Per-Device Volume & Mute:** Automatically binds each connected Bluetooth stream to its Windows WASAPI audio session so you can adjust volumes independently.
- **Live VU Peak Meters:** Real-time audio level monitoring per connected device.
- **Windows Output Control:** Adjust your default Windows speaker/headphone master volume and mute directly inside BAR.
- **Minimize to Tray:** Minimizing or closing BAR keeps audio playing in the background from the Windows system tray.

## Requirements

- Windows 10 (version 2004 / Build 19041) or Windows 11
- A Bluetooth adapter supporting A2DP Sink
- [.NET 10 SDK](https://dotnet.microsoft.com/) (to build and run from source)

## Build and Run

```powershell
dotnet build BAR.sln
dotnet run --project src/BAR.App/BAR.App.csproj
```

## Run Tests

```powershell
dotnet test BAR.sln
```

## Quick Start

1. Pair your phone or tablet in **Windows Settings → Bluetooth & devices** (you can also click **Pair device** inside BAR).
2. Launch **BAR** — your paired devices appear automatically.
3. Click **Connect** on any device and start playing audio on it.
4. Use each device's slider and mute button to balance levels independently, or minimize BAR to the system tray to keep listening in the background.

## Troubleshooting

### Phone volume and PC volume stay locked together
Windows enables Bluetooth **Absolute Volume** by default on some adapters, which couples the remote device's volume with Windows. If you want completely independent volume control on Windows:

1. Open Registry Editor (`Win + R` → `regedit`).
2. Navigate to:
   `HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT`
3. Create (or update) a `DWORD (32-bit)` value named `DisableAbsoluteVolume` and set it to `1`.
4. Restart your PC and reconnect your Bluetooth device.
