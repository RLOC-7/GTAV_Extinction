---
name: Extinction World Events
description: Adiciona ou altera eventos do mundo do Extinction seguindo o scheduler EventManager, o contrato IWorldEvent/ITickableWorldEvent, os seams em World/Events/Adapters, EventConfigLoader e politicas puras.
---

# Extinction — Eventos do mundo

Use esta skill ao criar, corrigir ou ajustar um evento de mundo (`Outbreak`,
`Looters`, `Rescue`, `Hunters`, `Convoy`, `Helicopter`, `SupplyDrop`, `Raiders`).

## Arquitetura atual (nao duplicar)

- `src/Extinction/World/EventManager.cs`: scheduler puro de chance/cooldown/
  gates (`[Events]` e `[Event.*]`), despacho por `WorldEventType` e isolamento
  de erro por evento. Ele **nao** deve conter lógica de gameplay do evento.
- `src/Extinction/World/EventPolicy.cs`: `WorldEventType`, `EventPolicy` e
  `EventDirectorPolicy` (night factor, threat factor, AFK speed gate, chance
  efetiva). Regras puras com testes.
- `src/Extinction/World/Events/IWorldEvent.cs`: contrato base (`Type`, `Fire`).
- `src/Extinction/World/Events/ITickableWorldEvent.cs`: eventos com estado
  implementam `ActiveCount`, `Update(player, playerPos, nowMs)` e `Reset()`.
- `src/Extinction/World/Events/<Evento>Event.cs`: máquina de estados/regras do
  evento. Deve depender de um seam (interface) e nunca chamar `GTA.World`
  diretamente quando isso impedir teste.
- `src/Extinction/World/Events/Adapters/<Evento>WorldAdapter.cs`: único lugar
  que traduz o seam para APIs SHVDN/mundo; implementa a interface do evento.
- `src/Extinction/World/Events/EventConfigLoader.cs`: lê `[Events]`/`[Event.*]`
  com defaults, clamps e correções cruzadas; testável sem GTA.
- Subcomponentes puros/auxiliares do evento ficam junto do evento
  (ex.: `AirdropDropState`, `DropGround`, `AirdropFlight`, `AirdropEvac`).

## Passos

1. Leia o evento existente mais parecido e o `EventManager` antes de propor
   qualquer coisa. Se for ajuste em evento existente, altere o evento/seam, não
   o scheduler.
2. Defina claramente: condições de disparo (chance/cooldown/diretor), estado,
   fases, transições, conclusão, falha, timeout e cleanup.
3. Mantenha a regra pura em `*Policy`/state quando possível e cubra com xUnit
   (`tests/Extinction.Tests/<Evento>PolicyTests.cs` ou equivalente).
4. Para estado/entidades do jogo, implemente `ITickableWorldEvent` quando o
   evento mantiver instâncias vivas; eventos fire-and-forget podem implementar
   apenas `IWorldEvent`.
5. Registre o evento em `EventManager.Initialize` (instância + `_tickable` na
   ordem correta; shutdown é reverso) e no despacho `Fire()`/`TryFire` quando
   aplicável.
6. Chaves novas vão em `EventConfigLoader` + `config/extinction.ini` +
   `ConfigSchema` (ver skill `extinction-config-schema`). Chances/cooldowns
   devem ser lidos ao vivo; modelos/contagens no `Initialize` quando o padrão
   do evento exigir.
7. Garanta cleanup total em `Reset()`/`Shutdown()`: peds, veículos, blips,
   objetos, armas e markers criados pelo evento; nada de entidade órfã após
   expirar, falhar ou `reloadscripts`.
8. Valide:
   - `dotnet build Extinction.sln -c Debug -p:TreatWarningsAsErrors=true`
   - `dotnet test tests/Extinction.Tests` (inclua os testes do evento e
     `EventConfigLoaderTests`)
   - Liste testes manuais no jogo usando `docs/manual-test-checklist.md` e o
     submenu Administração do F10 (`event <nome>`).

## Armadilhas

- `Extinction.World` sombreia `GTA.World`: qualifique `GTA.World.*` no adapter.
- Nunca logue por frame; telemetria do evento é throttleada.
- `EventManager` é `Regular` (1 s); não coloque loops pesados nem scans de
  mundo em `EveryFrame` sem necessidade e cache.
- Eventos em zona `Safe`: respeite `SafeBypassAllowed`/config, a menos que o
  novo evento seja explicitamente permitido na safe.
- Reconheça que o `EventManager` usa `EventManager._context`, `_rng`, helpers
  internos e `Logger`; mantenha o adapter fino e sem lógica de decisão.
- Build e testes não substituem validação in-game; nunca afirme ter testado no
  jogo.
