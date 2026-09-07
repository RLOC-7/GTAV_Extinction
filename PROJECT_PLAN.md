Claro. Abaixo está um **documento-base de projeto** pensado para você entregar diretamente ao seu agent CLI. A ideia é criar **GTA V: Extinction** do zero, usando _Simple Zombies_ apenas como referência de experiência/mecânicas, sem copiar código ou assets proprietários.

 # GTA V: Extinction

 > **Projeto:** GTA V: Extinction\
>  **Plataforma:** GTA V — Single-Player / Story Mode\
>  **Tipo:** Total Conversion / Zombie Survival Mod\
>  **Linguagem principal:** C#\
>  **Status:** Planejamento / Fase 0\
>  **Objetivo:** Criar uma experiência completa de sobrevivência durante um apocalipse zumbi em Los Santos.

---

 # 1\. Visão do projeto

 **GTA V: Extinction** será um mod de sobrevivência zumbi para GTA V Single-Player.

 O jogador deverá sobreviver em uma Los Santos devastada por uma epidemia, enfrentando:

 - hordas de infectados;
- escassez de recursos;
- fome e sede;
- falta de munição;
- sobreviventes hostis;
- sobreviventes aliados;
- áreas extremamente perigosas;
- eventos dinâmicos;
- exploração;
- construção e evolução de abrigos;
- progressão do personagem.

 O projeto será desenvolvido **do zero**.

 O **Simple Zombies** poderá ser utilizado como referência de design e análise de funcionalidades, mas o projeto não deverá copiar código, assets ou implementar componentes proprietários sem autorização.

---

 # 2\. Princípios do projeto

 ## 2.1 Modularidade

 Nenhum sistema importante deve depender diretamente de outro sistema.

 Exemplo:

```
Core
 ├── ZombieSystem
 ├── SurvivalSystem
 ├── LootSystem
 ├── AI
 ├── WorldSystem
 ├── HordeSystem
 ├── SurvivorSystem
 ├── ShelterSystem
 ├── UI
 └── SaveSystem
```

 Cada sistema deverá possuir uma interface clara.

---

 ## 2.2 Configuração externa

 Valores de gameplay não devem ficar hardcoded sempre que possível.

 Exemplo:

```
[Zombie]
MaxPopulation=40
SpawnDistance=60
DespawnDistance=120
HearingDistance=80
AttackDamage=15
```

 O objetivo é permitir balanceamento sem recompilar o mod.

---

 ## 2.3 Performance first

 GTA V possui um mundo enorme.

 Portanto:

 - não criar entidades desnecessariamente;
- limitar quantidade de NPCs;
- utilizar pooling quando apropriado;
- atualizar IA em intervalos diferentes;
- evitar loops extremamente frequentes;
- remover entidades fora do contexto;
- evitar processamento pesado no thread principal;
- utilizar cache;
- monitorar tempo de execução dos sistemas.

 A performance deverá ser considerada desde a primeira versão.

---

 # 3\. Objetivos do MVP

 A primeira versão jogável deverá conter somente o necessário para validar o conceito.

 ## MVP v0.1

 O jogador entra no mundo e encontra:

```
Player
  ↓
Zombie Manager
  ↓
Spawn
  ↓
Zombie AI
  ↓
Detection
  ↓
Chase
  ↓
Attack
  ↓
Death
```

 Funcionalidades:

 - carregamento do mod;
- configuração;
- logging;
- identificação do jogador;
- spawn de zumbis;
- limite global de zumbis;
- detecção do jogador;
- perseguição;
- ataque;
- morte;
- despawn;
- cleanup;
- comando/debug para testes.

 Não implementar inventário, crafting ou fome na primeira versão.

---

 # 4\. Arquitetura

 ## 4.1 Estrutura inicial

