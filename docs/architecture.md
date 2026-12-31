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
- On first tick it builds the `GameContext`, runs the declarative boot
  catalog (`BuildSystemCatalog` → `SystemBootstrapper.Run`: one
  `SystemDescriptor` per system, in init/shutdown order, with service types
  and wiring steps), resolves the `DebugManager` for key handling, and starts.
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
| `SystemTiming` | Measured per-system tick cost (calls/total/avg/max); `extinction perf` prints the top-10. |
| `IGameSystem` | Lifecycle contract: `Initialize` / `Tick` / `Shutdown`. |
| `SystemBootstrapper` / `SystemDescriptor` | Pure, ordered boot catalog: factory + service types + wiring per system; duplicate-name fail-fast. |
| `ConfigSchema` | Pure ini shape (fixed + patterned sections, value kinds, ranges, allowed text); `Audit()` finds typos/out-of-range without marking keys read. |
| `ModInfo` | Central mod name/version constants. |

### 3. Debug (`Extinction.Debug`)
- `DebugManager`: debug flag, overlay, hot-key handling; implements
  `IFrequencyTickable` so HUD redraws are rate-limited. In debug mode it also
  exposes live counters from the zombie/horde/noise systems on the overlay and
  drives the `/extinction` commands.
- `DebugCommands`: pure parser for `/extinction ...` chat/console commands.

### 4. Zombies (`Extinction.Zombies`)
- `ZombieManager`: `IGameSystem` (Slow tick) owning the ambient population. It
  spawns through a **spawn queue** (`QueueSpawn(type, position, isHordeMember,
  hordeId)`); ambient and queued work share one `ProcessSpawnWork` pipeline that
  finishes pending model loads and drains the queue together, runs the
  per-zombie FSM, builds perception (proximity + noise hearing), applies
  relationship/visuals and handles death/despawn. It also exposes
  `ConvertPed(Ped)` — the in-place conversion of an existing civilian into a
  tracked zombie (relationship group, cleared tasks, zombie FSM) with
  `IsPedConverted(Ped)` lookup and handle tracking.
- **Population targets (unified):**
  - `MaxGlobal`: hard absolute cap on active zombies.
  - `DesiredPopulation`: day/night target from `IPopulationDirector`, clamped to
    `MaxGlobal`; applies regardless of infection state (infection no longer
    bypasses the director entirely).
  - `ActivePopulation`: living zombie count (`AliveCount`).
  - `PendingPopulation`: queued + in-flight spawn requests.
  - `TargetPopulation`: effective spawn ceiling = `PopulationGate.ResolveCeiling(DesiredPopulation, MaxGlobal)`.
  - `AvailableSpawnHeadroom`: `MaxGlobal - ActivePopulation - PendingPopulation` free slots.
  - Infection conversion budget now uses `TargetPopulation` instead of `MaxGlobal`,
    so horde/day-night targeting still applies while infection is active.
  - The director's target never deletes existing zombies when it drops; it only
    stops new conversions/spawns until the active count settles.
- `ZombieSight`: pure acquisition rules — acquisition is **proximity-based**: a
  zombie acquires the player anywhere inside `VisionDistance`, with no line-of
  -sight requirement, so urban zombies never freeze behind buildings.
- `ZombieTypeConfig` / `ZombieTypeConfigParser`: per-type stats (`[Type.*]`) and
  weighted selection. Types inherit unimplemented AI keys from the `[Zombie]`
  baseline.
- `ZombieStatus`, `ZombiePerception`, `ZombieAIConfig`: pure per-zombie state
  and perception; `ZombieDespawnPolicy` gained an `isImportant` flag so horde
  members bypass far-cull while alive (converted civilians cull like any other).
- **Perception improvements (PR 4):**
  - `ZombiePerception` now carries `NoiseType` (Footsteps, Gunshot, Vehicle,
    Scream, Impact), `NoiseVolume` (0..1) and `TargetSneaking` flag, so the AI
    can react differently to a distant gunshot vs. nearby footsteps.
  - `ZombieAIConfig` gained `HearingMultiplier` (Runner hears farther, Soldier
    hears less), `VisionMultiplier` (Soldier sees farther, Brute sees less) and
    `MemorySize` (how many last-known positions to remember, default 3).
  - `ZombieStatus` now keeps a list of `LastKnownTargetPositions` (newest first)
    instead of a single position, plus `LastHeardNoiseType`/`Position`/`Ms` and
    `TargetWasSneaking`.
  - `ZombieAI` investigates known positions round-robin instead of walking
    straight to one spot, redirects to a new noise mid-investigation, and
    sneaking targets outside `SneakRevealDistance` are not noticed.
