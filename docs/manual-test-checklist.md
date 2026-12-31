# Checklist de teste manual — v0.12.5

Marcar cada item no jogo antes de fechar o release. Log esperado em
`scripts\logs\extinction.log` sem `ERROR`/`FATAL`.

Sessões sugeridas (Workstream F): S1 rua+safe (Zumbis/Sobrevivência/Seguidores),
S2 F10 > Administração forçando 1 evento por vez (Mundo e eventos + Por evento), S3 ini toggles
(Diretor global + Regressão + Performance com `extinction perf` no log).

## Carga
- [x] Mod carrega sem erros; `Extinction v0.12.5 loaded successfully` no log.
- [x] `reloadscripts` com player parado: sem queda, sem teleporte, saves intactos.

## Zumbis e hordas
- [X] Spawn ambiente limitada ao teto; sem spawn dentro da safe da tenda.
- [X] Mordida com F10 ON: sangramento e estágios de infecção progridem.
- [X] Mordida com F10 OFF: toast "Mordido! (infecção OFF)" e nada pega.
- [!] Morte: revive na hora em terra aleatória, sem hospital.
- [X] Horda migra, dissolve na safe e respeita `MaxGlobal`.
- [X] Zumbis, cobertura (cover): parede a <70m quebra a perseguição (perde o alvo em `LoseSightMs`).
- [X] Zumbis, carro parado: dano reduzido a 1/4 contra o veículo.
- [X] Zumbis, defunto: atrai shamble (não sprint) e loop de feed.
- [X] Zumbis, ataque: soco toca anim de melee sem teleporte do ped.
- [X] Screamer: grito audível coincide com o evento que atrai a horda; cooldown evita repetição.
- [ ] `[Audio] Enabled=false` silencia vozes dos zumbis, mas o ruído ainda atrai a IA.
- [ ] Runner/Screamer em perseguição: limite global de voz evita cacofonia com muitos peds.
- [X] Horda: nunca nasce em cima do player nem em telhados (anel 80–160m + probe de solo).

## Sobrevivência e loot
- [X] Fome/sede/fadiga drenam; barras e ícones sem piscar.
- [X] Sem Mapa/GPS: sem minimapa; com GPS: radar + coordenadas sobre o mapa.
- [X] GPS e barra de combustível ficam grudados no canto inferior esquerdo, mesmo layout e largura do minimapa.
- [X] Barra de combustível fica logo abaixo do GPS (gap mínimo), não mais no bottom da tela.
- [X] GPS e barra de combustível se movem juntos ao ajustar `[Hud] OffsetX/OffsetY` pelo F10.
- [X] 16:9, 16:10 e ultrawide: GPS e barra de combustível respeitam safe-area sem serem cortados.
- [X] RotaV HUD: carrega e desenha sem erros no log.
- [X] RotaV HUD: GPS aparece apenas quando o player tem o item GPS no inventário (a pé e dentro do veículo).
- [X] RotaV HUD: GPS mostra cidade, zona, rua, coordenadas X Y Z, bússola e velocidade dentro do veículo.
- [X] RotaV HUD: barra de combustível aparece apenas dentro de veículo, com barra de preenchimento e alcance estimado.
- [X] RotaV HUD: barra de combustível muda de cor (verde→amarelo→vermelho) conforme o nível baixa (25%/10%).
- [X] RotaV HUD: controle via menu F10 (HUD > GPS + Combustível), sem tecla F7.
- [X] RotaV HUD: sem cursor do mouse na tela (não interfere na mira).
- [X] RotaV HUD: sem linha fina branca acima do minimapa.
- [X] RotaV HUD: GPS e combustível grudados acima do minimapa vanilla, mesma largura do minimapa.
- [X] RotaV HUD: texto legível com drop shadow e cores do estúdio (fundo escuro, acento laranja, texto branco/cinza).
- [X] GPS antigo (GpsHud) e barra de combustível antiga (SurvivalHud.DrawFuelBar) removidos - somente o novo RotaV HUD está ativo.
- [X] Loot `E` em corpo/veículo/spot/prateleira; esfola animal só com faca; 2ª faca saqueada = "(já tem)" sem balas; `AMMO:*` do inventário recarrega.
- [ ] Prateleiras 24/7 (props `v_ret_247shelves01..05`): prompt ao chegar a até 1,5 m; `E` saqueia 1 item (70% `CannedFood` / 30% `WaterBottle`), toca a animação de furto, vira o jogador para a prateleira e a prateleira não pode ser saqueada de novo na sessão; mochila cheia mantém a prateleira disponível.
- [X] Mochila, trader (paginado), baú, bancada e F10 abrem no veículo.
- [X] Craft (incl. Faca/Molotov/Lanterna), reparo ritual de 7s, dormir +8h.

