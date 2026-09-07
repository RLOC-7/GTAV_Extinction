# Changelog

All notable changes to GTA V: Extinction will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
  - xUnit test project for the GTA-independent core (`Extinction.Tests`).