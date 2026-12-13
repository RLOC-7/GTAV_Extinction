# Roadmap

Milestone: **"Extinction carregando no GTA V sem erros e com infraestrutura pronta
para receber o Zombie System."**

## Phase 0 — Foundation (done)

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

## Phase 1 — Zombies (done)

- [x] Pure zombie AI state machine (idle / investigate / chase / attack / search / dead)
- [x] Zombie status + perception + tunable AI config (pure, unit-tested)
- [x] Spawn policy (population caps, distance ring, no line-of-sight pop-in)
- [x] Despawn policy (dead grace period, smart far cull)
- [x] Population counter (global / local)
- [x] `WorldPosition` pure 3D value type
- [x] `ZombieEntity` SHVDN adapter (tasks, attacks, ragdoll death, cleanup)
- [x] `ZombieManager` (ambient spawning, FSM driving, relationship, despawn)
- [x] `[Zombie]` / `[Spawn]` / `[Population]` / `[Despawn]` config sections
- [x] Debug: `Zombies: X/Y` on the overlay + `zombies` / `spawn zombie` / `clear zombies` commands
- [x] Unit tests (AI transitions, spawner policy, population, despawn policy)

**Exit criteria:** Zombies spawn around the player, stalk in a predictable
FSM, attack, die, and are despawned cleanly; population respects the configured
caps.

## Phase 2 — Horde (done)

- [x] Zombie types: Walker / Runner / Brute / Screamer with per-type config sections
- [x] Weighted type selection for spawns (`ZombieTypeConfigParser`)
- [x] Noise system: gunshot / footstep / vehicle / scream events with hearing radius
- [x] Horde FSM (dormant / roaming / investigating / migrating / attacking / dispersing)
- [x] Horde director with day/night population swing (20 day / 40 night)
- [x] Shared population: hordes are logical entities over the `ZombieManager` pool
- [x] Horde cohesion (follow point) and migration between objectives
- [x] Spawn queue + dynamic population director (`IPopulationDirector`)
- [x] Horde member despawn immunity (cull bypass) + screamer's scream on combat
- [x] `[Type.*]` / `[Noise]` / `[Horde]` / `[Director]` config sections
- [x] Debug: `types` / `noise` / `spawn horde` commands + Spawn Queue / Hordes / Noise / Time overlay
- [x] Hotkey actions F6/F7/F10/F12 with on-screen notifications (Story Mode has no chat)
- [x] Director target is eager at init + fallback to global cap if the director reports 0
- [x] Unit tests (types, noise bus, horde logic, director, population gate, despawn immunity)

**Exit criteria:** Zombies become four distinct types, hordes form and roam,
hunt and dissolve; population shifts between day and night without exceeding
global caps.

## Phase 2.1 — Bug-fix pass (done)

In-game issues from the Phase 2 test cycle were fixed in v0.2.1:

- [x] Zombies stand still → `ZombieSight` acquisition model (acquire ≤70m even
      through walls; ≤90m with LOS); idle zombies wander instead of frozen.
- [x] Ambient spawn only via F6 → hidden-first with in-view fallback; closer
      ring (25–90m); ground sanity (`WorldGeometry`) stops underground spawns.
- [x] F7 "queued" without peds → shared `ProcessSpawnWork` pipeline (queue +
      pending drained together, batch 4, load timeout 15s); closer horde ring
      (80–160m); manual horde headroom vs global cap; roaming hordes march
      toward the player.
- [x] Civilians/vehicles no longer block zombie vision (solid geometry only).

**Exit criteria:** ambient zombies spawn on their own and chase/attack; F7
hordes appear, march in and fight.

## Phase 2.2 — World infection / Total takeover (done)

v0.2.2 turns the Phase 2 world into a *Simple Zombies*-style takeover by
**converting existing civilians** around the player into zombies instead of
only spawning new peds:

- [x] `InfectionManager` (Slow tick): screens nearby peds via
      `World.GetNearbyPeds`, skips player / dead / vehicular / mission peds.
- [x] `InfectionPolicy` (pure/testable): conversion budget (per-tick cap,
      fraction of screened pool, global headroom) + eligibility band + chance.
- [x] `ZombieManager.ConvertPed` converts a civilian ped in place (relationship
      group, cleared tasks, zombie FSM), tracked by handle (`IsPedConverted`).
- [x] Infection replaces the ambient population gate: `TargetPopulation` is the
      `MaxGlobal` cap while infection is enabled; director shifts only hordes.
- [x] Legacy ambient spawner off by default (`[Population] AmbientSpawnEnabled=false`);
      `[Infection]` config section (Enabled/Radius/IntervalMs/
      ChancePerCandidate/MaxConvertsPerTick/MinSpawnDistance/MaxConvertFraction).
