# GTA V: Extinction — Guia de Uso

> **Versão:** 0.1.0 (Phase 1 — Zombies)
> Este guia descreve como instalar, configurar e usar o mod **GTA V: Extinction**
> no estado atual do desenvolvimento.

---

## 1. O que é o mod

**GTA V: Extinction** é um mod de sobrevivência zumbi para GTA V Single-Player,
desenvolvido do zero em C# usando ScriptHookVDotNet 3.

No estado atual (**Phase 1 — Zombies**), o mod carrega dentro do jogo, fornece a
infraestrutura de debug/config/log **e já possui Zumbis Funcionais**:

- população ambiente de zumbis que surge ao redor do jogador (fora do campo de
  visão), respeitando limites de população globais e locais;
- IA por máquina de estados: `Idle` (parado) → `Investigating` (investigando
  barulho) → `Chasing` (perseguindo) → `Attacking` (atacando) →
  `Searching` (procurando o alvo perdido) → `Idle`;
- zumbis perseguem o jogador, atacam com dano, morrem (ragdoll), e são
  removidos do mundo após um período ou quando ficam irrelevantes;
- visual sem assets custom: peds vanila com roupa aleatória, pele pálida e
  andar cambaleante (clips de movimento);
- logger centralizado (arquivo de log);
- configuração externa via arquivo `.ini` (sem precisar recompilar);
- sistema de debug (overlay e comandos no chat).

As hordas e a jogabilidade de sobrevivência serão adicionados em fases futuras
(fase 2 em diante do [PROJECT_PLAN.md](PROJECT_PLAN.md)).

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
[HH:MM:SS] [INFO] Initializing Extinction v0.1.0.
[HH:MM:SS] [INFO] Extinction initialized.
[HH:MM:SS] [INFO] Extinction v0.1.0 loaded successfully.
```

O caminho do log e a criação da pasta de logs: veja a seção [Logs](#7-logs).

---

## 5. Comandos no chat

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
| `/extinction clear zombies` | Remove todos os zumbis do mundo. |

### Exemplos

```
/extinction
/extinction debug on
/extinction debug off
/extinction overlay on
/extinction status
/extinction zombies
/extinction spawn zombie 5
/extinction clear zombies
```

Também é possível usar `1`/`0` ou `true`/`false` no lugar de `on`/`off`:

```
/extinction debug 1
/extinction overlay false
```

---

## 6. Atalhos de teclado

Os atalhos são processados pelo sistema de debug e são **configuráveis** pelo
arquivo `.ini` (chaves `OverlayKey` e `DebugKey` em `[Debug]`). Os padrões são:

| Tecla | Ação | Chave no `.ini` |
| --- | --- | --- |
| `F9` | Liga / desliga o overlay de status na tela. | `OverlayKey` |
| `F11` | Habilita / desabilita o modo debug globalmente. | `DebugKey` |

> As teclas `F8` e `F4` foram **evitadas por padrão**: `F8` conflita com mod
> menus como o **Menyoo**, e `F4` abre o console do ScriptHookVDotNet.
> Qualquer tecla válida (nome de `System.Windows.Forms.Keys`, ex.: `Home`,
> `NumPad1`) pode ser usada editando o `.ini`.

### O que o overlay mostra

Quando ativado, o overlay exibe uma legenda de debug com:

- `Version` — versão do mod;
- `Running` — se o mod está em execução;
- `Debug` — se o modo debug está ativo;
- `Zombies` — número de zumbis ativos / máximo global (ex.: `12/40`).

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
Version=0.1.0

[Loop]
TickIntervalMs=0
SlowTickIntervalMs=250
SlowTick2IntervalMs=1000
RegularTickIntervalMs=5000

[Debug]
DrawOverlay=false
ShowMetrics=true
ShowFps=true
OverlayKey=F9
DebugKey=F11

[Zombie]
MaxHealth=100
AttackDamage=15
MovementClipSet=move_m@drunk@verydrunk
VisionDistance=45
AcquisitionDistance=50
AttackRange=1.6
LoseTargetDistance=60
InvestigateTimeoutMs=6000
SearchTimeoutMs=10000
AttackCooldownMs=1400
WalkSpeed=0.9
ChaseSpeed=1.8

[Spawn]
SpawnIntervalMs=1500
MinSpawnDistance=45
MaxSpawnDistance=120

[Population]
MaxGlobal=40
MaxLocal=8
LocalCheckRadius=40

[Despawn]
DeadDespawnDelayMs=10000
CullDistance=120
```

### Descrição das chaves

**`[General]`**

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `Enabled` | `true` / `false` | `true` | Liga/desliga o mod. |
| `Debug` | `true` / `false` | `false` | Marca o modo debug como ativo na inicialização. |
| `LogLevel` | `Trace`..`Fatal` | `Info` | Nível mínimo de log gravado. |
| `LogToFile` | `true` / `false` | `true` | Liga/desliga a gravação em arquivo. |
| `Version` | string | `0.1.0` | Versão informativa (mantida como referência). |