## Interfaces
- [x] F10/Admin, mochila, trader, abrigo, prompts, notificações, GPS e progressão seguem a mesma paleta, acento, contraste e hierarquia visual.
- [x] Seleção continua legível com o acento padrão e com uma cor personalizada em `[Menu]`.
- [X] Mochila, Skills, Craft e Conquistas usam o layout de duas colunas do frontend; abas e filtros respondem ao mouse, com cursor alinhado em 16:9, 16:10 e ultrawide.
- [X] Mochila filtra Todas/Suprimentos/Médico/Armas/Ferramentas/Materiais sem esconder itens permanentemente; ícones de itens/armas aparecem e o nome permanece legível quando não há ícone.
- [X] Duplo clique usa/equipa item, desequipa slot ou usa acesso rápido; clique seleciona skill/receita/conquista e os botões executam somente ações reais.
- [X] Cursor padrão sem mira quadrada.
- [X] Revalidar após correção: ícones centralizados na nova grade da Mochila e nos cards/painel da aba Craft.
- [X] Arrastar item da mochila para slot compatível equipa no slot exato; slot incompatível/ocupado informa o motivo e não altera o inventário.
- [X] Arrastar item para acesso rápido atribui; arrastar equipamento para mochila desequipa; arrastar acesso rápido para mochila remove só a atribuição.
- [X] Arrastar não dispara duplo clique; clique simples seleciona e duplo clique continua usando/equipando.
- [X] Mochila mostra equipamento e inventário juntos; foco troca pelas bordas, Enter equipa/desequipa ou usa, e PgUp/PgDn pagina somente os itens.
- [X] Aba separada de armas não aparece; `C` percorre Mochila, Fabricar, Skills e Conquistas.
- [!] Arma saqueada/fabricada aparece na mochila; Enter equipa no slot compatível, selecioná-la torna-a utilizável, e desequipar retorna arma e munição sem duplicar/perder.
- [!] Munição saqueada, fabricada e comprada fica na mochila; Enter só consome o que o ped realmente aceitou e exige arma correspondente equipada.
- [ ] Arsenal de save antigo migra para a mochila; armas que já estavam em slots permanecem equipadas após reload.
- [X] Roda de armas contém somente armas equipadas em Arma 1, Arma 2, Pistola ou Faca; desequipar todas deixa o player sem armas selecionáveis.
- [X] Desequipar e reequipar uma arma preserva munição, acessórios e pintura; os mesmos dados sobrevivem a reloadscripts.
- [X] Armas recebidas de seguidores ou concedidas por eventos ficam na mochila até serem equipadas em um slot compatível.
- [ ] Pipebomb usada pelo acesso rápido pode ser lançada; após o uso, não deixa arma vazia na roda.
- [X] Ícones de armas e itens ficam maiores e continuam centralizados/legíveis nos slots da mochila em diferentes resoluções.
- [X] Conferir que `assets\weapons` é copiada para `scripts` e que todas as armas, inclusive variantes MK2, mostram o ícone correto na mochila, craft e abrigo (sem fallback para texto).
- [ ] Mochila equipada exibe skin visual no personagem (`[Survival] BackpackVisual*`): desenho da mochila aparece nas costas do player; `BackpackVisualDrawable=4` usa a skin `mpjanuary2016/hand_004_u` (ajuste o drawable se necessário in-game).
- [X] `Shift+1`–`Shift+5` atribui/remove o item selecionado no acesso rápido; `1`–`5` usa o item com a mochila aberta ou fechada, e as atribuições sobrevivem a reloadscripts.
- [X] Progresso da conquista selecionada acompanha kills, loot, crafting, nível, seguidores e nível do abrigo; eventos de zona refletem o desbloqueio salvo.
- [!!] GPS compacto fica alinhado à área do minimapa e respeita safe-area em resoluções/aspect ratios diferentes.
- [X] `[Gps] Scale=0.8` e `[Menu] Scale=0.85` reduzem o GPS e as telas de saque sem perder legibilidade/navegação.
- [x] `[Hud] Scale` mantém o HUD de sobrevivência legível nos limites mínimo, padrão e máximo.