- [x] Aggro never freezes: acquisition is proximity-based up to `VisionDistance`
      (LOS ray removed from perception hot loop) and idle wander is re-issued
      periodically.
- [x] `global.json` pins the SDK to 9.0.308 (SDK 10 breaks SourceLink build).
- [x] Unit tests: `InfectionPolicyTests`, updated `ZombieSightTests`, converted-
      civilian despawn case (117 → 134 tests).

**Exit criteria:** walking through a busy street converts civilians into
hunting zombies over time; hordes and F6/F7 still work; the world fills up to
`MaxGlobal` via conversion; nothing double-converts and no task is stale.

## Phase 2.3 — Combat & coverage hardening (done)

In-game reports after v0.2.2: "zombies don't attack / no automatic spawn."
Fixed in v0.2.3:

- [x] Chase re-issued `TASK_FOLLOW_NAV_MESH_TO_COORD` every tick (task thrash
      froze peds; `Attacking` was unreachable) → throttled re-path via pure
      `ChaseRetaskPolicy` (`[Zombie] ChaseRetaskDistance` / `ChaseRetaskIntervalMs`).
- [x] `Attacking` now uses real melee combat (`TASK_COMBAT_PED`, re-issued
      every ~1.5s) with the cooldown `APPLY_DAMAGE_TO_PED` swing kept as a
      guaranteed fallback.
- [x] Empty-area sweeps (no civilians to convert) now **seed** fresh zombies
      through the spawn ring (`[Infection] SeedEnabled` / `SeedIntervalMs` /
      `SeedBatchSize`) via pure `InfectionSeedPolicy`; ambient civilian
      density boost `[Infection] PedDensityMultiplier` every frame.
- [x] Peds owned by the mod are `IsPersistent`; conversion setup is
      best-effort so a cosmetic failure never drops the turn.
- [x] Telemetry: per-sweep stats (screened/candidates/budget/converted) +
      throttled `Zombie telemetry` state histogram in the log.
- [x] Unit tests: `InfectionSeedPolicyTests`, `ChaseRetaskPolicyTests`
      (134 → 147 tests).

**Exit criteria:** zombies chase and land real melee hits; the world never sits
empty (conversion or seeding tops it up toward `MaxGlobal`); the log shows
sweeps + state histogram for diagnosis.

## Phase 2.4 — GameLoop dispatch fix (done)

Root cause after v0.2.3: converted zombies stayed frozen ("igual antes, Phase 1 funcionava").

- [x] `GameLoop` kept one timestamp per `TickFrequency`; every system of the
      same frequency starved after the first to tick in a frame. Fixed to one
      timestamp per system instance — `ZombieManager` (`Slow` behind
      `NoiseManager`) and `HordeManager` (`Regular` behind `DebugManager`) now
      actually tick. Covers Phase 2 regression (Phase 1 had no `NoiseManager`).
- [x] `RetaskChase` now uses target drift (`nowTarget.DistanceTo(lastTarget)`)
      instead of zombie→player distance.
- [x] Removed periodic `RetaskCombat` (`ClearTasks + TASK_COMBAT_PED` every 1.5s
      mid-swing); combat is entered on `Attacking` and restored after each
      `CompleteAttack`.
- [x] Regression tests for the dispatch bug (two `Slow` both tick, different
      frequencies independent) (147 → 149 tests).

**Exit criteria:** converted/seeded zombies leave `Idle`, chase, enter real
`TASK_COMBAT_PED` and deal `APPLY_DAMAGE_TO_PED` on cooldown; telemetry
`chasing/attacking > 0` and hordes patrol/migrate again.

## Phase 2.5 — Shambler feel & strike configurability (done)

Per request after 0.2.4 worked: infecteds should crawl/shamble, only Runner keeps fast walk, plus a proper attack anim.

- [x] Shambler defaults `move_injured_generic` (Walker/Screamer + baseline); Runner `move_m@quick`, Brute `move_m@drunk@slow`.
- [x] `[Zombie] AttackAnimDict`/`AttackAnimName` single global (defaults `melee@unarmed@streamed_core`/`heavy_punch_a`); `ZombieEntity` uses the pair, `ZombieManager` reads once; candidates documented for in-game testing.
- [x] `TryApplyClipSet` Debug log on success.

**Exit criteria:** shamblers visibly limp/drag leg, Runner noticeably faster, strike anim tweakable via ini + `reloadscripts` without rebuild.

## Phase 3 — Survival (0.3.0 done / 0.3.1 done / 0.3.2 pending)

