# Architecture

## Overview

GTA V: Extinction is built around a small, testable core that is independent of
GTA V. Only the thin entry point touches the ScriptHookVDotNet API, which keeps
the bulk of the logic unit-testable without the game.

```
SHVDN (GTA.Script events)
        │
        ▼
ExtinctionEntry  ──►  GameContext
        │                 │
        │             ┌───┴──────────────┐
        │             │                  │
        ▼             ▼                  ▼
   (KeyUp)      Configuration      ServiceContainer
   (Tick)            │                  │
   (Aborted)         ▼                  ▼
                GameLoop ──────► IGameSystem implementations
```

## Layers

### 1. Entry point (`ExtinctionEntry`)
- Subclasses `GTA.Script`, registers `Tick`, `KeyUp`, `Aborted`.
- Resolves config and log paths inside the installed script folder.
- On first tick it builds the `GameContext`, registers systems, and starts.
- Wraps every `GameContext` entry point in try/catch, routing failures to the
  logger before SHVDN reports an error.

### 2. Core (`Extinction.Core`)
Game-state-free infrastructure, designed to run without GTA V:

| Type | Responsibility |
|------|----------------|
| `GameContext` | Owns the logger, configuration, service container and loop; drives system lifecycle. |
| `Logger` | Thread-safe, leveled, file + console sinks. |
| `Configuration` | INI parser with defaults; `Reload()` support. |
| `ServiceContainer` | Minimal interface-to-instance registry. |
| `GameLoop` | Dispatches `Tick` per configured frequency bucket. |
| `IGameSystem` | Lifecycle contract: `Initialize` / `Tick` / `Shutdown`. |
| `ModInfo` | Central mod name/version constants. |

### 3. Debug (`Extinction.Debug`)
- `DebugManager`: debug flag, overlay, hot-key handling; implements
  `IFrequencyTickable` so HUD redraws are rate-limited.
- `DebugCommands`: pure parser for `/extinction ...` chat/console commands.

## Design principles applied

- **Low coupling**: systems depend on `GameContext` (or small interfaces), never
  on each other directly.
- **Testability**: core and debug parsers require no GTA types, so xUnit runs
  them on CI/dev machines without the game.
- **Configurability**: every tunable interval and gameplay default is external.
- **Cleanup discipline**: `GameContext.Shutdown` calls `Shutdown` on systems in
  reverse registration order; `Logger` is `IDisposable`.
- **Performance by default**: per-frequency ticking means slow work is never
  run every frame.

## Tick model

| Frequency | Default interval | Intended use |
|-----------|------------------|--------------|
| EveryFrame | each frame | Input, critical player state |
| Slow       | 250 ms           | Nearby entity state, AI |
| Regular    | 1000 ms          | Survival, world time |
| Infrequent | 5000 ms          | Cleanup, population analysis |

Intervals map through `GameLoop` and can be overridden from configuration in a
later phase.