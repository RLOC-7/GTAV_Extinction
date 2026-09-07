# Changelog

All notable changes to GTA V: Extinction will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Phase 1 — Zombies:
  - Pure, unit-tested zombie AI state machine (`idle` / `investigate` /
    `chase` / `attack` / `search` / `dead`) with an injected clock for
    deterministic testing.
  - `ZombieStatus`, `ZombiePerception`, `ZombieAIConfig`, `ZombieType`
    (Phase 1 ships only the `Walker` archetype).
  - `ZombieSpawnerPolicy` + `ZombieSpawnerConfig`: global/local population
    caps, a distance ring around the player, and rejection of candidates in
    the player's line of sight (zombies never pop into view).
  - `ZombieDespawnPolicy` + `ZombieDespawnConfig`: dead zombies linger for a
    grace period; alive zombies are culled when far away and no longer
    engaged or visible.
  - `ZombiePopulation`: pure global/local counter used by the spawner.
  - `WorldPosition`: immutable game-independent 3D value type.
  - `ZombieEntity`: ScriptHookVDotNet adapter using stable raw natives
    (`TASK_FOLLOW_NAV_MESH_TO_COORD`, `TASK_PLAY_ANIM`,
    `APPLY_DAMAGE_TO_PED`, `Ragdoll`, clip sets) that translates AI state
    into ped tasks; ragdoll death; task reset on cleanup.
  - `ZombieManager`: `IGameSystem` driving ambient population — throttled
    ring spawning, per-zombie FSM updates, hostile relationship group,
    undead look (vanilla peds + pale skin + drunk stagger clip set),
    death handling and despawn, full cleanup on shutdown.
  - New config sections `[Zombie]`, `[Spawn]`, `[Population]`, `[Despawn]`.
  - Debug: `Zombies: X/Y` line on the overlay and `/extinction` commands
    `zombies`, `spawn zombie [n]`, `clear zombies`.
  - Unit tests: `ZombieAITests`, `ZombieSpawnerPolicyTests`,
    `ZombiePopulationTests`, `ZombieDespawnPolicyTests` (41 → 73 tests).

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

### Added (Phase 0)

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