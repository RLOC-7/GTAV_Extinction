# GTA V: Extinction

**Um apocalipse zumbi de sobrevivência para o GTA V Story Mode** — hordas que ouvem
tiros, mordidas que infectam, água escassa, barricadas construídas à mão, sobreviventes
que você recruta, e um mundo que não para de mandar eventos. Escrito do zero em C# sobre
o ScriptHookVDotNet 3.

[![Plataforma](https://img.shields.io/badge/plataforma-GTA%20V%20%C2%B7%20Story%20Mode-2f3640?style=flat-square)](#requisitos)
[![ScriptHookVDotNet](https://img.shields.io/badge/ScriptHookVDotNet-v3-4b7bec?style=flat-square)](https://github.com/scripthookvdotnet/scripthookvdotnet)
[![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512bd4?style=flat-square)](#requisitos)
[![Versão](https://img.shields.io/badge/vers%C3%A3o-0.12.5-brightgreen?style=flat-square)](CHANGELOG.md)
[![Licença](https://img.shields.io/badge/licen%C3%A7a-n%C3%A3o%20comercial-blue?style=flat-square)](LICENSE-PTBR.md)

> **Status:** em desenvolvimento (`v0.12.5`). Só single-player — o GTA Online não é
> suportado, e o Script Hook V não roda lá de qualquer forma.

**Português** · [English](README.md)

## Índice

- [Recursos](#recursos) · [Requisitos](#requisitos) · [Instalação](#instalação)
- [Controles](#controles) · [Configuração](#configuração)
- [Compilando do código-fonte](#compilando-do-código-fonte) · [Testes](#testes)
- [Estrutura do projeto](#estrutura-do-projeto) · [Documentação](#documentação)
- [Contribuindo](#contribuindo) · [Créditos](#créditos) · [Licença](#licença)

## Recursos

**Zumbis e hordas**
- Quatro tipos — `Walker`, `Runner`, `Brute`, `Screamer` — com atributos e modelos por tipo.
- Máquina de estados completa: idle, investigar, perseguir, atacar, procurar, morto — com
  audição, cobertura que quebra a perseguição e despawn que nunca aparece na sua vista.
- Hordas migram pelo mapa, se dissolvem em zona segura e respeitam o teto global.
- Sistema de ruído: tiros, corrida, veículos e gritos puxam os mortos para você.

**Sobrevivência**
- Fome, sede e fadiga drenam com o tempo; dormir e comer restauram.
- Sangramento e infecção em estágios — cada mordida rola os dois; antibiótico e água
  limpa importam, água suja e carne crua não ajudam.
- Sem item `Mapa` não tem minimapa; sem `GPS` não tem radar.
- Morrer é renascer em terra aleatória, não em hospital.

**Saque, craft e construção**
- Saqueie corpos, veículos, pontos fixos e prateleiras — uma vez cada; esfole animais só
  com faca.
- Mochila (`I`) com abas de grade, fabricação, skills, conquistas e armas.
- Receitas na bancada: bandagem, comida cozida, água purificada, supressor, faca, gazua,
  barricadas, fogueira, tenda.
- Peças colocáveis (paredes, portas, barricadas, escadas, portões) com fantasma de
  pré-visualização: mover, girar, subir, confirmar ou cancelar — sólidas, com correção
  de deriva.

**Sobreviventes**
- Recrute até 8 sobreviventes; dê ordens individuais ou em massa (seguir, guardar,
  aguardar, dispensar) pelo menu party ou `G`.
- Guardas de evento ficam presos ao posto (leash) e voltam quando são puxados.
- Dar ou tomar armas sem perder a munição carregada.

**Abrigo, garagem e progressão**
- Tenda → melhorias de abrigo, baú de armas, baú de itens, bancada.
- Garagem com 10 slots de veículo (salvar, chamar, ir até, liberar), sistema de
  combustível e kits de reparo.
- XP, ranks, skills e conquistas, com o distintivo de rank seguindo o HUD.

**Mundo e eventos**
- Scheduler de eventos por chance, cooldown e nível de ameaça: `Outbreak`, `Looters`,
  `Rescue`, `Hunters`, `Convoy`, `Helicopter`, `SupplyDrop`, `Raiders`.
- Airdrop militar: anúncio da região, Titan em rota cinemática solta a caixa, 6 guardas
  com leash mais um Jeep, e evacuação encenada quando o tempo acaba.
- Blackout, trânsito e trens ajustados, e dispatch silenciado para mortes não gerarem
  sirenes.

**Interface**
- Menu admin no `F9` (zumbis, eventos, player, itens, mundo) e menu sistema no `F10`
  (infecção, blackout, veículos, party, HUD).
- HUD com ícones de vitais e barra de combustível, reposicionável e redimensionável no
  jogo, persistido no ini.

## Requisitos

- **GTA V** — Story Mode / Single-Player.
- **[Script Hook V](http://www.dev-c.com/gtav/scripthookv/)** do Alexander Blade.
- **[ScriptHookVDotNet 3](https://github.com/scripthookvdotnet/scripthookvdotnet)**
  (`ScriptHookVDotNet3.dll`, compilado contra a 3.6.0).
- **[LemonUI](https://github.com/LemonUIbyLemon/LemonUI)** para SHVDN 3
  (`LemonUI.SHVDN3.dll`, 2.2.0) — usada pelos menus.
- **.NET Framework 4.8** e o **Visual C++ Redistributable (x64)**.

## Instalação

1. Instale o **Script Hook V** na raiz do jogo (`ScriptHookV.dll`, `dinput8.dll`).
2. Coloque os arquivos do runtime do **ScriptHookVDotNet 3** e o `LemonUI.SHVDN3.dll` em
   `<GTA V>\scripts\`.
3. Copie o **`Extinction.dll`** para `<GTA V>\scripts\`.
4. Copie o **`config\extinction.ini`** para `<GTA V>\scripts\config\` (opcional — o mod
   roda com os padrões internos; o ini é para ajuste fino).
5. Opcionalmente copie as pastas `assets\` (`assets\hud`, `assets\hud\items`,
   `assets\weapons`, `assets\ranks`) para `<GTA V>\scripts\assets\` para os ícones
   do HUD, itens, armas e distintivos de rank; sem elas o HUD cai para rótulos de texto.

Resultado esperado:

```
<GTA V>\scripts\
├── ScriptHookVDotNet3.dll
├── LemonUI.SHVDN3.dll
├── Extinction.dll
├── assets\
│   ├── hud\  (ícones, items\, ATTRIBUTION.txt)
│   ├── weapons\ (ícones individuais das armas)
│   └── ranks\ (distintivos de rank)
└── config\
    └── extinction.ini
```

Ao iniciar, o log vai para `<GTA V>\scripts\logs\extinction.log` e deve mostrar
`Extinction v0.12.5 loaded successfully` sem linhas `ERROR` / `FATAL`.

## Controles

| Tecla | Ação |
| --- | --- |
| `F9` | Menu admin: zumbis, eventos (status ao vivo + forçar spawn), player, itens, mundo |
| `F10` | Menu sistema: infecção, blackout, veículos, party, posição/escala do HUD |
| `E` | Contexto: saquear corpo/veículo/ponto, falar com trader, abrir painel do abrigo, recrutar, gazua |
| `Shift+E` | Reparar veículo com kit de reparo, ou mover uma peça colocada |
| `G` / `1`–`4` | Ordem em massa para seguidores próximos |
| `X` | Combustível: abastecer, sifonar sucata ou arrombar um carro trancado |
| `I` | Mochila (`C` troca de aba, setas + `Enter` navegam/usam, `Backspace` fecha) |
| `Q` | No baú: alterna quantidade 1 → 5 → tudo |

No modo construção entram `R` (trazer o fantasma para frente), scroll do mouse (girar),
`PgUp`/`PgDn` (subir/descer), setas (mover), `Z`/`X` (girar em passos), `T` (eixo mundo/peça)
e `Enter`/`E`/`Backspace` (confirmar/recolher/cancelar).

Toda tecla é remapeável em `[Debug]` / `[Loot]` / `[Fuel]` no ini. `F4` (console do SHVDN)
e `F8` (Menyoo) são deliberadamente não usadas por padrão. O guia completo do jogador está
em **[TUTORIALS.md](TUTORIALS.md)**.

## Configuração

Todos os valores de gameplay vivem em `config/extinction.ini` — ajustar nunca exige
recompilar. Destaques:

- `[Zombie]` e `[Type.*]` — IA, tetos, modelos, armas (`Type.*` herda do baseline `[Zombie]`).
- `[Events]` e `[Event.*]` — pesos do scheduler, cooldowns, ajuste por evento, áudio e
  notificações.
- `[Airdrop.*]` — pontos fixos de drop, raios, guardas, evacuação.
- `[Survival]`, `[Loot]`, `[Build]`, `[Survivors]`, `[Fuel]`, `[Hud]`, `[Loop]`.

Chaves de chance e cooldown são lidas ao vivo; chaves que moldam um spawn (modelos,
contagens) são lidas quando o recurso inicializa. `extinction config` no console audita o
arquivo e reporta typos, seções desconhecidas e valores fora de faixa no log.

## Compilando do código-fonte

Requer o **.NET SDK 10** (pinado em [`global.json`](global.json), roll-forward
`latestFeature`; o MSBuild do Visual Studio 2022 também serve) e os reference assemblies
do .NET Framework 4.8.

```sh
dotnet build Extinction.sln /p:Configuration=Debug
dotnet test tests/Extinction.Tests
```

O build copia `Extinction.dll`, `config/extinction.ini` e os assets do HUD para o
`GTAVScriptsDir` do [`Directory.Build.props`](Directory.Build.props) **somente se essa
pasta existir**, então um clone novo compila sem GTA V instalado. Aponte essa propriedade
para a sua pasta `scripts` localmente e mantenha a mudança fora dos commits.

## Testes

A camada de gameplay é C# puro sem dependência do GTA: as 49 políticas
(`ZombieSpawnerPolicy`, `ZombieDespawnPolicy`, `EventPolicy`, `AirdropPolicy`,
`SupplyDropPolicy`, `SurvivalPolicy`, `InfectionPolicy`, `HudPolicy`, ...), o game loop,
o parse da configuração e o manuseio de saves são cobertos por **1166 testes xUnit que
rodam sem o GTA V**:

```sh
dotnet test tests/Extinction.Tests                                   # tudo
dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~AirdropPolicy"
```

O CI (`.github/workflows/build.yml`) compila e roda a suíte em todo push na `main` e em
todo pull request.

## Estrutura do projeto

```
src/Extinction/          Assembly do mod (net48, SHVDN 3)
  Core/                  Logger, configuração, game loop, container de serviços
  Zombies/ Horde/        IA de zumbi, políticas de spawn/despawn, hordas
  Survivors/             Seguidores, ordens de party, IA de sobrevivente
  World/                 Scheduler de eventos, airdrop, trânsito, blackout
  Survival/ Loot/        Vitais, inventário, pontos de loot, craft
  Shelter/ Progression/  Base, garagem, armazenamento, XP e rank
  Noise/ UI/ Debug/      Eventos de ruído, HUD e menus, comandos + overlay de debug
tests/Extinction.Tests/  Testes unitários (xUnit) — sem precisar do GTA V
config/                  extinction.ini (padrões + ajuste fino)
assets/                  Ícones do HUD, arte de itens/armas, distintivos de rank (ver ATTRIBUTION)
docs/                    Arquitetura, roadmap, checklist de teste manual
```

Estado de jogo nunca vai para o repositório: os saves do jogador
(`config/extinction_*.ini`) são gitignored, gravados de forma atômica com fallback `.bak`
e versionados, então um save de formato futuro é recusado em vez de corrompido.

## Documentação

| Documento | Conteúdo |
| --- | --- |
| [TUTORIALS.md](TUTORIALS.md) | Guia do jogador: instalação, comandos, teclas e cada chave do ini |
| [docs/architecture.md](docs/architecture.md) | Como o mod é montado: core, sistemas, cadência de tick, seams de evento |
| [docs/roadmap.md](docs/roadmap.md) | Fases entregues e o que falta |
| [docs/manual-test-checklist.md](docs/manual-test-checklist.md) | Checklist de validação in-game por release |
| [CHANGELOG.md](CHANGELOG.md) | Notas de release, mais recentes primeiro |
| [PROJECT_PLAN.md](PROJECT_PLAN.md) | Documento de design completo |

## Contribuindo

- **Core puro primeiro.** Regra de gameplay pertence a uma classe `*Policy` / `*Config`
  sem GTA e com testes unitários; um manager fino adapta ao jogo.
- **Config antes de hardcode.** Todo valor ajustável vai para `config/extinction.ini`
  com default e clamp.
- **Nada por frame.** Retask de ped por intervalo/deriva, trabalho pesado nos ticks
  lentos, e nunca log por frame.
- **Tudo que nasce tem que morrer** — inclusive no `Shutdown()` / `reloadscripts`.
- Código original apenas; assets de terceiros precisam ser CC com atribuição em `assets/`.

## Créditos

- [Script Hook V](http://www.dev-c.com/gtav/scripthookv/) — Alexander Blade.
- [ScriptHookVDotNet](https://github.com/scripthookvdotnet/scripthookvdotnet) v3.
- [LemonUI](https://github.com/LemonUIbyLemon/LemonUI) — framework de menu.
- Atribuições da arte do HUD e das armas ficam em `assets/hud/ATTRIBUTION.txt` e
  `assets/audio/ATTRIBUTION.txt`.
- Inspiração de design: Simple Zombies. Nenhum código foi reaproveitado.

## Licença

[Licença de Código-Fonte Não Comercial do Extinction Team](LICENSE-PTBR.md) — use,
estude, modifique, faça fork e redistribua livremente para fins não comerciais, com
atribuição; sem venda ou distribuição atrás de paywall. A versão em inglês está em
[LICENSE](LICENSE).