- [x] **0.3.0 vitais:** `SurvivalStats`/`SurvivalConfig`/`SurvivalPolicy` puros + `SurvivalManager` (`Regular` 1s) com fome/sede/fadiga, drenos configuráveis, dano ao zerar, overlay `H/T/F` no `F9`, comandos `survival|eat|drink|heal|cure`, seção `[Survival]` (149 → 161 testes).
- [x] **0.3.1 HUD DayZ:** `SurvivalHud` (`EveryFrame`) com 4 barras inferior-centrais rotuladas — HP/Food/Water/Fatigue — `ContainerElement`+`TextElement` vanilla, cores por faixa, `STARVING/DEHYDRATED/EXHAUSTED/WOUNDED` piscando, `HudPolicy` puro + `SurvivalHudConfig`/`[Hud]` externo (170 → 178 testes).
- [x] **0.4.3 HUD fix:** canvas 1280×720 — `HudLayout` puro centraliza as 4 barras em pixels; `OffsetX/Y` em pixels (178 → 180 testes).
- [x] **0.5.2 fadiga vanilla:** `FatigueMode=Native` espelha `RemainingSprintStamina` (`100−stamina`), `StaminaRegenBoost` só bem alimentado, bloqueio `SET_PLAYER_SPRINT` quando exausto com restore no `Shutdown` (199 → 202).
- [x] 0.3.2 combate: sangramento ao tomar dano (rate por golpe, stacks `base × dano`, expiram sozinhos), infecção por mordida (estágios + imunidade rara) + hook `PlayerBitten`; `Critical` = dano pesado + stun de corrida; itens `Bandage`/`Antibiotic` temporários (ponte Phase 4); HUD com slots bleed (`Nx`) e infecção por cor (230 → 249 testes).

Hunger, thirst, stamina, infection, bleeding, status effects.

## Phase 4 — Loot (done)

- [x] Loot tables: `LootItem`/`LootTable` puros (`[Loot.<Tabela>]` por peso, `Roll` + `RollCount` escalado por `LootMultiplier` da zona), `WEAPON_*` via hash (todas as armas do GTA), `AMMO:<arma>` balas soltas (`[Loot.Ammo]`), testes `LootTableTests`.
- [x] Inventory: `Inventory` (Food/Water/Medicine/Ammo por contadores, cap); `Bandage`/`Antibiotic` migrados; `eat/drink` consomem `CannedFood`/`WaterBottle` (fallback debug); comando `inv`.
- [x] Containers: corpos + veículos vazios ≤3m + `[LootSpot.*]` fixos (loja/hospital/militar) com cooldown; cada fonte saqueia 1x; prompt `Pressione E` + tecla `E` (`[Loot] LootKey`, sem conflito: entrar no carro é `F`).
- [x] Weapons/ammunition: `GIVE_WEAPON_TO_PED` (arma nova) ou `ADD_AMMO_TO_PED` (duplicada vira bala); `LootManager` (`EveryFrame` com scan a cada 250ms).

## Phase 5 — World (done)

- [x] Zones: `Zone`/`ZonePolicy` puros + `ZoneManager` (`Regular`) carregando `[Zone.*]` (`Center/Radius/Threat/ZombieDensity/LootMultiplier/HordeChance`), `Wilderness` fallback, overlay `Zone: Name (Threat)`, comandos `zone`/`zones` (180 → 197 testes).
- [x] **0.5.1 balance:** hordas persistentes (`MinMembers=3`, graça 60s), motivos no log (`reason=distance/members/migration`), Runner 5.0 m/s + alcance 2.2m, `MigrationSpeed` 3.5 + interceptação de veículo (predição ×2s), spam de log limpo (197 → 199).
- [x] Safe areas refinements: `Threat=Safe` suprime conversão/spawn de horda, dissolve hordas (`reason=safe-zone`), regen HP fora de combate (`[SafeArea]`), banner ao entrar/sair, evento `ZoneChanged` (230 → 271 testes).
- [x] Dynamic density scaling: `DensityPolicy` puro (população por `ZombieDensity`, `HordeChance` = max(diretor, zona), orçamento de conversão escalado, Runner/Brute ×1.5 no Extreme) fiado em `HordeManager`/`InfectionManager`/`ZombieManager`.
- [x] World events: `EventManager` (`Regular`) + `EventPolicy` puro — supply drop (caixa + blip de rota), surto local, comboio militar, helicóptero de reconhecimento (atrai hordas via ruído), saqueadores (consomem spots); `[Events]` por evento (chance/cooldown), comando `event <nome>`, hostis pulam zona Safe (271 → 277 testes).

Zones, safe areas, dangerous areas, dynamic density, world events.

## Phase 6 — Survivors (done)