- **Performance (PR 6):**
  - `ZombieAIConfig` gained `EngagedUpdateMs` (default 250ms), `DistantIdleUpdateMs` (default 2000ms),
    `MaxUpdatesPerTick` (default 12) and `DistantThreshold` (default 120m).
  - `ZombieStatus` gained `LastAIUpdateMs` to track when each zombie's AI was
    last updated, enabling per-zombie update cadence.
  - `ZombieManager.UpdateZombies()` now updates AI in a distributed fashion:
    engaged zombies (investigating/chasing/attacking/searching) update every
    `EngagedUpdateMs`; idle distant zombies update every `DistantIdleUpdateMs`;
    at most `MaxUpdatesPerTick` zombies get full AI per tick. Non-selected
    zombies still get `SyncFromGame()` and health checks but skip the AI state
    machine, saving CPU when many zombies are idle or far from the player.
  - `InfectionManager` conversion budget now uses `TargetPopulation` instead of
    `MaxGlobal`, so horde/day-night targeting still applies during infection.
- `ZombieEntity`: SHVDN adapter translating AI state into ped tasks; idle peds
  wander instead of standing still (the one-shot wander is re-issued on a ~6s
  timer so idle zombies keep milling).
- `WorldGeometry` (`Extinction` namespace): shared ground sanity used by the
  ambient and horde spawners so peds are not planted underground or at Z=0.

### 4b. Infection (`Extinction.Zombies.Infection`)
- `InfectionManager`: `IGameSystem` (Slow tick) that drives the ambient
  population by **converting existing civilians** instead of spawning new peds.
  Every `IntervalMs` it screens `World.GetNearbyPeds` within `Radius`, filters
  out the player, dead/vehicular and mission-critical peds, computes a
  conversion budget, and rolls `ChancePerCandidate` per shuffled candidate,
  handing each winner to `ZombieManager.ConvertPed`.
- `InfectionConfig`: pure per-sweep tuning (`[Infection]` section).
- `InfectionPolicy`: pure rules — `ConversionBudget` (per-tick cap, fraction of
  the screened pool, global headroom), eligibility band (`MinSpawnDistance`..
  `Radius`) and per-ped chance roll. Unit-tested without a game API.
- While enabled, infection **replaces the population gate**: ambient density is
  bounded by `MaxGlobal` alone; the day/night director still only governs
  horde spawn chance and director-horde headroom.
- **Ambient civilian leak prevention (PR 1):**
  - `MaxVisibleSweeps` (`[Infection]`, default `4`): an eligible civilian that
    remains visible (`IS_ENTITY_ON_SCREEN`) and unconverted for N consecutive
    sweeps is removed gradually, avoiding both instant pop-out and indefinite
    persistence. Mission-critical peds, survivors, animals and protected
    positions are never touched.
  - `MaxSpeedRadiusBonus` / `SpeedThresholdMps` (`[Infection]`): when the
    player moves faster than the threshold (sprinting or driving), the scan
    radius is expanded so newly reached areas are screened sooner instead of
    waiting for the next fixed cadence. Logic lives in pure
    `InfectionPolicy.EffectiveScanRadius`.
  - Per-sweep handle dedup: a `HashSet` of processed ped handles prevents
    double-processing within the same sweep.
  - Full per-sweep telemetry logged at `DEBUG`: screened, elegibles,
    protected, deferred, converted, budget, deleted, lingeringRemoved.
- **Proximity spawn boost (`[Population]`/`[Spawn]`):** when `ProximityBoostEnabled=true`
  and fewer than `ProximityMinZombies` zombies are within `ProximityRadiusM` of the
  player, ambient spawn relaxes `MinSpawnDistance` to `ProximityMinSpawnDistanceM`,
  placing zombies closer and faster. `AmbientWithInfection=true` allows direct spawn
  even while `[Infection] TotalInfection=true` (no civilians to convert).