## Mundo e eventos
- [X] Caça: animais nos pontos, blip Hunting, RawMeat ao esfolar.
- [!] Drop: anúncio da região → Titan em rota reta solta a caixa sobre o alvo (log `radius|crossed`, nunca `timeout` com avião parado); pouso plano <150m do alvo, assentada no solo (log `settled` se corrigir); círculo amarelo 200m + fumaça/flare vermelhos; blip `CrateDrop` exato só ≤50m; 6 guardas a 3-10m com leash + 1 Jeep próximo; `E` saqueia na caixa; timer 30min conta do pouso; vazio expira em 30s; cheio expira com evacuação (guardas saem de Jeep, log `evacuated`); sem loot fantasma; novo só após 60min; nunca 2 ativos.
- [X] Heli: voo (`Model` configurável), queda com `ch_prop` + X global vermelho, 3 guardas militares hostis no wreck, loot dos destroços (2 rolls + 1 arma bonus com 35% de vir `(+mod)` supressor/tint).
- [X] Trens parados sem buzina nem solavanco.
- [X] Trânsito/pedestres só somem fora de vista.
- [!] Mortes não atraem sirenes (dispatch bloqueado).
- [X] Rescue paga só por perto (fora do raio não conclui).
- [X] Looters zeram spot próximo (spot entra em cooldown + notify).
- [X] Blackout ON apaga a cidade com faróis e sirenes acesos; OFF restaura.
- [!] Mundo morto (`[DeadWorld] Enabled=true`): densidades zeradas, sem carros civis dirigindo, sem cops, trens parados, sem sirenes; `reloadscripts` não gera crash/teleporte/save loss; densidades restauradas no shutdown e reaplicadas no boot.
- [!] Mundo morto sem infecção (`TotalInfection=false` + `DeadWorldEnabled=true`): mesmo efeito de ruas vazias, sem a mecânica de conversão de civis.
- [!] `DeadWorldGlobalCleanupRadiusM>0`: limpeza ampliada ao redor do player (cops/veículos distantes somem).
- [!] `DeadWorldDeleteOnScreenVehicles=true`: veículos com motorista NPC **e veículos sem piloto** somem mesmo na tela (whitelist respeita player/missão/evento/garagem).
- [!] `DeadWorldDisableAbandonedVehicles=true`: veículos abandonados não ganham motorista skater.
- [!] `DeadWorldDisableDistantTraffic=true` / `DeadWorldDisableAnimalSpawner=true`: nenhum novo trânsito distante ou animal spawnado.
- [!] `DeadWorldRemoveShockingEvents=true`: sem sirenes, gritos ou acidentes chocantes no mundo.