```
GTA-V-Extinction/
│
├── README.md
├── LICENSE
├── CHANGELOG.md
├── CONTRIBUTING.md
├── .gitignore
│
├── docs/
│   ├── architecture.md
│   ├── gameplay.md
│   ├── performance.md
│   ├── modding.md
│   └── roadmap.md
│
├── src/
│   └── Extinction/
│       │
│       ├── Core/
│       │   ├── Extinction.cs
│       │   ├── GameContext.cs
│       │   ├── Logger.cs
│       │   ├── Configuration.cs
│       │   └── ServiceContainer.cs
│       │
│       ├── Zombies/
│       │   ├── ZombieManager.cs
│       │   ├── Zombie.cs
│       │   ├── ZombieFactory.cs
│       │   ├── ZombieSpawner.cs
│       │   ├── ZombieAI.cs
│       │   ├── ZombiePool.cs
│       │   └── ZombieType.cs
│       │
│       ├── World/
│       │   ├── WorldManager.cs
│       │   ├── SpawnPoint.cs
│       │   ├── ZoneManager.cs
│       │   └── Zone.cs
│       │
│       ├── Player/
│       │   ├── PlayerManager.cs
│       │   ├── PlayerState.cs
│       │   └── PlayerEffects.cs
│       │
│       ├── Survival/
│       │   ├── SurvivalManager.cs
│       │   ├── HungerSystem.cs
│       │   ├── ThirstSystem.cs
│       │   └── StaminaSystem.cs
│       │
│       ├── Loot/
│       │   ├── LootManager.cs
│       │   ├── LootTable.cs
│       │   ├── LootContainer.cs
│       │   └── LootItem.cs
│       │
│       ├── Horde/
│       │   ├── HordeManager.cs
│       │   ├── Horde.cs
│       │   └── HordeDirector.cs
│       │
│       ├── Survivors/
│       │   ├── SurvivorManager.cs
│       │   ├── Survivor.cs
│       │   ├── SurvivorAI.cs
│       │   └── SurvivorFaction.cs
│       │
│       ├── Shelter/
│       │   ├── ShelterManager.cs
│       │   ├── Shelter.cs
│       │   └── ShelterUpgrade.cs
│       │
│       ├── Events/
│       │   ├── EventManager.cs
│       │   ├── WorldEvent.cs
│       │   └── EventType.cs
│       │
│       ├── UI/
│       │   ├── HudManager.cs
│       │   └── DebugOverlay.cs
│       │
│       ├── Save/
│       │   ├── SaveManager.cs
│       │   └── SaveData.cs
│       │
│       └── Debug/
│           ├── DebugManager.cs
│           └── DebugCommands.cs
│
├── config/
│   ├── extinction.ini
│   ├── zombies.ini
│   ├── loot.ini
│   ├── zones.ini
│   └── events.ini
│
├── assets/
│   ├── models/
│   ├── textures/
│   ├── audio/
│   └── ui/
│
└── tests/
    ├── CoreTests/
    └── SystemTests/
```

 A estrutura poderá ser alterada conforme a implementação revelar necessidades melhores.

---

 # 5\. Core

 O Core será responsável pela infraestrutura do mod.

 ## Responsabilidades

 - inicialização;
- shutdown;
- configuração;
- logging;
- ciclo principal;
- gerenciamento de serviços;
- tratamento de exceções;
- versão do mod;
- debug.

 Fluxo:

```
Game Start
    ↓
Extinction.Initialize()
    ↓
Load Configuration
    ↓
Initialize Services
    ↓
Register Events
    ↓
Start Game Loop
```

---

 # 6\. Game Loop

 Não colocar toda a lógica em um único loop.

 Utilizar diferentes frequências.

 Exemplo conceitual:

```
Every frame
 ├── Input
 └── Critical player state

Every 100ms
 └── Nearby zombie state

Every 250ms
 └── Zombie AI

Every 500ms
 └── Spawn manager

Every 1s
 ├── Survival
 ├── Horde director
 └── World events

Every 5s
 ├── Cleanup
 ├── Population analysis
 └── Save/autosave checks
```

 Os intervalos deverão ser configuráveis.

---

 # 7\. Zombie System

 Este será um dos sistemas centrais.

 ## 7.1 Zombie

 Cada zumbi deverá possuir:

```
ID
Entity
Type
State
Health
Target
LastKnownTargetPosition
SpawnTime
LastUpdate
LastDamageTime
```

---

 # 8\. Estados da IA

 Inicialmente:

```
Idle
  ↓
Investigating
  ↓
Alert
  ↓
Chasing
  ↓
Attacking
  ↓
Searching
  ↓
Wandering
```

 Estados adicionais:

```
Stunned
Dead
Despawning
```

 Máquina de estados:

```
             ┌──────────────┐
             │     IDLE     │
             └──────┬───────┘
                    │ stimulus
                    ▼
             ┌──────────────┐
             │ INVESTIGATE  │
             └──────┬───────┘
                    │ player detected
                    ▼
             ┌──────────────┐
             │    CHASE     │
             └──────┬───────┘
                    │ close
                    ▼
             ┌──────────────┐
             │    ATTACK    │
             └──────┬───────┘
                    │ lost target
                    ▼
             ┌──────────────┐
             │   SEARCH     │
             └──────┬───────┘
                    │ timeout
                    ▼
                  IDLE
```