- **Low-population infection seed (`[Infection]`):** when few zombies are near the
  player (`SeedProximityRadiusM` / `SeedProximityMinZombies`), seeding uses
  `SeedBatchSizeLowPopulation` and `SeedIntervalLowPopulationMs` instead of the
  regular batch/interval, so sparse areas are repopulated faster.

### 5. Noise (`Extinction.Noise`)
- `NoiseManager`: `IGameSystem` (Slow tick) that samples player state
  transitions (shooting, sprinting/walking, in a moving vehicle) and the
  Screamer's scream, emitting cooldown-gated `NoiseEvent`s into a bounded
  `NoiseEventBus`.
- `NoiseEventBus`: capacity-bounded ring buffer of events with a lifetime;
  `TryHearLoudest(listener, maxHearingDistance, ...)` scores events by
  radius/distance and freshness. `ZombieManager.BuildPerception` uses it so an
  idle zombie can switch to `Investigating` when it hears a gunshot.
- Zombie voice cues use spatial ped speech and pain natives, gated by
  `[Audio] Enabled` and a shared cooldown. Screamer audio is queued with its
  gameplay `NoiseEvent`, so voice volume cannot change AI attraction.
- **Contextual vehicle noise (PR 5):**
  - `VehicleIdleRadius`/`VehicleIdleCooldownMs`: engine running, stopped
    (meters / ms).
  - `VehicleAccelRadius`/`VehicleAccelCooldownMs`: gaining speed
    (1–20 m/s).
  - `VehicleSpeedRadius`/`VehicleSpeedCooldownMs`: cruising at >= 20 m/s.
  - `VehicleHonkRadius`/`VehicleHonkCooldownMs`: horn honk.
  - `VehicleCrashRadius`/`VehicleCrashCooldownMs`: collision detected
    (`HAS_ENTITY_COLLIDED_WITH_ANYTHING`).
  - Each state has its own cooldown and radius, so acceleration, speeding,
    honking and crashing emit distinct events instead of a single
    "started moving" event. All radii scale with the stealth scale.

### 6. Horde (`Extinction.Horde`)
- `HordeManager`: `IGameSystem` (Regular tick) that derives hordes, maintains
  `Horde` logical entities (id + member id set), spawns members through the
  zombie pool, pulls members toward a moving `FollowPoint` for cohesion, and
  dissolves hordes when the player leaves `MaxHordePlayerDistance` or member
  count/membership constraints are violated.
- `HordeLogic`: pure FSM (`dormant` → `roaming` → `migrating` ↔ `roaming`,
  `investigating` → `attacking`, `dispersing`) driven by `HordeInputs` and a
  `HordeConfig`. Roaming rolls `wander`/`migrate`, and otherwise sets a
  destination near the player so hordes close in and fight; arriving at the
  destination disperses; `dormant` fallback dissolves via
  `DormantDissolveTimeoutMs`.
- `HordeDirector` + `HordeDirectorConfig`: maps `World.CurrentTimeOfDay` to a
  desired population (`PopulationDay`/`PopulationNight`) and a horde-spawn
  chance (`DayHordeChance`/`NightHordeChance`). Implements
  `IPopulationDirector`; `ZombieManager` only honours it for the ambient ceiling
  while infection is disabled (with infection on, `MaxGlobal` wins).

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

| Frequency | Default interval | Ini key | Intended use |
|-----------|------------------|---------|--------------|
| EveryFrame | each frame | — | Input, critical player state |
| Slow       | 250 ms           | `SlowMs` | Nearby entity state, AI |
| Regular    | 1000 ms          | `RegularMs` | Survival, world time |
| Infrequent | 5000 ms          | `InfrequentMs` | Cleanup, population analysis |

Intervals map through `GameLoop` and are hot-tunable from configuration.
Legacy key names (`SlowTickIntervalMs`, `SlowTick2IntervalMs`,
`RegularTickIntervalMs`) still work with a one-time boot warning; when both
are present the new key wins.

### 7. Survival (`Extinction.Survival`) — 0.3.0 + HUD 0.4.2 + fadiga vanilla 0.5.2