## Zumbis (spawn e densidade)
- [!] `[Population] AmbientSpawnEnabled=true`: zumbis nascem direto ao redor do player, não apenas de conversão de civil.
- [!] `[Population] AmbientWithInfection=true` + `[Infection] TotalInfection=true`: mesmo sem civis, zumbis spawnam por spawn direto.
- [!] `[Population] ProximityBoostEnabled=true`: quando poucos zumbis estão perto (dentro de `ProximityRadiusM`), eles spawnam mais perto e mais rápido (distância relaxada para `ProximityMinSpawnDistanceM`).
- [!] `[Infection] SeedBatchSizeLowPopulation` + `SeedIntervalLowPopulationMs`: quando população local está baixa, o seed planta mais zumbis e mais frequentemente.
- [!] `[Population] MaxGlobal=60` / `MaxLocal=12`: teto maior permite mais zumbis no mundo e por local.

## Seguidores e abrigo
- [X] `E` recruta neutro por perto (vira seguidor, respeita o teto).
- [!] `E` no seguidor abre ordens 1-4.
- [!] `G` + 1-3 emite ordem em massa.
- [X] Party (F10): ordens individuais/em massa, dar/tomar arma, embarcar/desembarcar, recrutar, curar; seguidores entram/saem do carro.
- [X] Baú guarda arma (`WEAPON_*`); garagem salva cor/placa; tenda monta/abrigo evolui.
- [X] Reload com carro da garagem fora: sem dupe, sem clone reparado; blip fica no carro dirigido; destruído sai da lista.
- [X] Parquímetro: craft na bancada (5 Eletronicos + 1 Bateria + 5 Metal); usar o item instala a garagem e consome 1.
- [X] `B` perto de veículo abre o inventário do veículo (tela dividida MOCHILA/VEÍCULO, usado/1000).
- [X] `B`, `Backspace` e `Esc` fecham o inventário do veículo.
- [X] Guardar item da mochila no veículo (mover para o porta-malas); retirar item do veículo para a mochila.
- [X] Arrastar item entre MOCHILA e VEICULO ou duplo clique esquerdo abre confirmação de quantidade.
- [X] Confirmação é opaca (não aparece o inventário atrás), valor legível e botões `1`/`-1`/`+1`/`TODOS`/`CONFIRMAR`/`CANCELAR` funcionam por clique.
- [X] Digitar valor + ENTER move; Backspace apaga; ESC cancela; `TODOS` move o máximo disponível.
- [X] Confirmar quantidade 1 move somente 1 unidade sem afetar os demais itens da mochila.
- [X] Guardar todos os itens da mochila move exatamente a quantidade selecionada para o carro, sem perder o restante.
- [X] Abrir `I` (mochila) fecha o inventário do veículo e vice-versa (sem sobreposição).
- [X] Desequipar arma na mochila (`I`) e guardá-la no veículo; retirar arma não abre confirmação de quantidade e não duplica munição.
- [X] Guardar toda a munição de uma arma no carro, reequipar a arma e confirmar que a munição guardada NÃO volta.
- [X] Equipar/desequipar armas repetidamente sem duplicar munição; munição visível na mochila reflete a contagem real ao abrir `B`.
- [testar] `PetrolCan`/arremessáveis não geram entradas `AMMO:*`; saquear/craftar munição de shotgun e recarregar a escopeta.
- [X] Equipar a Mochila no slot do personagem, confirmar 60 kg e +50 slots por item, e que persiste após `reloadscripts`.
- [X] `PgDn` + duplo clique/arraste move o item correto da página atual (não volta para a página 1).
- [X] Filtros de categoria da mochila funcionam no painel MOCHILA do inventário do veículo.
- [X] Baú do abrigo (`E` na caixa): abre em **página inicial com 5 opções** (Dormir, Baú, Bancada, Melhorar, Recolher) como cards.
- [X] Selecionar "Baú" na página inicial abre a tela dividida MOCHILA/BAÚ com painel direito mostrando capacidade própria (ex: 100 slots nv 1, evolui com nível).
- [X] Filtros de categoria (Todas/Suprimentos/Médico/Armas/Ferramentas/Materiais) funcionam no painel esquerdo (mochila) do baú do abrigo.
- [X] Arrastar item da mochila para o baú (ou vice-versa) abre confirmação de quantidade opaca com `1`/`-1`/`+1`/`TODOS`/`CONFIRMAR`/`CANCELAR`.
- [X] Digitar quantidade + ENTER move; Backspace apaga; ESC cancela; `TODOS` move o máximo disponível respeitando o cap do baú.
- [X] Arma no baú: retirar/guardar não abre confirmação de quantidade e não duplica munição.
- [X] Selecionar "Dormir" na página inicial cura e salva o jogo; "Recolher" desmonta o abrigo; "Melhorar" mostra custo e aplica upgrade; "Bancada" abre grade de receitas no mesmo grid da mochila (slots 5x4, canvas 1920x1080).
- [X] Backspace volta da tela de baú/craft/upgrade/pickup para a página inicial; Esc fecha completamente.
- [X] `B`/`Backspace`/`Esc` fecha o HUD do abrigo sem sobreposição com inventário de veículo ou mochila.
- [X] `PgUp`/`PgDn` paginam preservando a página do painel focado (mochila ou baú).
- [X] `reloadscripts` com HUD do abrigo aberto: sem crash, sem save loss, HUD fecha limpo.
- [X] 16:9, 16:10 e ultrawide: nada cortado pelas bordas do baú do abrigo (safe-area).
- [X] Veículo de rua auto-vinculado guarda itens na primeira inserção; persiste por placa+modelo entre sessões.
- [X] Veículo salvo na garagem mantém o inventário ao dar respawn/reattach.
- [x] Guardar itens no carro, conferir em `logs/extinction.log` a linha `Vehicle storages saved (...) -> <caminho>` e que `config/extinction_vehicle_storages.ini` foi criado; dar `reloadscripts` e reabrir `B`: itens continuam lá.
- [X] Abrir `B` com arma equipada: a arma **mantém** sua munição carregada; guardar munição da arma equipada no carro reduz a munição da arma e não a recupera ao reequipar.
- [X] Equipar e desequipar a mesma arma várias vezes: a munição total permanece exata, sem dobrar.

