<p align="center">
  <img src="assets/bar-logo.png" alt="BAR logo" width="128" height="128" />
</p>

<h1 align="center">BAR</h1>

<p align="center">
  A lightweight Windows 11 Bluetooth A2DP audio receiver with per-device volume control, live VU peak meters, and system tray playback.
</p>

<p align="center">
  <a href="https://github.com/BondyTwil/BAR/releases/latest">
    <img src="https://img.shields.io/github/v/release/BondyTwil/BAR?style=flat-square&color=60A5FA&label=Release" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20(2004%2B)-18181B?style=flat-square" alt="Windows 11 / 10" />
  <img src="https://img.shields.io/badge/.NET-10-18181B?style=flat-square" alt=".NET 10" />
</p>

---

## Features

- **Bluetooth A2DP Sink:** Stream stereo audio from paired phones, tablets, or handhelds into your PC using Windows' native `AudioPlaybackConnection` API — no virtual audio drivers required.
- **Multi-Device Connections:** Discover paired Bluetooth audio sources automatically and connect one or multiple devices.
- **Per-Device Volume & Mute:** Binds each connected Bluetooth stream to its Windows WASAPI audio session so you can adjust each device's volume independently.
- **Live VU Peak Meters:** Real-time audio level monitoring per connected channel.
- **Windows Master Output Control:** Adjust your active Windows speaker/headphone volume and mute right inside BAR.
- **Minimize to Tray:** Minimizing or closing BAR keeps audio streaming quietly from the Windows system tray.

---

## Download (Pre-built Release)

No SDK or setup required:

1. Open the [**Latest Release**](https://github.com/BondyTwil/BAR/releases/latest) page.
2. Download **`BAR-win-x64.exe`**.
3. Run **`BAR-win-x64.exe`** directly (standalone single-file executable — place it anywhere, such as your Desktop or Start Menu).

> **Note:** On first launch, Windows SmartScreen may show *"Windows protected your PC"* because the binary is not code-signed. Click **More info → Run anyway**, or build from source below.

---

## Build from Source

### Prerequisites
- Windows 10 (version 2004 / Build 19041+) or Windows 11
- A Bluetooth adapter supporting A2DP Sink
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Clone, Build, and Run
```powershell
git clone https://github.com/BondyTwil/BAR.git
cd BAR
dotnet build BAR.sln
dotnet run --project src/BAR.App/BAR.App.csproj
```

### Publish a Standalone Single-File `.exe`
```powershell
dotnet publish src/BAR.App/BAR.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish/win-x64
```
Your standalone executable will be generated at `publish/win-x64/BAR.exe`.

### Run Unit Tests
```powershell
dotnet test BAR.sln
```

---

## Quick Start

1. Pair your phone or tablet in **Windows Settings → Bluetooth & devices** (or click **Pair device** inside BAR).
2. Open **BAR** — paired Bluetooth audio devices appear automatically.
3. Click **Connect** on a device and play audio from it.
4. Use each channel's fader and mute toggle to balance volumes independently, or minimize BAR to the system tray.

---

## Troubleshooting

### Phone volume and PC volume stay locked together
Windows enables Bluetooth **Absolute Volume** by default on some adapters, coupling remote volume with PC volume. To decouple them:

1. Open Registry Editor (`Win + R` → `regedit`).
2. Navigate to:
   `HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT`
3. Create (or update) a `DWORD (32-bit)` value named `DisableAbsoluteVolume` and set it to `1`.
4. Restart your PC and reconnect your device.

### Stuttering or delay when outputting to Bluetooth headphones
Receiving Bluetooth A2DP audio from a phone while simultaneously transmitting A2DP audio out to Bluetooth headphones over the same PC Bluetooth radio can cause extra latency or dropouts. For the cleanest experience, use wired speakers, built-in speakers, a USB DAC, or a 2.4 GHz USB-dongle wireless headset for your Windows output.
