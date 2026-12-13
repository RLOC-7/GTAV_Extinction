# AGENTS.md — GTA V: Extinction

SHVDN3 (net48) zombie-survival mod for GTA V Single-Player. Thin GTA-bound shell over a pure, unit-tested core.

## Build / test

- SDK pinned in `global.json` (10.0.400, `latestFeature` roll-forward). Verified on 10.0.400: clean build, 0 warnings (SDK 9.0.308 no longer required).
- `TargetFramework net48`, `LangVersion 9.0` in both csproj files.
- Build: `msbuild Extinction.sln /p:Configuration=Debug` (or `dotnet build`; VS2022 MSBuild also works).
- Test (runs without GTA V): `dotnet test tests/Extinction.Tests`
- Single test: `dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~<ClassOrMethod>"`
- Build auto-deploys `Extinction.dll` + `config/extinction.ini` + HUD assets to `$(GTAVScriptsDir)` **only if that folder exists** (`CopyToScripts` target). `GTAVScriptsDir` in `Directory.Build.props` is a machine-local game path — never commit changes to it.

## Architecture (see `docs/architecture.md`)

- `src/Extinction/ExtinctionEntry.cs : GTA.Script` is the only SHVDN entry. Keeps no gameplay state; wires `Tick`/`KeyUp`/`Aborted`, resolves paths, registers systems on `GameContext`, wraps everything in try/catch to the logger.
- `Core/`: `GameContext` (owns logger/config/services/loop), `GameLoop`, `ServiceContainer`, `Configuration` (INI + defaults + `Reload()`), `Logger` (TRACE..FATAL), `ModInfo` (version constant).
- Every feature is an `IGameSystem` (`Initialize`/`Tick`/`Shutdown`), registered in `ExtinctionEntry.Initialize()` **and** in `Services` when other code needs it. Shutdown runs in reverse registration order.
- Tick cadence via `IFrequencyTickable`: `EveryFrame` / `Slow` (250ms: AI, entity state) / `Regular` (1s: survival, world time) / `Infrequent` (5s: cleanup, population). Defaults in `GameLoop`, overridden by `[Loop]` in ini.
- ⚠️ `[Loop]` key names are misleading (verified in `Core/GameContext.cs`): `SlowTick2IntervalMs` → `Regular`, `RegularTickIntervalMs` → `Infrequent`. `TickIntervalMs` is unused.
- SHVDN loads assemblies with shadow copy, so `Assembly.Location` points at a temp folder. Scripts dir is resolved by anchoring on `config\extinction.ini`; logs go to `scripts\logs\extinction.log` (auto-created).

## Conventions that matter

- **Pure-core rule:** new gameplay logic goes in a GTA-free `*Policy` / `*Config` / `*Logic` class (no `GTA.*` types) + thin `*Manager : IGameSystem` adapter that touches the game. Policies must be xUnit-testable — add/extend a `*Tests.cs` for every rule change.
- **Config over hardcode:** gameplay values live in `config/extinction.ini` (`[Type.*]` inherits unset AI keys from `[Zombie]` baseline). Tune via ini, not constants.
- **Logging:** centralized `Logger` only — never `Console.WriteLine`. Per-frame log spam is a bug; throttle telemetry.
- **Cleanup:** every entity the mod creates needs an explicit despawn/cleanup path; honor `Shutdown()`. Infection-converted and spawned peds are marked `IsPersistent`.
- **Perf:** never re-issue ped tasks every frame (it freezes peds — use drift/distance + interval retask pattern like `ChaseRetaskPolicy`). Heavy work goes on Slow/Regular/Infrequent ticks, never EveryFrame.
- **No third-party copying:** Simple Zombies is a design reference only. Original implementation, CC-licensed assets only (attribution in `assets/`).
- Work in one small phase at a time; do not delete existing features without confirmation.

## Gotchas

- Version bump touches 3 places: `src/Extinction/Extinction.csproj` (`Version`/`AssemblyVersion`/`FileVersion`), `Core/ModInfo.cs`, and `config/extinction.ini` (`[General] Version` + header comment).
- `Extinction.World` namespace shadows `GTA.World` — qualify `GTA.World.*` explicitly in files using both.
- Story Mode has no chat: `/extinction` commands need chat/console; in-game use `F9` (admin menu) / `F10` (system menu). Never bind `F4` (SHVDN console) or `F8` (Menyoo conflict) by default.
- Player saves (`config/extinction_*.ini`: save/followers/shelter/vehicles/progression/system) are gitignored, written atomically with `.bak` fallback, and carry `SaveVersion` — future versions are refused. Never commit them; to reset state delete them with the game closed.
- In-game validation is manual (`docs/manual-test-checklist.md`): mod loads with no `ERROR`/`FATAL` in the log, `reloadscripts` while idle causes no crash/teleport/save loss. Zombies/hordes/events never persist across reloads — the world repopulates itself.
- Roadmap state lives in `docs/roadmap.md`; full design in `PROJECT_PLAN.md` (Portuguese). `TUTORIALS.md` documents player-facing behavior/keys.

## GIT WORKFLOW RULES

- Never commit directly to main.
- Never merge branches without explicit authorization.
- Create development branches from develop.
- Follow the project's branch naming conventions.
- Use Conventional Commits.
- Run available tests before proposing changes.
- Never discard uncommitted user changes.
- Keep changes focused and avoid unrelated modifications.