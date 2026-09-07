# Changelog

All notable changes to GTA V: Extinction will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- Log file now lands in `scripts\logs\extinction.log` (the scripts directory is
  resolved using `config\extinction.ini` as an anchor instead of relying on
  `Assembly.Location`, which points to a shadow-copy temp folder).
- Removed the hard-coded `F8` / `Ctrl+F8` hotkeys that conflicted with mod menus
  like Menyoo. The overlay and debug-mode keys are now configurable.

### Changed

- Default hotkeys: `F9` toggles the status overlay, `F11` toggles debug mode
  (both editable via `[Debug] OverlayKey` / `DebugKey` in `extinction.ini`).
- The build now also deploys `config\extinction.ini` to `scripts\config\`.
- Initialization order reworked: resolve scripts dir → load config → configure
  logger (respecting `LogToFile` / `LogLevel`) → build context.

### Added

- Phase 0 foundation:
  - Entry point (`ExtinctionEntry : Script`) wiring SHVDN events to the core.
  - Centralized `Logger` with levels TRACE..FATAL, file + console sinks.
  - External `Configuration` (INI parser) with defaults and reload support.
  - `ServiceContainer` minimal service locator.
  - `GameLoop` with configurable per-frequency tick dispatch.
  - `GameContext` lifecycle (initialize / tick / shutdown).
  - `DebugManager` + `DebugCommands` (overlay toggle, debug mode, status).
  - Version metadata via `ModInfo`.
  - `OverlayKey` and `DebugKey` configuration keys under `[Debug]`.
  - xUnit test project for the GTA-independent core (`Extinction.Tests`).