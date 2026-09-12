# Checklist de teste manual — v0.10.3

Marcar cada item no jogo antes de fechar o release. Log esperado em
`scripts\logs\extinction.log` sem `ERROR`/`FATAL`.

## Carga
- [x] Mod carrega sem erros; `Extinction v0.10.3 loaded successfully` no log.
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
- [!] Drop: Titan cruza o céu em linha reta, blip sempre amarelo que acompanha a queda com fumaça, pouso perto da marca sem tremor/barulho, E saqueia na caixa, timer conta do pouso, sem loot fantasma antes de pousar, pouso sempre em área aberta.
- [X] Heli: voo, queda com `ch_prop` + X preto, loot dos destroços.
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

## Performance (olhômetro)
- [X] 40 zumbis + horda + drop sem quedas perceptíveis de FPS.
- [X] Log sem spam por frame (só telemetria espaçada).
