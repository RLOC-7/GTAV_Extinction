# GTA V Extinction --- Zombie System 2.0

**Status:** Especificação inicial para refatoração gradual\
**Branch de referência:** `develop`\
**Commit auditado:** `5cd7600dc60dc18038e3a8cab18ad27232f2b6f2`\
**Diretrizes:** mixed / dynamic population / varied archetypes /
WalkersSounds / balanced vehicles

## 1. Objetivo

Evoluir o sistema de zumbis existente sem reconstruí-lo do zero. A
experiência deve combinar exploração, tensão, terror e ação, com
comportamento coerente, população controlada, áudio variado e desempenho
sustentável.

Princípios: 1. O mundo não deve apresentar pedestres civis ambientes
persistentes. 2. Zumbis não conhecem a posição do jogador sem estímulos
válidos. 3. Ruídos têm consequências proporcionais e previsíveis. 4. Nem
todo encontro precisa resultar em combate. 5. A população respeita
limites globais, locais e de desempenho. 6. NPCs de missão,
sobreviventes registrados e entidades protegidas nunca são removidos por
limpeza genérica. 7. Sistemas externos de áudio não devem ser duplicados
ou sobrescritos sem compatibilidade comprovada.

## 2. Estado atual auditado

### Componentes existentes

-   `src/Extinction/Zombies/Infection/InfectionManager.cs`
    -   Varredura de pedestres próximos.
    -   Conversão com orçamento por varredura.
    -   Proteção de NPCs de missão e sobreviventes.
    -   Limpeza de civis não convertidos.
    -   Spawn alternativo quando não há civis para converter.
-   `src/Extinction/Zombies/ZombieManager.cs`
    -   Gerenciamento da população viva.
    -   Limites globais e locais.
    -   Fila de spawn.
    -   Atualização de IA, áudio e despawn.
    -   `PlayScheduledZombieAudio()` já implementa coordenação parcial.
-   `src/Extinction/Zombies/ZombieEntity.cs`
    -   Adaptador de entidade GTA.
    -   Áudio de perseguição, grito, gemido ocioso, impacto e morte.
    -   `MaybeMuteSpeech()` usa `STOP_PED_SPEAKING`.
-   `src/Extinction/Zombies/ZombieAudioPolicy.cs`
    -   Política reutilizável de cooldown de áudio.
-   `src/Extinction/Noise/NoiseManager.cs`
    -   Eventos de tiros, passos, sinalizadores e veículos.
    -   Veículo gera evento principalmente na transição para movimento.
-   `src/Extinction/Horde/HordeDirector.cs`
    -   População desejada e chance de horda por período do dia.
-   `src/Extinction/Horde/HordeManager.cs`
    -   Atualiza `DesiredPopulation` considerando horário, zona e
        dificuldade.
-   `src/Extinction/Zombies/ZombieSpawnPipeline.cs`
    -   Fila de spawn com carregamento de modelos.
-   `config/extinction.ini`
    -   Configura população, infecção, áudio, ruído e hordas.
-   `tests/Extinction.Tests/`
    -   Já contém testes para políticas de infecção, população, áudio,
        ruído, spawn e IA.

### Problema P0: civis visíveis

Em `InfectionManager.DeleteLeftovers()`, pedestres que passam em
`IS_ENTITY_ON_SCREEN` são ignorados. Isso evita pop-in/pop-out, mas
permite que civis elegíveis permaneçam visíveis.

A varredura atual também é limitada por: - `Radius=60` -
`IntervalMs=2500` - `MaxConvertsPerTick=3` - `ChancePerCandidate=0.35`

Durante deslocamento rápido, o jogador pode alcançar novas áreas antes
de a próxima varredura tratar os pedestres.

**Regra de correção:** civis ambientes elegíveis não podem permanecer
indefinidamente na área ativa. A solução deve tratar civis visíveis de
forma gradual e coerente, sem deletar NPCs de missão, sobreviventes ou
entidades protegidas. Não remover simplesmente a checagem de tela sem
introduzir uma política de conversão/transição segura.

### Problema P0: áudio repetitivo e compatibilidade externa

O `ZombieManager.PlayScheduledZombieAudio()` já: - Prioriza gritos. -
Limita sons por atualização. - Usa cooldown global. - Consulta cooldown
individual de caça de cinco segundos.

O `ZombieEntity` também possui gemidos ociosos e sons de ataque/morte.
Portanto, a solução não é criar um segundo coordenador paralelo.

**Regra de evolução:** centralizar a decisão de agendamento e
diversidade no mecanismo existente, reduzir repetições recentes e evitar
concorrência entre fontes de áudio.

### WalkersSounds

Página:
https://www.gta5-mods.com/misc/new-zombie-sounds-for-simple-zombies-farusca

A página descreve a versão 1.1: - 11 sons de Walker. - 47 sons de
Runner. - Variações masculinas e femininas. - Expressões faciais
associadas à reprodução. - Instalação de arquivos de áudio via OIV e
scripts na pasta `scripts`.

O código-fonte/interface do script externo ainda não foi inspecionado. A
compatibilidade real não deve ser presumida. Em particular, testar se
`STOP_PED_SPEAKING` interfere com os sons externos e se o script externo
identifica os peds do Extinction.

**Regra:** não reproduzir sons adicionais para substituir o
WalkersSounds nem modificar seus arquivos. Primeiro testar o
comportamento com o complemento instalado. Se não houver API pública, a
integração deverá ser por compatibilidade de comportamento e
configuração, sem acoplamento fictício.

### Problema P1: população desejada

Em `ZombieManager.TargetPopulation`, quando `InfectionManager.IsEnabled`
é verdadeiro, o teto atual retorna `MaxGlobal`. Isso faz a população
desejada do diretor deixar de controlar o teto do spawn normal durante a
infecção.