- `SurvivalStats`: vitais 0–100 (Hunger/Thirst/Fatigue) puros, clone/clamp.
- `SurvivalConfig`: `[Survival]` externo (`FatigueMode` `Native`/`Custom`, `StaminaRegenBoost`, `SprintLockedWhenExhausted` + drenos/thresholds).
- `SurvivalPolicy`: `ApplyDrains` + `ComputeDamagePerSec` + `ResolveFatigue(mode, nativeStamina, custom)` puros/testáveis.
- `SurvivalManager`: `IGameSystem` `Regular` (1s) lendo `GamePlayer` + `RemainingSprintStamina`/`GET_PLAYER_SPRINT_STAMINA_REMAINING` (fallback), `RESTORE_PLAYER_STAMINA` boost, `SET_PLAYER_SPRINT` bloqueio/retorno, `APPLY_DAMAGE_TO_PED`; exposto ao overlay (`H/T/F`) e HUD DayZ (fadiga vanilla espelha barra nativa).
- `SurvivalHud` (`EveryFrame`): 4 barras inferior-centrais rotuladas HP/Food/Water/Fatigue via `ContainerElement`+`TextElement` (sem assets), cores por faixa + blink; `HudPolicy` puro + `SurvivalHudConfig` (`[Hud]` Enabled/Scale/Opacity/ShowValues/OffsetX/Y).

### 8. World Zones (`Extinction.Zones`) — 0.5.0

- `Zone`/`ZoneThreat`/`ZonePolicy`: zonas puras (`Center/Radius/Threat/ZombieDensity/LootMultiplier/HordeChance`) com `Contains`/`ResolveCurrentZone` (prioridade por ameaça, desempate por proximidade) e `TryParseCenter`.
- `ZoneManager`: `IGameSystem` `Regular` que carrega `[Zone.*]` via `Configuration.GetSectionNames()`, rastreia `CurrentZone`/`CurrentThreat`/`CurrentZombieDensity`, loga transições, fallback `Wilderness`. Exposto ao overlay (`Zone: Name (Threat)`) e comandos `zone`/`zones`.

### 9. Loot (`Extinction.Loot`)

- `LootManager` (`EveryFrame`): tabelas `[Loot.*]`, spots `[LootSpot.*]`/`[ShelfSpot.*]` + dinâmicos (`AddDynamicSpot`), prompt `E` por proximidade, `TryRepair`, save de spots. Prateleiras 24/7 (`v_ret_247shelves01..05`) são detectadas como props no mundo via `ShelfLootPolicy` puro (chave por modelo+posição arredondada, raio de interação, `CannedFood` 70% / `WaterBottle` 30%, 1x por sessão); o scan de props é limitado por `[Loot] ShelfScanMs/ShelfScanRadius` e reaproveita a animação `Robbery`.
- `InventoryManager` é uma fachada sobre o inventário/equipamentos canônicos de `SurvivalManager`; `InventoryHud` integra os oito slots equipáveis à mochila e oferece Mochila/Skills/Craft/Conquistas. Os cinco acessos rápidos referenciam itens reais do inventário e são persistidos em `[QuickSlots]` no save de survival; armas/munição passam pela mochila e slots antes de uso. O progresso exibido nas conquistas é derivado dos contadores de progressão, seguidores e abrigo existentes (`AchievementProgressPolicy`), sem importar recompensas ou requisitos incompatíveis do preview. `WeaponLootPolicy` planeja armazenamento de armas sem exceder peso/limite; arsenal legado é migrado do ped para a mochila, mantendo equipadas; `Recipe`/`CraftingPolicy` puros (desconto, `Basic` vs bancada); `ItemIcons`/`ItemIconCache` (PNG com fallback texto); `InventoryWeight`/`InventoryLabels` puros.

### 10. Shelter (`Extinction.Shelter`)

- `ShelterManager`: tenda/workbench/peças (`Buildable` + `IsDoor`/`IsContainer`), fantasma de posicionamento, baú (`Deposit`/`Withdraw`, armas com munição), `ShelterPolicy` puro; save `extinction_shelter.ini`.
- `ShelterHud`: tela dividida herdando `FrontendHudBase` (canvas virtual 1920×1080, origem/escala centrais, `FrontendToSpriteScale`, safe-area via `FrontendViewportService`). Abre em uma **página inicial com 5 opções** (Dormir, Baú, Bancada, Melhorar, Recolher) desenhadas como cards; cada opção abre sua própria UI, sem sobreposição:
  - **Main**: página inicial com 5 cards, navegação por setas, Enter seleciona.
  - **Chest**: tela dividida MOCHILA (esquerda, com 6 filtros de categoria) / BAÚ (direito, capacidade própria `StorageCapPerItem = 25×Level`). Drag-and-drop entre painéis, confirmação de quantidade em overlay opaco (`1`/`-1`/`+1`/`TODOS`/`CONFIRMAR`/`CANCELAR`), armas transferem direto, PgUp/PgDn paginam preservando a página, Backspace volta para o Main, Esc fecha.
  - **Workbench**: grade de receitas no mesmo grid da mochila (slots 5×4, canvas 1920×1080, `DrawFrontendSlot`), painel direito com detalhe de ingredientes e status de craftabilidade, Enter fabrica.
  - **Upgrade**: nível atual, custo de materiais para o próximo nível, Enter melhora.
  - **Pickup**: confirmação para desmontar o abrigo e devolver a Tenda.

