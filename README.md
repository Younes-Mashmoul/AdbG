# AdbG — ADB Manager for Android & Android TV

A Windows desktop tool for connecting to, controlling and mirroring Android phones, set-top boxes and Android TVs over ADB — built for IT teams that manage many devices on a local network (hotel TVs, digital-signage players, kiosks).

> 🇮🇷 Persian documentation: [README.fa.md](README.fa.md)

## Why

Managing a fleet of Android TV boxes with raw `adb` commands is slow and error-prone for support staff. AdbG wraps the common tasks in a simple GUI: connect by IP, see the device, install an app, take a screenshot, or open a live mirror and control the screen — without touching the command line.

## Features

- **Network connect** — `adb connect <ip>:<port>` with connection history and last-used address memory
- **Device info** — model and connection status at a glance
- **Live screen mirroring** — custom scrcpy client: pushes `scrcpy-server` to the device, receives the H.264 stream over TCP and decodes it with FFmpeg into a WinForms window
- **Remote control** — click and drag on the mirror to tap and swipe; Back, Home and Recents buttons — all sent through scrcpy's control channel
- **One-click actions** — install APK, list installed packages, take and preview screenshots
- **Custom buttons** — define your own ADB or shell commands with label and color; saved to `config.json`
- **Output console** — every command's output with log export
- **DPI-aware UI** — scales correctly on high-DPI displays (Persian interface)

## How mirroring works

```
┌────────────┐  adb push / adb forward   ┌──────────────────────┐
│   AdbG     │ ────────────────────────▶ │ Android device        │
│ (WinForms) │                           │  scrcpy-server v3.3.4 │
│            │ ◀──── H.264 video (TCP) ── │                      │
│            │ ───── control msgs (TCP) ─▶│                      │
└─────┬──────┘                           └──────────────────────┘
      │ raw H.264
      ▼
  FFmpeg (h264 → bgr24 frames) ──▶ rendered in MirrorForm
```

| File | Responsibility |
|---|---|
| `Form1.cs` | Main window, device connection, command buttons, config persistence |
| `MirrorForm.cs` | Mirror window, mouse-to-touch mapping and navigation buttons |
| `ScrcpyManager.cs` | Pushes and starts scrcpy-server, sets up ADB forwarding and the video proxy |
| `ControlChannel.cs` | Serializes touch/key events into scrcpy control messages |
| `FfmpegDecoder.cs` | Spawns FFmpeg and turns the H.264 stream into frames |
| `Models.cs` | Config and custom-button models |

## Tech stack

C# · .NET 9 (Windows Forms) · ADB · scrcpy protocol · FFmpeg · TCP sockets · async/await

## Requirements

- Windows 10/11
- .NET 9 SDK
- `ffmpeg.exe` next to the executable or on `PATH` (needed for mirroring)
- USB debugging or ADB over network enabled on the device

`adb.exe` and the scrcpy server are bundled in the repo.

## Getting started

```powershell
git clone https://github.com/Younes-Mashmoul/AdbG.git
cd AdbG
dotnet run --project .\adbG.csproj
```

Or open `adbG.sln` in Visual Studio and press F5.

## Roadmap

- Multi-device dashboard (manage a whole fleet from one screen)
- Web-based version for remote management

## Third-party components

ADB (Android SDK Platform-Tools), [scrcpy](https://github.com/Genymobile/scrcpy) server (Apache 2.0) and FFmpeg are the property of their respective owners and are distributed under their own licenses.
