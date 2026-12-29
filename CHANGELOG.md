# Changelog

All notable changes to GTA V: Extinction will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **Logica hostil compartilhada (Hunters/Raiders/Convoy).** `HostileMotorizedPolicy` pura + `HostileMotorizedAdapter`/`IHostileMotorizedWorld` aplicam relacao hostil configuravel (`EXT_HOSTILES`), `SET_PED_ALERTNESS` FullyAlert, AlwaysFight/CanFightArmed, `PedGroup` por lider, blips vermelhos por ped/veiculo com alpha dinamico (a pe x embarcado; comboio so apos revelar) e limpeza de peds a pe alem de `HostileDeleteRangeM`; motorista so recebe `DriveTo` fora de combate. Chaves novas: `[Events] HostileBlipEnabled/HostilePedGroupMax/HostileRelationshipGroup` e `[Event.Raiders/Hunters/Convoy] HostileDeleteRangeM`. `HostileMotorizedPolicyTests` + testes de integracao nos eventos (1537 -> 1561).
- **Boot declarativo (Workstream B).** `ExtinctionEntry` não registra mais 28 sistemas na mão: `BuildSystemCatalog` declara um `SystemDescriptor` por sistema (ordem = init, reverso = shutdown, tipos de serviço, wiring) e `SystemBootstrapper` (puro, em `Core`) executa a sequência — mesma ordem, mesmos serviços, mesmo `PlayerBitten` wiring. Nomes duplicados falham no boot em vez de registrar 2x. `SystemBootstrapperTests` (6 testes; 962 → 968).
- **Evento Outbreak extraído (Workstream C, piloto).** Lógica movida verbatim para `World/Events/OutbreakEvent : IWorldEvent` (contrato futuro dos 8 eventos; scheduler continua no `EventManager`); acesso ao jogo via seams (`IOutbreakSpawns` + delegates de ring/noite/abrigo/notify), produção via `OutbreakSpawnAdapter`. `OutbreakEventTests` com RNG semeado cobrindo todos os ramos de recusa + pack/scream/notify (9 testes; 968 → 977).
- **Evento Looters extraído (Workstream C, nº 2).** Primeiro evento com estado: `World/Events/LootersEvent` é dono das parties (âncora + peds + fase + expiração) com `Fire/Update/ActiveCount/Reset`; scheduler só despacha, conta status e chama `Reset` no shutdown. Acesso ao jogo via `ILootersWorld` (produção em `LootersWorldAdapter`, peds deletados + unregister como no `CleanupActive`). `LootersEventTests` com mundo fake (aggro/throttle/chegada/strip-único/expiração/reset; 12 testes; 977 → 989).
- **Evento Rescue extraído (Workstream C, nº 3).** `World/Events/RescueEvent` é dono dos casos (alvo + blip + cache de ameaça + expiração) com `Fire/Update/ActiveCount/Reset`; blip estilizado, scan de ameaça escalonado em 3s, recompensa ouro/bandagem + XP e release follower-aware preservados via `IRescueWorld` (`RescueWorldAdapter`). Campos órfãos `LastThreatMs/ThreatNear` removidos do `ActiveEvent`. `RescueEventTests` com mundo fake (16 testes; 989 → 1005).
- **Evento Hunters extraído (Workstream C, nº 4).** `World/Events/HuntersEvent` é dono do esquadrão (carro + tripulação + blip + fase + expiração, um por vez) com `Fire/Update/ActiveCount/Reset`; tuning `[Events] Hunters*` lido ao vivo via `HuntersFireTuning/HuntersUpdateTuning`, snap em rua, embarque por assento, dissolve por wipe/distância e retask do motorista preservados via `IHuntersWorld` (`HuntersWorldAdapter`, mesmo stream de RNG). `DeleteAndUnregister` compartilhado com o adapter dos Looters. `HuntersEventTests` com mundo fake (18 testes; 1005 → 1023).
- **Evento Convoy extraído (Workstream C, nº 5).** `World/Events/ConvoyEvent` é dono do comboio (veículos + escolta + blips + fase + waypoints + expiração, um por vez) com `Fire/Update/ActiveCount/Reset`; formação, armamento com índice só em sucesso, motorista-fallback, reveal do blip, alerta/desembarque, fuga no fim da rota, carga destruída com blast e combate com throttle preservados via `IConvoyWorld` (`ConvoyWorldAdapter`). Removidos `UpdateConvoy`, `HasActiveConvoy`, `DismountAll`, `RevealConvoyBlip`, `RetaskConvoyDrivers` e os campos órfãos `WaypointIndex/BlipRevealed/RouteIndex` (~200 linhas). `ConvoyEventTests` com mundo fake (17 testes; 1023 → 1040).
- **Evento Helicopter extraído (Workstream C, nº 6).** `World/Events/HelicopterEvent` é dono dos voos (heli + piloto/guardas + crate + spot + blip + fase + expiração) com `Fire/Update/ActiveCount/Reset`; recon com ruído intervalado, despawn por distância, queda com crate + spot one-shot + guardas hostis + blip global + sino de crash preservados via `IHelicopterWorld` (`HelicopterWorldAdapter`). Removidos `UpdateHelicopter`, `IsHeliCrashed`, `RegisterCrashSite`, `SpawnHeliGuards`, `AttachCrashBlip` e o campo órfão `LastNoiseMs` (~150 linhas). `HelicopterEventTests` com mundo fake (14 testes; 1040 → 1054).
- **Evento SupplyDrop extraído (Workstream C, nº 7).** `World/Events/SupplyDropEvent` é dono do drop (fases flyby/fall/landed/looted/evac, um por vez) com `Fire/Update/ActiveCount/Reset`; anúncio em 2 fases, Titan cinemático, física de queda, pouso validado, guardas + Jeep + hostis, evacuação encenada e abort com refund preservados via `ISupplyDropWorld` (`SupplyDropWorldAdapter`, mesmo stream de RNG). Geometria de pouso virou `DropGround` puro-testável sobre `IDropProbes` (+`DropGroundTests`). Removidas ~30 rotinas do scheduler e 30 campos órfãos do `ActiveEvent` (~1400 linhas). `SupplyDropEventTests` com voo completo simulado (15 testes; 1054 → 1076).
- **ConfigSchema + `config audit` (Workstream D).** `Core/ConfigSchema` puro declara a forma do ini (seções fixas + padrões `Zone.*`/`Type.*`/etc., dados livres em loot/trader/receitas isentos, ranges só contra nonsense, enums de texto validados); `Audit()` não marca chaves como lidas (novo `TryGetRaw`). `extinction config` agora lista typos, seções desconhecidas, valores ilegíveis e fora de faixa (cap 40 linhas no log). `ConfigSchemaTests` inclui o guard de drift: o ini distribuído audita limpo (11 testes; 1099 → 1110).
- **Loop honesto + telemetria (Workstream E).** `[Loop]` agora é `SlowMs/RegularMs/InfrequentMs`; chaves legadas funcionam com um aviso de depreciação (nova prevalece). `GameLoop` mede custo por sistema (`SystemTiming`: calls/total/avg/max, sem log no hot path) com `GetTimings/ResetTimings`, e `extinction perf` imprime o top-10 no log. `LoopIntervalCompatTests` + `TickTimingTests` (9 testes; 1110 → 1119).
- **Checklist rumo a 1.0 (Workstream F, parcial).** Mega-itens divididos em sub-itens rastreáveis (cover/dano em carro/feed/anim/spawn de horda; trens/trânsito/sirenes; rescue/looters; recrutar/ordens); item `extinction config` marcado (cobertura via `ConfigSchemaTests`); sessões S1–S3 sugeridas. Restam ~30 `[ ]` de validação in-game + 3 `[!]` parciais.
- **MenuShell comum F9/F10 (Workstream G).** Protocolo anti-overlap extraído para `UI/MenuShellState` puro-testado (mostra/esconde/restaura/suprime) + helpers LemonUI `UI/MenuShell` (neon, ações guardadas, fiação de submenu); F9 e F10 adotam, com exclusão mútua agora simétrica (abrir um fecha o outro, como documentado em 0.10.3). `MenuShellStateTests` (8 testes; 1119 → 1127).
- **HUD: barra de gasolina + ícone de colete.** Fileira `IconOnlyRight` com 6 ícones (HP/Food/Water/Blood/Fatigue/**Vest** = `Armor/100`); barra de combustível full-width abaixo da fileira (primeiro ao último ícone), só em veículo com motor, via `VehicleFuelManager.TryGetPlayerFuel`. Gauge de texto legado removido (posição sobreposta). `vest.png` ainda não existe em `assets/hud` — até lá o slot mostra `%` (mesmo fallback dos badges). `[Hud] FuelBar` liga/desliga. `HudPolicy.IconCount` + `FuelBarLayout` puros e testados (1127 → 1131).
- **HUD reposicionável pelo F10.** Submenu HUD (mover em passos de 10px, escala ±0.1, reset, toggle da barra de gasolina) com posição ao vivo + persistência no `extinction.ini` preservando comentários (`Core.IniFile` puro + `IniFileTests`). `%` do modo Percent agora independe do PNG (corrige slot VEST invisível sem `vest.png`); barra afinada (6px, +8px de respiro). TUTORIALS atualizado (1131 → 1138).
- **Rank segue o HUD.** `ProgressionHud` relê `[Hud]` Scale/OffsetX/OffsetY/Layout todo tick (antes só no `Initialize`): mover/escala pelo F10 arrasta o distintivo `Nv X` junto, ao vivo.
- **Barra de gasolina sob o minimapa.** Alinhada à largura do mapa (canto inferior esquerdo, com respiro), ainda seguindo OffsetX/Y do F10 e `[Hud] FuelBar`.
- **Mochila: auto-repeat + aba Armas.** Segurar setas repete (400ms + 90ms, `KeyRepeatPolicy` puro; sem duplo-passo no soltar via `TryConsumeRepeat`); 5ª aba Armas no ciclo `C` lista as armas do ped (snapshot único, só visualização — munição/equipar ficam para depois). `WeaponCells`/`KeyRepeatPolicy` puros + testes; TUTORIALS atualizado.
- **Evento Raiders extraído (Workstream C, nº 8, fecha o scheduler).** `World/Events/RaidersEvent` é dono do HQ persistente (guarnição + crates com restock via `StartBase/TickBase/StopBase`) e do raid (`Fire/Update/ActiveCount/Reset`) via `IRaidersWorld` (`RaidersWorldAdapter`); alvo no abrigo, embarque, desembarque, combate com throttle e release follower-aware preservados. Scheduler agora é puro despachante: removidos `ActiveEvent`, `CleanupActive`, `_active`, `Cleanup()` e as últimas rotinas inline; `UpdateActives` chama cada evento incondicionalmente (isolamento por try/catch mantido) — **corrige regressão em que updates paravam com a lista vazia**. `RaidersEventTests` com mundo fake (23 testes; 1076 → 1099).
- **Airdrop militar com flyby.** `SupplyDrop` evoluído: pontos fixos `[Airdrop.*]` (banda de proximidade do player + fallback no anel), anúncio da região antes do ponto exato, Titan em voo cinemático sobre o alvo (imune ao congelamento fora do streaming), release com clamp sobre o ponto anunciado, queda física com paraquedas e retry espaçado, pouso plano validado + assentamento ao se aproximar, 6 guardas com leash + Jeep único, blip exato só a ≤50m, 30min de timer do pouso com evacuação encenada ao expirar (guardas saem de Jeep) e cooldown de 60min. `AirdropPolicy`/`EvacPolicy` puras + testes; `DropFlybyEnabled/LocateMinM/LocateMaxM/ReleaseClampM/MaxSlopeDz/GuardLeashM/Evac*/NotifyAnnounced/NotifyExpired`.
- **Refactor do scheduler de eventos (Workstream C, fechamento).** `EventManager` virou só despachante (~587 linhas, era 2.542 no início da branch): seams de mundo em `World/Events/Adapters/*Adapter.cs` (um arquivo por evento), leitura do INI em `World/Events/EventConfigLoader.cs` (`EventConfig` + defaults/clamps, testável sem GTA) e contrato `ITickableWorldEvent` (`ActiveCount/Update/Reset`) para os 7 eventos com estado — `Update`/`Shutdown` iteram uma lista em vez de um bloco por evento. `SupplyDropEvent` caiu de 1.193 para 782 linhas com `AirdropBlips`, `AirdropEvac`, `AirdropGuards` e `AirdropFlight` (voo/queda). Políticas sem duplicata (`AirdropPolicy.ShouldRelease`, `EventPolicy.IsExpired` wrap-safe, geometria em `Distance2D/Within2D/PassedRouteLimit`) e SDK 10.0.400 pinado no `global.json`. Testes novos: `EventConfigLoaderTests` (8), `WorldEventContractTests` (2) e 14 casos de geometria — suite em 1166.
- **Mundo morto independente da infecção.** `DeadWorldPolicy` pura + `DeadWorldConfig` lida a nova seção `[DeadWorld]` do ini (`Enabled`, `GlobalCleanupRadiusM`, `DeleteOnScreenVehicles`, `DisableAbandonedVehicles/DistantTraffic/AnimalSpawner`, `RemoveShockingEvents`). `ApocalypseProfile` expõe `IsDeadWorldActive`, aplica limpeza ampliada de cops/tráfego/peds, remove veículos sem motorista (carros fantasma) e desliga `AbandonedVehicles` (incluindo o motorista skater), `DistantTraffic` e `AnimalSpawner` enquanto o mundo morto está ativo. `DeadWorldPolicyTests` (17 testes; 1578 → 1578).
- **Reforço de spawn de zumbis próximos.** `ZombieSpawnerConfig` + `ZombieSpawnerPolicy.CanSpawnWithProximityBoost` pura: `AmbientWithInfection` permite spawn direto mesmo com `TotalInfection`; `ProximityBoostEnabled` relaxa a distância mínima quando poucos zumbis estão perto do player. `InfectionConfig` + `InfectionSeedPolicy.ShouldSeed` com intervalo efetivo: `SeedBatchSizeLowPopulation`/`SeedIntervalLowPopulationMs` plantam mais zumbis e mais frequentemente quando a população local está baixa. Novas chaves em `[Population]`, `[Spawn]` e `[Infection]`. `ZombieSpawnerPolicyTests` (9) + `InfectionSeedPolicyTests` (8); suite em 1576.

### Fixed

- **Higiene Workstream A.** `CHANGELOG.md` volta a ter `[Unreleased]` único (notas das Phases 3–8 consolidadas em seção histórica própria); `VersionConsistencyTests` trava csproj = `ModInfo` = ini; notas de design `EVENTO_*` arquivadas em `docs/sessions/` (raiz limpa); `architecture.md` documenta o `BlackoutManager`; roadmap Phases 9/10 agora refletem o entregue vs. o que falta (962 testes verdes).

## [0.12.5] - 2026-09-12

### Added

- **Menu F9 no layout do F10.** `DebugMenuHud` reescrito sobre LemonUI (`ObjectPool` + `NativeMenu`): 5 submenus (Zumbis/Eventos/Player/Itens/Mundo), mesma identidade neon e padrão anti-overlap do F10. Textos dinâmicos extraídos para `AdminMenuLabels` pura + `AdminMenuLabelsTests`.
- **F9 com infos ao vivo.** Refresh por tick: `Zumbis: X/Y`, sufixos dos 7 eventos (`[OFF]`/`ativo N`/`Ns`), vitais + nível no Player e `Zona (Threat)` no Mundo; checkboxes de Debug/Overlay sincronizados.
- **Menu F9 com todos os itens.** Submenu Itens completo (52 entradas): faltavam Água suja, Mapa, GPS, Garrafa vazia, Fibra de carbono, Álcool, Bateria, Fósforos, Plástico, Carnes, Peças, Madeira, Multivitamínico, acessos IV, Trapos, Explosivo/Detonador, Bomba caseira, Bancada, Eletrônicos, Parquímetro e Gazua.
- **Portão de ferro deslizante.** `BUILD_IRONGATE` corre 4m de lado (estilo aeroporto, ~1.5s com easing) ao destrancar e volta ao trancar; colisão libera na abertura e fecha ao concluir; peças novas nascem fechadas e o load reposiciona conforme `Locked`.
- **Portão igual ao SP_ZombiesMod.** Portas deslizantes nascem descongeladas (`IsPositionFrozen=false` só para portas) e o E aciona o door-system por modelo+posição (nativa `0xF82D8F1926A02C3D`), sem ADD/hash/ratio nem animação por frame — o motor desliza pelo trilho do arquétipo; colisão e drift correction saíram da frente.
- **Levantar de novo (Fase A da paridade).** Morte limpa rola `Revive.GetUpChance` de reanimar após `GetUpDelayMs`; headshot (último osso = cabeça), fogo e explosão nunca levantam; timer pausa a 3m do player; XP só na morte final; `MaxRevives=0` desliga. Regra pura `RevivePolicy` + `RevivePolicyTests`.
- **Stealth por trás (Fase B da paridade).** Fora do arco frontal (`SneakArcDeg`) + quieto + além de `SneakRevealDistance`, o player não é adquirido; sprint/tiro/motor deduram; ruído continua puxando investigação. `SneakPolicy` pura + `SneakPolicyTests`.
- **Flare distrai (Fase C da paridade).** Pistola/flare do player acende isca de 30s no ponto de queda (re-emitida a cada 3s); idle investiga via barramento atual. `FlareNoisePolicy` pura + `FlareNoisePolicyTests`; `[Noise] FlareRadius/LifetimeMs/RefreshMs/ThrowDistance`.
- **Noite agressiva (Fase D da paridade).** `[Infection] NightConvertMult` (conversão x à noite) e `[Type.Runner] NightTackleMult` (tackle x à noite), no padrão do `RunnerNightWeight`; helper puro `NightFactor/EffectiveChance` + testes.
- **Hit squad motorizado (P1 hostis).** Novo evento `Hunters`: carro comum + 3–4 bandidos armados que dirigem até o player, desembarcam e assaultam; blip vermelho + aviso; dissolve se wipe ou >500m. `HuntersPolicy` pura + `HuntersPolicyTests`; chaves `[Events] Hunters*`; F9 + `event hunters`.
- **Patrulhas a pé (P2 hostis).** Novo `SurvivorState.Patrol`: grupos de 2–4 bandits vagando em anel, engajam à vista e voltam a patrulhar; `PatrolPolicy` pura + testes; `[Survivors] PatrolChance/Radius/GroupMin/Max`.
- **Pacote tático (P3).** Prompt `E Recrutar/Ordens/Mercador` com motivo da recusa; `Reagrupar` no Party (manual, fora de combate); blip verde + rota no rescue.
- **Comboio militar refeito.** 4 veículos em formação (líder/carga/2 escoltas, 8 soldados) por 3 rotas fixas; anúncio só com região, blip da carga revela a 150m; alerta/desembarque a 100m; carga destruída atrai zumbis; fuga no fim da rota; expira em 30min. `ConvoyRoutePolicy` + testes; chaves `[Events] Convoy*`.
- **Drop sem caixa fantasma.** `LandPackage` com retorno + verificação (aborta com `WARNING` em vez de deixar marcador sem caixa/loot), clamp de 150m no pouso, modelo do crate fixado até pousar, re-anexo do blip na fase 2 e retry do loot spot.
- **Drop com preload + retry.** Modelos da caixa pré-carregados no anúncio (sem travar); abort por falta de modelo não queima o cooldown (refaz em ~4min, com backoff após 3 falhas).
- **Hostil não recruta, corpo saqueável.** `E` em hostil (vivo ou morto) cai direto no loot — sem "Facção hostil!" bloqueando o saque; prompt some para hostis.
- **Mundo morto total (densidades).** `KillTrafficScripts` termina geradores na raiz (`traffick_air/ground`, `emergencycall`, táxis, lojas — lista editável, só volta com restart); `AircraftCleanup` deleta helis/aviões com piloto NPC em qualquer lugar (missão/player/evento poupados); `ShouldClearAircraft` puro + testes.
- **Purga no load + streaming de modelos.** `PurgeWorld` única no init remove trânsito dirigido e civis soltos do mapa todo (poupa tela/missão/nossos); log de scripts terminados; `Request` de construção 2000→5000ms (peças grandes de mapa).
- **Mapa só nosso.** `DistantTraffic` default OFF; `ClearCivilians` remove civis soltos no raio (ficam zumbis/hostis/neutros/missão/animais/corpos); táxi com você dentro nunca é deletado; estacionados mantidos (loot).
- **Portão de grade animado.** `BUILD_FENCEGATE` usa o mesmo sistema do portão de ferro (descongelada + door-system por modelo+posição no E).
- **Safe estéril + conversão total.** Sem abandonados dentro do `TentRadius`/zona Safe; `ConvertPed` e sweeps convertem em qualquer lugar (safe não bloqueia mais); loads de evento/sobrevivente com `Request` 5000ms (crate abortado e hunters curto eram timeout sob carga).
- **Ajuste fino preciso.** `Shift` = passo micro (0.02m / 1° / 0.02m altura); `T` alterna eixo mundo ↔ peça; posição/heading/eixo ao vivo na tela durante o posicionamento.
- **Ponte de madeira com pallet.** `BUILD_WOODENBRIDGE` agora usa `bkr_prop_coke_pallet_01a` (prop avulso com colisão) mantendo `cs1_11b_bridge_sml` de fallback; receita intacta.
- **Revisão dos crafts (modelos testados).** Receitas conferidas item a item (ponte/cerca/arame = spec); `Cerca` nova (`BUILD_SANDYFENCE`, `sc1_00d_fencedoor`, 3x Metal + 15x Pregos + 10x Sucata, só bancada) separada do `Portão de cerca`; `Cerca` de madeira agora usa `prop_fncwood_01a`; escada usa `prop_air_stair_01`; `prop_gate_01`/`prop_fnc_wood_01`/`prop_stairs_01` removidos (não existem no jogo).
- **Prompt do portão + física durante o deslize.** Perto de porta/portão aparece `E Abrir/Fechar <nome>` (ou `Abrindo...`/`Fechando...`); a colisão só libera após metade do curso — sem atravessar o portão fechado. Toggle e fim do deslize registrados no log.

- **Recursos Pregos e Arame farpado.** Novos itens `Nails`/`BarbedWire` (labels PT, pesos 0.05/0.6kg): loot em `[Loot.Store]` (14/8), `[Loot.Vehicle]` (8) e `[Loot.Corpse]` (6), venda no `[Trader]` (2/4 ouro) e atalhos no menu debug de itens.
- **Novas peças construtíveis (só bancada).** `BUILD_WOODENBRIDGE` (Ponte de madeira, `cs1_11b_bridge_sml`: 15x Tábua + 50x Pregos + 10x Corda), `BUILD_FENCEGATE` (Portão de cerca com trava, `sc1_00d_fencedoor`: 3x Metal + 15x Pregos + 10x Sucata) e `BUILD_WIREFENCE` (Cerca de arame, `prop_fnclink_02gate5`: 10x Metal + 2x Arame farpado + 15x Pregos).

### Changed

- **Portão de ferro refeito.** `BUILD_IRONGATE` passa a usar `prop_gate_prison_01` (com `prop_gate_01` de fallback) e nova receita de bancada (5x Metal + 20x Pregos + 15x Sucata).
- **Blip do abrigo: casinha verde-limão.** `Safehouse` (40) + `Green` (2) no lugar de `Standard` amarelo.
- **Diagnóstico de prop indisponível.** `ModelAvailable` loga `valid/loaded` por candidato e o aviso mostra o modelo (`Modelo indisponivel! (prop)`); falha total também vai ao log com a lista de candidatos.

## [0.12.4] - 2026-09-11

### Added

- **Evento Saqueadores de base.** Esquadrão Merryweather (4, MK2) no INSURGENT parte do Camp Altruist e invade a base; base persistente com 8 de guarnição + caixas militar/médica com restock; `event raiders`; chaves `Raiders*`.
- **Evento Comercios Abandonados.** 40 lojas (mercados, adegas, Ammu-Nation, roupas, barbeiros) com portas trancadas (gazua com 50%), loot por tipo, blip a 100m e zumbis por perto; item `LOCKPICK` (craft básico + loot); seções `[Shop.*]`.

### Fixed

- **Blackout no menu F10 sincronizado e com faróis/sirenes sem crash.** `BlackoutPolicy.ToNativeState(true)` passa `false` para `SET_ARTIFICIAL_LIGHTS_STATE` (desliga a iluminação da cidade ao marcar a opção em F10) e `ToVehicleExemptState(true)` passa `false` para `SET_ARTIFICIAL_LIGHTS_STATE_AFFECTS_VEHICLES` (`0xE2B187C0939B3D32`), declarando que veículos são isentos do blackout e prevenindo o crash de conflito gráfico ao ligar faróis ou sirenes.
- **Airdrop com patrulha defensiva, caixa visível, fumaça vermelha, flare e queda em terreno acessível.** `SurvivorManager.Spawn`, `SpawnCrate`, `SpawnChute`, `SpawnPed` e `SpawnVehicle` aguardam o carregamento de modelo com yield loop, garantindo que guardas militares e hostis apareçam para defender a caixa; `WorldGeometry.TryGetOutdoorGround` valida raio para proibir quedas em telhados ou interiores inacessíveis; `SET_ENTITY_LOD_DIST(1000)` e alinhamento no solo com congelamento garantem a visibilidade da caixa a longa distância.
- **Trens parados.** `SET_RANDOM_TRAINS(false)` + `DELETE_ALL_TRAINS` no lugar do `SET_TRAIN_SPEED(0)` por tick (que brigava com a IA: solavancos + buzina constante); restaura no shutdown.
- **Sem pop à vista.** Limpezas (trânsito, sobras da infecção, despawn distante) pulam entidades visíveis; deleção só fora da tela.
- **Sem socorro.** Dispatch de emergência (polícia/bombeiro/ambulância) bloqueado: mortes não atraem mais sirenes; restaura no shutdown.
- **Baú guarda armas de verdade.** `TryParseWeaponHash` ignorava o prefixo `WEAPON_` (todo depósito/devolução falhava silencioso); botão Arma redundante removido do painel; ícones por arma (`assets/weapons/`).

## [0.12.3] - 2026-09-11

### Fixed

- **Bau: setas alcançam as 2 colunas e foco não pula.** `←/→` anda na fileira e cruza de lado na borda (mesma fileira); guardar/retirar mantém foco e cursor visível (página segue o cursor).

## [0.12.2] - 2026-09-11

### Changed

- **Bau em grade igual ao inventario.** Cada lado virou mini-grade 2x3 com icones (nome + xN), paginação automática ao descer/subir mantendo a coluna (reusa `GridNav.MoveVertical`); `PgUp/PgDn` removidos do bau (bancada mantém). Foco, quantidades e transferência intactos; scroll manual antigo (`ChestScroll`, painel de altura variável) removido.

## [0.12.1] - 2026-09-11

### Fixed

- **Bau sem quebrar na tela.** Painel com altura fixa (`MenuGeometry.FitRows`), janela de scroll por coluna que segue o cursor (`ChestScroll` puro), `PgUp/PgDn` pagina, nomes truncados em 22 chars e `+N` quando há mais abaixo. Lógica de depósito/saque intacta.

## [0.12.0] - 2026-09-11

### Added

- **Menu da barraca em grade 3x2.** Principal com icones (sono, bau, bancada, upgrade, tenda, arma — 3 novos CC BY) + detalhe contextual (cura/save, cap do bau, receitas, custo have/need do upgrade, etc.) e subtitulo `Nv X/4 | Bau Y/cap`. `Select()` intacto.

## [0.11.2] - 2026-09-11

### Added

- **Icones nas skills e conquistas.** 18 PNGs game-icons.net (CC BY 3.0) em `assets/hud/items/`; celulas das grades Skills 3x2 e Achievements 6x2 mostram o icone no topo (`SkillLabels.IconFile`, `AchievementDef.Icon`, distintos e testados).

## [0.11.1] - 2026-09-11

### Fixed

- **Icones dentro do slot.** `ItemIconCache` agora posiciona + `Draw()` sem args (o `Draw(size)` deslocava para baixo-direita). Vale para mochila, craft e bancada.
- **Auto-pagina ao descer.** Sair da última fileira vira a página caindo na mesma coluna (e subir volta); trava nas extremidades. Regra pura `GridNav.MoveVertical` + `InventoryView.SetPage` testadas.

## [0.11.0] - 2026-09-11

### Added

- **Icones dos itens no inventario.** 61 PNGs game-icons.net (CC BY 3.0) em `assets/hud/items/`; celulas da mochila, craft e bancada mostram o icone no topo com nome + `xN` na base (texto como fallback). Cache `ItemIconCache` (1 load por arquivo) e regra pura `ItemIcons.Resolve` testada.

## [0.10.3] - 2026-09-11

### Added

- **Persistência com integridade (Phase 9).** Toda escrita preserva `.bak` rotativo; load com fallback principal → backup + aviso → padrões; versão futura recusada com segurança; `SaveMigration` normaliza saves legados sem `SaveVersion=`.
- **Arsenal no save.** Seção `[Arsenal]` (`ARMA=munição`) em `extinction_save.ini`: snapshot a cada 30s/shutdown, restore no primeiro tick; parse valida `WEAPON_*`.
- **Phase 10 Polish.** `[Loop]` do ini passa a valer; HUDs com caches; `SensingRange` 120→90m; sons vanilla (`[Audio]`, navegação, compra, craft, loot, level-up, morte); anims best-effort do player (`[Anims]`) + clips por tipo; economia rebalanceada (ouro, preços, loot mín 1, teto do diretor, dificuldade 0.06/0.6).
- **GPS = Mapa + coordenadas.** Item `GPS` libera o radar como o `Mapa` e mostra `X Y Z | Zona [Threat] H` sobre o minimapa; barras vanilla do minimapa ocultas via scaleform (`[Hud] HideVanillaBars`).
- **Safe estéril configurável.** `[SafeArea] TentRadius` (padrão 100m): sem spawn/conversão dentro, supressão mantida, zumbi atual continua caçando.
- **Menus no veículo + exclusivos.** F10/mochila/mercador/abrigo abrem no carro; abrir um fecha os outros; radar só com Mapa/GPS.
- **Drop e heli refeitos.** Titan flyby com som, física de queda + fumaça ptfx, guardas hostis armados, loot único, flare no chão, caixa `ch_prop` + X de morte no heli, loadout hostil aleatório, `prop_mil_crate_01` militar, blips progressivos, zona hostil e timer.
- **Saque justo.** Fonte esgota por uso (sem farm de `E`), teto não consome, cooldowns à prova de wrap, spots com nome único, rescue paga perto, mercador paginado.
- **Zumbis revisados (4 fases).** Teto em todo caminho, só vivos no cap, despawn com visibilidade real, LOS no peito, alvo validado, feed com timeout, tackle com dano e mordida, `TargetSelector`/`SpawnPipeline` extraídos, clips e garra vanilla.
- **Mundo vivo.** Caça (`[HuntSpot.*]`, esfola com faca), prateleiras esgotáveis, sono com tempo/risco, reparo ritual, perfil apocalipse, blacklist `[NoSpawn.*]`, baú de armas, tuner persistido.
- **Seguidores táticos.** Ordens (`E` + 1-4, `G` em massa), `Hold`, dar/tomar arma pelo menu Party (F10), entram/saem do veículo, recrutamento fora de combate, esquadrão motorizado hostil.
- **Craft e comida.** Garrafa d'água, bandagem que cura, armas craftáveis (Faca/Molotov/Lanterna), `WeaponNames` centralizado (fix do parse `WEAPON_` que zerava loot/loja/craft de armas).
- **Respawn e toasts.** Revive instantâneo sem hospital, reload sem queda (skip <2m), avisos no canto superior esquerdo (`[Notify]`).

## [0.10.2] - 2026-09-11

### Changed

- **F10 com banner Extinction.** Cabeçalho do menu passa de `SISTEMA` para `Extinction`.

## [0.10.1] - 2026-09-11

### Fixed

- **Blackout invertido no F10.** Handlers alternavam o estado em vez de seguir o checkbox; agora aplicam o valor do próprio checkbox (idempotente) e sincronizam no init.

### Added

- **Save das configs do F10.** Infecção global e blackout persistem em `extinction_system.ini` (`[System]`, salvo a cada toggle); no load o sidecar sobrescreve o default. Regra pura `SystemMenuSave` testada.

## [0.9.4] - 2026-09-09

### Changed

- **M fiel só em F9, F10 e Tenda.** Mochila (4 abas), trader, baú e bancada voltam ao painel centralizado neon; F9, F10 e o menu principal do abrigo mantêm o top-left. Filete, seleção em barra e dicas iguais em todos.

## [0.9.3] - 2026-09-09

### Changed

- **Menus top-left estilo M vanilla.** Todos os painéis dockados no canto superior esquerdo (`MenuGeometry.PanelTopLeft`, 20/120 × Scale, mesmos tamanhos); linha selecionada ganha barra de destaque full-width (`MenuChrome.DrawRowHighlight`); F11 admin entra na identidade junto (painel + filete + dicas). Navegação e lógica intactas (419 testes).

## [0.9.2] - 2026-09-09

### Changed

- **Menu F10 na identidade.** Painel centralizado com filete neon, subtítulo com infecção ON/OFF e rodapé de dicas; seleção no accent. Fluidez: `Backspace` fecha, `PgUp/PgDn` pula 3 linhas, fecha em veículo (igual mochila). Lógica (toggles, garagem, status) intacta.

## [0.9.1] - 2026-09-09

### Added

- **Faixa de rank na aba Skills.** Entre grade e detalhe: ícone do nível atual + barra de XP (`Nv X • into/needed XP`) + ícone do próximo nível (some no máximo). Regra pura `ProgressionPolicy.GetLevelProgress` testada (354 → 356 testes).

## [0.9.0] - 2026-09-09

### Added

- **Abas Skills (K) e Achievements (L).** Inventario ganha 2 abas em grade na identidade: Skills 3x2 (nome + pts/max, detalhe com efeito + bonus atual + custo, `Enter` gasta ponto) e Achievements 6x2 (`[x]`/`[ ]` + detalhe com descricao e status). `K`/`L` globais abrem a mochila já na aba; `C` cicla as 4 abas; `U` legado faz o mesmo que `K`. Painel cinza do `ProgressionHud` removido (rank bar continua). (335 → 354 testes).

## [0.8.7] - 2026-09-09

### Changed

- **Bancada igual ao craft.** Modo Bancada em grade 5x2 com detalhe have/need (`Nome have/need` + `FABRICAVEL`/`FALTA MATERIAL`); `←/→` movem entre colunas, `PgUp/PgDn` pagina. `InventoryLabels.Short` compartilhado com a mochila (334 → 335 testes).

## [0.8.6] - 2026-09-09

### Added

- **Craft em grade igual a mochila.** Aba Fabricar usa o mesmo painel 800x480, grade 5x2 e navegacao (`GridNav`); a receita selecionada mostra abaixo o detalhe have/need por ingrediente (`Nome have/need`, verde = ok, vermelho = falta) + status `FABRICAVEL`/`FALTA MATERIAL`. Regra pura `CraftingPolicy.IngredientStatus` + celulas com topo livre para futuros icones de item (334 testes).

## [0.8.5] - 2026-09-08

### Removed

- **Aba Lista antiga da mochila.** Só restam Grade (nova mochila) e Fabricar (nova identidade); `C` alterna entre as duas. Método morto `ToggleCraft` removido.

## [0.8.4] - 2026-09-08

### Changed

- **Aba Fabricar na identidade `Extinction.UI`.** Painel centralizado com filete neon, páginas no subtítulo e dicas no rodapé; receita selecionável no accent, sem material no muted. Receitas e teclas intactas.

## [0.8.3] - 2026-09-08

### Changed

- **Abrigo na identidade `Extinction.UI`.** Principal/baú/bancada em painel centralizado com filete neon, títulos no accent e dicas no rodapé; seleção na cor do accent. Lógica do baú, teclas e paginação intactas.

## [0.8.2] - 2026-09-08

### Changed

- **Loja do trader na identidade `Extinction.UI`.** Painel centralizado com filete neon, título `MERCADOR`, ouro no subtítulo e dicas no rodapé; seleção na cor do accent. Comportamento, teclas e ofertas intactos (abrigo fica para depois do fix do baú).

## [0.8.1] - 2026-09-08

### Fixed

- **Setas `←/→` na grade movem o cursor entre colunas** (antes paginavam e impediam alcançar as outras colunas), com trava na borda da linha via `GridNav` puro; paginação da grade foi para `PgUp/PgDn` (lista/craft continuam com `←/→`). (329 → 333 testes).

## [0.8.0] - 2026-09-08

### Added

- **Mochila em grade (aba principal).** `InventoryHud` abre na grade 5x3 com a identidade `Extinction.UI` (painel + filete neon + `PESO: x/y kg` + mini-barra, vermelha no overload); setas movem por linha, `←/→` pagina, `Enter` usa, `C` cicla Grade→Lista→Fabricar. Peso informativo via `InventoryWeight` puro (30kg + bônus da mochila; nada bloqueia loot). `[Loot]` ganha GridCols/GridRows (324 → 329 testes).

## [0.7.3] - 2026-09-08

### Added

- **Fundação `Extinction.UI` (identidade mochila).** `MenuTheme` puro (fundo quase-preto, accent neon `#00FF66`, slots; `[Menu]` com AccentR/G/B, BgOpacity, SlotOpacity, Scale) + `MenuGeometry` pura (painel centralizado 1280x720, grade row-major) + adapters `MenuChrome` (fundo + filete + título + subtítulo + rodapé) e `SlotGrid` (slots + destaque de seleção), tudo best-effort. Base para unificar mochila/trader/abrigo; sem mudança de comportamento (316 → 324 testes).

## [Lançado em 0.3.2–0.10.3] — notas consolidadas das Phases 3–8 (conteúdo já em release, sem seção própria na época)

### Added

- **Engineering = desconto de craft.** −3%/ponto até −50% (mín 1 por ingrediente), aplicado na bancada, aba `C` e munição; cores da UI respeitam o desconto.
- **Phase 8 — Progression.** XP diferenciado por tipo, níveis com pontos manuais em 6 skills (UI `U`), patente `rank_<nível>.png`, 12 conquistas com toast, dificuldade com teto alimentando diretor/densidade, anti-farm (debug/idade/proximidade), save versionado, comandos `xp/skill/addexp/achievements` (334 → 352 testes).
- **HUD otimizado.** Fileira de 5 (`HP FOOD WATER BLOOD FATIGUE`, sangue entre water e fatigue); badges de bleed/infecção flutuam acima do HP em 20px (310 → 311 testes).
- **Sistema de sangue.** Vital `Blood` 100: stacks drenam sangue (`BleedDamage × stacks`), abaixo de 20% drena vida (`2/s`), abaixo de 50% trava sprint (padrão exausto); `SalineBag` (+50%) e `IronTablets` (+10%/10s por 60s, hospital/loja, trader 10/6); 7º slot no HUD com `blood.png` (304 → 310 testes); morte reseta vitais/cortes/infecção; sangue regenera 1/s parado.
- **Airdrop físico.** Supply drop agora tem caixa `exp_prop_crate_closed_bc` + fogo sinalizador ao lado; ambos somem ao saquear ou expirar.
- **Drop polido.** Entrega em estágios (aviso de aeronave → queda de 8s → impacto com barulho que atrai, shake e fumaça); 3 tiers (militar 60 / base 25 / médico 15, blip por cor, tabelas `[Loot.AirdropBase/Medical]`); blip piscando e aviso aos 60s do fim (367 → 370 testes).
- **Sinalizador do drop.** Flare arremessável (`WEAPON_FLARE`) em vez de fogo: acende no pouso e reacende a cada 25s até saquear/expirar.
- **Fix drop silencioso.** Modelo com fallback (`ex_prop_crate_closed_bc` → caixotes) + log do carregado; falha avisa e não queima cooldown; paraquedas na queda (some no pouso) + sinalizador acende no solo.
- **Fixes display + E.** Aviso da tenda não bloqueia mais o loot; receitas/loot/notificações usam nomes PT (`Barricada de madeira`, `+1 Tecido`); labels `BUILD_*` restauradas; paginação da aba Fabricar e da bancada (`←/→`, tenda/supressor estavam na pág. 2 inalcançável).
- **Construção por mira.** Fantasma segue a mira (tenda inclusa, fim do +3m fixo); scroll gira, `PgUp/PgDn` altura, `Shift` fino em tudo, arma restaurada; barricada de madeira usa `prop_fncwood_16b`; clamp de altura (313 → 314 testes).
- **Construção estilo Simple Zombies.** Fantasma nasce 3m à frente e **vira** a peça final (sem deletar/recriar — posição exata); sem mira seguidora, sem scroll, sem polling (fim do crash e da troca de arma); `R` recentraliza; passos discretos por tecla.
- **Peças sem colisão.** Mecânica da tenda para tudo: só porta/portão trancados colidem; peças novas nascem destrancadas; `keepPhysics` preserva o freeze.
- **Tudo sólido.** Tenda, bancada e peças colidem (só porta/portão destrancados atravessam); reafirmação pós-colisão + log `ghost= vs placed=` + correção de deriva >0.5m no Tick.
- **Pacote mundo/player.** Morte = respawn aleatório em terra + posição salva (volta de onde parou); item `Mapa` (sem ele, sem minimap/HP/stamina); safezone 100m na tenda + blips vermelhos nos caçadores com mapa; drop com 6 guardas + 35% bandidos e tiers rebalanceados; menu `F10` (infecção, blackout, 5 vagas de veículo, status).
- **Fixes construção.** Altura do fantasma = solo + PgUp (mira só XY, sem flutuar); roleta de armas travada no posicionamento; baú em 2 colunas (mochila esq / baú dir, `←/→` foco) com quantidade `Q` (1/5/Tudo); `Deposit/Withdraw` com quantidade (314 → 316 testes).
- **Fixes tenda/roda/baú.** Confirmar lê o transform do fantasma (peça fica onde foi posicionada) + `FREEZE` em tudo colocado; `BLOCK_WEAPON_WHEEL_THIS_FRAME` de verdade na roleta; cabeçalho do baú em 3 linhas com painel largo.
- **Fixes posicionamento.** Altura crava no solo sem PgUp; setas/Z/X/PgUp/PgDn funcionam por evento (passos fixos, `Shift` fino) além do polling; `R` alterna mira/âncora.
- **Posicionamento por uso + âncora.** `TENT/WORKBENCH/BUILD_*` usáveis no `I` abrem o fantasma; `E` nunca auto-posiciona (loot desbloqueado); `R` alterna `LIVRE`/`ANCORADO`, ajuste manual ancora; bancada no fluxo fantasma; alcance a partir do player sem tenda.
- **Fixes craft/supressor.** Supressor aceita nome com/sem `WEAPON_` + avisa instalado/incompatível; craft sem material avisa `Falta X (tem/precisa)`; barricada de ferro na aba `C` (311 → 312 testes).
- **Bancada portátil + colete + bônus soldier.** Item `Workbench` (craft: bancada em qualquer lugar, recolhe 100%); `Vest` (armor 100, trader 18); corpos Soldier rolam bônus na tabela militar (`Tent`/`Vest`); madeiras e fogueira viram básicas.
- **Tenda exigida + recursos novos.** Posicionar peças exige tenda (`Monte a tenda primeiro!`); `Tent` e `Suppressor` com receitas novas no `C` (`Rope+Canvas+CarbonFiber`, `Scrap+DuctTape+EmptyBottle`); recursos `Rope/Canvas/CarbonFiber/DuctTape/EmptyBottle` em loot/trader.
- **Lote de itens.** 16 itens (`Alcohol/Battery/Matches/Plastic/RawMeat/VehicleParts/WeaponsParts/Wood/Multivitamin/IVStartKit/IVSalineBag/Rags/PlasticExplosive/RemoteDet/PipeBomb`); `IVSalineBag` (+50 gradual), `Multivitamin` (imune 60s), `CookedMeat` (fogueira), `RawMeat` (risco), `PipeBomb` (equipa arma), `RepairKit` de `VehicleParts+Metal`; estação `Campfire` p/ cozinhar; `Plank` de `Wood`.
- **Sandblocks + Areia/Cimento/Pedra.** 5 variantes `prop_mb_sandblock_01..05` (só bancada) com suas receitas; `Sand/Stone` em corpo/veículo/militar, `Cement` em loja/militar; trader vende os 3; labels restauradas (333 → 334 testes).
- **Tábua + diagnóstico craft.** Recurso `Plank` (veículos/lojas/corpos, trader) nas receitas de madeira/caixa/fogueira/bancada; log `recipes=<n> basic=<m>` + comando `recipes` para diagnosticar a aba `C`.
- **Tipo Soldier + very drunk geral.** Novo `ZombieType.Soldier` (200HP/25dmg, 10 peds militares vanilla, `Chance=0.12`, bônus ×1.5 no Extreme); pools civis expandidos (Walker 18, Runner 10, Brute 6, Screamer 8); `move_m@drunk@verydrunk` nos 5 tipos; rebalance de chances (303 → 304 testes).
- **Itens novos.** `Suppressor` (craft/trader 25 ouro: silencia a arma atual, verificado por hash), `Backpack` (craft/trader 20 ouro: +50 mochila até +200, persiste), `DirtyWater` (loot: +30 sede com 15% infecção) + `Chlorine` (purifica na receita `PurifyWater`), barricada/porta de **madeira**; aba Fabricar (`C` na mochila) com receitas básicas; trader vende materiais (294 → 303 testes).
- **Phase 7 — modo construção estilo Simple Zombies.** 9 peças craftáveis (`BUILD_*`: parede, barricada, escada, porta, portão/cerca/grade de ferro, caixa de armas, fogueira): `E` posiciona com fantasma, setas movem, `Z/X` giram (`Shift` = fino), `Enter` confirma, `E` recolhe com 50%, `Backspace` cancela, `Shift+E` edita porta/portão (trava = colisão); limite `5×nível`, zumbis não spawnam perto das peças, tudo em `extinction_shelter.ini` (290 → 294 testes).
- **Phase 7 — Shelter.** Item `Tent` (loot militar + craft `6 Cloth+4 Scrap`): `E` monta o abrigo onde o player está (blip amarelo, `extinction_shelter.ini`); painel com dormir (cura total, salva, sem relógio), baú separado com cap por nível, bancada com `[Recipe.*]` (Bandage/Antibiotic/CannedFood/WaterBottle/Medkit/Ammo9mm/Tent), upgrades 1-4 Fortified, recolher devolve a tenda. Materiais `Cloth/Scrap/Metal` + `Medkit` (full HP + limpa bleed) em loot/trader; surtos evitam o abrigo (`25m × nível`).
- **Morfina.** Item `Morphine` cura 30% do HP (`[Survival] MorphineHealPercent`): saqueável (hospital/militar/corpos), comprável (15 ouro), usável na mochila (`I`) ou comando `morphine`; regen Safe reduzida −30% (`HealPerSec` 2.0 → 1.4).
- **Phase 6 — Survivors.** NPCs com facções (`Friendly/Neutral/Hostile`, tipos Civilian/Medic/Police/Military/Bandit/Trader via `[Survivor.*]`), grupos `EXT_SURVIVORS`/`EXT_BANDITS`, spawn por `SurvivorChance` da zona, `E` recruta/dispensa (máx 8 seguidores, fogem com HP baixo), `E` no trader abre loja em ouro (`[Trader]`), evento `rescue` com recompensa, ouro saqueável em corpos/veículos, seguidores persistem no reload (277 → 284 testes).
- **Phase 5 — safe areas, dynamic density, world events.** `Threat=Safe` agora vale: sem conversão/spawn de horda, dissolve hordas (`reason=safe-zone`), regen de HP fora de combate (`[SafeArea] HealPerSec/CombatGraceMs`), banner ao entrar/sair. `DensityPolicy`: população e conversão escalam por `ZombieDensity`, chance de horda = max(diretor, zona), Runner/Brute ×1.5 no Extreme. `EventManager`: supply drop (blip de rota), surto local, comboio militar, helicóptero (ruído atrai hordas), saqueadores (roubam spots); `[Events]` configurável + comando `event <nome>` (259 → 277 testes).
- **Phase 4 — Loot.** Saque com tecla `E` perto de corpos, veículos vazios (1x cada) e pontos fixos `[LootSpot.*]` (loja/hospital/militar) com cooldown. Tabelas `[Loot.Corpse/Vehicle/Store/Hospital/Military]` por peso, `LootMultiplier` da zona escala rolagens, todas as armas do GTA via hash (`WEAPON_*` dá arma + balas, `AMMO:*` balas soltas). `Inventory` por contadores (migra `Bandage`/`Antibiotic`; `eat/drink` consomem do inventário); comando `inv`, prompt na tela, `[Loot.Ammo]` configurável (250 → 254 testes).

- **Phase 3 (0.3.2) — sangramento e infecção do player.** Mordida de zumbi (`PlayerBitten` hook em `MaybeBiteTurn`) pode conceder sangramento (rate por golpe, stacks multiplicam o dano: `base × stacks`, expiram independente) e infecção em estágios (`Exposed → Incubating → Symptomatic → Critical`) com imunidade rara rolada uma vez na primeira mordida. `Critical` = dano pesado contínuo + sem correr (`CriticalBlocksSprint`). Itens médicos temporários `Bandage` (remove 2 stacks) e `Antibiotic` (regride 1 estágio) com contadores + comandos `bandage`/`antibiotic` (ponte para o loot da Phase 4 via `AddMedical`); `cure` limpa tudo. HUD ganha 2 slots (`bleed.png`/`infection.png` opcionais com fallback em texto: `2x` p/ stacks, cor por gravidade p/ infecção). Tudo configurável em `[Survival]` (249 testes).

### Base histórica (Phases 0–1, sem versão marcada)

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

## [0.7.2] - 2026-09-07

### Fixed

- **HUD moved to bottom-right, bars removed.** New default layout `IconOnlyRight` places 4 icons (HP/Food/Water/Fatigue) horizontally in the bottom-right corner with percentage text underneath. No bars drawn. Icon size 32px × `IconScale`, gap 6px, margin 20px right / 40px bottom (adjustable via `OffsetX/Y`).
- **Critical blink:** percentage text flashes red when <25% via `ShouldBlink`.
- **Config simplified:** single `Layout` key (`IconOnlyRight` | `HorizontalCenter` | `VerticalLeft`), removed `VerticalLayout`/`CompactMode`. `IconMode` (`Percent`/`DayZ`/`None`) still works.

### Added

- `IconTint(fraction)` in `HudPolicy` for DayZ-style green/yellow/red tint by fraction.
- `HudLayout` now takes `layout` string enum instead of boolean flags.

## [0.7.0] - 2026-09-07

### Added

- **HUD icons (CC0 + native).** Four survival bars (HP, Food, Water, Fatigue) now show an icon to the left. Icons sourced from game-icons.net (Lorc/Delapouite/Skoll, CC BY 3.0) as white transparent PNGs (`assets/hud/hp.png`, `food.png`, `water.png`, `fatigue.png`) with attribution in `ATTRIBUTION.txt`. Config `[Hud] Icons=true/false`, `IconScale` multiplier; fallback to text-only if PNGs missing. Deployed via `CopyToScripts` to `scripts\assets\hud\`. Zero per-frame allocations — sprites built once in `Initialize()`.

## [0.5.2] - 2026-09-07

### Changed

- **Fadiga vanilla + configurável.** `FatigueMode=Native` (padrão, espelha `RemainingSprintStamina` → `Fatigue=100−stamina`, HUD vanilla), `Custom` preserva drenos antigos. `StaminaRegenBoost` (regen extra quando bem) e `SprintLockedWhenExhausted` (`SET_PLAYER_SPRINT`) configuráveis; `Shutdown` restaura sprint. Puro `SurvivalPolicy.ResolveFatigue` testado; adapter SHVDN resiliente com fallback `Game.Player` → native `PLAYER_ID`/`GET_PLAYER_SPRINT_STAMINA_REMAINING` e `Shutdown` seguro.

## [0.5.1] - 2026-09-07

### Fixed

- **Hordes dissolved within ~11s.** Real cause: `MinMembers=6` killed any horde after early losses (vehicle hits / fall damage; `dead` up to 11/29). Changed defaults to `MinMembers=3` + 60s grace (`DispersalGraceMs`) before member-based dissolve — pure `HordeConfig`/`HordeLogic`, config `[Horde]`. Reasoned logs: `dispersed (reason=...)` and distance case.

### Changed

- **Runners can now catch you.** `Runner ChaseSpeed` 3.1 → 5.0 m/s, `[Zombie] AttackRange` 1.6 → 2.2 m. Shamblers still slow.
- **Hordes intercept vehicles.** `MigrationSpeed` 2 → 3.5 m/s + chase the predicted player position (velocity ×2s) so hordes close on a car.
- **Cleaner logs.** `Total infection cleared` demoted INFO → Debug.

### Added

- Horde grace/velocity tests (`HordeLogic: grace respected`) (197 → 199).

## [0.5.0] - 2026-09-07

### Added

- **Phase 5 — World Zones.** Los Santos divided into threat zones (`Safe/Low/Medium/High/Extreme`) via `[Zone.<Name>]` (`Center=x,y,z`, `Radius`, `Threat`, `ZombieDensity`, `LootMultiplier`, `HordeChance`, `SurvivorChance`). Pure `Zone`/`ZonePolicy` (`ResolveCurrentZone`, `Contains`, `TryParseCenter`, threat-priority resolver) + `ZoneManager` (`Regular` tick, zone transitions logged, `Wilderness` fallback). Debug overlay shows `Zone: Name (Threat)`, commands `zone`/`zones`, config-driven with 4 example zones. Tests `ZonePolicyTests`.
- **Multi-target hunting (Simple Zombies-style).** Zombies now scan for the nearest hated ped (`[Zombie] SensingRange=120`, throttled per zombie by `TargetScanIntervalMs` with id jitter) instead of only sensing the player: civilians flee, cops fight back (mutual hate with `CIVMALE`/`CIVFEMALE`/`COP` groups), the dead player is dropped so zombies wander instead of guarding a corpse, and dead civilians are fed on (looping feed anim, `[Zombie] FeedAnimDict/FeedAnimName`).
- **Bite-to-turn** (`[Infection] BiteTurnEnabled/BiteTurnThreshold=0.25`): a swing that leaves an on-foot civilian at/below the threshold turns it via `ConvertPed`. Never the player, mission peds or drivers; pure `InfectionPolicy.ShouldBiteTurn` with unit tests.
- **Runner jump attack** (`[Type.Runner] JumpAttackChance=0.3`): tackles the victim with a jump + 2s ragdoll instead of a punch swing.
- **Runner hunt audio** (`[Type.Runner] PlayAudio=true`): pain groan + facial anim while chasing, throttled ~5s.

### Fixed

- **Zombies stopped attacking the player.** The multi-target scanner required a `Hate` relationship that was bound against group 0 when the player did not exist yet at init, so no prey ever qualified. The player is now unconditional prey while alive (pure `ZombieTargeting` rule, unit-tested), the relationship setup retries until the player exists and logs the bound group hashes, and empty scans log a diagnostic at Debug.
- Movement clip sets are re-applied on AI state changes (the game drops them across combat tasks), so zombies no longer silently lose their limp mid-fight.
- `GTA.World` calls qualified explicitly: the new `Extinction.World` (zones) namespace hijacked unqualified `World.*` references and broke the build.

## [0.4.1] - 2026-09-07

### Fixed

- **Spawns collapsed onto a single ped variant.** `SplitModels` never trimmed ini lists, so every model after the first hashed with a leading space, failed `IsInCdImage` and fell through to `PedModels[0]`. Lists are now trimmed (pure, unit-tested with `PedModelListIsTrimmed`).

### Changed

- Type chances flattened for visible variety: Walker 0.35 / Runner 0.3 / Brute 0.2 / Screamer 0.15.

### Added

- **Blood wounds on every zombie.** `ApplyPedSetup` (spawns and conversions) applies `BigHitByVehicle` + `Explosion_Med` damage packs with zero damage (visual only, best-effort), and faces are now randomized per zombie instead of a fixed head blend. Unit tests (169 → 170).

## [0.4.0] - 2026-09-07

### Added

- **Total-infection world mode** (`[Infection] TotalInfection`, default `true`): the Simple Zombies "infection mode" apocalypse — every frame zeroes ped/scenario/vehicle/random/parked densities and caps the wanted level, while a throttled pass (`CleanupRadius`/`CleanupIntervalMs`) clears nearby cops (`CLEAR_AREA_OF_COPS` + no random cop spawns) and deletes civilian-driven traffic (parked cars stay as wrecks, plane pilots are killed, trains are stopped). Mission-critical peds and the player's vehicle are preserved. Leftover on-foot civilians that sweeps do not convert are removed, so the world holds only the infected; seeding keeps the population at `MaxGlobal`. Restores `MaxWantedLevel=5` + random cops on shutdown. Pure rules in `InfectionPolicy` (`EffectivePedDensity`, `ShouldDeleteTrafficVehicle`, `ShouldClearCops`, `ShouldDeleteSurvivor`) with unit tests (161 → 169).

### Fixed

- **Zombies climbed ladders and scaled walls.** `ZombieManager.ApplyPedSetup` (covers spawns and conversions) now disables ladder/climbover pathing (`SET_PED_PATH_CAN_USE_LADDERS` / `SET_PED_PATH_CAN_USE_CLIMBOVERS`), off by default via `[Zombie] AllowClimbing=false`.

## [0.3.0] - 2026-09-07

### Added

- **Phase 3 — Survival (0.3.0 vitais):** fome/sede/fadiga com drenos por segundo, dano ao zerar, fadiga sobe correndo/sprintando e recupera parado. Tudo puro/testável (`SurvivalStats`, `SurvivalPolicy`, `SurvivalConfig`) + `SurvivalManager` (`Regular` 1s, `APPLY_DAMAGE_TO_PED`) com damage cap. Config externa completa em `[Survival]` + overlay `H/T/F` no `F9` e comandos `/extinction survival|eat|drink|heal|cure` (sem loot até Phase 4). Testes `SurvivalPolicyTests`/`SurvivalStatsTests` (149 → 161).

## [0.2.5] - 2026-09-07

### Changed

- Shamblers (Walker/Screamer) now shamble with `move_injured_generic` (mancar arrastado) instead of `move_m@drunk@verydrunk`; baseline `ZombieTypeConfig` also `move_injured_generic`. Runner keeps `move_m@quick`, Brute keeps `move_m@drunk@slow` as requested. Configurable per-type via `[Zombie]`/`[Type.*] MovementClipSet` (ini + `F4 → reloadscripts`).
- Attack swing is now a single global config in `[Zombie]` (`AttackAnimDict`/`AttackAnimName`, defaults `melee@unarmed@streamed_core`/`heavy_punch_a`, fail-safe keeps damage). `ZombieEntity` stores the pair (set in `ZombieManager.SpawnInstance`/`ConvertPed`); vanilla candidates to try: `melee@unarmed@streamed_variations`, `melee@unarmed@streamed_core:heavy_punch_a|heavy_punch_b|punch_a` — validate in-game (missing dict skips anim but keeps damage).

### Fixed

- `TryApplyClipSet` now logs `Applied movement clip set X to zombie Y.` at `Debug` on success so the active clipset per zombie is visible in `logs/extinction.log`.

## [0.2.4] - 2026-09-07

### Fixed

- **CRITICAL: `GameLoop` starved every timed system after the first per frequency.** The loop kept one timestamp per `TickFrequency` (`Slow`, `Regular`, …) and every system of that frequency shared it; the first system to tick in a frame reset the clock and the rest always saw "0ms elapsed" — so `ZombieManager` (`Slow`, behind `NoiseManager`) and `HordeManager` (`Regular`, behind `DebugManager`) **never ticked**. Fix: `GameLoop` now keeps one timestamp per system instance. Regression tests added: two `Slow` systems both tick, different frequencies stay independent.
- **Converted zombies stayed frozen.** Fixed above — the zombie FSM and task layer only run inside `ZombieManager.Tick`, which was starved. Phase 1 worked because there was no `NoiseManager` to starve `Slow`.
- **Chase throttle measured the wrong thing.** `RetaskChase` compared zombie→player distance to the threshold instead of how far the target drifted since the last order, so the throttle almost never fired. Now it stores the last ordered target and compares `nowTarget.DistanceTo(lastTarget)`.
- **Attacking re-issued combat mid-swing.** `RetaskCombat` sent `ClearTasks + TASK_COMBAT_PED` every 1.5s while attacking, cutting the punch anim/damage window. Removed the periodic retask — combat is now issued on entering `Attacking` and restored after each `CompleteAttack` (`_appliedTaskState = -1`).

### Changed

- Version bumped to `0.2.4` (csproj, `ModInfo`, `[General] Version=/comment`).
- Unit tests: `GameLoopTests.TwoTimedSystemsWithSameFrequencyBothTick`, `SystemsWithDifferentFrequenciesTickIndependently` (147 → 149 tests).

## [0.2.3] - 2026-09-07

### Fixed

- **Zombies did not attack.** A chasing zombie re-issued
  `TASK_FOLLOW_NAV_MESH_TO_COORD` on every tick (250ms), which thrashes GTA ped
  tasks and makes the zombie stall — so it never closed the gap to
  `AttackRange`. Chasing now re-paths only when the target drifts
  `[Zombie] ChaseRetaskDistance` meters or `ChaseRetaskIntervalMs` ms elapsed
  (pure `ChaseRetaskPolicy`, throttled re-issue ~1.5s).
- **Attacks were cosmetic.** `Attacking` only stood still + played a punch anim
  + applied damage. Now the zombie enters real melee combat via
  `TASK_COMBAT_PED` (`FocusCombat`), re-issued every ~1.5s to survive stumbles;
  the `APPLY_DAMAGE_TO_PED` swing stays as a guaranteed fallback on cooldown.
- Peds the mod owns (converted civilians and spawns) are now marked
  `IsPersistent`, so the game's ped management cannot delete them mid-chase;
  conversion setup is best-effort (a cosmetic failure no longer drops the turn).

### Added

- **Seeding fallback for sparse worlds.** When an infection sweep finds no
  civilian ped to convert (remote/low-density areas), the infection plants
  fresh zombies through the spawn ring so the world is never stuck empty
  (`[Infection] SeedEnabled / SeedIntervalMs / SeedBatchSize`), governed by the
  pure `InfectionSeedPolicy`.
- **Ambient density boost** `[Infection] PedDensityMultiplier` (default 1.5):
  `SET_PED_DENSITY_MULTIPLIER_THIS_FRAME` + scenario multiplier every frame, so
  conversion sweeps have more victims; 1.0/less leaves density untouched.
  `InfectionManager` now runs `EveryFrame` (density) with the sweep still
  cadence-gated by `IntervalMs`.
- **Diagnosable logs.** Every sweep logs screened/candidates/budget/converted;
  seed events log at Info; a throttled `Zombie telemetry` histogram
  (idle/investigating/chasing/attacking/searching/dead + avg distance) prints
  every 20s so state-machine stalls are visible in `logs/extinction.log`.

### Changed

- Version bumped to `0.2.3` (csproj, `ModInfo`, `[General] Version=/comment`).
- New `[Zombie]` keys `ChaseRetaskDistance`, `ChaseRetaskIntervalMs`.
- Unit tests: `InfectionSeedPolicyTests`, `ChaseRetaskPolicyTests`
  (134 → 147 tests).

## [0.2.2] - 2026-09-07

### Added

- **World infection** (`[Infection]`), the Simple Zombies-style core of Phase 2:
  instead of always spawning brand-new zombie peds, the mod now **converts
  existing civilian peds** around the player into zombies in place. Converted
  peds keep their model but are handed to the zombie relationship group, their
  scripted tasks are cleared, and the zombie FSM takes over (chase/attack).
  - `InfectionManager` (`IGameSystem`, Slow): periodically screens peds via
    `World.GetNearbyPeds`, skips the player, dead/vehicular and mission-critical
    peds, and converts a rolling budget per sweep.
  - `InfectionPolicy` (pure/testable): conversion budget = min(per-tick cap,
    fraction of screened pool, global headroom); eligibility band + per-candidate
    chance roll.
  - `ZombieManager.ConvertPed(Ped)` performs the in-place conversion and tracks
    converted handles (`IsPedConverted`) so nothing double-converts.
  - Infection **replaces the population gate**: while enabled,
    `ZombieManager.TargetPopulation` is the hard `MaxGlobal` cap, not the
    day/night director target, so the converted world decides density.
  - Legacy ambient spawner is off by default (`[Population] AmbientSpawnEnabled=
    false`); `F6`/`F7` hotkeys and hordes still spawn peds directly.
- `global.json` pins the SDK to `9.0.308` (`.NET 10` SDKs currently break the
  SourceLink import for this repo).

### Fixed

- Zombies could still stand frozen because the one-shot idle wander task was
  only issued once (on entering `Idle`). `ZombieEntity` now re-issues the
  wander periodically (~6s) so idle zombies keep milling around.
- Zombies beyond `AcquisitionDistance` but within `VisionDistance` required an
  unobstructed line of sight to aggro, so urban zombies behind buildings (~70–90m)
  never pursued. Acquisition is now proximity-only inside the vision envelope
  (`ZombieSight` ignores geometry), and the hot per-tick LOS raycast was removed
  from perception (it remains for spawn placement).

### Changed

- Version bumped to `0.2.2` (csproj, `ModInfo`, `[General] Version=/comment`).
- New config section `[Infection]` (`Enabled`, `Radius`, `IntervalMs`,
  `ChancePerCandidate`, `MaxConvertsPerTick`, `MinSpawnDistance`,
  `MaxConvertFraction`); `[Population]` gains `AmbientSpawnEnabled`.

## [0.2.1] - 2026-09-07

### Fixed

- Zombies spawned by `F6` or ambient spawns could stand completely still and
  never pursue the player. Perception now uses an aggressive acquisition model
  (`ZombieSight`): a zombie within `AcquisitionDistance` (70m by default)
  acquires the player even without line of sight; beyond that a clear sight line
  is needed up to `VisionDistance` (90m). Idle zombies now wander instead of
  standing frozen.
- Ambient spawning effectively only worked via the `F6` hotkey. Spawning no
  longer rejects **every** candidate when the player has a wide view: it still
  prefers hidden spots, but falls back to in-view candidates so open areas are
  populated. The spawn ring is closer (25–90m) so zombies land within reach of
  the acquisition model, and the ground probe (rejecting `Z=0`/implausible
  drops, `WorldGeometry`) stops zombies planting underground.
- `F7` reported "horde queued" but no members appeared. Horde spawn is now
  unblocked from the ambient pipeline (`ProcessSpawnWork` drains the queue and
  finishes pending model loads together, `SpawnBatchSize=4`,
  `PendingSpawnTimeoutMs=15s`), the spawn ring is closer (80–160m), manual hordes
  check headroom against the hard global cap instead of the day target, and
  horde centers/members use the ground sanity probe. Roaming hordes now march
  toward the player instead of drifting through their own ring, so groups
  actually arrive and fight.
- Line-of-sight raycasts no longer treat civilians/vehicles as vision blockers
  (only solid geometry hides the player).

### Changed

- Version bumped to `0.2.1` (csproj, `ModInfo`, `[General] Version=/comment`).
- Tuning defaults: `VisionDistance` 45→90, `AcquisitionDistance` 50→70,
  `LoseTargetDistance` 60→110, `MinSpawnDistance` 45→25,
  `MaxSpawnDistance` 120→90, horde ring 150–300→80–160m, `SpawnBatchSize` 2→4.
- Added `ZombieSight` (pure acquisition rules) and `WorldGeometry` (shared
  ground sanity for ambient and horde spawners).
- Ambient and horde spawning share the single `ProcessSpawnWork` pipeline.

### Added

- Unit tests: `ZombieSightTests`, in-view spawn-fallback cases in
  `ZombieSpawnerPolicyTests`, horde-chases-player case in `HordeLogicTests`,
  acquisition/vision default invariants in `ZombieTypeConfigTests`
  (117 → 124 tests).

## [0.2.0] - Phase 2 — Horde

### Added

- Zombie types: `Runner`, `Brute`, `Screamer` in addition to the original
  `Walker`. Each type has its own `[Type.*]` config section (`ZombieTypeConfig`,
  `ZombieTypeConfigParser`) and spawns are picked from a weighted chance table.
  Brute uses a larger vanilla model (no `Entity.Scale` / `SET_PED_SCALE`
  available in ScriptHookVDotNet).
- Noise system (`[Noise]`): `NoiseManager` samples gunfire, footstep, vehicle
  and scream events and publishes them to a capacity-bounded `NoiseEventBus`
  with a hearing-radius query (`TryHearLoudest`). Zombies in `[Noise]`-range
  hear gunfire even while idle, and investigate.
- Hordes (`[Horde]`): `HordeManager` + pure `HordeLogic` FSM
  (`dormant` / `roaming` / `investigating` / `migrating` / `attacking` /
  `dispersing`). Hordes roam the map, migrate between objectives, dissolve
  when they leave the player's range or fall below the minimum member count,
  and despawn after being dormant for too long.
- `HordeDirector` (`[Director]`): day/night population swing (20 by day /
  40 by night) and a nightly horde-spawn roll, exposed to the spawner through
  `IPopulationDirector`. `ZombieManager`'s target population now honours a
  plugged-in director.
- Spawn queue: ambient spawns go through a throttled `QueueSpawn` pipeline
  (batch size + pending-slot gate) so bursts never exceed global caps.
- Horde members are spawned through the shared zombie pool and are exempt from
  far-cull (`ZombieDespawnPolicy.ShouldDespawn` gained an `isImportant` flag).
- Screamer emits a scream noise while chasing / attacking (cooldown-gated).
- Debug: `Zombies: X/Y`, `Spawn Queue: n`, `Hordes: n`, `Noise` and
  `Time HH:MM (Day/Night)` lines on the overlay; `/extinction` commands
  `types`, `noise [on|off|burst]`, `spawn horde [n]`.
- Hotkey actions (Story Mode has no chat): `F6` spawn 5 zombies,
  `F7` form a horde, `F10` clear zombies, `F12` noise burst — configurable via
  `[Debug] SpawnZombieKey` / `SpawnHordeKey` / `ClearZombiesKey` /
  `NoiseBurstKey`, with on-screen notification feedback.
- Unit tests: `ZombieTypeConfigTests`, `NoiseEventBusTests`,
  `HordeLogicTests`, `HordeDirectorTests`, `PopulationGateTests` and
  `isImportant` despawn cases (73 → 117 tests).

### Fixed

- Ambient spawning could stall at `Zombies: 0/0` when the population director
  had not published its day/night target yet (its `DesiredPopulation` was 0
  until the first horde tick). The director now computes the target eagerly at
  initialization; if it ever reports `<= 0` the spawner falls back to the
  configured global cap (`PopulationGate`) instead of dying silently.
- Player resolution is now done through the raw `PLAYER_PED_ID` native
  (`GamePlayer` helper) instead of `Game.Player.Character`, which could go
  stale in some game states; a throttled log warns when the player ped is
  unavailable so a paused system is never silent.
- Git-style chat commands (`/extinction ...`) were never reachable in Story
  Mode because there is no chat; the most useful actions are now bound to
  hotkeys with in-game notifications.

### Changed

- Version bumped to `0.2.0` (csproj, `ModInfo`).
- `ZombieManager` reworked around the spawn queue, noise-aware perception and
  horde membership.
- New config sections `[Type.Walker]`, `[Type.Runner]`, `[Type.Brute]`,
  `[Type.Screamer]`, `[Noise]`, `[Horde]`, `[Director]`.