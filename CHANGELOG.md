# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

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
