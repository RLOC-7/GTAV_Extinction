# GTA V: Extinction

GTA V: Extinction

<p align="center">
<a href="https://gtavextinction.vercel.app/">
<img src="https://img.shields.io/badge/🌐_OFFICIAL_WEBSITE-Visit%20GTA%20V%20Extinction-5865F2?style=for-the-badge" alt="Official Website">
</a>
</p>

A survival-focused zombie apocalypse for GTA V Story Mode — hordes that hear gunshots, bites that infect, scarce water, hand-built barricades, survivors you can recruit, and a world that keeps sending events at you. Written from scratch in C# on top of ScriptHookVDotNet 3.

**A survival-focused zombie apocalypse for GTA V Story Mode** — hordes that hear
gunshots, bites that infect, scarce water, hand-built barricades, survivors you can
recruit, and a world that keeps sending events at you. Written from scratch in C#
on top of ScriptHookVDotNet 3.

[![Platform](https://img.shields.io/badge/platform-GTA%20V%20%C2%B7%20Story%20Mode-2f3640?style=flat-square)](#requirements)
[![build](https://github.com/RLOC-7/GTAV_Extinction/actions/workflows/build.yml/badge.svg)](https://github.com/RLOC-7/GTAV_Extinction/actions/workflows/build.yml)
[![ScriptHookVDotNet](https://img.shields.io/badge/ScriptHookVDotNet-v3-4b7bec?style=flat-square)](https://github.com/scripthookvdotnet/scripthookvdotnet)
[![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512bd4?style=flat-square)](#requirements)
[![Version](https://img.shields.io/badge/version-0.12.5-brightgreen?style=flat-square)](CHANGELOG.md)
[![License](https://img.shields.io/badge/license-non--commercial%20source-blue?style=flat-square)](LICENSE)

> **Status:** in development (`v0.12.5`). Single-player only — GTA Online is not
> supported, and Script Hook V does not run there anyway.

**English** · [Português](README.pt-BR.md)

## Contents

- [Features](#features) · [Requirements](#requirements) · [Installation](#installation)
- [Controls](#controls) · [Configuration](#configuration)
- [Building from source](#building-from-source) · [Tests](#tests)
- [Project layout](#project-layout) · [Documentation](#documentation)
- [Contributing](#contributing) · [Credits](#credits) · [License](#license)

## Features

**Zombies and hordes**
- Four types — `Walker`, `Runner`, `Brute`, `Screamer` — with per-type stats and models.
- Full AI state machine: idle, investigate, chase, attack, search, dead — with
  hearing, cover that breaks pursuit, and a despawn policy that never pops out in view.
- Hordes migrate across the map, dissolve inside safe zones and respect a global cap.
- Noise system: gunshots, sprinting, vehicles and screams pull the dead toward you.

**Survival**
- Hunger, thirst and fatigue drain over time; sleep and food restore them.
- Bleeding and a staged infection — each bite rolls both; antibiotics and clean
  water matter, dirty water and raw meat do not help.
- No `Map` item means no minimap; no `GPS` means no radar.
- Death is a random respawn on land, not a hospital.

**Looting, crafting and building**
- Loot bodies, vehicles, fixed spots and shelves — once each; skin animals only
  with a knife.
- Backpack (`I`) with grid, crafting, skills, achievements and weapon tabs.
- Workbench recipes: bandages, cooked food, purified water, suppressor, knife,
  lockpick, barricades, campfire, tent.
- Placeable pieces (walls, doors, barricades, stairs, gates) with a ghost preview:
  move, rotate, raise, then confirm or cancel — solid, with drift correction.

**Survivors**
- Recruit up to 8 survivors; issue individual or mass orders (follow, guard, wait,
  dismiss) from the party menu or `G`.
- Event guards are leashed to their post and walk back when pulled away.
- Give or take weapons without losing the loaded ammo.

**Shelter, garage and progression**
- Tent → shelter upgrades, weapon chest, storage chest, workbench.
- Garage with 10 saved vehicle slots (save, summon, drive-to, release), fuel
  system and repair kits.
- XP, ranks, skills and achievements, with the rank badge following the HUD.

**World and events**
- Event scheduler firing on chance, cooldown and threat level: `Outbreak`,
  `Looters`, `Rescue`, `Hunters`, `Convoy`, `Helicopter`, `SupplyDrop`, `Raiders`.
- Military airdrop: region announcement, a Titan on a straight kinematic route
  drops the crate, 6 leashed guards plus a Jeep, and a staged evacuation when the
  timer runs out.
- Blackout, tuned traffic/rail behaviour, and dispatch silenced so deaths do not
  spawn sirens.

**Interface**
- `F9` admin menu (zombies, events, player, items, world) and `F10` system menu
  (infection toggle, blackout, vehicles, party, HUD).
- HUD with vitals icons and a fuel bar, repositionable and rescalable in game and
  persisted to the ini.

## Requirements

- **GTA V** — Story Mode / Single-Player.
- **[Script Hook V](http://www.dev-c.com/gtav/scripthookv/)** by Alexander Blade.
- **[ScriptHookVDotNet 3](https://github.com/scripthookvdotnet/scripthookvdotnet)**
  (`ScriptHookVDotNet3.dll`, built against 3.6.0).
- **[LemonUI](https://github.com/LemonUIbyLemon/LemonUI)** for SHVDN 3
  (`LemonUI.SHVDN3.dll`, 2.2.0) — used by the menus.
- **.NET Framework 4.8** and the **Visual C++ Redistributable (x64)**.

## Installation

1. Install **Script Hook V** in the game root (`ScriptHookV.dll`, `dinput8.dll`).
2. Put the **ScriptHookVDotNet 3** runtime files and `LemonUI.SHVDN3.dll` in
   `<GTA V>\scripts\`.
3. Copy **`Extinction.dll`** into `<GTA V>\scripts\`.
4. Copy **`config\extinction.ini`** into `<GTA V>\scripts\config\` (optional — the
   mod runs on built-in defaults, the ini is for tuning).
5. Optionally copy the `assets\` folders (`assets\hud`, `assets\hud\items`,
   `assets\weapons`, `assets\ranks`) into `<GTA V>\scripts\assets\` for HUD,
   item, weapon and rank icons; without them the HUD falls back to text labels.

Expected result:

```
<GTA V>\scripts\
├── ScriptHookVDotNet3.dll
├── LemonUI.SHVDN3.dll
├── Extinction.dll
├── assets\
│   ├── hud\  (icons, items\, ATTRIBUTION.txt)
│   ├── weapons\ (individual weapon icons)
│   └── ranks\ (rank badges)
└── config\
    └── extinction.ini
```

On startup the log goes to `<GTA V>\scripts\logs\extinction.log` and should show
`Extinction v0.12.5 loaded successfully` with no `ERROR` / `FATAL` lines.

## Controls

| Key | Action |
| --- | --- |
| `F9` | Admin menu: zombies, events (live status + force spawn), player, items, world |
| `F10` | System menu: infection, blackout, vehicles, party, HUD position/scale |
| `E` | Context: loot body/vehicle/spot, talk to trader, open shelter panel, recruit, lockpick |
| `Shift+E` | Repair a vehicle with a repair kit, or move a placed piece |
| `G` / `1`–`4` | Mass order to nearby followers |
| `X` | Fuel: refuel, siphon a junk car, or break into a locked one |
| `I` | Backpack (`C` cycles tabs, arrows + `Enter` navigate/use, `Backspace` closes) |
| `Q` | In the chest: switch quantity 1 → 5 → all |

Building mode adds `R` (bring ghost forward), mouse wheel (rotate), `PgUp`/`PgDn`
(raise), arrows (move), `Z`/`X` (rotate in steps), `T` (world/piece axis),
`Enter`/`E`/`Backspace` (confirm/reclaim/cancel).

Every key is rebindable in `[Debug]` / `[Loot]` / `[Fuel]` in the ini. `F4` (SHVDN
console) and `F8` (Menyoo) are deliberately unused by default. The full player
guide, in Portuguese, is **[TUTORIALS.md](TUTORIALS.md)**.

## Configuration

All gameplay values live in `config/extinction.ini` — tuning never requires a
rebuild. Highlights:

- `[Zombie]` and `[Type.*]` — AI, caps, models, weapons (`Type.*` inherits from
  the `[Zombie]` baseline).
- `[Events]` and `[Event.*]` — scheduler weights, cooldowns, per-event tuning,
  event audio and notifications.
- `[Airdrop.*]` — fixed drop points, radii, guards, evacuation.
- `[Survival]`, `[Loot]`, `[Build]`, `[Survivors]`, `[Fuel]`, `[Hud]`, `[Loop]`.

Chance and cooldown keys are read live; keys that shape a spawn (models, counts)
are read when the feature initializes. `extinction config` on the console audits
the file and reports typos, unknown sections and out-of-range values in the log.

## Building from source

Requires the **.NET SDK 10** (pinned in [`global.json`](global.json), roll-forward
`latestFeature`; Visual Studio 2022 MSBuild works too) and the .NET Framework 4.8
reference assemblies.

```sh
dotnet build Extinction.sln /p:Configuration=Debug
dotnet test tests/Extinction.Tests
```

The build deploys `Extinction.dll`, `config/extinction.ini` and the HUD assets to
`GTAVScriptsDir` from [`Directory.Build.props`](Directory.Build.props) **only if
that folder exists**, so a fresh clone builds without a GTA V install. Set that
property to your own `scripts` folder locally and keep it out of commits.

## Tests

The gameplay layer is pure C# with no GTA dependency: the 49 policies
(`ZombieSpawnerPolicy`, `ZombieDespawnPolicy`, `EventPolicy`, `AirdropPolicy`,
`SupplyDropPolicy`, `SurvivalPolicy`, `InfectionPolicy`, `HudPolicy`, ...), the
game loop, config parsing and save-file handling are covered by **1166 xUnit
tests that run without GTA V**:

```sh
dotnet test tests/Extinction.Tests                                   # everything
dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~AirdropPolicy"
```

## Project layout

```
src/Extinction/          Mod assembly (net48, SHVDN 3)
  Core/                  Logger, configuration, game loop, service container
  Zombies/ Horde/        Zombie AI, spawn/despawn policy, hordes
  Survivors/             Followers, party orders, survivor AI
  World/                 Event scheduler, airdrop, traffic, blackout
  Survival/ Loot/        Vitals, inventory, loot spots, crafting
  Shelter/ Progression/  Base, garage, storage, XP and rank
  Noise/ UI/ Debug/      Noise events, HUD and menus, debug commands + overlay
tests/Extinction.Tests/  Unit tests (xUnit) — no GTA V required
config/                  extinction.ini (defaults + tuning)
assets/                  HUD icons, item/weapon art, rank badges (see ATTRIBUTION)
docs/                    Architecture, roadmap, manual test checklist
```

Runtime state is never stored in the repo: player saves
(`config/extinction_*.ini`) are gitignored, written atomically with a `.bak`
fallback and versioned, so a future save format is refused instead of corrupting.

## Documentation

| Document | Contents |
| --- | --- |
| [TUTORIALS.md](TUTORIALS.md) | Player guide (PT-BR): install, commands, keys, every ini key |
| [docs/architecture.md](docs/architecture.md) | How the mod is wired: core, systems, tick cadence, event seams |
| [docs/roadmap.md](docs/roadmap.md) | Delivered phases and what is left |
| [docs/manual-test-checklist.md](docs/manual-test-checklist.md) | In-game validation checklist per release |
| [CHANGELOG.md](CHANGELOG.md) | Release notes, newest first |
| [PROJECT_PLAN.md](PROJECT_PLAN.md) | Full design document (PT-BR) |

## Contributing

- **Pure core first.** Gameplay rules belong in a GTA-free `*Policy` / `*Config`
  class with unit tests; a thin manager adapts it to the game.
- **Config over hardcode.** New tunables go to `config/extinction.ini` with a
  default and a clamp.
- **No per-frame work.** Retask peds on interval/drift, keep heavy work on the
  slow ticks, and never log per frame.
- **Everything spawned must be cleaned up** — including on `Shutdown()` /
  `reloadscripts`.
- Original code only; third-party assets must be CC-licensed with attribution in
  `assets/`.

## Credits

- [Script Hook V](http://www.dev-c.com/gtav/scripthookv/) — Alexander Blade.
- [ScriptHookVDotNet](https://github.com/scripthookvdotnet/scripthookvdotnet) v3.
- [LemonUI](https://github.com/LemonUIbyLemon/LemonUI) — menu framework.
- HUD and weapon art attributions live in `assets/hud/ATTRIBUTION.txt` and
  `assets/audio/ATTRIBUTION.txt`.
- Design inspiration: Simple Zombies. No code was reused.

## License

[Extinction Team Non-Commercial Source License](LICENSE) — use, study, modify,
fork and redistribute freely for non-commercial purposes, with attribution; no
selling or paywalled distribution. A Portuguese translation of the license is in
[LICENSE-PTBR.md](LICENSE-PTBR.md).
