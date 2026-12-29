# QuickBenchmark

[![Build](https://github.com/BinaryRulez/QuickBenchmark/actions/workflows/build.yml/badge.svg)](https://github.com/BinaryRulez/QuickBenchmark/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/BinaryRulez/QuickBenchmark)](https://github.com/BinaryRulez/QuickBenchmark/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A small **Windows tray** utility that measures how fast your PC is in about a minute: processor,
graphics card, memory and disk.

![The main window](docs/window.png)

*Taken on a small cloud server without a graphics card, hence the low scores.*

## Use

QuickBenchmark lives in the notification area as a **flexed arm**.

- **Left click** opens the window: overall score, one score per category, raw measurements, history.
- **Right click** opens the menu: run a quick benchmark, game estimates, optimize this PC, language (English or French), check for
  updates, quit.

Close games and heavy apps before a run, and plug a laptop in. The arm turns orange during the run.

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

During a run, QuickBenchmark reads the temperatures twice a second and keeps the highest ones. It also
repeats the first all-cores test and the first graphics test at the end, and compares the speeds.

- **Thermal throttling** is reported when Windows or the NVIDIA driver says that heat is limiting the
  speed, or when the end is at least 7 % slower while the component is hot (90 °C for the processor,
  83 °C for the graphics card).
- **A slowdown** without that proof is reported as such: it can also come from a power limit.

The results say how many times each component was throttled and for how long, because throttling lowers
the scores. For the processor, the count comes from Windows or from readings of 98 °C and more; for the
graphics card, from the NVIDIA driver. When neither is available, only the slowdown is known.

Temperatures are read without a driver:

- **Graphics card**: from the graphics driver, on nearly all PCs.
- **Processor, ASUS laptops**: from the manufacturer's sensor.
- **Processor, Lenovo Legion and LOQ**: from the manufacturer's sensor, which only answers to an
  administrator. Windows asks for permission at each run. A second copy of the app then reads the
  temperature and the performance profile for the time of the run; the app itself never gets those rights.
  If you refuse, the run goes on without them, and the menu can turn the question back on.
- **Processor, Acer gaming laptops**: from the manufacturer's sensor, in the same way as Lenovo.
- **Processor, other PCs**: from the motherboard's ACPI sensor or the integrated graphics. It is
  approximate, and many PCs do not report it at all.

## Several graphics chips

On a PC with a graphics card and graphics built into the processor, a normal run always tests the
graphics card. **Test the integrated graphics** (window or menu) does a full run with the other chip.
The results name the chip that was tested. If only the integrated one is listed, the graphics card is
probably switched off in the laptop manufacturer's app.

## Laptop performance profiles

Most laptops have several performance profiles, often on a key such as Fn+Q or Fn+F5. The results show
the one in use: eco, standard, full power or custom.

| Laptop | How the profile is found |
|---|---|
| ASUS (ROG, TUF, Vivobook, Zenbook) | Read from the firmware |
| Lenovo (Legion, LOQ) | Read from the firmware, with administrator rights (see below) |
| Others | Guessed from the Windows power mode, which can differ from the manufacturer's: check it, and click the profile to correct it |

QuickBenchmark never changes the profile. For a slower profile, it estimates what a faster one would bring:

| Change | Processor, all cores | Graphics card |
|---|---|---|
| Standard to full power | about +8 % (0 to +15 %) | about +15 % (0 to +55 %) |
| Eco to standard | about +5 % (0 to +20 %) | about +30 % (+20 to +60 %) |
| Eco to full power | about +13 % (0 to +25 %) | about +50 % (+20 to +90 %) |

These are typical values from a few published tests of gaming laptops
([Zephyrus G14](https://www.notebookcheck.net/One-of-the-best-compact-gaming-laptops-gets-a-brighter-OLED-Asus-ROG-Zephyrus-G14-2026-Review.1321952.0.html),
[Strix G17](https://www.notebookcheck.net/Asus-ROG-Strix-G17-G713PI-Gaming-laptop-impresses-in-the-test-with-the-new-Ryzen-9.701633.0.html),
[Legion Pro 5 RTX 4070](https://www.notebookcheck.net/Ryzen-7-7745HX-performance-debut-Lenovo-Legion-Pro-5-16-Gen-8-laptop-review.717942.0.html),
[Legion Pro 5 RTX 4050](https://www.notebookcheck.net/Lenovo-Legion-Pro-5-16ARX8-review-Gaming-laptop-with-RTX-4050-in-great-form.737696.0.html),
[Zephyrus G16](https://techonramen.com/best-armoury-crate-settings/),
[Legion Pro 5i RTX 4070](https://www.ultrabookreview.com/64102-lenovo-legion-pro-5i-review-4070/), games in the three modes); the ranges also include
our own runs of a Legion Pro 5 with an RTX 4070. Laptops differ a lot.
Run the benchmark once in each profile to get the real difference on yours. There is no estimate for a
custom profile, on battery or on a desktop PC.

## Game estimates

The **Games** tab estimates the average FPS of seven games that have lasted for years, at 1080p, 1440p
and 4K, in medium and maximum quality. **No game is run**: the numbers are computed from your scores.
Expect errors of about 30 %, and treat them as an order of magnitude.

On a laptop, choose **eco, standard or full power** above the table to see the estimates for that profile.
They use this PC's last run in that profile, or the typical differences listed above when there is none.

For the graphics card, only the two tests that draw pictures count: the compute test draws more power than a game, and
would exaggerate what a quiet profile costs. For each game, the processor scores give the frame rate the processor can prepare, the graphics score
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
| The Witcher 3 Remastered (5.0) | [TechSpot](https://www.techspot.com/review/3180-the-witcher-3-remastered-benchmarks/), [Karan Benchmarks via VGTimes](https://vgtimes.com/gaming-news/169499-the-witcher-3-remaster-tested-on-budget-gpus.html), and one measurement in the game on a Legion Pro 5 with an RTX 4070 |
| Red Dead Redemption 2 | [Notebookcheck](https://www.notebookcheck.net/Red-Dead-Redemption-2-Notebook-and-PC-Benchmarks.446993.0.html), [Jarrod's Tech via Hostbor](https://hostbor.com/rtx-4060-vs-4070-laptop/), [KitGuru](https://kitguru.net/components/graphic-cards/dominic-moass/pny-rtx-3060-xlr8-gaming-review/15) |
| Cyberpunk 2077 | [Notebookcheck](https://www.notebookcheck.net/Cyberpunk-2077-Phantom-Liberty-tech-review-Laptop-and-desktop-benchmarks.758347.0.html), version 2.0 |

## Optimize this PC

The **Optimize this PC →** button, at the top right, widens the window to the right with three tabs.

- **Check-up** reads the state of the PC (drives, memory, screen, graphics driver, startup programs, heat) and
  says what to improve first. It changes nothing.
- **Games** records a game you play full screen: images per second, slowdowns and temperatures, then advice.
  Windows itself counts the images, which takes administrator rights: it asks at each recording. Nothing is
  added to the game or changed in it.
- **Settings** limits the processor frequency, in steps of 0.1 GHz, to lower the heat. *Find the limit* runs the
  processor and the graphics card at full load until the PC is hot, then lowers the frequency by 0.1 GHz at a time,
  and stops once the temperature has stayed below the one you chose (60 to 100 °C) for 5 seconds. It needs a PC that
  reports its processor temperature.

The settings are those of the active Windows power plan, for mains power. They change during a search and are put
back at the end. A setting you apply stays after a restart, until **Put everything back** or the uninstallation.

Every test, benchmark and recorded game is remembered with the performance profile and the processor limit that
were in place.

The report is written to `Documents\QuickBenchmark\rapport-pc.md` and stays on the PC.

## Hall of Fame

**Send to Hall of Fame** publishes the result on screen in the ranking at
[quickbenchmark.pages.dev](https://quickbenchmark.pages.dev). **Nothing is sent without that click.**

- **Sent**: an optional nickname, the PC model, processor, graphics card, memory size, laptop profile,
  highest temperatures, number of throttlings, and the raw measurements.
- **Never sent**: your Windows name, the PC's name, serial numbers, files.
- **Delete**: once a result is sent, the button opens the ranking on it, with a button there to delete
  everything this PC has sent. Do it before uninstalling: the key that allows it is deleted with the settings.

The ranking shows the best run of each PC for each graphics card and profile. Results are not verified:
impossible values are refused, but a determined cheat can still get in. The results also serve to replace
the estimated reference values with real measurements. The code is in [`server`](server).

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

- **Update**: click the notification, or *Install update X.Y.Z*, which appears in the menu when a release is out (checked daily, or on
  demand with *Check for updates*).
- **Quit** closes the app and removes it from startup. Launching it again restores startup.
- **Uninstall** from *Settings › Apps › Installed apps*. Settings and results are deleted too.

## Files

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\Programs\QuickBenchmark\` | The exe |
| `%LOCALAPPDATA%\QuickBenchmark\config.json` | Settings |
| `%LOCALAPPDATA%\QuickBenchmark\results.json` | The last 100 runs |
| `%LOCALAPPDATA%\QuickBenchmark\tests.json` | The last 100 limit searches and heat tests |
| `%LOCALAPPDATA%\QuickBenchmark\games.json` | The recorded games |
| `%LOCALAPPDATA%\QuickBenchmark\power-backup.json` | The original processor settings, while others are applied |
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
