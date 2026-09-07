# Roadmap

Milestone: **"Extinction carregando no GTA V sem erros e com infraestrutura pronta
para receber o Zombie System."**

## Phase 0 — Foundation (current)

- [x] Repository + solution + project scaffolding
- [x] Buildable net48 SHVDN assembly
- [x] Centralized logger
- [x] External configuration (INI)
- [x] Minimal game loop with configurable frequencies
- [x] Debug mode + command parsing + overlay
- [x] Version metadata
- [x] Unit tests for the game-independent core

**Exit criteria:** The mod loads in GTA V without errors and can be enabled /
disabled / reloaded safely.

## Phase 1 — Zombies
Zombie entity, manager, factory, spawner, AI (idle/investigate/chase/attack/
search), detection, death, despawn.

## Phase 2 — Horde
Horde manager, director, noise system, migration, dynamic population, zombie
types.

## Phase 3 — Survival
Hunger, thirst, stamina, infection, bleeding, status effects.

## Phase 4 — Loot
Loot tables, containers, item system, inventory, weapons/ammunition, medical
items.

## Phase 5 — World
Zones, safe areas, dangerous areas, dynamic density, world events.

## Phase 6 — Survivors
NPC survivors, factions, relationships, combat, rescue events, traders.

## Phase 7 — Shelter
Shelter, storage, upgrades, crafting, defenses.

## Phase 8 — Progression
XP, skills, progression, difficulty, achievements.

## Phase 9 — Persistence
Save/load, migration, backups, corruption protection.

## Phase 10 — Polish
UI, sounds, animations, balancing, optimization, bug fixing.

See `PROJECT_PLAN.md` for the full design document.