---

 # 9\. Detecção

 Zumbis não deverão simplesmente "saber" onde o jogador está.

 Utilizar estímulos:

 ## Visão

 Considerar:

 - distância;
- campo de visão;
- obstáculos;
- iluminação, se viável;
- direção do jogador.

 ## Audição

 Eventos que podem gerar ruído:

 - tiros;
- explosões;
- buzinas;
- veículos;
- portas;
- colisões;
- jogador correndo;
- outros NPCs;
- alarmes.

 Modelo:

```
Noise
{
    Position
    Intensity
    Radius
    Type
    Timestamp
}
```

 Exemplo:

```
PISTOL SHOT
Intensity: 70
Radius: 80m
```

---

 # 10\. Hordas

 Não criar uma horda simplesmente como "30 zumbis spawnados".

 Uma horda deverá ser uma entidade lógica:

```
Horde
 ├── ID
 ├── Center
 ├── Radius
 ├── Members
 ├── State
 ├── Destination
 └── ThreatLevel
```

 Estados:

```
Dormant
Roaming
Investigating
Migrating
Attacking
Dispersing
```

---

 # 11\. Zombie Director

 O `HordeDirector` deverá controlar a dificuldade global.

 Entradas:

```
Day
PlayerLocation
PlayerNoise
Population
RecentCombat
ZoneDanger
PlayerProgression
```

 Saída:

```
DesiredZombiePopulation
HordeProbability
SpawnIntensity
ZombieTypes
EventProbability
```

 Isso permitirá criar dificuldade dinâmica.

---

 # 12\. Tipos de zumbi

 Primeira versão:

 ### Walker

 - lento;
- pouca resistência;
- comportamento básico.

 ### Runner

 - rápido;
- menor vida;
- perigoso em perseguições.

 ### Brute

 - lento;
- muita vida;
- alto dano.

 ### Screamer

 - fraco;
- emite grito;
- atrai outros zumbis.

 Os tipos devem ser configuráveis.

---

 # 13\. Spawn System

 Nunca spawnar zumbis diretamente em cima do jogador.

 O `ZombieSpawner` deverá:

 1. obter posição do jogador;
2. escolher região;
3. gerar candidatos;
4. verificar distância;
5. verificar terreno;
6. verificar visibilidade;
7. verificar quantidade local;
8. verificar população global;
9. criar entidade.

 Exemplo:

```
Player
   ↓
Spawn Director
   ↓
Candidate Positions
   ↓
Validation
   ↓
Zombie Factory
   ↓
Zombie Pool
   ↓
World
```

---

 # 14\. Despawn

 Despawn deverá ser inteligente.

 Condições possíveis:

```
distance > threshold
AND
not engaged
AND
not visible
AND
not important
```

 Zumbis envolvidos em uma horda/evento importante não devem desaparecer simplesmente porque ultrapassaram uma distância.

---

 # 15\. Zombie Pool

 Investigar reutilização de entidades para reduzir custo de criação/destruição.

 Conceito:

```
Pool
 ├── Available
 └── Active
```

 Quando necessário:

```
Acquire()
```

 Quando terminado:

```
Release()
```

 A implementação deverá ser validada contra as limitações da engine antes de ser adotada definitivamente.

---

 # 16\. Survival System

 Depois do MVP.

 Status do jogador:

```
Health
Hunger
Thirst
Stamina
Infection
Bleeding
Fatigue
```

 Exemplo:

```
Hunger: 0 ───────────── 100
Thirst: 0 ───────────── 100
```

 Valores deverão diminuir gradualmente.

---

 # 17\. Infecção

 Sistema opcional, mas importante para a identidade do mod.

 Uma mordida poderá gerar:

```
Exposure
   ↓
Infection Chance
   ↓
Incubation
   ↓
Symptoms
   ↓
Critical
```

 A infecção não deverá necessariamente significar morte instantânea.

 Poderá existir:

 - antibiótico;
- tratamento;
- imunidade rara;
- progressão;
- efeitos temporários.

---

 # 18\. Loot System

 Objetivo: tornar a exploração relevante.

 Locais:

```
Houses
Stores
Hospitals
Police Stations
Military Areas
Garages
Vehicles
Warehouses
Restaurants
```

 Categorias:

```
Food
Water
Medicine
Ammo
Weapons
Materials
Tools
Rare Items
```

 Loot tables configuráveis.

 Exemplo:

```
[MedicalCabinet]
Bandage=35
Painkiller=20
Antibiotic=8
Medkit=2
```

---

 # 19\. Inventário

 O jogador terá um inventário baseado em slots/peso.

 Exemplo:

```
Inventory
├── Food
├── Water
├── Medicine
├── Weapons
├── Ammo
└── Materials
```

 O sistema deverá permitir expansão posteriormente.

---

 # 20\. Mundo e zonas

 Los Santos será dividida em zonas de perigo.

 Exemplo:

```
Zone
{
    Name
    Center
    Radius
    ZombieDensity
    LootMultiplier
    HordeChance
    SurvivorChance
    ThreatLevel
}
```

 Categorias:

```
Safe
Low
Medium
High
Extreme
```

---

 # 21\. Progressão

 O jogador poderá evoluir através de:

 - sobrevivência;
- exploração;
- combate;
- missões;
- construção;
- descoberta.

 Possíveis atributos:

```
Combat
Survival
Scavenging
Medical
Engineering
Stealth
```

---

 # 22\. Survivors

 Sistema posterior.

 Tipos:

```
Civilian
Medic
Police
Military
Bandit
Trader
Leader
```

 Facções:

```
Neutral
Friendly
Hostile
Zombie
```

 NPCs deverão possuir necessidades e objetivos próprios quando tecnicamente viável.

---

 # 23\. Shelter System

 O jogador poderá possuir um abrigo.

 Características:

```
Storage
Beds
Medical Station
Workbench
Defenses
Water
Food
Generators
```

 Progressão:

```
Level 1
  ↓
Level 2
  ↓
Level 3
  ↓
Fortified
```

---

 # 24\. Eventos dinâmicos

 O mundo deverá parecer vivo.

 Exemplos:

 - horda migrando;
- sobrevivente pedindo ajuda;
- veículo abandonado;
- comboio militar;
- área infestada;
- helicóptero;
- saqueadores;
- transmissão de rádio;
- supply drop;
- survivor rescue;
- outbreak;
- blackout.

 O `EventManager` deverá controlar frequência e condições.

---

 # 25\. Sistema de ruído

 Um sistema global de estímulos poderá conectar vários subsistemas.

```
Gunshot
   ↓
NoiseManager
   ├── ZombieManager
   ├── HordeManager
   ├── SurvivorManager
   └── EventManager
```

 Isso cria interações emergentes.

---

 # 26\. Save System

 Salvar:

```
Player
Inventory
Stats
Shelter
World State
Known Locations
Progression
Events
Important NPCs
```

 O save deverá possuir versão:

```
{
    "saveVersion": 1,
    "modVersion": "0.1.0"
}
```

 Isso permitirá migrações futuras.

---

 # 27\. Debug System

 Durante desenvolvimento deverá existir um modo debug.

 Exemplos:

```
/extinction debug
/extinction zombies
/extinction spawn zombie
/extinction spawn horde
/extinction clear
/extinction stats
/extinction reload
```

 HUD de debug:

```
EXTINCTION DEBUG

Zombies: 32 / 40
Hordes: 2
Entities: 78
AI Updates: 14ms
Spawn Queue: 3
FPS: 61
```

 Os comandos reais dependerão da API/framework utilizado.

---

 # 28\. Configuração

 Arquivo principal:

```
[General]
Enabled=true
Debug=false
LogLevel=Info

[Population]
MaxZombies=40
MaxHordes=3

[Spawn]
MinDistance=45
MaxDistance=120
SpawnInterval=1000

[AI]
VisionDistance=50
HearingDistance=80
UpdateInterval=250

[Performance]
EnablePooling=true
EnableDebugMetrics=true
```

---

 # 29\. Logging

 Logs deverão possuir níveis:

```
TRACE
DEBUG
INFO
WARNING
ERROR
FATAL
```

 Exemplo:

```
[21:34:12] [INFO] Extinction initialized.
[21:34:12] [INFO] Configuration loaded.
[21:34:13] [INFO] Zombie system initialized.
[21:34:18] [DEBUG] Spawned zombie #42.
```

 Nunca utilizar `Console.WriteLine` espalhado pelo código.

 Criar um logger centralizado.

---

 # 30\. Performance Budget

 Meta inicial:

```
Target FPS impact:
< 5% ideal
< 10% acceptable
> 15% investigate
```

 Monitorar:

```
Main thread
AI
Spawn
Entity management
UI
Save
Memory
```

 Cada sistema deverá poder ser desativado durante testes.