### 11. Survivors (`Extinction.Survivors`)

- `SurvivorManager` (`Slow`): recruta/ordens individuais e em massa (`FollowerOrder`), dar/tomar arma, embarque (`FollowerVehiclePolicy`), trader (`TryShop` + `TraderHud`); `SurvivorAI`/`SurvivorEntity`/`SurvivorStatus`; save `extinction_followers.ini`.

### 12. World (`Extinction.World`)

- `EventManager` (`Regular`): supply drop (Titan + queda física + tiers), comboio invasor, heli, looters, rescue, raiders (MK2 de Altruist) + políticas puras (`EventPolicy`, `SupplyDropPolicy`, `HeliPolicy`, ...); dispara por chance/cooldown `[Events]`, `event <nome>` força. Scheduler em decomposição: `World/Events/IWorldEvent` é o contrato (`OutbreakEvent` + seam `IOutbreakSpawns`, `LootersEvent` stateful com `Fire/Update/ActiveCount/Reset` + seam `ILootersWorld`, `RescueEvent` com casos + seam `IRescueWorld`, `HuntersEvent` com esquadrão motorizado + tuning ao vivo (`HuntersFireTuning/HuntersUpdateTuning`) + seam `IHuntersWorld`, `ConvoyEvent` com formação/rota/fuga + seam `IConvoyWorld`, `HelicopterEvent` com recon/queda + seam `IHelicopterWorld`, `SupplyDropEvent` com flyby/queda/pouso/evac (blips em `AirdropBlips`, evacuação em `AirdropEvac`, guardas/hostis em `AirdropGuards`, voo/queda em `AirdropFlight`) + seam `ISupplyDropWorld` e `DropGround` puro sobre `IDropProbes`, `RaidersEvent` com HQ persistente + raid + seam `IRaidersWorld`. Decomposição concluída: `EventManager` é puro scheduler (chance/cooldown/gates + despacho incondicional com isolamento por evento), os seams de mundo vivem em `World/Events/Adapters/*Adapter.cs` (um arquivo por evento) e a leitura do INI vive em `World/Events/EventConfigLoader.cs` (`EventConfig` + defaults/clamps, testável sem GTA); `ITickableWorldEvent` (`ActiveCount`/`Update`/`Reset`) é o contrato dos 7 eventos com estado, então `Update`/`Shutdown` iteram uma lista de registro em vez de um bloco por evento; `ActiveEvent`/`CleanupActive`/`_active` removidos.
- `HostileMotorizedPolicy` (puro) + `HostileMotorizedAdapter`: lógica hostil compartilhada por Hunters/Raiders/Convoy (`IHostileMotorizedWorld`) — relação hostil (`EXT_HOSTILES` configurável), `SET_PED_ALERTNESS` FullyAlert, AlwaysFight/CanFightArmed, `PedGroup` por líder (limite `HostilePedGroupMax`), blips dinâmicos por ped/veículo (alpha alterna a pé/embarcado/motorista vivo/oculto no comboio até revelar) e limpeza de peds a pé além de `HostileDeleteRangeM` (motorista só dirige fora de combate). Chaves `[Events] HostileBlipEnabled/HostilePedGroupMax/HostileRelationshipGroup` e `[Event.*] HostileDeleteRangeM` lidas no init do `EventManager`.
- `VehicleGarage` (`Regular`): 10 slots `Stored`/`Active` com tracking de handle, medidor `prop_parknmeter_01`, blips por tipo, anti-dupe; `VehicleGarageSave` + `GaragePolicy` puros; save `extinction_vehicles.ini`.
- `VehicleStorageManager` (`Regular`): inventário por veículo vinculado ao handle/placa+modelo. Qualquer veículo próximo pode receber itens (auto-vínculo imediato `placa|modelo → StorageId` na criação); veículos salvos na garagem preservam o inventário entre sessões via `StorageId` no slot da garagem. 1000 slots totais, sem limite de peso, armas como instâncias únicas (tint + acessórios) e itens/munição empilhados (munição até 9999). Save `extinction_vehicle_storages.ini` com `.bak`, `SaveVersion` e recusa de versão futura; `VehicleStorageCompoundSave` (formato composto de storages + mapas), `VehicleStorageSave` e `VehicleStoragePolicy` puros e testados. `MarkDirty` e `VehicleStorageHud.OpenForVehicle` gravam imediatamente (sem janela de 5 s), com log `Info` do caminho e `Warning` em falha; `LoadAll` usa fallback `.bak`; `GetOrCreateForVehicle` recupera por `placa|modelo`, metadados `Plate`+`ModelHash` ou storage órfão com itens do mesmo `ModelHash` antes de gerar novo GUID. `AbandonedVehicles` atribui placa determinística (`EXT#####`) a veículos de spot fixo para que o vínculo sobreviva a `reloadscripts`.
- `FrontendHudBase`: motor de desenho frontend compartilhado por `InventoryHud` e `VehicleStorageHud` (canvas virtual 1920×1080 com origem/escala centrais, `FrontendToSpriteScale = 1280/1920`, `FrontendPanel`, `FrontendBorder`, `DrawFrontendSlot`, `DrawFrontendIcon` e paleta `Front*`), garantindo que grades, textos e ícones sejam idênticos entre mochila e veículo.
- `VehicleStorageHud` (`EveryFrame`): interface do inventário do veículo em tela dividida sobre `FrontendHudBase`: MOCHILA à esquerda (com os mesmos filtros de categoria da mochila: `FrontendCategoryNames`/`FrontendCategory`) e VEÍCULO à direita, sem abas ITENS/ARMAS (itens e armas compartilham a mesma grade do veículo). 1000 slots totais, sem limite de peso, munição empilha até 9999 (`MaxAmmoStack`), contador usado/1000. Ao abrir, `SurvivalManager.SyncPedAmmoToInventory()` move apenas a munição de armas **não equipadas** do ped para a mochila (`SET_PED_AMMO`), **nunca descarregando armas equipadas**. Ao guardar `AMMO:*`, `ConsumeAmmoFromPlayer` consome da mochila e subtrai o restante da arma equipada no ped (`SET_PED_AMMO`), garantindo que a munição guardada não seja recuperada ao reequipar nem duplicada ao desequipar/equipar. Interação por mouse igual à mochila (arrastar entre painéis, duplo clique esquerdo, clique simples para selecionar, ghost visual; PgUp/PgDn paginam preservando a página atual do painel), abrindo confirmação de quantidade em **tela exclusiva e totalmente opaca** com campo de alto contraste e botões clicáveis `1`/`-1`/`+1`/`TODOS`/`CONFIRMAR`/`CANCELAR`; armas (instância única) transferem direto, sem confirmação. `VehicleStoragePolicy.ResolveTransferQuantity` (puro, testado) garante 1..disponível; retirada considera o total de todas as pilhas do item e compara o incremento real de `Inventory.Add`. Armas desequipadas no inventário podem ser guardadas; retirar arma do veículo credita arma + munição **apenas no inventário** (loadout preservado via `RestoreWeaponLoadout`), nunca no ped. Menu exclusivo com `InventoryHud` (abrir um fecha o outro). Teclas `B`/`Backspace`/`Esc` fecham (`[Vehicles] VehicleStorageKey`); acessível a pé perto do veículo ou dentro dele.
- `SurvivalManager.RemovePedWeaponAndAmmo`: envolve `REMOVE_WEAPON_FROM_PED` + `SET_PED_AMMO(hash, 0)` em todos os fluxos de equipar/desequipar/storage/garagem/loot; `TryEquipPedWeapon` e `RestoreArsenal` definem a munição exata com `SET_PED_AMMO` em vez de `ADD_AMMO_TO_PED`, eliminando a munição residual do jogo que duplicava ao reequipar.
- `WeaponPolicy.IsAmmoBearingWeapon` (puro, testado): restringe `AMMO:*` a armas de fogo, excluindo `PetrolCan`, melee e arremessáveis; `WeaponNames.ToId` e `SurvivalManager.TryParseWeapon` mapeiam o alias `WEAPON_SHOTGUN` → `WeaponHash.PumpShotgun` (`0x1D073A89`), e `[Loot.Ammo]`/`[Recipe.AmmoShotgun]` fornecem munição 12g.
- `InventoryWeight`: mochila equipada no slot de `EquipmentSlotType.Backpack` persiste no save de equipamentos e eleva a capacidade para 60 kg (`BaseCapacityKg 30 + BackpackEquippedKg 30`) e +50 slots por item (`MaxPerItem`), além do bônus de skills.
- `ShopManager` (`Regular`): 40 `[Shop.*]` com portas trancadas (gazua 50%), loot por tipo, blip 100/130m, zumbis próximos; `ShopPolicy` + `ShopSave` puros; save `extinction_shops.ini`.
- `ApocalypseProfile` (`EveryFrame`): densidades zeradas, limpeza de tráfego/polícia, trens parados, dispatch bloqueado; restaura no shutdown. `DistantTraffic`/`AbandonedVehicles`/`AnimalSpawner` complementam vida distante.
- `DeadWorldPolicy` (puro) + `DeadWorldConfig`: modo mundo morto independente da infecção, lido da seção `[DeadWorld]` do ini. Regras puras de deletar/manter ped (player, mission, zumbi, sobrevivente, animal, cadáver e veículo do player ficam; civil solto some), veículo (trânsito com motorista NPC vai; parado/player/mission/fica), avião e trem. Suporta `GlobalCleanupRadiusM` (limpeza ampliada), `DeleteOnScreenVehicles` (whitelist obrigatória) e desliga `AbandonedVehicles` (incluindo o motorista skater), `DistantTraffic` e `AnimalSpawner` quando ativo. Exposto via `ApocalypseProfile.IsDeadWorldActive` para consulta dos demais sistemas.
- `BlackoutManager` (helper estático, sem `IGameSystem`): aplica o blackout via `SET_ARTIFICIAL_LIGHTS_STATE` (cidade escura) mantendo `SET_ARTIFICIAL_VEHICLE_LIGHTS_STATE` isento (faróis/sirenes funcionam); mapeamento puro em `Debug/BlackoutPolicy.cs`; toggle no F10 persistido em `extinction_system.ini`; chamado só em toggle/load/shutdown, nunca por frame.

### 13. Progression (`Extinction.Progression`)

- `ProgressionManager`: XP por tipo, níveis, skills manuais, ranks, conquistas com toast, dificuldade; `ProgressionPolicy`/`SkillLabels` puros; save `extinction_progression.ini`.

### 14. UI e menus debug (`Extinction.UI`, `Extinction.Debug`)

- `Notify`/`NotifyHud` (fila com `NotifyQueue` pura), `MenuChrome`/`MenuGeometry`, `GameAudio` (`[Audio]`).
- F10 `SystemMenuHud` (LemonUI: infecção/blackout, Veículos, Party, HUD e status) é a entrada única; `DebugMenuHud` fica dentro dele como submenu Administração (Zumbis/Eventos/Player/Itens/Mundo, `event <nome>`). Ambos usam `UI/MenuShell` (tema grafite e cinza, ações, anti-overlap via `MenuShellState` puro).
- `RotaVHud` (`EveryFrame`): HUD estilo RotaV HUD Studio integrado ao sistema existente. Desenha GPS e medidor de combustível usando natives diretos do SHVDN (`DRAW_RECT` / `SET_TEXT_*`) com coordenadas 0-1, calculando a âncora do minimapa vanilla via `GET_ACTUAL_SCREEN_RESOLUTION`, `GET_SAFE_ZONE_SIZE` e `GET_ASPECT_RATIO`. GPS aparece apenas quando o player tem o item GPS (`SurvivalManager.HasGps`); barra de combustível aparece apenas dentro de veículo. GPS e combustível ficam grudados acima do minimapa vanilla com a mesma largura. Controlado exclusivamente pelo menu F10 (HUD > GPS + Combustível), sem tecla F7. Substitui completamente o antigo `GpsHud` e a barra de combustível do `SurvivalHud`. Sem cursor do mouse na tela.