## Persistência
- [X] Relogar mantém vitais, inventário, arsenal, abrigo, seguidores, garagem, progressão e inventários de veículos vinculados.
- [X] Save corrompido carrega `.bak` com aviso; versão futura recusada.

## Eventos configuráveis (Fases A–C)

Forçar pelo submenu Administração do F10 um evento por vez, com o jogo fechado entre
trocas de ini quando a chave só lê no `Initialize` (todas as `[Event.*]`;
`Chance/Cooldown` valem ao vivo). Resetar a chave após cada item.

### Diretor global (`[Events]`)
- [no] `NotifyEnabled=false`: nenhum aviso de evento aparece; `=true` restaura.
- [no] `EventAudioEnabled=false`: marcos sem cue (drop pousou, alerta, resgate); `=true` toca.
- [no] `NightChanceMult=3` às 22h: eventos disparam visivelmente mais; de dia volta ao normal.
- [no] `ThreatChanceMult_Extreme=3` em Sandy Shores vs `ThreatChanceMult_Safe=0`: surto some na safe.
- [no] `MinPlayerSpeedMps=5`: parado a pé nada dispara; dirigindo dispara.
- [no] `SafeAllowsRescue=true`: Rescue dispara dentro da safe/tenda; `=false` bloqueia.

### Por evento (`[Event.*]`, forçar via admin)
- [X] Outbreak: `CountMin/Max` + `NightCountMult` (pacote maior à noite); `ScreamRadius=0` não atrai horda.
- [!] Looters: `AggroM=5` só ataca de perto; `StripRadiusM=0` não esvazia spot; `Count=5` spawna 5.
- [X] Rescue: `RewardGold=10` paga 10 (toast mostra +10); `AttackersMax=6` cerca mais; `ThreatScanM=0` conclui sem limpar.
- [X] Raiders: `SquadMin=2 SquadMax=6` varia o raid; `Vehicle`/`Loadout` custom refletem no raid; `CrateTables` extra gera 3ª caixa; `BaseBlipName` renomeia a base.
- [!] Raiders HQ: boot com log `Raiders base at (-1140,...)`; 2 crates visíveis e paradas no camp (blips `Suprimentos militares/medicos` sobre elas, `E` saqueia na crate); destruir crate repõe no camp com 1 blip só (sem duplicar); `CrateMaxSlopeDz=0` desliga a checagem.
- [!] Hunters: `CarModels` custom + `Speed=30` alcança mais rápido; longe dissolve (`HuntersDissolveDistance`).
- [!] Convoy: 2º force com comboio ativo é recusado (log "already active"); `Routes=0` trava na rota do deserto; `Loadout` custom arma a escolta; `CargoBlastNoiseRadius=250` atrai zumbis ao estourar o caminhão.
- [no] Hostis (`[Events]`): `HostileBlipEnabled=true` mostra blip vermelho por inimigo ao desembarcar e esconde o blip do veículo sem motorista; `=false` remove esses blips extras (o blip principal do evento continua).
- [no] Hostis (`[Events]`): `HostilePedGroupMax=6` mantém a tripulação em `PedGroup` por líder (0 desliga); `HostileRelationshipGroup=EXT_HOSTILES` mantém a hostilidade ao player e aos zumbis.
- [no] Hostis (`[Event.Raiders/Hunters/Convoy]`): `HostileDeleteRangeM` apaga peds hostis a pé além do raio (ex.: 100) sem tocar na tripulação embarcada; `=0` desliga a limpeza.
- [X] SupplyDrop: `BlipColor=Red` pinta área + ponto + crate + guardas; `NotifyLanded` custom aparece; `CrateBlipSprite` custom gruda na caixa.
- [!] SupplyDrop em morro: forçar drop sobre encosta (anel dinâmico) → ou pousa visível/saqueável ou aborta com `WARNING` + `NotifyFailed` sem marker/blip órfão (nunca caixa no limbo); cooldown devolvido (novo drop pode sortear em seguida).
- [!] SupplyDrop rota alta: Titan sobre o Chiliad mantém altura (nunca some na encosta); `DropFlyClearanceM=0` desliga o seguimento (só debug).
- [X] Config: `extinction config` no console lista chaves suspeitas no log (sem spam no boot). Cobertura via `ConfigSchemaTests` (schema + typos + faixas + ini distribuído limpo).
- [X] Helicopter: `Model=FROGGER` voa o modelo novo; `CrashNoiseRadius=0` não atrai zumbis; `CrashBlipName` custom no X; `CrashBlipColor` default é vermelho.
- [X] Blips: zumbi caçador sem blip (`[Zombie] HunterBlipEnabled=false`); patrulha bandida com ponto vermelho `Patrulha hostil`; neutros recrutáveis (civil/médico) spawnam de pistola; dormir recusado marca todos os zumbis no raio com `Zumbi` vermelho persistente até limpar/dormir.