---

 # 31\. Testes

 Não depender exclusivamente de testes manuais.

 Testar:

 - criação de zumbi;
- remoção;
- spawn;
- limite populacional;
- configuração;
- estados da IA;
- loot;
- save/load;
- eventos;
- cleanup.

 Além disso, criar testes de stress:

```
10 zombies
25 zombies
50 zombies
75 zombies
100 zombies
```

 O objetivo é descobrir o limite antes de permitir que o jogador chegue a ele.

---

 # 32\. Git

 Branches:

```
main
develop
feature/*
fix/*
refactor/*
```

 Commits:

```
feat: add zombie manager
feat: implement zombie chase state
fix: prevent zombie spawn near player
perf: reduce zombie ai update frequency
refactor: extract spawn validation
```

 Não realizar commits gigantes.

---

 # 33\. Desenvolvimento orientado a fases

 ## Phase 0 — Foundation

 - repository;
- solution;
- build;
- logging;
- configuration;
- loader;
- basic game loop;
- debug mode.

 **Resultado:**\
 O mod carrega e pode ser desativado/recarregado com segurança.

---

 ## Phase 1 — Zombies

 - Zombie entity;
- Zombie Manager;
- Factory;
- Spawner;
- AI;
- detection;
- chase;
- attack;
- death;
- despawn.

 **Resultado:**\
 Primeiro apocalipse funcional.

---

 ## Phase 2 — Horde

 - Horde Manager;
- Horde Director;
- noise system;
- migration;
- dynamic population;
- zombie types.

 **Resultado:**\
 O mundo começa a reagir ao jogador.

---

 ## Phase 3 — Survival

 - hunger;
- thirst;
- stamina;
- infection;
- bleeding;
- status effects.

---

 ## Phase 4 — Loot

 - loot tables;
- containers;
- item system;
- inventory;
- weapons/ammunition;
- medical items.

---

 ## Phase 5 — World

 - zones;
- safe areas;
- dangerous areas;
- dynamic density;
- world events.

---

 ## Phase 6 — Survivors

 - NPC survivors;
- factions;
- relationships;
- combat;
- rescue events;
- traders.

---

 ## Phase 7 — Shelter

 - shelter;
- storage;
- upgrades;
- crafting;
- defenses.

---

 ## Phase 8 — Progression

 - XP;
- skills;
- progression;
- difficulty;
- achievements.

---

 ## Phase 9 — Persistence

 - save;
- load;
- migration;
- backups;
- corruption protection.

---

 ## Phase 10 — Polish

 - UI;
- sounds;
- animations;
- balancing;
- optimization;
- bug fixing.

---

 # 34\. Definition of Done

 Uma feature só será considerada concluída quando:

 - estiver implementada;
- não gerar erros no log;
- possuir tratamento de exceções apropriado;
- não causar vazamentos de entidades;
- puder ser desativada quando necessário;
- estiver configurável quando apropriado;
- possuir documentação mínima;
- tiver sido testada manualmente;
- tiver testes automatizados quando aplicável;
- não degradar significativamente a performance.

---

 # 35\. Regras para o Agent CLI

 O agent deverá seguir estas regras:

 ## Regra 1

 **Não implementar tudo de uma vez.**

 Sempre trabalhar em uma fase pequena e funcional.

 ## Regra 2

 Antes de alterar arquitetura existente:

 1. analisar o código;
2. explicar o problema;
3. propor solução;
4. implementar;
5. testar.

 ## Regra 3

 Não apagar funcionalidades existentes sem confirmação.

 ## Regra 4

 Não criar abstrações desnecessárias.

 ## Regra 5

 Priorizar código simples e testável.

 ## Regra 6

 Não hardcodar valores de gameplay sem necessidade.

 ## Regra 7

 Toda entidade criada pelo mod deverá possuir estratégia clara de cleanup.

 ## Regra 8

 Toda exceção relevante deverá ser registrada.

 ## Regra 9

 Performance deverá ser medida antes de otimizações complexas.

 ## Regra 10

 Não copiar código ou assets de terceiros.

 O Simple Zombies deverá ser tratado somente como **referência funcional/design**, salvo componentes que estejam explicitamente disponíveis sob licença que permita reutilização.

---

 # 36\. Prompt inicial para o Agent CLI

 Use o seguinte prompt na primeira execução do agent:

```
Você é o principal engenheiro do projeto GTA V: Extinction.

GTA V: Extinction é um mod de sobrevivência zumbi para GTA V Single-Player.

Objetivo:
Criar uma experiência de apocalipse zumbi modular, performática e extensível.

Referência:
O projeto pode utilizar mods existentes, incluindo Simple Zombies, como referência de gameplay e análise conceitual. NÃO copie código, assets, arquivos proprietários ou componentes protegidos. A implementação deve ser original.

Stack:
C#
GTA V Single-Player
Utilizar o framework/API de scripting apropriado para GTA V Single-Player após verificar a documentação e compatibilidade atuais.

Princípios:
- modularidade;
- performance;
- código testável;
- configuração externa;
- logging centralizado;
- cleanup rigoroso de entidades;
- baixo acoplamento;
- desenvolvimento incremental.

IMPORTANTE:
Não implemente todas as funcionalidades do documento imediatamente.

Primeiro execute uma fase de descoberta.

PASSO 1:
Analise o ambiente de desenvolvimento disponível.

Verifique:
- sistema operacional;
- .NET SDK;
- compilador;
- Git;
- estrutura de diretórios;
- ferramentas disponíveis;
- dependências necessárias;
- framework/API de scripting disponível para GTA V Single-Player.

PASSO 2:
Determine a arquitetura mínima necessária para iniciar o projeto.

PASSO 3:
Crie o repositório/solution/projeto.

PASSO 4:
Implemente somente:

- entry point;
- inicialização;
- shutdown;
- logger;
- configuration;
- game loop mínimo;
- sistema de debug;
- versionamento;
- estrutura básica dos diretórios.

NÃO implemente ainda:
- zumbis;
- hordas;
- loot;
- inventário;
- sobrevivência;
- survivors;
- shelter;
- eventos.

PASSO 5:
Compile o projeto.

PASSO 6:
Execute todos os testes disponíveis.

PASSO 7:
Apresente um relatório contendo:

1. ambiente detectado;
2. dependências;
3. arquitetura escolhida;
4. arquivos criados;
5. comandos utilizados;
6. resultado do build;
7. testes realizados;
8. problemas encontrados;
9. próximos passos.

Não avance para a Phase 1 sem primeiro apresentar esse relatório.
```

---

 # 37\. Primeiro milestone

 O primeiro objetivo concreto do projeto é:

 > **"Extinction carregando no GTA V sem erros e com infraestrutura pronta para receber o Zombie System."**

 Somente depois disso começaremos:

```
Zombie
   ↓
ZombieManager
   ↓
ZombieSpawner
   ↓
ZombieAI
```

 Esse ponto é importante porque evita construir dezenas de sistemas sobre uma fundação que ainda não foi validada.

---

 # 38\. Roadmap resumido

```
                    GTA V: EXTINCTION

                         FOUNDATION
                             │
                             ▼
                         ZOMBIES
                             │
                             ▼
                          HORDE
                             │
                             ▼
                         SURVIVAL
                             │
                             ▼
                           LOOT
                             │
                             ▼
                          WORLD
                             │
                             ▼
                        SURVIVORS
                             │
                             ▼
                          SHELTER
                             │
                             ▼
                       PROGRESSION
                             │
                             ▼
                           SAVE
                             │
                             ▼
                         POLISH
                             │
                             ▼
                         RELEASE
```

---

 # 39\. Visão de longo prazo

 A visão final não é simplesmente:

 > "GTA V com zumbis."

 O objetivo é criar um **simulador de apocalipse emergente**.

 O jogador deverá poder gerar situações que não foram previamente roteirizadas:

```
Jogador dispara uma arma
        ↓
Zumbis próximos ouvem
        ↓
Horda é atraída
        ↓
Sobreviventes percebem a horda
        ↓
Sobreviventes abandonam área
        ↓
Jogador foge para uma loja
        ↓
Encontra recursos
        ↓
Anoitece
        ↓
Horda aumenta
        ↓
Jogador decide voltar ao abrigo
        ↓
Outro evento acontece no caminho
```

 Esse tipo de interação entre sistemas será uma das principais características de **GTA V: Extinction**.

---

 # 40\. Regra de ouro

 **Sistemas simples que interagem entre si \> um sistema gigante e monolítico.**

 O projeto deverá ser construído para que novos sistemas possam ser adicionados posteriormente sem precisar reescrever o núcleo.

 Esse documento já pode servir como **`PROJECT_PLAN.md`** no repositório e como referência permanente para o agent. Eu começaria exatamente pela **Phase 0**, porque ela vai revelar qual stack/API de Single-Player está disponível no seu ambiente antes de amarrarmos o projeto a uma tecnologia específica.