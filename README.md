# Quick Benchmark

[![Build](https://github.com/BinaryRulez/QuickBenchmark/actions/workflows/build.yml/badge.svg)](https://github.com/BinaryRulez/QuickBenchmark/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/BinaryRulez/QuickBenchmark)](https://github.com/BinaryRulez/QuickBenchmark/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A small **Windows tray** utility that measures how fast your PC is in about a minute: processor,
graphics card, memory and disk.

![The main window](docs/window.png)

*Taken on a small cloud server without a graphics card, hence the low scores.*

## Use

Quick Benchmark lives in the notification area as a **lightning bolt**.

- **Left click** opens the window: overall score, one score per category, raw measurements, history.
- **Right click** opens the menu: run a quick benchmark, language (English or French), check for
  updates, quit.

Close games and heavy apps before a run, and plug a laptop in. The bolt turns orange during the run.

## What is measured

| Category | Share | Tests |
|---|---|---|
| CPU, one core | 20 % | Integer mixing (ChaCha20-style), physics (double-precision gravity), LZ77 compression, sorting |
| CPU, all cores | 20 % | The same four, on every logical processor at once |
| Graphics | 35 % | Direct3D 11, off-screen at 1920x1080: 32-bit compute, a heavy full-screen effect, a scene of about 2 million triangles |
| Memory | 10 % | Copy speed, random access latency |
| Disk | 15 % | Sequential write and read, random 4 KB reads, on the drive that holds your user profile, without the Windows cache |

With several graphics cards, the one with the most dedicated memory is tested. The disk test writes
up to 512 MB to a temporary file and deletes it.

### How to read the score

1,000 points stand for a mid-range desktop PC; twice as fast gives 2,000. A category is the geometric
mean of its tests, the overall score the weighted geometric mean of the categories.

The reference values are **provisional estimates**, not measurements of a real reference PC (see
[`Scoring.cs`](src/QuickBenchmark/Bench/Scoring.cs)). Use the points to compare runs and PCs with each
other. They are not comparable with Cinebench, Geekbench or 3DMark. Past runs keep their raw
measurements, so they are rescored if the references change.

Known limits: the CPU tests use neither AVX nor other vector instructions, at most 64 logical
processors are used, and the disk is tested one request at a time, so NVMe drives show less than the
figures on their box.

## Install

Requires Windows 10 or 11, 64-bit. No administrator rights needed.

**PowerShell (install or update):**

```powershell
irm https://github.com/BinaryRulez/QuickBenchmark/releases/latest/download/install.ps1 | iex
```

**Or** download `QuickBenchmark.exe` from the [latest release](https://github.com/BinaryRulez/QuickBenchmark/releases/latest)
and double-click it. It installs itself to `%LOCALAPPDATA%\Programs\QuickBenchmark`, appears in
*Settings › Apps › Installed apps*, starts with Windows and launches. Windows SmartScreen may warn
about an unrecognized app because the exe is not code-signed: choose *More info › Run anyway*.

If Windows hides the icon, pin it from *Settings › Personalization › Taskbar › Other system tray icons*.

- **Update**: *Install update vX.Y.Z* appears in the menu when a release is out (checked daily, or on
  demand with *Check for updates*).
- **Quit** closes the app and removes it from startup. Launching it again restores startup.
- **Uninstall** from *Settings › Apps › Installed apps*. Settings and results are deleted too.

## Files

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\Programs\QuickBenchmark\` | The exe |
| `%LOCALAPPDATA%\QuickBenchmark\config.json` | Settings |
| `%LOCALAPPDATA%\QuickBenchmark\results.json` | The last 100 runs |
| `%LOCALAPPDATA%\QuickBenchmark\error.log` | Error log |

## Build from source

C# on .NET Framework 4.8, which ships with Windows. With the .NET SDK 8 or later:

```powershell
dotnet build QuickBenchmark.sln -c Release
dotnet test tests/QuickBenchmark.Tests -c Release
```

`QuickBenchmark.exe --self-test DIR` runs the whole benchmark without a window and writes a report and
pictures into DIR.

**Releasing:** bump `<Version>` in `Directory.Build.props`, add a section to `CHANGELOG.md` and push to
`main`. GitHub Actions builds, tests and publishes release `vX.Y.Z`.

## License

[MIT](LICENSE) © 2026 BinaryRulez. Uses [SharpDX](https://github.com/sharpdx/SharpDX) (MIT).
