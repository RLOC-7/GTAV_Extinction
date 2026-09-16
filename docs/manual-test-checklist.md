# Checklist de teste manual — v0.12.5

Marcar cada item no jogo antes de fechar o release. Log esperado em
`scripts\logs\extinction.log` sem `ERROR`/`FATAL`.

## Carga
- [x] Mod carrega sem erros; `Extinction v0.12.5 loaded successfully` no log.
- [x] `reloadscripts` com player parado: sem queda, sem teleporte, saves intactos.

## Zumbis e hordas
- [X] Spawn ambiente limitada ao teto; sem spawn dentro da safe da tenda.
- [X] Mordida com F10 ON: sangramento e estágios de infecção progridem.
- [X] Mordida com F10 OFF: toast "Mordido! (infecção OFF)" e nada pega.
- [!] Morte: revive na hora em terra aleatória, sem hospital.
- [X] Horda migra, dissolve na safe e respeita `MaxGlobal`.

## Sobrevivência e loot
- [X] Fome/sede/fadiga drenam; barras e ícones sem piscar.
- [X] Sem Mapa/GPS: sem minimapa; com GPS: radar + coordenadas sobre o mapa.
- [!] Loot `E` em corpo/veículo/spot/prateleira; esfola animal só com faca; 2ª faca saqueada = "(já tem)" sem balas; `AMMO:*` do inventário recarrega.
- [X] Mochila, trader (paginado), baú, bancada e F10 abrem no veículo.
- [X] Craft (incl. Faca/Molotov/Lanterna), reparo ritual de 7s, dormir +8h.

## Mundo e eventos
- [X] Caça: animais nos pontos, blip Hunting, RawMeat ao esfolar.
- [!] Drop: anúncio da região → Titan em rota reta solta a caixa sobre o alvo (log `radius|crossed`, nunca `timeout` com avião parado); pouso plano <150m do alvo, assentada no solo (log `settled` se corrigir); círculo amarelo 200m + fumaça/flare vermelhos; blip `CrateDrop` exato só ≤50m; 6 guardas a 3-10m com leash + 1 Jeep próximo; `E` saqueia na caixa; timer 30min conta do pouso; vazio expira em 30s; cheio expira com evacuação (guardas saem de Jeep, log `evacuated`); sem loot fantasma; novo só após 60min; nunca 2 ativos.
- [X] Heli: voo (`Model` configurável), queda com `ch_prop` + X cinza, loot dos destroços.
- [ ] Trens parados sem buzina; trânsito/pedestres só somem fora de vista; mortes não atraem sirenes.
- [ ] Rescue paga só por perto; looters zeram spot próximo.
- [X] Blackout ON apaga a cidade com faróis e sirenes acesos; OFF restaura.

## Seguidores e abrigo
- [ ] `E` recruta; `E` no seguidor abre ordens 1-4; `G` + 1-3 em massa.
- [X] Party (F10): ordens individuais/em massa, dar/tomar arma, embarcar/desembarcar, recrutar, curar; seguidores entram/saem do carro.
- [X] Baú guarda arma (`WEAPON_*`); garagem salva cor/placa; tenda monta/abrigo evolui.
- [X] Reload com carro da garagem fora: sem dupe, sem clone reparado; blip fica no carro dirigido; destruído sai da lista.
- [ ] Parquímetro: craft na bancada (5 Eletronicos + 1 Bateria + 5 Metal); usar o item instala a garagem e consome 1.

## Persistência
- [X] Relogar mantém vitais, inventário, arsenal, abrigo, seguidores, garagem, progressão.
- [X] Save corrompido carrega `.bak` com aviso; versão futura recusada.

## Eventos configuráveis (Fases A–C)

Forçar pelo menu admin (F9) um evento por vez, com o jogo fechado entre
trocas de ini quando a chave só lê no `Initialize` (todas as `[Event.*]`;
`Chance/Cooldown` valem ao vivo). Resetar a chave após cada item.

### Diretor global (`[Events]`)
- [ ] `NotifyEnabled=false`: nenhum aviso de evento aparece; `=true` restaura.
- [ ] `EventAudioEnabled=false`: marcos sem cue (drop pousou, alerta, resgate); `=true` toca.
- [ ] `NightChanceMult=3` às 22h: eventos disparam visivelmente mais; de dia volta ao normal.
- [ ] `ThreatChanceMult_Extreme=3` em Sandy Shores vs `ThreatChanceMult_Safe=0`: surto some na safe.
- [ ] `MinPlayerSpeedMps=5`: parado a pé nada dispara; dirigindo dispara.
- [ ] `SafeAllowsRescue=true`: Rescue dispara dentro da safe/tenda; `=false` bloqueia.

### Por evento (`[Event.*]`, forçar via admin)
- [ ] Outbreak: `CountMin/Max` + `NightCountMult` (pacote maior à noite); `ScreamRadius=0` não atrai horda.
- [ ] Looters: `AggroM=5` só ataca de perto; `StripRadiusM=0` não esvazia spot; `Count=5` spawna 5.
- [ ] Rescue: `RewardGold=10` paga 10 (toast mostra +10); `AttackersMax=6` cerca mais; `ThreatScanM=0` conclui sem limpar.
- [ ] Raiders: `SquadMin=2 SquadMax=6` varia o raid; `Vehicle`/`Loadout` custom refletem no raid; `CrateTables` extra gera 3ª caixa; `BaseBlipName` renomeia a base.
- [ ] Hunters: `CarModels` custom + `Speed=30` alcança mais rápido; longe dissolve (`HuntersDissolveDistance`).
- [ ] Convoy: 2º force com comboio ativo é recusado (log "already active"); `Routes=0` trava na rota do deserto; `Loadout` custom arma a escolta; `CargoBlastNoiseRadius=250` atrai zumbis ao estourar o caminhão.
- [ ] SupplyDrop: `BlipColor=Red` pinta área + ponto + crate + guardas; `NotifyLanded` custom aparece; `CrateBlipSprite` custom gruda na caixa.
- [ ] Helicopter: `Model=FROGGER` voa o modelo novo; `CrashNoiseRadius=0` não atrai zumbis; `CrashBlipName` custom no X.

### Regressão de config
- [ ] `reloadscripts` com evento ativo: sem crash/teleporte/save loss; eventos não persistem (mundo repopula).
- [ ] Ini com typos (arma inexistente, `BlipColor=Roxo`, texto com `{9}`): fallback legado + aviso no log, sem crash.
- [ ] Forçar os 8 eventos em sequência: log sem `ERROR`/`FATAL`, sem blip/ped/veículo órfão após expirarem.

## Performance (olhômetro)
- [X] 40 zumbis + horda + drop sem quedas perceptíveis de FPS.
- [X] Log sem spam por frame (só telemetria espaçada).
