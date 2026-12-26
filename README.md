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
- **Right click** opens the menu: run a quick benchmark, game estimates, limit throttling, language (English or French), check for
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

## Temperatures and throttling

During a run, Quick Benchmark reads the temperatures twice a second and keeps the highest ones. It also
repeats the first all-cores test and the first graphics test at the end, and compares the speeds.

- **Thermal throttling** is reported when Windows or the NVIDIA driver says that heat is limiting the
  speed, or when the end is at least 7 % slower while the component is hot (90 °C for the processor,
  83 °C for the graphics card).
- **A slowdown** without that proof is reported as such: it can also come from a power limit.

**Limit thermal throttling during the test** (menu or window) waits before each demanding test until the
PC is almost as cool as at the start, 20 seconds at most each time. The run then takes up to 3 minutes
longer and shows what the PC can do when cool. Leave it off to measure real conditions.

Temperatures are read without administrator rights and without a driver. Graphics cards nearly always
report theirs. The processor's comes from the motherboard's ACPI sensor, or from the graphics part built
into the processor; it is approximate, and many PCs do not report it at all.

## Game estimates

The **Games** tab estimates the average FPS of seven games that have lasted for years, at 1080p, 1440p
and 4K, in medium and maximum quality. **No game is run**: the numbers are computed from your scores.
Expect errors of about 30 %, and treat them as an order of magnitude.

For each game, the processor scores give the frame rate the processor can prepare, the graphics score
the frame rate the graphics card can draw at that resolution, and the slower of the two decides
([`GameEstimator.cs`](src/QuickBenchmark/Bench/GameEstimator.cs)). The estimates assume native
resolution, without ray tracing, DLSS, FSR or frame generation. They ignore the amount of graphics
memory, game updates and mods.

| Game | Based on |
|---|---|
| League of Legends | [LaptopMedia](https://laptopmedia.com/?p=1073066), [Notebookcheck](https://www.notebookcheck.net/League-of-Legends-LoL-Laptop-and-Desktop-Benchmarks.426961.0.html) |
| Minecraft (Java, no mods) | [Nemez](https://nemez.net/posts/20240414-minecraft-cpu-performance-testing/page-2/) for the processor; the graphics card side is our own guess |
| Counter-Strike 2 | [Notebookcheck](https://www.notebookcheck.net/Counter-Strike-2-in-review-laptop-and-desktop-benchmarks.767018.0.html) |
| GTA V (original version) | [Notebookcheck](https://www.notebookcheck.net/Ryzen-7-7745HX-performance-debut-Lenovo-Legion-Pro-5-16-Gen-8-laptop-review.717942.0.html); medium quality is our own guess |
| The Witcher 3 (before the 4.0 update) | [Notebookcheck](https://www.notebookcheck.net/Ryzen-7-7745HX-performance-debut-Lenovo-Legion-Pro-5-16-Gen-8-laptop-review.717942.0.html), "medium" is its High preset without HairWorks |
| Red Dead Redemption 2 | [Notebookcheck](https://www.notebookcheck.net/Red-Dead-Redemption-2-Notebook-and-PC-Benchmarks.446993.0.html), [KitGuru](https://kitguru.net/components/graphic-cards/dominic-moass/pny-rtx-3060-xlr8-gaming-review/15) |
| Cyberpunk 2077 | [Notebookcheck](https://notebookcheck.net/GeForce-RTX-4070-4060-4050-Laptop-Analysis-Nvidia-s-new-Mainstream-Laptop-GPUs-in-Review.696414.0.html) |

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
