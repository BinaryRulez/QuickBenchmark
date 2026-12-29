# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [2.5.0] - 2026-12-29

- Game estimates reviewed for the seven games and the three laptop profiles:
  - **The Witcher 3** is now the Remastered version (5.0), much heavier than the one the old estimate came from.
    At 1440p in medium quality, an RTX 4070 laptop in eco goes from 110 to about 55 FPS, as measured in the game.
  - **Red Dead Redemption 2** in maximum quality goes up, **Cyberpunk 2077** a little too (version 2.0 and later).
  - Counter-Strike 2, GTA V, League of Legends and Minecraft keep their values.
- Eco, standard and full power follow what games really lose: the compute test, which draws more power than a game, no
  longer counts in the estimates. Typical gains between profiles come closer to measurements made in games.

## [2.4.0] - 2026-12-27

- **Optimize this PC** is no longer a second window: its button, at the top right, widens the main window to the right.
  Click it again to close the panel.
- No benchmark can start during a heat test, a limit search or a game recording: the button is greyed out meanwhile.
- On small screens, the window is drawn a little smaller so that it still fits with the panel open.

## [2.3.0] - 2026-12-27

- Updates work the same way as in the other BinaryRulez apps. When one is found, click the notification to install it.
- Too late to click? *Install update x.y.z* stays in the right-click menu, next to *Check for updates*.
- If the update has been withdrawn in the meantime, a message says so and the menu entry goes away.

## [2.2.0] - 2026-12-27

- **Find the limit** works the other way round: processor and graphics card first run at full load until the PC
  is hot, then the frequency goes down by 0.1 GHz at a time. It stops once the temperature has stayed below
  your threshold for 5 seconds. Choose the threshold to the degree, from 60 to 100 °C. A few minutes instead of 14.
- The processor limit can be set in steps of 0.1 GHz.
- Limit searches and heat tests are remembered. Every test, benchmark and recorded game keeps the performance
  profile and the processor limit in place at that time, and the histories show them.
- Runs made with different processor limits are no longer compared with each other to estimate the gain of a profile.
- "Compare 5 settings" is removed: finding the limit replaces it.

## [2.1.0] - 2026-12-27

- New window, **Optimize this PC** (button and menu), with three tabs:
  - **Check-up**: drives, memory, screen, graphics driver, startup programs, heat, with what to improve first.
  - **Games**: records a game you play (images per second, slowdowns, temperatures), then gives advice.
    Windows asks for administrator rights. Nothing is added to the game.
  - **Settings**: a frequency limit for the processor against heat, found step by step, and a comparison of
    five settings. Nothing is kept without a click, and the original settings can be put back.
- Acer gaming laptops: processor temperature and fan speeds, with administrator rights.
- Uninstalling puts the original processor settings back.

## [1.6.0] - 2026-12-27

- **Hall of Fame**: a button sends the result on screen to a public ranking, https://quickbenchmark.pages.dev.
  Nothing is sent without that click. The first time, the app says what becomes public and asks for an
  optional nickname. The page can delete all the results of your PC.
- Only complete runs made with version 1.5 or later, on a real graphics card, can be sent.
- New icon: a flexed arm. It replaces the lightning bolt.

## [1.5.2] - 2026-12-27

- The app is now called QuickBenchmark, in one word, everywhere. Settings and history are kept.

## [1.5.1] - 2026-12-27

- Graphics scores and game estimates: the reference of the 3D scene test came from a single run, twice as
  fast as all the others of the same laptop. It now comes from the new way of measuring (version 1.5).
  Graphics scores are higher, also for past runs.
- The gain of a faster profile is only measured between runs that test the graphics card in the same way:
  runs made before version 1.5 are no longer compared with newer ones.

## [1.5.0] - 2026-12-27

- History: performance profile, duration and number of thermal throttlings of each run.
- Graphics test: the three tests now take turns, so that power swings on laptops affect them equally.
- Score references and game estimates corrected with runs of the same laptop in its three profiles: the
  first adjustment was based on a slower run than believed. Graphics and all-cores scores are lower, also
  for past runs, and so are the game estimates in the slower profiles.

## [1.4.0] - 2026-12-27

- Game estimates follow the performance profile: choose eco, standard or full power in the Games tab.
  They come from this PC's own run in that profile when there is one.
- A profile read from the firmware can no longer be changed by hand.

## [1.3.0] - 2026-12-27

- Laptops: the performance profile used during the run (eco, standard, full power or custom) is stored
  and shown with the results. Read from the firmware on ASUS and Lenovo laptops, otherwise from the
  Windows power mode; it can be corrected by hand.
- Estimate of the speed gained with a faster profile. When this PC already has a run with that profile,
  the real difference is shown instead.
- PCs with several graphics chips: the graphics card is tested by default, and a button and a menu item
  test the integrated graphics. Integrated graphics are now recognised by their shared memory instead
  of its size.
- Thermal throttling: how many times it was reached and for how long, with a warning that it lowers the
  scores.
- Processor temperature on Lenovo and ASUS laptops. On Lenovo, Windows asks for administrator rights at
  each run; the menu can turn this off.
- Removed the option "Limit thermal throttling during the test".

## [1.2.0] - 2026-12-27

### Added
- Games tab: estimated FPS in seven long-lived games (League of Legends, Minecraft, Counter-Strike 2,
  GTA V, The Witcher 3, Red Dead Redemption 2, Cyberpunk 2077) at 1080p, 1440p and 4K, in medium and
  maximum quality. Computed from the scores, also for past runs; included in the copied results.
- Temperatures of the processor and the graphics card during the run, when the PC reports them, and
  detection of thermal throttling and slowdowns.
- Option "Limit thermal throttling during the test": pauses to let the PC cool down before each
  demanding test.

## [1.1.0] - 2026-12-26

### Added
- Duration of the run, in the window and in the copied results.

### Changed
- Score references adjusted after a first run on a real gaming laptop: the all-cores score was too
  low, and the three graphics tests now weigh in evenly. Past runs are rescored automatically.

## [1.0.0] - 2026-12-26

### Added
- Quick benchmark (about a minute): CPU on one core and on all cores, graphics (Direct3D 11), memory
  and disk, with a score per category and an overall score.
- Lightning bolt in the notification area. Right click: run a benchmark, language, updates, quit.
  Left click: main window with scores, raw measurements, history and a copy button.
- English and French, following the Windows language by default.
- Per-user install without administrator rights, start with Windows, update from the menu.
