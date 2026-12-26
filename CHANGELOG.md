# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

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