### Regressão de config
- [X] `reloadscripts` com evento ativo: sem crash/teleporte/save loss; eventos não persistem (mundo repopula).
- [X] Ini com typos (arma inexistente, `BlipColor=Roxo`, texto com `{9}`): fallback legado + aviso no log, sem crash.
- [X] Forçar os 8 eventos em sequência: log sem `ERROR`/`FATAL`, sem blip/ped/veículo órfão após expirarem.

## Performance (olhômetro)
- [X] 40 zumbis + horda + drop sem quedas perceptíveis de FPS.
- [X] Log sem spam por frame (só telemetria espaçada).

## Infecção / Civis (PR 1 — prevent ambient civilian leaks)
- [X] Civil visível e elegível não é deletado no primeiro frame (sem pop-out abrupto).
- [X] Civil visível e elegível é removido após N varreduras consecutivas visíveis (`MaxVisibleSweeps`, default 4).
- [X] Civil que sai da tela antes do limite tem o contador zerado (sobrevive naturalmente).
- [ ] Jogando rápido (sprint/veículo): raio de varredura se expande (`MaxSpeedRadiusBonus`), screenando áreas recém-alcançadas.
- [ ] Mission-critical peds, sobreviventes, animais e posições protegidas (safe/tenda) nunca são convertidos nem removidos.
- [ ] `logs/extinction.log` mostra telemetria por varredura: screened, elegibles, protected, deferred, converted, budget, deleted, lingeringRemoved.