- [x] `SurvivorAI`/`SurvivorPolicy` puros (FSM `Idle/Follow/Guard/Combat/Flee`, recrutar com cap e facção, preço) + `SurvivorAITests` (277 → 284).
- [x] `SurvivorManager` (`Slow`): grupos `EXT_SURVIVORS`/`EXT_BANDITS`, spawn por `SurvivorChance` da zona, cap próprio, tipos `[Survivor.*]` (Civilian/Medic/Police/Military/Bandit/Trader) com armas; zumbis caçam via ódio mútuo sem mudar scanner; infecção/bite-turn poupam sobreviventes.
- [x] Follow/guard/combate + `E` recruta/dispensa (até 8), fogem com HP baixo, trader abre loja.
- [x] Ouro nas tabelas corpo/veículo; loja `[Trader]` em ouro (consumíveis + balas); evento `rescue` (recompensa ouro); seguidores persistem em `extinction_followers.ini`.

## Phase 7 — Shelter (done)

- [x] Materials: `Cloth/Scrap/Metal` em loot + trader; `Medkit` (full HP + limpa bleed) via `I`/`medkit`, loot hospital, trader.
- [x] Recipes: `Recipe`/`CraftingPolicy` puros + `[Recipe.*]` (Bandage/Antibiotic/CannedFood/WaterBottle/Medkit/Ammo9mm/Tent; Morphine e ouro sem receita) + `CraftingPolicyTests`.
- [x] Tent shelter: item `Tent` (militar raro + craft), `E` posiciona (consome, blip, `extinction_shelter.ini` versionado/atômico); painel (dormir cura total sem relógio, baú com caps por nível, bancada, upgrade 1-4 Fortified, recolher); surtos respeitam proteção (`25m × nível`).
- [x] Save fixes: `saveVersion` + escrita atômica nos 3 saves; Phase 6 gaps (model case, facção no load, cap-antes-débito, saque-só-se-deu-item).

## Phase 8 — Progression (done)

- [x] Núcleo puro: `ProgressionPolicy` (curva `base×nível^expo`, 6 skills +5%/ponto máx 10, dificuldade com teto, XP por tipo, anti-farm) + `AchievementDefs` (~12) + `ProgressionPolicyTests` (334 → 352).
- [x] `ProgressionManager` (`Slow`): kills (proximidade 60m + idade 15s), loot/craft/resgate/descoberta/tempo, `extinction_progression.ini` versionado, patente `rank_<nível>.png` + nível/pontos no HUD.
- [x] UI skills (`U`: `↑/↓` + `Enter`, `Esc` fecha) + comandos `xp/level/skill/addexp/achievements` + toasts; overlay com `Lvl/XP/Pts/xDificuldade`.
- [x] Fiação: Survival (−dreno), Medical (+cura), Scavenging (+rolls), Engineering (+peças), Combat (−dano recebido corpo-a-corpo), Stealth (−ruído); dificuldade → população/hordas/conversão.

## Phase 9 — Persistence (parcial em 0.10.3, fechar no 1.0)

Já entregue:

- [x] Escrita atômica com `.bak` rotativo em todos os saves (`SaveFiles`)
- [x] Fallback principal → backup + aviso → padrões; `SaveVersion` com recusa de versão futura
- [x] `SaveMigration` normalizando saves legados sem `SaveVersion`
- [x] Saves versionados: survival (+ arsenal), followers, shelter, vehicles, progression, system (F10), shops
- [x] Testes: `SaveFilesTests`, `SaveMigrationTests`, `SurvivalSaveTests`, `ShopSaveTests`, `VehicleGarageSaveTests`, `SystemMenuSaveTests`

Falta:

- [ ] Zerar os itens de persistência do `manual-test-checklist.md` (relogar mantém tudo; corrompido carrega `.bak`; versão futura recusada)
- [ ] Auditoria única de saves no boot (um aviso por arquivo ausente/corrompido, sem spam)

## Phase 10 — Polish (parcial, fechar no 1.0)

Já entregue:

- [x] `[Loop]` configurável; HUDs com caches; `SensingRange` 120→90m
- [x] Sons vanilla (`[Audio]`), anims best-effort (`[Anims]`), rebalance de economia
- [x] Identidade `Extinction.UI` (`MenuTheme`/`MenuGeometry`/`MenuChrome`/`SlotGrid`)

Falta:

- [ ] Telemetria de tick por sistema + performance budget (§30 do `PROJECT_PLAN.md`)
- [ ] `MenuShell` comum F9/F10 (navegação/anti-overlap compartilhados, sem mudar teclas)
- [ ] Zerar o `manual-test-checklist.md` (~25 itens `[ ]` abertos) ou convertê-los em issues pós-1.0
- [ ] Balance final + varredura de `ERROR`/`FATAL` em sessão longa

See `PROJECT_PLAN.md` for the full design document.