**`[Loop]`** — controla os intervalos do game loop (em milissegundos). Os
intervalos definem a frequência com que cada faixa de `Tick` é processada.
Usado principalmente para desenvolvimento/performance.

**`[Debug]`**

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `DrawOverlay` | `true` / `false` | `false` | Mostra o overlay na inicialização. |
| `ShowMetrics` | `true` / `false` | `true` | (reservado) mostra métricas futuras. |
| `ShowFps` | `true` / `false` | `true` | (reservado) mostra o FPS no overlay. |
| `OverlayKey` | Nome de `System.Windows.Forms.Keys` | `F9` | Tecla que liga/desliga o overlay. |
| `DebugKey` | Nome de `System.Windows.Forms.Keys` | `F11` | Tecla que liga/desliga o modo debug. |

> Evite `F8` (conflito com mod menus como o Menyoo) e `F4` (console do SHVDN).

> As opções `ShowMetrics` e `ShowFps` ainda são **reservadas** — nesta versão
> elas não alteram comportamento; serão implementadas conforme o overlay
> evolui.

**`[Zombie]`** — características dos zumbis (Phase 1: apenas `Walker`):

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `MaxHealth` | int | `100` | Vida máxima de cada zumbi. |
| `AttackDamage` | int | `15` | Dano aplicado ao jogador por golpe. |
| `MovementClipSet` | nome de clip | `move_m@drunk@verydrunk` | Clip de movimento (andar cambaleante). Vazio desativa. |
| `VisionDistance` | float (m) | `45` | Alcance de visão do zumbi. |
| `AcquisitionDistance` | float (m) | `50` | Distância em que um jogador visível inicia a perseguição. |
| `AttackRange` | float (m) | `1.6` | Distância em que a perseguição evolui para ataque. |
| `LoseTargetDistance` | float (m) | `60` | Perda de alvo na perseguição (entra em `Searching`). |
| `InvestigateTimeoutMs` | ms | `6000` | Tempo investigando um barulho antes de desistir. |
| `SearchTimeoutMs` | ms | `10000` | Tempo procurando o alvo perdido antes de voltar ao `Idle`. |
| `AttackCooldownMs` | ms | `1400` | Intervalo mínimo entre dois golpes. |
| `WalkSpeed` | float | `0.9` | Velocidade ao andar (não perseguindo). |
| `ChaseSpeed` | float | `1.8` | Velocidade ao perseguir. |

**`[Spawn]`** — geração ambiente:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `SpawnIntervalMs` | ms | `1500` | Intervalo entre tentativas de spawn. |
| `MinSpawnDistance` | float (m) | `45` | Distância mínima do jogador para surgir. |
| `MaxSpawnDistance` | float (m) | `120` | Distância máxima do jogador para surgir. |

**`[Population]`** — limites populacionais:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `MaxGlobal` | int | `40` | Teto global de zumbis no mundo. |
| `MaxLocal` | int | `8` | Máximo de zumbis perto de um mesmo ponto. |
| `LocalCheckRadius` | float (m) | `40` | Raio usado para contar zumbis "locais". |

**`[Despawn]`** — remoção de zumbis:

| Chave | Valores | Padrão | Descrição |
| --- | --- | --- | --- |
| `DeadDespawnDelayMs` | ms | `10000` | Tempo que um cadáver permanece antes de ser removido. |
| `CullDistance` | float (m) | `120` | Zumbis vivos além dessa distância, sem engajamento nem visão, são removidos. |

> Os zumbis nunca surgem dentro do campo de visão do jogador: a geração é
> rejeitada quando há linha de visão desobstruída até o ponto candidato.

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
| Comando não faz nada | Confirme a sintaxe: deve começar com `/` e usar o prefixo `extinction` (ex.: `/extinction status`). |
| Overlay não aparece | Pressione `F9` (ou `/extinction overlay on`) para ligar o overlay. |
| `F9`/`F11` param de funcionar | Algum outro mod pode estar capturando a tecla; troque para outra tecla em `[Debug] OverlayKey`/`DebugKey` no `.ini`. |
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

**Em desenvolvimento (próximas fases):**

- hordas (director, migração, novos tipos de zumbi);
- sobrevivência (fome, sede, stamina, infecção);
- loot e inventário;
- zonas, sobreviventes, abrigo, progressão e salvamento.

Consulte [PROJECT_PLAN.md](PROJECT_PLAN.md), [docs/roadmap.md](docs/roadmap.md)
e [docs/architecture.md](docs/architecture.md) para mais detalhes sobre o
planejamento e a arquitetura do projeto.