## População alvo unificada (PR 3 — unify dynamic population targets)
- [ ] Dia: população alvo é `PopulationDay` (ex: 20); noite: `PopulationNight` (ex: 40).
- [ ] `DesiredPopulation` nunca excede `MaxGlobal` (ex: 40).
- [ ] Durante infecção ativa, o diretor ainda controla a meta (não retorna mais `MaxGlobal` sem consulta).
- [ ] Quando a meta cai (noite→dia), zumbis existentes não são deletados abruptamente; apenas para de spawnar/convertar.
- [ ] `ActivePopulation + PendingPopulation <= MaxGlobal` sempre.
- [ ] Horda pode spawnar mesmo quando população ambiente está cheia (hordas têm caminho separado).

## Percepção e comportamento dos zumbis (PR 4 — improve perception and behavior)
- [X] Zumbi investiga múltiplas posições conhecidas em sequência (não fica parado em um só lugar).
- [ ] Novo ruído enquanto investiga redireciona o zumbi para a nova posição.
- [X] Zumbi não vê alvo silencioso (sneaking) fora da distância de revelação.
- [ ] Runner ouve ruídos de longe (HearingMultiplier > 1), Soldier vê mais longe (VisionMultiplier > 1).
- [ ] Memória de posições: zumbi lembra até N últimas posições onde viu/ouviu o player.
- [melhorar] Diferentes tipos de ruído (passos, tiro, veículo, grito) são distinguíveis.

## Ruído contextual de veículo (PR 5 — contextual vehicle noise)
- [ ] Motor ligado, parado (idling): emite ruído de motor leve (VehicleIdleRadius).
- [ ] Acelerando (ganhando velocidade 1-20 m/s): emite ruído de aceleração (VehicleAccelRadius).
- [ ] Em alta velocidade (>= 20 m/s): emite ruído de motor em alta rotação (VehicleSpeedRadius).
- [ ] Buzinar: emite ruído de buzina (VehicleHonkRadius).
- [ ] Colidir com algo: emite ruído de colisão (VehicleCrashRadius, maior alcance).
- [ ] Cada tipo de ruído tem seu próprio cooldown (não spama o mesmo tipo continuamente).
- [ ] Zumbis reagem ao tipo apropriado de ruído de veículo (investigam a direção do som).

## Performance do sistema de zumbis (PR 6 — optimize population and AI updates)
- [ ] Zumbis engajados (chasing/attacking/searching) atualizam IA a cada `EngagedUpdateMs` (default 250ms).
- [X] Zumbis ociosos distantes (> `DistantThreshold` m, default 120m) atualizam a cada `DistantIdleUpdateMs` (default 2000ms).
- [ ] Máximo de `MaxUpdatesPerTick` (default 12) zumbis recebem atualização completa de IA por tick.
- [X] Zumbis distantes não congelam ou ficam parados — ainda recebem SyncFromGame e verificação de saúde.
- [ ] Relatórios de telemetria (`System telemetry` no log) mostram custo por sistema estável mesmo com muitos zumbis.