Separar: - `MaxGlobal`: limite absoluto. - `DesiredPopulation`: meta
calculada por horário, zona e dificuldade. - `ActivePopulation`:
entidades vivas. - `PendingPopulation`: entidades em fila ou
carregamento.

Invariante: `ActivePopulation + PendingPopulation <= MaxGlobal`

A meta deve controlar novas conversões e novos spawns, mas não deletar
abruptamente entidades existentes quando a meta diminuir.

### Problema P1: ruído de veículos

`NoiseManager` atualmente emite ruído de veículo principalmente na
transição de parado para movimento. Evoluir para eventos espaçados e
condicionados por: - motor ligado/parado; - velocidade; - aceleração; -
buzina; - colisão.

Evitar emissão por frame. Reutilizar `NoiseEventBus` e cooldowns.

## 3. Diretrizes de experiência

-   Estilo: misto --- exploração, terror e ação.
-   População: dinâmica por horário, região e dificuldade.
-   Arquétipos: variados, com Walker, Runner, Brute, Screamer e Soldier
    existentes.
-   Áudio: manter compatibilidade com WalkersSounds.
-   Veículos: úteis para fuga, mas geram ruído e risco.

## 4. Arquitetura-alvo

Preservar e evoluir os componentes existentes: - `ZombieManager`:
coordenação de população e entidades. - `InfectionManager`: conversão e
tratamento de civis. - `HordeManager` / `HordeDirector`: metas e
comportamento coletivo. - `NoiseManager`: eventos ambientais. -
`ZombieEntity`: adaptador de ped e tarefas GTA. - `ZombieAudioPolicy`:
políticas puras de cooldown e diversidade. - `ZombieSpawnPipeline`:
materialização controlada.

Evitar um gerenciador monolítico e evitar dois sistemas concorrentes
para a mesma responsabilidade.

## 5. Plano incremental

### PR 1 --- `fix(zombies): prevent ambient civilian leaks`

1.  Mapear todos os caminhos de criação e remoção de pedestres.
2.  Definir critérios explícitos de elegibilidade e proteção.
3.  Tratar civis visíveis sem remoção abrupta.
4.  Adaptar varredura à velocidade/deslocamento do jogador.
5.  Evitar processamento duplicado de handles.
6.  Adicionar telemetria: examinados, elegíveis, convertidos,
    protegidos, adiados e removidos.
7.  Adicionar testes puros para orçamento, elegibilidade e política de
    transição.

### PR 2 --- `fix(zombies): improve audio scheduling compatibility`

1.  Reutilizar o agendador atual do `ZombieManager`.
2.  Revisar a interação de `MaybeMuteSpeech()` com o WalkersSounds.
3.  Adicionar prevenção de repetição recente sem presumir acesso aos
    arquivos do complemento.
4.  Preservar prioridade de gritos, ataques e morte.
5.  Testar com e sem WalkersSounds instalado.

### PR 3 --- `refactor(zombies): unify dynamic population targets`

1.  Unificar a meta de população.
2.  Fazer conversão e spawn respeitarem a meta e o teto absoluto.
3.  Considerar população ativa e pendente.
4.  Evitar remoção abrupta quando a meta cair.
5.  Testar dia/noite, zonas e dificuldade.

### PR 4 --- `feat(zombies): improve perception and behavior`

1.  Auditar estados e transições existentes.
2.  Melhorar investigação e memória da última posição.
3.  Ajustar audição/visão por estímulos e contexto.
4.  Manter diferenças entre arquétipos.

### PR 5 --- `feat(world): contextual vehicle noise`

1.  Emitir ruído em intervalos controlados.
2.  Diferenciar marcha lenta, aceleração, velocidade, buzina e colisão.
3.  Integrar com `NoiseEventBus` e hordas.
4.  Balancear a fuga sem tornar veículos invulneráveis.

### PR 6 --- `perf(zombies): optimize population and AI updates`

1.  Medir custo por sistema.
2.  Distribuir trabalho por cadência.
3.  Reduzir chamadas nativas redundantes.
4.  Simular população distante sem manter IA completa para cada ped.
5.  Testar sessões prolongadas.

## 6. Critérios de aceitação

-   Nenhum civil ambiente elegível permanece indefinidamente na área
    ativa.
-   NPCs de missão e sobreviventes registrados são preservados.
-   Não há desaparecimento visível abrupto causado pela limpeza.
-   Não há spawn de zumbi diretamente à frente do jogador.
-   População ativa mais pendente nunca ultrapassa `MaxGlobal`.
-   A população desejada influencia conversão e spawn.
-   WalkersSounds não é duplicado por um segundo mecanismo de
    vocalização.
-   Sons não são interrompidos indevidamente pelo controle de fala.
-   Veículos geram ruído proporcional e com cooldown.
-   Testes automatizados passam e testes manuais no GTA V validam o
    comportamento.

## 7. Procedimento de trabalho

-   Branch base: `develop`.
-   Criar branch específica para cada PR.
-   Uma responsabilidade principal por PR.
-   Não alterar `main` diretamente.
-   Executar `dotnet test` e build antes de abrir PR.
-   Registrar testes manuais realizados no jogo.
-   Não considerar concluído apenas porque compila.

## 8. Primeiro passo de implementação

Começar pelo PR 1. Antes de editar, mapear os pontos de criação,
conversão, limpeza e proteção de pedestres em `InfectionManager`,
`ZombieManager`, `SurvivorManager` e nos adaptadores de mundo.
Implementar primeiro as políticas puras e seus testes; depois alterar as
chamadas nativas.
