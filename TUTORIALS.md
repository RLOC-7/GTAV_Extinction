# GTA V: Extinction — Guia de Uso

> **Versão:** 0.10.3 (Phase 10 — polish: persistência, sons, anims, otimização, mundo vivo, seguidores táticos)
> Este guia descreve como instalar, configurar e usar o mod **GTA V: Extinction**
> no estado atual do desenvolvimento.

---

## 1. O que é o mod

**GTA V: Extinction** é um mod de sobrevivência zumbi para GTA V Single-Player,
desenvolvido do zero em C# usando ScriptHookVDotNet 3.

No estado atual (**Phase 10 — Polish**), o mod carrega dentro do jogo,
fornece a infraestrutura de debug/config/log **e já possui Zumbis Funcionais**:

- **tomada do mundo por infecção** (estilo *Simple Zombies*): civilized
  existentes ao redor do jogador **se convertem em zumbis** no mundo — o ped
  mantém a aparência, mas entra no grupo hostil e passa a perseguir/atacar;
- IA por máquina de estados: `Idle` (vagueando) → `Investigating` (investigando
  barulho) → `Chasing` (perseguindo) → `Attacking` (atacando) →
  `Searching` (procurando o alvo perdido) → `Idle`;
- zumbis perseguem o jogador de forma **agressiva**: sentem o jogador a até
  ~90m **mesmo sem linha de visão** (não congelam atrás de prédios), atacam com
  dano, morrem (ragdoll), e são removidos do mundo após um período ou quando
  ficam irrelevantes;
- **4 tipos de zumbi**: `Walker`, `Runner`, `Brute` e `Screamer`, com
  estatísticas e modelos configuráveis por tipo;
- visual sem assets custom: peds vanila com roupa aleatória, pele pálida e
  andar cambaleante (clips de movimento);
- **sistema de ruído**: tiros, corrida, veículos e gritos geram eventos que
  zumbis/hordas ouvem e investigam;
- **hordas**: grupos lógicos de zumbis que se formam, **marcham em direção ao
  jogador**, atacam e se dissolvem quando o jogador se afasta ou a horda
  encolhe;
- **director dia/noite**: hordas são mais prováveis à noite (a infecção é quem
  define a densidade ambiente, limitada pelo teto global);
- logger centralizado (arquivo de log);
- configuração externa via arquivo `.ini` (sem precisar recompilar);
- sistema de debug (overlay e comandos no chat).

A jogabilidade de sobrevivência (fome, sede, loot, abrigo etc.) será adicionada
nas fases futuras do [PROJECT_PLAN.md](PROJECT_PLAN.md).

---

## 2. Requisitos

Para rodar o mod você precisa de:

- **GTA V** (versão Single-Player / Story Mode);
- **Script Hook V** — [baixar](http://www.dev-c.com/gtav/scripthookv/);
- **ScriptHookVDotNet 3** — `ScriptHookVDotNet3.dll`
  (assim como as dlls `ScriptHookVDotNet2.dll` / `ScriptHookVDotNet3.dll` de suporte);
- **.NET Framework 4.8** ou superior;
- **Visual C++ Redistributable (x64)**.

> O mod usa a API do ScriptHookVDotNet 3 (`net48`). Confirme que a pasta
> `scripts` do jogo contém os arquivos de runtime do SHVDN.

---

## 3. Instalação

1. **Instale o Script Hook V** na raiz do jogo
   (coloque `ScriptHookV.dll` e `dinput8.dll` na pasta do GTA V).

2. **Instale o ScriptHookVDotNet 3** colocando os arquivos `*.dll` do runtime
   na pasta `scripts\` do jogo:
   ```
   <GTA V>\scripts\
   ```

3. **Copie o mod compilado** para a pasta `scripts\` do jogo:
   ```
   <GTA V>\scripts\Extinction.dll
   ```

   O caminho típico da instalação é algo como:
   ```
   D:\Steam\steamapps\common\Grand Theft Auto V\scripts\
   ```

4. **Copie a pasta `config\`** para dentro de `scripts\` (junto da DLL):
   ```
   <GTA V>\scripts\config\extinction.ini
   ```
   Sem esse arquivo o mod ainda funciona (ele usa valores padrão),
   mas ter o arquivo permite ajustar a configuração.

> **Dica:** os passos 3 e 4 são feitos automaticamente pelo build
> (`dotnet build` copia a DLL e a configuração para a pasta `scripts\` quando
> a propriedade `GTAVScriptsDir` do `Directory.Build.props` aponta para o jogo).

### Estrutura final esperada na pasta `scripts\`

```
scripts\
├── ScriptHookVDotNet3.dll        (runtime do SHVDN)
├── ScriptHookVDotNet2.dll        (runtime do SHVDN, se presente)
├── Extinction.dll                (o mod)
└── config\
    └── extinction.ini            (configuração do mod)
```

---

## 4. Iniciar o mod

1. Inicie o **GTA V** em modo **Story Mode / Single-Player**.
2. Carregue/continue um jogo salvo.
3. O mod é carregado automaticamente pelo ScriptHookVDotNet ao entrar no modo
   história.

Se tudo funcionou, o log deve conter mensagens como:

```
[HH:MM:SS] [INFO] Initializing Extinction v0.10.3.
[HH:MM:SS] [INFO] HUD initialized (enabled=True, scale=1.00, opacity=220, values=True).
[HH:MM:SS] [INFO] Extinction initialized.
[HH:MM:SS] [INFO] Extinction v0.10.3 loaded successfully.
```

O caminho do log e a criação da pasta de logs: veja a seção [Logs](#7-logs).

---

## 5. Comandos no chat

> **Importante (Story Mode):** o modo história do GTA V **não tem chat** (a tecla
> `T` só existe no modo online / com mods de chat). Por isso, os comandos mais
> úteis também estão disponíveis por **teclas de atalho** — veja a
> [seção 6](#6-atalhos-de-teclado). Os comandos abaixo continuam válidos em
> ambientes com chat ou console habilitado.

Os comandos são digitados no chat do jogo (normalmente a tecla **T** para abrir
o chat) e sempre começam com a barra `/` e o prefixo `extinction`.

### Sintaxe geral

```
/extinction <subcomando> [argumentos]
```

### Comandos disponíveis

| Comando | Descrição |
| --- | --- |
| `/extinction` | Mostra o resumo de uso dos comandos. |
| `/extinction debug [on\|off]` | Liga (`on`) ou desliga (`off`) o modo debug. Sem argumento, alterna o estado atual. |
| `/extinction overlay [on\|off]` | Mostra ou esconde o overlay de status na tela. Sem argumento, alterna. |
| `/extinction status` | Exibe o status do mod (versão, running, debug, overlay, zumbis) no log. |
| `/extinction zombies` | Exibe quantos zumbis estão ativos no mundo (`X/Y`). |
| `/extinction spawn zombie [n]` | Gera `n` zumbis ao redor do jogador imediatamente (padrão: 1). |
| `/extinction spawn horde [n]` | Forma uma horda com `n` membros ao redor do jogador (padrão: tamanho máximo da horda). |
| `/extinction clear zombies` | Remove todos os zumbis do mundo. |
| `/extinction types` | Lista os tipos de zumbi configurados (peso de seleção e resumo). |
| `/extinction noise [on\|off\|burst]` | Liga/desliga o sistema de ruído, ou emite um `burst` de barulho no jogador para teste. |
| `/extinction survival` | Mostra fome/sede/fadiga, sangramento (Nx), infecção (estágio), bandagens/antibióticos. |
| `/extinction eat` | Restaura fome (100). |
| `/extinction drink` | Restaura sede (100). |
| `/extinction heal` | Restaura todos os vitais (não limpa sangramento/infecção). |
| `/extinction cure` | Limpa tudo: vitais, sangramento e infecção. |
| `/extinction bandage` | Usa 1 bandagem: remove até 2 stacks de sangramento. |
| `/extinction antibiotic` | Usa 1 antibiótico: regride 1 estágio da infecção. |
| `/extinction morphine` | Usa 1 morfina: recupera 30% do HP (só se ferido). |
| `/extinction medkit` | Usa 1 kit médico: HP cheio + limpa sangramento. |
| Novos itens | `IVSalineBag` (+50 sangue gradual), `Multivitamin` (imune 60s), `CookedMeat` (fogueira), `RawMeat` (risco), `PipeBomb` (equipa), `RepairKit` agora de `VehicleParts+Metal`; recursos: `Alcohol/Battery/Matches/Plastic/Wood/Rags/VehicleParts/WeaponsParts`. | — |
| Morte e mapa | Morreu = nasce aleatório no mapa (terra) + status resetados; posição salva a cada 30s (volta de onde parou); sem item `Mapa` = sem minimap e sem barras HP/stamina. | — |
| Tenda 100m | Safezone de 100m na tenda (spawn/conversão bloqueados, perseguição entra); com `Mapa`, caçadores (`Chasing/Attacking/Searching`) marcados de vermelho. | — |
| Drop defendido | Airdrop militar: aviso da região → Titan sobrevoa e solta a caixa de paraquedas (fumaça vermelha); 6 militares + Jeep guardam, blip exato só de perto; 30min para saquear ou eles evacuam. | — |
| `U` | Abre o painel de skills (`↑/↓` + `Enter` gasta ponto, `Esc` fecha). | — |
| `/extinction xp` | Mostra nível, XP, pontos e dificuldade. | — |
| `/extinction skill [nome]` | Gasta 1 ponto na skill (combat/survival/scavenging/medical/engineering/stealth). | — |
| `/extinction achievements` | Lista conquistas (feitas e faltantes). | — |
| `/extinction saline` | Usa 1 soro: +50% sangue (só se faltando). |
| `/extinction iron` | Toma sulfato ferroso: +10% sangue/10s por 60s. |
| `/extinction inv` | Mostra o inventário (comida, água, remédios, balas). |
| `/extinction event [supplydrop\|outbreak\|convoy\|helicopter\|looters\|rescue\|raiders]` | Força um evento de mundo (também ocorrem sozinhos por chance/cooldown em `[Events]`). |
| Saqueadores de base | Esquadrão Merryweather de 4 no INSURGENT blindado parte do Camp Altruist e invade sua base; base com 8 de guarnição + caixas militar/médica (blip vermelho). Chaves `Raiders*` no `[Events]`. Inimigos a pé aparecem com blip vermelho individual e agem em grupo (`HostileBlipEnabled/HostilePedGroupMax`). | — |
| Comboio invasor | CRUSADER + BARRACKS lotados e armados (MK2) invadem a tenda; desembarcam e atacam; blip vermelho; expira em ~10min. Blips hostis individuais só aparecem após revelar/alertar o comboio; escolta em grupos por veículo. | — |
| Mundo morto | Sem trens (removidos, sem buzina), sem dispatch de emergência (sem sirenes em mortes), trânsito/pedestres só somem fora de vista. Ative com `[DeadWorld] Enabled=true` (independente da infecção) para ruas vazias; `GlobalCleanupRadiusM` amplia a limpeza, `DeleteOnScreenVehicles=true` remove veículos com motorista NPC mesmo na tela (pode apagar o que você está mirando). Tudo restaura ao descarregar. | — |
| `/extinction survivors` | Mostra sobreviventes ativos e seguidores. |

> **Infecção do player:** cada mordida rola sangramento (35%) e infecção (25%).
> Estágios `Exposed` (30s) → `Incubating` (60s) → `Symptomatic` (90s, drena vida)
> → `Critical` (terminal: só sai com antibiótico, que regride 1 estágio, ou
> `cure`/morte). O HUD mostra o estágio com contagem regressiva. Desligar a
> infecção no `F10` zera mordidas, água suja e carne crua. Multivitamina bloqueia
> por 60s (mas ainda pode conceder imunidade permanente). Recarregar mantém o
> tempo restante do estágio.

> O progresso de survival (vitais, sangramento, infecção, inventário e arsenal)
> é salvo em `config/extinction_save.ini` e **persiste no `reloadscripts`**:
> salva a cada 5s quando há mudança e sempre ao descarregar. Abrigo, baú,
> seguidores, garagem e progressão têm seus próprios arquivos (`extinction_*.ini`).
> Cada escrita preserva um `.bak` da versão anterior: se o principal corromper,
> o backup é carregado com aviso no log; sem backup válido, começa do zero.
> Saves de versão futura são recusados com segurança. Zumbis, hordas e eventos
> **não** persistem — o mundo se repovoa sozinho ao carregar. Para recomeçar do
> zero, apague os `extinction_*.ini` (e `.bak`) com o jogo fechado.

### Exemplos

```
/extinction
/extinction debug on
/extinction debug off
/extinction overlay on
/extinction status
/extinction zombies
/extinction spawn zombie 5
/extinction spawn horde 8
/extinction clear zombies
/extinction types
/extinction noise burst
```

Também é possível usar `1`/`0` ou `true`/`false` no lugar de `on`/`off`:

```
/extinction debug 1
/extinction overlay false
```

---

## 6. Atalhos de teclado

Os atalhos são processados pelo sistema de debug e são **configuráveis** pelo
arquivo `.ini` (chaves `[Debug]`). Os padrões são:

| Tecla | Ação | Chave no `.ini` |
| --- | --- | --- |
| `F10` | Menu único do sistema: infecção global on/off, blackout, Veículos (10 slots), Party, HUD e Administração (Zumbis, Eventos, Player, Itens, Mundo). Eventos mostra status ao vivo (`[OFF]`, `ativo N`, cooldown em s) e permite forçar o spawn. | `SystemKey` (`[Debug]`) |
| `E` na loja trancada | Portas trancadas abrem com gazua (consome 1, 50% por tentativa; persiste); sem gazua = "Trancada!". Blip branco a 100m; loot por tipo dentro. | — |
| `E` | Perto de seguidor: abre ordens (`1` seguir, `2` guardar, `3` aguardar, `4` dispensar). Perto de NPC: recruta (máx 8) ou abre loja do trader. Perto da tenda/bancada: abre o painel. Perto de peça: porta/portão tranca-destranca (`Shift+E` edita posição). Senão: saqueia corpo, veículo vazio, ponto fixo ou prateleira 24/7 próxima (1x cada; prateleira rende 1 item por sessão, 70% comida enlatada / 30% água limpa, com animação de furto). | `LootKey` (`[Loot]`) |
| `G` / `1`-`4` | Ordem em massa aos seguidores próximos (`[Survivors] OrderRadius`). | — |
| Armas (Party) | Dar/tomar arma do seguidor pelo submenu Party do `F10` (munição preservada). | — |
| `Shift+E` (perto de veículo) | Repara 33% com 1 `RepairKit` (3 usos = 100%). | — |
| `X` (a pé, perto de veículo) | Gasolina: com `Galão de gasolina` abastece +25; com `Garrafa vazia` sifona sucata parada (+1 galão); com `Gazua` destranca (60%). Tanque 0 = motor morto. Barra de gasolina sob o minimapa ao dirigir (`[Hud] FuelBar`). | `FuelKey` (`[Fuel]`) |
| `B` (perto de veículo ou dentro dele) | Abre/fecha o inventário do veículo (porta-malas): tela dividida no mesmo modelo da mochila, com MOCHILA à esquerda (inclui os mesmos filtros de categoria) e VEÍCULO à direita, 1000 slots totais, sem limite de peso. Arraste um item entre os painéis ou dê **duplo clique esquerdo** para abrir a confirmação de quantidade (tela exclusiva e opaca, com botões `1`, `-1`, `+1`, `TODOS`, `CONFIRMAR`, `CANCELAR` e digitação numérica); armas são transferidas direto, sem confirmação de quantidade. `Shift+ENTER` move 1 unidade; `PgUp`/`PgDn` paginam; `B`/`Backspace`/`Esc` fecha. Para guardar uma arma, desequipe-a antes na mochila (`I`); retirar uma arma bloqueia se o jogador já carrega a mesma. Itens persistem entre sessões (auto-vínculo por placa+modelo; garantido para veículos da garagem). | `VehicleStorageKey` (`[Vehicles]`) |
| `I` | Abre/fecha a mochila (grade 5×4 por padrão, paginada). | `InventoryKey` (`[Loot]`) |
| `Backspace` | Fecha a mochila. | `InventoryCloseKey` (`[Loot]`) |
| `↑/↓/←/→`, `PgUp/PgDn` + `Enter` | Navega pelos itens/equipamentos e páginas; `Enter` usa ou equipa. Segurar a seta repete. | — |
| `C` (mochila aberta) | Alterna entre Mochila, Skills, Craft e Conquistas. Os oito slots de equipamento ficam integrados à Mochila. Armas saqueadas aparecem no inventário: `Enter` equipa no slot correspondente e coloca a arma em mãos; munição fica na mochila e `Enter` sobre ela carrega a arma equipada. `Enter` no slot devolve arma e munição ao inventário. Use `←/→` nas bordas para alternar foco entre equipamento e inventário. Equipar a Mochila persiste no slot do personagem e eleva a capacidade para 60 kg (mais +50 slots por tipo de item); equipar o Colete aplica 100 de armadura. Armas fabricadas também vão para a mochila. | — |
| Mouse (mochila aberta) | Clique para selecionar; duplo clique usa/equipa. Arraste itens para slots de equipamento compatíveis ou para o acesso rápido; arraste equipamento para a mochila para desequipar e acesso rápido para a mochila para remover a atribuição. A ordem da mochila é automática. | — |
| `Shift+1`–`Shift+5` / `1`–`5` | Na aba Mochila, atribui/remove o item selecionado no acesso rápido; os números usam o item atribuído mesmo com a mochila fechada, desde que outro painel não esteja aberto. | — |
| `recipes` | Lista as receitas carregadas (`[Basic]` = aba `C`). Diagnóstico se algo não aparece. | — |
| `I` → `Enter` no item | Tenda, bancada e peças (`BUILD_*`) ativam o fantasma **pelo uso** (nada pelo `E`). | — |
| `I` → `Enter` no item | Tenda, bancada e peças (`BUILD_*`) abrem o fantasma **3m à frente** (nada pelo `E`); o fantasma **vira** a peça final (posição exata). | — |
| `R` | Traz o fantasma para a frente do player. | — |
| Scroll do mouse | Gira a peça (15° por notch, 5° com `Shift`); a arma é restaurada. | — |
| `PgUp` / `PgDn` | Sobe/desce a peça (0.5m, 0.02m com `Shift`); sem mexer, altura = solo. | — |
| `↑/↓/←/→` | Move em passos fixos (0.5m, **0.02m com `Shift`**). | — |
| `Z` / `X` | Giram em passos (15°, **1° com `Shift`**). | — |
| `T` | Alterna eixo do movimento: mundo ↔ peça (frente/lado). Posição/heading/eixo ao vivo na tela. | — |
| `R` | Alterna mira livre / ancorado. | — |
| `Enter` / `E` / `Backspace` | No modo construção: confirma / recolhe (50%) / cancela. | — |
| Peças sólidas | Tenda, bancada e peças colidem (só porta/portão destrancados atravessam); posição cravada no fantasma + correção de deriva. | — |
| `Q` (baú aberto) | Alterna quantidade: 1 → 5 → Tudo (`Enter` transfere). Baú em 2 colunas (mochila esq / baú dir, `←/→` foco). | — |
| `E` na caixa de armas | Com tenda: abre o BAÚ direto. Armas e munição retiradas vão para a mochila; ao guardar uma arma equipada, o slot é liberado. `Shift+E` move a peça. | — |
| `I` → `Enter` no Parquimetro | Instala a garagem (parquímetro) na posição e consome 1 (a pé, fora do veículo); craft na bancada. | — |

> As ações do menu admin mostram o resultado como **notificação na
> tela** (funciona no Story Mode) e também gravam no log.
>
> As teclas `F8` e `F4` foram **evitadas por padrão**: `F8` conflita com mod
> menus como o **Menyoo**, e `F4` abre o console do ScriptHookVDotNet.
> Para alterar a tecla de abertura do menu, configure `SystemKey` em `[Debug]`
> usando um nome válido de `System.Windows.Forms.Keys` (por exemplo `Home`).
> `MenuKey` é uma chave legada e não é mais usada.

### O que o overlay mostra

Quando ativado, o overlay exibe uma legenda de debug com:

- `Version` — versão do mod;
- `Running` — se o mod está em execução;
- `Debug` — se o modo debug está ativo;
- `Time` — hora no jogo e fase do ciclo (ex.: `14:32 (Day)` / `21:05 (Night)`);
- `Zombies` — número de zumbis ativos / teto efetivo (ex.: `12/40`);
- `Spawn Queue` — fila de spawn pendente do diretor (ex.: `3`);
- `Hordes` — número de hordas ativas (ex.: `1/2`);
- `Noise` — estado do sistema de ruído (ex.: `on`/`off`).

O overlay é desenhado como subtítulo dentro do jogo e é atualizado em
intervalos regulares (não a cada quadro).

---

## 7. Logs

O mod grava logs em um arquivo para facilitar a resolução de problemas.

- **Caminho do log:**
  ```
  <GTA V>\scripts\logs\extinction.log
  ```
- A pasta `logs\` é criada automaticamente quando o mod carrega.
- O mod localiza a pasta `scripts\` real mesmo quando o SHVDN usa *shadow copy*:
  ela procura o arquivo `config\extinction.ini` (âncora) em cada candidato.
- **Nível mínimo de log:** controlado pela configuração
  (`[General] LogLevel`, veja a [seção de configuração](#8-configuração)).

Níveis disponíveis (do menor para o maior):

```
TRACE
DEBUG
INFO
WARNING
ERROR
FATAL
```

Mensagens abaixo do nível configurado são ignoradas. Exemplo de formato:

```
[21:34:12] [INFO] Extinction initialized.
[21:34:13] [INFO] Debug system initialized (enabled=False).
```

---

## 8. Configuração

O arquivo de configuração fica em `scripts\config\extinction.ini`. Os valores
podem ser editados **sem recompilar o mod** — basta recarregar o jogo
(ou recarregar o mod) depois de editar.

Estrutura padrão do arquivo:

```ini
[General]
Enabled=true
Debug=false
LogLevel=Info
LogToFile=true
Version=0.10.3

[Loop]
TickIntervalMs=0
SlowTickIntervalMs=250
SlowTick2IntervalMs=1000
RegularTickIntervalMs=5000

[Debug]
DrawOverlay=false
ShowMetrics=true
ShowFps=true
SystemKey=F10

[Zombie]
MaxHealth=100
AttackDamage=15
MovementClipSet=move_injured_generic
AttackAnimDict=melee@unarmed@streamed_core
AttackAnimName=heavy_punch_a
VisionDistance=90
AcquisitionDistance=70
AttackRange=1.6
LoseTargetDistance=110
InvestigateTimeoutMs=6000
SearchTimeoutMs=10000
AttackCooldownMs=1400
WalkSpeed=0.9
ChaseSpeed=1.8
ChaseRetaskDistance=3
ChaseRetaskIntervalMs=1500

[Type.Walker]
PedModels=a_m_m_hillbilly_01, a_m_m_trampbe_01
Chance=0.5

[Type.Runner]
MaxHealth=60
AttackDamage=12
MovementClipSet=move_m@quick
PedModels=a_m_y_hipster_01, a_m_y_hippy_01
Chance=0.25
WalkSpeed=1.5
ChaseSpeed=3.1
AttackCooldownMs=800

[Type.Brute]
MaxHealth=300
AttackDamage=40
MovementClipSet=move_m@drunk@slow
PedModels=a_m_m_fatlatin_01
Chance=0.15
WalkSpeed=0.5
ChaseSpeed=1.3
AttackCooldownMs=2000

[Type.Screamer]
MaxHealth=50
AttackDamage=8
MovementClipSet=move_injured_generic
PedModels=a_f_m_beach_01, a_f_y_beach_01
Chance=0.1
WalkSpeed=0.8
ChaseSpeed=1.7
ScreamRadius=60
ScreamCooldownMs=4000

[Spawn]
SpawnIntervalMs=1500
MinSpawnDistance=25
MaxSpawnDistance=90

[Population]
AmbientSpawnEnabled=false
MaxGlobal=40
MaxLocal=8
LocalCheckRadius=40

[Despawn]
DeadDespawnDelayMs=10000
CullDistance=120

[Noise]
Enabled=true
GunshotRadius=90
GunshotCooldownMs=150
FootstepRadius=25
FootstepCooldownMs=1000
VehicleRadius=45
VehicleCooldownMs=1000
HearingDistance=80
EventLifetimeMs=4000

[Horde]
MaxActive=2
MinMembers=6
MaxMembers=12
SpawnBatchSize=4
SpawnRingMin=80
SpawnRingMax=160
Radius=15
MigrationSpeed=2
MigrationRange=120
DispersalProximity=12
ScatterRadius=40
MaxHordePlayerDistance=500

[Director]
SunriseHour=6
SunsetHour=18
PopulationDay=20
PopulationNight=40
DayHordeChance=0.02
NightHordeChance=0.15

[Infection]
Enabled=true
Radius=60
IntervalMs=2500
ChancePerCandidate=0.35
MaxConvertsPerTick=3
MinSpawnDistance=12
MaxConvertFraction=0.5
SeedEnabled=true
SeedIntervalMs=10000
SeedBatchSize=2
PedDensityMultiplier=1.5
```

**`[Survival]` — Visual da mochila (Backpack)**

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `BackpackVisualEnabled` | `true` / `false` | `true` | Liga/desliga a visual da mochila no personagem quando equipada. |
| `BackpackVisualComponent` | `-1` / `5` / `9` | `-1` | Componente da roupa para a mochila. `-1` usa padrão: `5` (Freemode) ou `9` (Story Mode). |
| `BackpackVisualDrawable` | `0`..`500` | `0` | ID do drawable da mochila. Para `accs_010_u` (Franklin/player_one undershirt) tente valores até aparecer. Use `BackpackVisualAutoDetect=true` para escanear automaticamente. |
| `BackpackVisualTexture` | `0`..`50` | `0` | ID da textura da mochila. |
| `BackpackVisualAutoDetect` | `true` / `false` | `true` | Quando `true`, escaneia automaticamente drawables validos para a mochila se o configurado for invalido. Recomendado TRUE para Story Mode (Franklin/Michael/Trevor). |
| `BackpackParachuteTint` | `-1` / `0`..`13` | `-1` | Cor do paraquedas vanilla (apenas Freemode). `-1` = padrão. |

Exemplo para usar a skin `accs_010_u` (Franklin/player_one undershirt, gtahash.com/pt/clothes/npc/player_one/undershirts/accs_010_u):
```
[Survival]
BackpackVisualEnabled=true
BackpackVisualComponent=-1
BackpackVisualDrawable=0
BackpackVisualTexture=0
BackpackVisualAutoDetect=true
```

Com `BackpackVisualAutoDetect=true` o mod escanea automaticamente os drawables disponíveis no componente de mochila e aplica o primeiro valido que encontrar para o seu ped (Franklin, Michael ou Trevor).

### Descrição das chaves

**`[General]`**

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` / `false` | `true` | Liga/desliga o mod. |
| `Debug` | `true` / `false` | `false` | Marca o modo debug como ativo na inicialização. |
| `LogLevel` | `Trace`..`Fatal` | `Info` | Nível mínimo de log gravado. |
| `LogToFile` | `true` / `false` | `true` | Liga/desliga a gravação em arquivo. |
| `Version` | string | `0.2.4` | Versão informativa (mantida como referência). |

**`[Loop]`** — controla os intervalos do game loop (em milissegundos). Os
intervalos definem a frequência com que cada faixa de `Tick` é processada.
Usado principalmente para desenvolvimento/performance.

**`[Debug]`**

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `DrawOverlay` | `true` / `false` | `false` | Mostra o overlay na inicialização. |
| `ShowMetrics` | `true` / `false` | `true` | (reservado) mostra métricas futuras. |
| `ShowFps` | `true` / `false` | `true` | (reservado) mostra o FPS no overlay. |
| `SystemKey` | Nome de `System.Windows.Forms.Keys` | `F10` | Abre/fecha o menu único do sistema, incluindo Administração. |

> Evite `F8` (conflito com mod menus como o Menyoo) e `F4` (console do SHVDN).

> O Story Mode não tem chat: use Administração dentro do menu (`F10`) no lugar dos comandos de chat quando estiver
> no modo história. O resultado aparece como notificação na tela.

> As opções `ShowMetrics` e `ShowFps` ainda são **reservadas** — nesta versão
> elas não alteram comportamento; serão implementadas conforme o overlay
> evolui.

**`[Zombie]`** — características base dos zumbis (baseline do `Walker`). Cada
tipo pode sobrescrever as chaves na sua seção `[Type.*]`; as que ele não define
herdam daqui:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `MaxHealth` | int | `100` | Vida máxima de cada zumbi. |
| `AttackDamage` | int | `15` | Dano aplicado ao jogador por golpe. |
| `MovementClipSet` | nome de clip | `move_injured_generic` | Clip de movimento (shambler mancar arrastado; Runner `move_m@quick`, Brute `move_m@drunk@slow`). Vazio desativa. |
| `VisionDistance` | float (m) | `90` | Envelope de "sentido": dentro dele o zumbi detecta/persegue o jogador **mesmo sem linha de visão** (não congela atrás de prédios). |
| `AcquisitionDistance` | float (m) | `70` | (reservado) faixa de aquisição agressiva; a partir da v0.2.2 a detecção é por distância até `VisionDistance`. |
| `AttackRange` | float (m) | `1.6` | Distância em que a perseguição evolui para ataque. |
| `LoseTargetDistance` | float (m) | `110` | Perda de alvo na perseguição (entra em `Searching`). |
| `InvestigateTimeoutMs` | ms | `6000` | Tempo investigando um barulho antes de desistir. |
| `SearchTimeoutMs` | ms | `10000` | Tempo procurando o alvo perdido antes de voltar ao `Idle`. |
| `AttackCooldownMs` | ms | `1400` | Intervalo mínimo entre dois golpes. |
| `WalkSpeed` | float | `0.9` | Velocidade ao andar (não perseguindo). |
| `ChaseSpeed` | float | `1.8` | Velocidade ao perseguir. |
| `ChaseRetaskDistance` | float (m) | `3` | (v0.2.3) Deriva do alvo que força re-emissão do caminho durante a perseguição. |
| `ChaseRetaskIntervalMs` | ms | `1500` | (v0.2.3) Intervalo mínimo entre comandos de perseguição (re-emitir toda frame congela o ped). |
| `MuteSpeech` | `true`/`false` | `true` | Corta falas ambientes (saudações); o grito explícito do Screamer continua permitido. |
| `SpeechMuteMs` | ms | `1500` | Intervalo entre cortes de fala por zumbi (menor = corte mais agressivo). |
| `AudioGlobalCooldownMs` | ms | `1000` | Intervalo mínimo entre vozes audíveis de zumbis; `0` remove o limite global. Configuração global, não sobrescrita por tipo. `[Audio] Enabled=false` silencia as vozes sem desligar a atração de zumbis por ruído. |
| `AttackAnimDict` | string | `melee@unarmed@streamed_core` | (v0.2.5) Dict do golpe — global único; candidatos: `melee@unarmed@streamed_core`, `melee@unarmed@streamed_variations`. |
| `AttackAnimName` | string | `heavy_punch_a` | (v0.2.5) Anim do golpe — candidatos: `heavy_punch_a`, `heavy_punch_b`, `punch_a` (validar no jogo; dict ausente pula anim e mantém dano). |

**`[Type.Walker]` / `[Type.Runner]` / `[Type.Brute]` / `[Type.Screamer]`** —
configuração por tipo de zumbi. As chaves de IA não definidas aqui herdam de
`[Zombie]`:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `PedModels` | lista separada por vírgula | varia | Modelos de ped vanilla usados por esse tipo. |
| `Chance` | float (peso) | varia | Peso na seleção ponderada do tipo (soma normalizada pelo sistema). |
| `MaxHealth` / `AttackDamage` / `WalkSpeed` / `ChaseSpeed` / `AttackCooldownMs` | — | herda de `[Zombie]` | Sobrescreve a baseline para o tipo. |
| `ScreamRadius` | float (m) | `60` | (Screamer) raio do grito que atrai zumbis/hordas; `0` desativa. |
| `ScreamCooldownMs` | ms | `4000` | (Screamer) intervalo mínimo entre gritos. |
| `ScreamSpeech` | fala vanilla | `GENERIC_FRIGHTENED_HIGH` | (Screamer) fala ped vanilla reproduzida no grito. |
| `ScreamSpeechParam` | parâmetro vanilla | `SPEECH_PARAMS_FORCE_SHOUTED` | Intensidade/parâmetros da fala do grito. |

As vozes dos zumbis respeitam `[Audio] Enabled`; o limite global escolhe uma
voz por vez e prioriza gritos pendentes sobre gemidos de perseguição.

> Resumo dos tipos padrão: **Walker** (equilibrado, `Chance=0.5`), **Runner**
> (rápido e frágil, `0.25`), **Brute** (tanque lento, `0.15`) e **Screamer**
> (grita ao atacar, `0.1`). O Brute usa um modelo vanilla maior, pois não há
> como redimensionar peds pela API do ScriptHookVDotNet.

**`[Spawn]`** — geração ambiente:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `SpawnIntervalMs` | ms | `1500` | Intervalo entre tentativas de spawn. |
| `MinSpawnDistance` | float (m) | `25` | Distância mínima do jogador para surgir. |
| `MaxSpawnDistance` | float (m) | `90` | Distância máxima do jogador para surgir. |

Os spawns passam por uma **fila** (drenada em lotes de `[Horde]
SpawnBatchSize`), garantindo que rajadas nunca estourem os tetos de população.
A geração prefere locais fora da visão, mas em áreas abertas cai para pontos à
vista para o ambiente nunca ficar vazio.

**`[Population]`** — limites populacionais:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `AmbientSpawnEnabled` | `true` / `false` | `false` | `false` (recomendado): a população ambiente vem da **infecção** (`[Infection]`), que converte civis. `true`: reativa o gerador clássico que cria peds novos. |
| `MaxGlobal` | int | `40` | Teto global de zumbis no mundo. |
| `MaxLocal` | int | `8` | Máximo de zumbis perto de um mesmo ponto. |
| `LocalCheckRadius` | float (m) | `40` | Raio usado para contar zumbis "locais". |

> Com a infecção ativa, o teto efetivo ambiente é o `MaxGlobal` (o diretor
> dia/noite deixa de limitar a densidade ambiente). Sem infecção, vale o menor
> entre `MaxGlobal` e a população desejada pelo diretor (`[Director]`).

**`[Despawn]`** — remoção de zumbis:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `DeadDespawnDelayMs` | ms | `10000` | Tempo que um cadáver permanece antes de ser removido. |
| `CullDistance` | float (m) | `120` | Zumbis vivos além dessa distância, sem engajamento nem visão, são removidos. |

> Membros de horda são **imunes ao culling** enquanto vivos (só são removidos
> quando a própria horda se dissolve).

> Os zumbis nunca surgem **dentro** do alcance de aquisição sem que o jogador
> perceba: a geração prefere pontos sem linha de visão e faz fallback para
> pontos à vista quando necessário (v0.2.1), para o mundo não ficar vazio em
> áreas abertas.

**`[Noise]`** — sistema de ruído (Phase 2):

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` / `false` | `true` | Liga/desliga a geração de eventos de ruído. |
| `GunshotRadius` | float (m) | `90` | Alcance em que tiros são ouvidos. |
| `GunshotCooldownMs` | ms | `150` | Intervalo mínimo entre eventos de tiro (filtrar rajadas). |
| `FootstepRadius` | float (m) | `25` | Alcance em que corrida/caminhada é ouvida. |
| `FootstepCooldownMs` | ms | `1000` | Intervalo mínimo entre eventos de passo. |
| `VehicleRadius` | float (m) | `45` | Alcance em que motores/veículos em movimento são ouvidos. |
| `VehicleCooldownMs` | ms | `1000` | Intervalo mínimo entre eventos de veículo. |
| `HearingDistance` | float (m) | `80` | Distância máxima em que um zumbi consegue ouvir qualquer evento (raio de audição). |
| `EventLifetimeMs` | ms | `4000` | Duração de cada evento no barramento. |

**`[Horde]`** — formação e comportamento das hordas (Phase 2):

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `MaxActive` | int | `2` | Número máximo de hordas simultâneas. |
| `MinMembers` | int | `3` | Abaixo disso, a horda se dissolve (com 60s de carência). |
| `MaxMembers` | int | `12` | Teto de membros ao formar uma horda. |
| `SpawnBatchSize` | int | `4` | Quantos membros a fila materializa por tick (~250ms). |
| `SpawnRingMin` | float (m) | `80` | Distância mínima do jogador para a horda surgir. |
| `SpawnRingMax` | float (m) | `160` | Distância máxima do jogador para a horda surgir. |
| `Radius` | float (m) | `15` | Raio de agrupação/coesão da horda. |
| `MigrationSpeed` | float | `2` | Velocidade de deslocamento durante migração. |
| `MigrationRange` | float (m) | `120` | Alcance de cada salto de migração (objetivo móvel). |
| `DispersalProximity` | float (m) | `12` | Chegou a essa distância do objetivo → dispersa. |
| `ScatterRadius` | float (m) | `40` | Raio de dispersão dos membros ao dissolver. |
| `MaxHordePlayerDistance` | float (m) | `500` | Jogador além dessa distância da horda → ela se dissolve. |

> Quando não há engajamento nem ruído, as hordas **marcham em direção ao
> jogador** (v0.2.1) em vez de vagar indefinidamente pelo mapa, para que os
> grupos cheguem e lutem.

**`[Director]`** — dificuldade global pelo ciclo dia/noite (Phase 2):

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `SunriseHour` | float (h) | `6` | Hora do amanhecer (define "dia"). |
| `SunsetHour` | float (h) | `18` | Hora do anoitecer (define "noite"). |
| `PopulationDay` | int | `20` | População-alvo durante o dia. |
| `PopulationNight` | int | `40` | População-alvo durante a noite. |
| `DayHordeChance` | float (0..1) | `0.02` | Chance de formar horda durante o dia (por tentativa). |
| `NightHordeChance` | float (0..1) | `0.15` | Chance de formar horda à noite. |

**`[Infection]`** — tomada do mundo por conversão de civis (v0.2.2):

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` / `false` | `true` | Liga/desliga a infecção ambiente. |
| `Radius` | float (m) | `60` | Raio ao redor do jogador onde civis são avaliados para conversão. |
| `IntervalMs` | ms | `2500` | Intervalo entre varreduras de conversão. |
| `ChancePerCandidate` | float (0..1) | `0.35` | Chance de cada civil elegível virar zumbi na varredura. |
| `MaxConvertsPerTick` | int | `3` | Máximo de conversões por varredura. |
| `MinSpawnDistance` | float (m) | `12` | Raio mínimo do jogador (peds muito próximos não são convertidos). |
| `MaxConvertFraction` | float (0..1) | `0.5` | Fração máxima dos candidatos convertidos por varredura. |
| `SeedEnabled` | `true` / `false` | `true` | (v0.2.3) Quando uma varredura não acha civil para converter, "planta" zumbis novos pelo anel de spawn (áreas vazias nunca ficam sem ação). |
| `SeedIntervalMs` | ms | `10000` | (v0.2.3) Intervalo mínimo entre dois eventos de "plantio". |
| `SeedBatchSize` | int | `2` | (v0.2.3) Quantos zumbis cada evento de plantio tenta criar. |
| `PedDensityMultiplier` | float | `1.5` | (v0.2.3) Multiplicador de densidade de civis aplicado todo frame (mais vítimas para converter). `1.0`/abaixo não mexe na densidade. |

> Peds **nunca** convertidos: o próprio jogador, peds mortos/em veículos e peds
> de missão crítica. Sempre que um civil é convertido, ele passa a contar no
> `MaxGlobal` — com a infecção ativa esse teto é o limite ambiente efetivo.

**`[DeadWorld]`** — mundo morto (v0.4.x): suprime população ambiente independente da infecção.

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` / `false` | `false` | Liga o modo mundo morto (densidades zeradas, trânsito/cops suprimidos). |
| `GlobalCleanupRadiusM` | float (m) | `0` | Raio de limpeza global ao redor do jogador. `0` = usa apenas `CleanupRadius` de `[Infection]`. |
| `DeleteOnScreenVehicles` | `true` / `false` | `false` | Deleta veículos com motorista NPC **e veículos sem motorista** (carros fantasma) mesmo na tela. Whitelist de player/missão/evento/garagem respeitada. |
| `DisableAbandonedVehicles` | `true` / `false` | `true` | Desliga o spawn de veículos abandonados (incluindo o motorista skater) enquanto o mundo morto está ativo. |
| `DisableDistantTraffic` | `true` / `false` | `true` | Desliga o trânsito distante enquanto o mundo morto está ativo. |
| `DisableAnimalSpawner` | `true` / `false` | `true` | Desliga o spawn de animais enquanto o mundo morto está ativo. |
| `RemoveShockingEvents` | `true` / `false` | `false` | Remove eventos chocantes (sirenes, gritos, acidentes) todo frame enquanto o mundo morto está ativo. |

> Carros "fantasma" (veículos naturais do jogo sem ped dirigindo) são tratados como trânsito e removidos quando `DeleteOnScreenVehicles=true`. Com o padrão `false` eles são preservados apenas se estiverem na tela; fora dela seguem sendo limpos pelo passe periódico.

**`[Population]`** — população global de zumbis.

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `AmbientSpawnEnabled` | `true` / `false` | `false` | Liga o spawner clássico de zumbis novos ao redor do player. `false` faz a população vir só da conversão de civis via `[Infection]`. |
| `AmbientWithInfection` | `true` / `false` | `false` | Permite spawn direto de zumbis mesmo com `[Infection] TotalInfection=true` (sem civis para converter). |
| `MaxGlobal` | int | `60` | Teto global de zumbis vivos ao mesmo tempo. |
| `MaxLocal` | int | `12` | Máximo de zumbis em um único local (raio `LocalCheckRadius`). |
| `LocalCheckRadius` | float (m) | `40` | Raio usado para contar zumbis "locais". |
| `ProximityBoostEnabled` | `true` / `false` | `false` | Quando poucos zumbis estão perto do player, relaxa a distância mínima para spawnar mais perto e mais rápido. |
| `ProximityMinZombies` | int | `4` | Mínimo de zumbis desejados perto do player antes do boost relaxar. |
| `ProximityRadiusM` | float (m) | `60` | Raio ao redor do player considerado "perto". |

**`[Spawn]`** — regras de spawn de zumbis.

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `SpawnIntervalMs` | ms | `1000` | Intervalo entre tentativas de spawn ambiente. Mais baixo = zumbis aparecem mais rápido. |
| `MinSpawnDistance` | float (m) | `25` | Nunca spawn mais perto que isso (metros). |
| `MaxSpawnDistance` | float (m) | `90` | Nunca spawn mais longe que isso (metros). |
| `ProximityMinSpawnDistanceM` | float (m) | `12` | Distância mínima relaxada quando `ProximityBoostEnabled` está ativo. |

**`[Infection]`** — seed de zumbis quando não há civis para converter.

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `SeedEnabled` | `true` / `false` | `true` | Planta zumbis novos quando uma varredura não acha civil para converter. |
| `SeedIntervalMs` | ms | `10000` | Intervalo mínimo entre eventos de plantio. |
| `SeedBatchSize` | int | `2` | Quantos zumbis cada evento de plantio tenta criar. |
| `SeedBatchSizeLowPopulation` | int | `4` | Quantos zumbis plantar quando poucos estão perto do player. |
| `SeedIntervalLowPopulationMs` | ms | `4000` | Intervalo de plantio quando população local está baixa. |
| `SeedProximityRadiusM` | float (m) | `60` | Raio ao redor do player para considerar população baixa. |
| `SeedProximityMinZombies` | int | `3` | Mínimo de zumbis perto do player para disparar plantio agressivo. |

---

## 9. Desinstalar / desativar

- **Desativar temporariamente:** edite `scripts\config\extinction.ini` e
  altere `[General] Enabled` para `false`. Depois reinicie/recarregue o jogo.
- **Desinstalar:** remova os arquivos abaixo da pasta `scripts\`:
  ```
  Extinction.dll
  config\extinction.ini
  ```
  O log (`logs\extinction.log`) também pode ser removido se não for mais útil.

> Lembre-se de **não** remover os arquivos do Script Hook V nem do
> ScriptHookVDotNet, somente os arquivos deste mod.

---

## 10. Solução de problemas

| Problema | Possível causa / solução |
| --- | --- |
| O mod não carrega | Confirme que Script Hook V e ScriptHookVDotNet 3 estão instalados e que o GTA V está no Story Mode. |
| `Extinction.dll` não aparece nas DLLs carregadas | Verifique se a DLL está em `scripts\` e se os runtimes do SHVDN estão presentes. |
| Não encontra o arquivo de log | Verifique se `LogToFile=true`. O diretório `scripts\logs\` é criado automaticamente e o log é gravado em `scripts\logs\extinction.log` (o mod resolve a pasta real do script mesmo quando o SHVDN usa shadow copy). |
| Comando não faz nada | No Story Mode não existe chat (`T`): use os atalhos F6/F7/F10/F12 (configuráveis em `[Debug]`). Os comandos de chat só funcionam com chat/console habilitado. |
| Overlay não aparece | Abra Administração no menu (`F10`) e ligue o overlay por lá (ou `/extinction overlay on`). |
| Zumbis ficam em `0/0` e nada surge | Confira o log (`scripts\logs\extinction.log`). Com a infecção ativa (v0.2.2+), a população ambiente vem da **conversão de civis**; desde a v0.2.3, quando a varredura não acha civil (área vazia) a infecção **planta zumbis novos** pelo anel de spawn a cada `SeedIntervalMs`. Spawns/hotkeys precisam do jogador fora do menu/pausa. |
| Zumbis ficam **parados** e não atacam | Bug crítico da v0.2.3: o `GameLoop` deixava `ZombieManager`/`HordeManager` sem tickar (corrigido na **v0.2.4**). Atualize para 0.2.4 e confira `Zombie telemetry` no log a cada 20s — deve mostrar `chasing/attacking > 0`. Se ainda zerar, confira `VisionDistance`/`AttackRange` no `.ini`. |
| Horda formada mas **nenhum zumbi aparece** | A horda surge a 80–160m e **marcha até você**; os membros levam ~1s para materializar (carga de modelo). Se mesmo assim nada surgir, veja o log em `scripts\logs\extinction.log`. |
| `F10` para de funcionar | Algum outro mod pode estar capturando a tecla; troque `SystemKey` em `[Debug]` no `.ini`. |
| Quero nível de log mais detalhado | Ajuste `[General] LogLevel` para `Debug` ou `Trace`. |

Se ainda houver problemas, confira o arquivo de log
`scripts\logs\extinction.log` — ele registra erros de inicialização e exceções
em tempo de execução.

---

## 11. Estado atual e próximos passos

**Implementado (Phase 0):**

- entrada do mod e loop de jogo;
- logger centralizado;
- configuração externa (INI);
- overlay e comandos de debug.

**Implementado (Phase 1 — Zombies):**

- IA de zumbi por máquina de estados (idle / investigar / perseguir / atacar /
  procurar / morto);
- geração ambiente de zumbis ao redor do jogador com limites de população;
- ataque com dano, morte (ragdoll) e remoção (despawn com período de graça);
- visual com peds vanila (roupa aleatória, pele pálida, andar cambaleante);
- novos comandos e contador de zumbis no overlay;
- seções `[Zombie]`, `[Spawn]`, `[Population]`, `[Despawn]` no `.ini`.

**Implementado (Phase 2 — Hordes):**

- 4 tipos de zumbi (`Walker`, `Runner`, `Brute`, `Screamer`) com seleção
  ponderada e seções `[Type.*]`;
- sistema de ruído (tiros, passos, veículos, gritos) que zumbis ouvem e
  investigam;
- hordas (FSM: dormant / roaming / investigating / migrating / attacking /
  dispersing) que migram, atacam e se dissolvem;
- director dia/noite (população 20/40 e horde chance) via `IPopulationDirector`;
- fila de spawn (lotes de `SpawnBatchSize`) e imunidade de membros de horda ao
  culling;
- comandos `spawn horde`, `types`, `noise` e overlay com `Spawn Queue`,
  `Hordes`, `Noise` e `Time (Day/Night)`;
- menu único (`F10`) com Administração (Zumbis/Eventos/Player/Itens/Mundo) e notificações — o Story Mode não tem chat;
- seções `[Type.*]`, `[Noise]`, `[Horde]`, `[Director]` no `.ini`.

**Correções da v0.2.1:**

- zumbis passam a perseguir de forma agressiva (`ZombieSight`: adquire ≤~70m
  mesmo sem visão; ≤~90m com linha de visão) e ociosos **vagam** em vez de
  ficar congelados;
- spawn ambiente funciona sozinho (fallback para locais à vista em áreas
  abertas, raio 25–90m, sanidade de chão `WorldGeometry`);
- hordas aparecem de verdade (raio 80–160m, pipeline de spawn
  unificado, membros materializam) e **marcham até o jogador**;
- civis/veículos não bloqueiam mais a visão do zumbi (só geometria sólida).

**Adições da v0.2.2:**

- **infecção do mundo** (`[Infection]`): civis existentes ao redor do jogador
  são **convertidos em zumbis** — com `max` de conversões por varredura,
  chance por candidato e teto `MaxGlobal` como densidade ambiente
  (substitui o gate do diretor);
- zumbis **não congelam** mais: detecção por proximidade até `VisionDistance`
  (sem exigir linha de visão) e re-emissão periódica do wander dos ociosos;
- seção `[Infection]` e chave `[Population] AmbientSpawnEnabled=false` no
  `.ini`.

**Correções da v0.2.3:**

- **zumbis realmente atacam**: o estado `Attacking` entra em **combate real**
  (`TASK_COMBAT_PED`) em vez de só ficar parado; o `Chasing` para de reemitir
  o caminho toda frame (o que congelava o ped) — agora re-caminha conforme o
  alvo deriva (`ChaseRetaskDistance`) ou a cada `ChaseRetaskIntervalMs`;
- **áreas vazias nunca ficam sem ação**: varredura sem civil converteu →
  **plantio** de zumbis novos pelo anel de spawn (`SeedEnabled/SeedIntervalMs/
  SeedBatchSize`);
- **densidade de civis** opcional (`PedDensityMultiplier`) para haver mais
  vítimas para converter;
- peds do mod são marcados `IsPersistent` (o jogo não os apaga no meio da
  perseguição);
- **logs diagnósticos**: cada varredura registra `screened/candidates/budget/
  converted` e o histograma `Zombie telemetry` (estados + distância média)
  aparece a cada 20s em `scripts\logs\extinction.log`.

**Correções da v0.2.4 (raiz do "imóvel igual antes / Phase 1 funcionava"):**

- **dispatch do `GameLoop`**: `ZombieManager` (`Slow`) e `HordeManager`
  (`Regular`) ficavam famintos atrás de `NoiseManager`/`DebugManager` (um
  timestamp por frequência); agora um timestamp por sistema — convertidos
  saem do `Idle`, perseguem e entram em `TASK_COMBAT_PED` com dano real;
- `ChaseRetask` passa a medir deriva do alvo (`nowTarget.DistanceTo(lastTarget)`);
- `Attacking` não reemite combate a cada 1.5s no meio do golpe.

**Em desenvolvimento (próximas fases):**

- sobrevivência (fome, sede, stamina, infecção);
- loot e inventário;
- zonas, sobreviventes, abrigo, progressão e salvamento.

Consulte [PROJECT_PLAN.md](PROJECT_PLAN.md), [docs/roadmap.md](docs/roadmap.md)
e [docs/architecture.md](docs/architecture.md) para mais detalhes sobre o
planejamento e a arquitetura do projeto.
