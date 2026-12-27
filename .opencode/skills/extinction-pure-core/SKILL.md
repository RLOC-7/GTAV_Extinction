---
name: Extinction Pure Core
description: Projeta ou estende regras puras testaveis (Policy/Config/Logic/Save) sem tipos GTA e integra ao manager SHVDN adaptador com testes xUnit.
---

# Extinction — Core puro + adaptador

Use esta skill quando a tarefa criar ou alterar uma regra de gameplay,
config, cálculo ou estado do mod.

## Regras da camada pura

- A classe pura (`*Policy`, `*Config`, `*Logic`, `*Save`) **não pode** usar
  `using GTA;`, `GTA.Math`, `GTA.Native`, `Ped`, `Vehicle`, `World`, `Function`
  nem qualquer tipo SHVDN. Pode usar `Extinction.Core` (`GameClock`,
  `WorldPosition`, `Configuration`, etc.).
- Determinismo: receba relógio/distância/estado como parâmetros
  (`long nowMs`, `float movedDistance`, structs de entrada). Nunca use
  `DateTime.Now`, `Random` global ou estado estático mutável na política.
- Prefira funções/métodos estáticos puros ou pequenas classes de dados com
  campos públicos, seguindo o estilo do projeto (sem LINQ pesado em hot path).
- Limites e fallbacks (clamps, `<= 0`, valores inválidos) ficam na política ou
  no `*Config` puro, não espalhados no manager.

## Passos

1. Localize a política existente do domínio e o manager correspondente com
   `grep`/`glob`/`read`. Não crie política paralela se uma puder ser estendida.
2. Extraia/implemente a regra pura em `src/Extinction/<Area>/<Nome>Policy.cs`
   (ou `*Logic.cs`), com comentário XML curto explicando a regra.
3. Crie ou estenda `tests/Extinction.Tests/<Nome>PolicyTests.cs` com xUnit:
   caso feliz, limites exatos, entradas inválidas/negativas, zero e regressões
   específicas da mudança.
4. No manager adaptador (`src/Extinction/<Area>/<Nome>Manager.cs`), apenas:
   leia config/estado do jogo, monte as entradas, chame a política e traduza o
   resultado em natives/entidades. Nada de regra duplicada no manager.
5. Se criar sistema novo, implemente `IGameSystem` e registre em
   `ExtinctionEntry.BuildSystemCatalog()` (ordem de init/shutdown) e em
   `Services` quando outro sistema consumir.
6. Valide:
   - `dotnet build Extinction.sln -c Debug -p:TreatWarningsAsErrors=true`
   - `dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~<Nome>"`
   - depois `dotnet test tests/Extinction.Tests`

## Exemplos reais

- `src/Extinction/Zombies/ChaseRetaskPolicy.cs` +
  `tests/Extinction.Tests/ChaseRetaskPolicyTests.cs`
- `src/Extinction/Zombies/Infection/InfectionPolicy.cs`
- `src/Extinction/Survival/SurvivalPolicy.cs`
- `src/Extinction/World/EventPolicy.cs` / `EventDirectorPolicy`
- `src/Extinction/World/Events/SupplyDropEvent.cs` (seam `ISupplyDropWorld`,
  lógica auxiliar em `AirdropDropState`, `DropGround` etc.)

## Checklist

- [ ] Nenhum `GTA.*` na classe pura.
- [ ] Relógio/aleatoriedade injetados ou parâmetros explícitos.
- [ ] Testes cobrindo bordas e a regressão que motivou a mudança.
- [ ] Manager apenas adapta; política é a única fonte da regra.
- [ ] Build sem warnings e testes passando.
- [ ] Config/save associados cobertos pelas skills
      `extinction-config-schema` / `extinction-save-persistence`.
