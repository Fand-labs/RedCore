# RedCore

[![Release](https://img.shields.io/github/v/release/Fand-labs/RedCore?color=e5484d)](https://github.com/Fand-labs/RedCore/releases)
[![License](https://img.shields.io/badge/license-MIT-e5484d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-242426)](#requirements)
[![.NET](https://img.shields.io/badge/.NET-10-242426)](https://dotnet.microsoft.com)

**English** · [Português (Brasil)](README.pt-BR.md)

<p align="center">
  <img src="assets/social-preview.png" alt="RedCore — AMD hardware monitor for Windows" width="800">
</p>

**RedCore is a free, open-source AMD hardware monitoring application for Windows**, focused on
AMD Ryzen CPUs and AMD Radeon GPUs. It puts CPU and GPU side by side in a dark dashboard:
real per-core frequency, GPU Hot Spot and memory temperatures, fan RPM with animated fans,
power, and a dedicated RAM tab with one card per DIMM.

Project page: **https://fand-labs.github.io/#redcore**

## Screenshots

| Home | CPU |
|---|---|
| ![Home tab: CPU and GPU side by side, RAM strip](assets/screenshots/inicio.png) | ![CPU tab: per-core frequency and usage](assets/screenshots/cpu.png) |
| **GPU** | **RAM** |
| ![GPU tab: clocks, temperatures, power and fans](assets/screenshots/gpu.png) | ![RAM tab: physical and virtual memory, DIMM cards](assets/screenshots/ram.png) |

Screenshots come from the built-in `--uitest --screenshot` mode. The app interface is in Portuguese (pt-BR).

## Features

- **Home tab**: CPU and GPU side by side (frequency, usage, temperature and fan) plus a compact
  RAM strip (usage, total, free and mini DIMM cards).
- **RAM tab**: physical memory (total, used, available, % and bar), virtual memory
  (commit: total, used, available and %) and one card per DIMM with unique identity, slot, bank,
  manufacturer, capacity, type and frequency. Fields the firmware does not report show as
  “unavailable”.
- **CPU tab**: real frequency per core, usage per core, temperature, voltage, package power and
  the cooler fan (animated in sync with real RPM).
- **GPU tab**: Core and Memory Clock in MHz, usage, temperatures (Core, Hot Spot, Memory),
  voltage, power/energy, VRAM and the **three fans** of the RX 7600, animated in sync through
  the single RPM reading available.
- **CPU effective clock** from two compared sources:
  - **MSR APERF/MPERF** via the PawnIO driver (needs admin; the same technique as HWiNFO/CPU-Z);
  - **Windows PDH** fallback (no admin; the same source as Task Manager).
- **Temperatures and fans** via LibreHardwareMonitor (CPU, GPU and motherboard).
- Dynamic thermal bars based on each component's real limit (Ryzen Tjmax 95 °C; reference RDNA
  GPU edge/hotspot/VRAM limits, configurable).
- CPU/GPU images in CPU-Z style: download from the CDN, convert to transparent PNG, local cache
  and a built-in offline image.
- Fans **stay visible at 0 RPM** (zero is a valid reading, not a missing sensor) and animate with
  inertia and anti-aliasing.
- 800×700 window that opens ready (resizable), single instance and self-elevation to unlock
  deep sensors.

## Requirements

- Windows 10/11 x64.
- **PawnIO driver** for MSR and CPU sensor readings — the app self-elevates and, without the
  driver or admin rights, runs in basic mode (PDH + GPU sensors). Driver: https://pawnio.eu

## Download

Two packages, both on the [Releases](https://github.com/Fand-labs/RedCore/releases) page:

- **Portable**: extract `RedCore-2.1-portable.zip` — one self-contained exe (no .NET install),
  run it from any folder.
- **Installer**: extract `RedCore-2.1-installer.zip` and run `Instalar.cmd` (installs to
  `%LOCALAPPDATA%\Programs\RedCore`, creates a Start Menu shortcut and an uninstall entry — no
  admin rights needed).

Direct links for the current version (2.1.0):

| File | Download | SHA-256 |
|---|---|---|
| RedCore-2.1-portable.zip | [download](https://github.com/Fand-labs/RedCore/releases/download/v2.1.0/RedCore-2.1-portable.zip) | `2df716b3d18c7a33e2f3a37df6ba22c7e97dc1fe28c361fc4dcd1dbb4d5d3bb1` |
| RedCore-2.1-installer.zip | [download](https://github.com/Fand-labs/RedCore/releases/download/v2.1.0/RedCore-2.1-installer.zip) | `fdfddcdfe797375d56d95293469096121be991fb4555a2c9b4dfbeb0836bf581` |

Verify before running:

```powershell
Get-FileHash .\RedCore-2.1-portable.zip -Algorithm SHA256
```

The executables are **not code-signed** yet (checked with `Get-AuthenticodeSignature`, status
`NotSigned`), so Windows SmartScreen may show a warning. Earlier versions (2.0, 1.0) remain on
their release tags.

## Build from source

```powershell
dotnet build src\RedCore.csproj -c Release
src\bin\Release\net10.0-windows\RedCore.exe --dump     # sensor collection test (headless)
src\bin\Release\net10.0-windows\RedCore.exe --uitest   # opens the window, navigates the 4 tabs and validates
src\bin\Release\net10.0-windows\RedCore.exe --uitest --screenshot C:\temp\redcore-shots  # saves tab PNGs
```

### Publish

```powershell
dotnet publish src\RedCore.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist\v2.1 --nologo
```

Or use `build-release.ps1`, which publishes and creates the portable and installer zips.
Large binaries live in the release assets, not in the repository.

### Icon

The canonical icon is `src\Assets\redcore.svg`. To convert it to `.ico`:

```powershell
dotnet run --project tools\IconTool -- src\Assets\redcore.svg src\Assets\redcore.ico
```

## Project structure

```
RedCore\
├── src\                app (WPF/.NET 10) — sensor engine, UI, device images
│   └── Assets\         redcore.svg/.ico and the component images
├── tools\IconTool\     SVG -> ICO converter (Svg.Skia)
├── assets\             icon, social preview and screenshots
└── build-release.ps1
```

## Known limitations

- Thermal and power limits are **references per hardware family** (configurable in
  `%APPDATA%\RedCore\settings.json`), not values read from the driver via ADLX.
- The driver identifies the GPU chip only (e.g. “AMD Radeon RX 7600”); board vendor and model
  are not exposed — the image is per chip/model, with a manual override in
  `%LOCALAPPDATA%\RedCore\images\<slug>.png`.
- The CPU tab fan is the **Fan #2** of this reference hardware (CPU cooler); other fans are
  still collected internally.
- RedCore is read-only: no overclock, no voltage changes and no fan curve control.

## FAQ

**Is RedCore free?** Yes. MIT license, free to download and use, source code on GitHub.

**Does it work without administrator rights?** Yes, in basic mode: Windows PDH frequency and
GPU sensors. MSR readings need elevation plus the PawnIO driver.

**Which hardware is supported?** AMD Ryzen CPUs and AMD Radeon GPUs on Windows 10/11 x64.
Other sensors from LibreHardwareMonitor may appear, but the dashboard targets AMD.

## Contributing

Ideas, bug reports and PRs are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md) and
[SECURITY.md](SECURITY.md) for vulnerability reports.

## License

[MIT](LICENSE) © Fand-labs

---

Part of **[Fand-labs](https://github.com/Fand-labs)** — an independent open-source software lab
building practical desktop applications, Windows utilities, hardware monitoring tools and
developer resources. Project hub: [fand-labs.github.io](https://fand-labs.github.io/). More
projects: [VeloCopy](https://github.com/Fand-labs/VeloCopy), [PowerControl](https://github.com/Fand-labs/PowerControl)
and [Net Speed Monitor](https://github.com/Fand-labs/NetSpeedMonitor).
