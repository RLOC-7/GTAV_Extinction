---
name: Extinction Release Validation
description: Prepara e valida uma entrega/bump do mod Extinction (build sem warnings, testes, versao em 3 lugares, docs/checklist, regras de git e Conventional Commits).
---

# Extinction — Release e validacao

Use esta skill ao fechar uma alteracao, preparar bump de versao ou revisar o
estado final antes de propor commit/release.

## Comandos canonicos

```sh
dotnet build Extinction.sln -c Debug -p:TreatWarningsAsErrors=true
dotnet test tests/Extinction.Tests
```

Teste isolado:

```sh
dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~<ClasseOuMetodo>"
```

O build usa o SDK fixado em `global.json` (10.0.400, `latestFeature`) e o alvo
`net48`/`LangVersion 9.0`. O alvo `CopyToScripts` copia DLL/config/assets para
`GTAVScriptsDir` se essa pasta existir — esperado, não commite
`Directory.Build.props`.

## Bump de versao (os 3 lugares)

1. `src/Extinction/Extinction.csproj`: `Version`, `AssemblyVersion`,
   `FileVersion`, `InformationalVersion`.
2. `src/Extinction/Core/ModInfo.cs`: constante `Version`.
3. `config/extinction.ini`: `[General] Version` + comentário de cabeçalho.

Se a tarefa não pedir release/bump, não altere versão.

## Documentacao e checklist

- Comportamento/config/arquitetura: atualize
  `docs/architecture.md`, `docs/roadmap.md`, `TUTORIALS.md` e
  `docs/manual-test-checklist.md` quando aplicável.
- Registre a entrega em `CHANGELOG.md` no topo, seguindo o formato existente.
- O checklist manual em `docs/manual-test-checklist.md` é a fonte para os
  passos de validação no jogo; o agente não testa in-game. Liste claramente o
  que ficou pendente de validação manual e log esperado em
  `scripts\logs\extinction.log` sem `ERROR`/`FATAL`.

## Revisao antes de concluir

- [ ] `git status` e `git diff` revisados; nenhuma alteração alheia descartada.
- [ ] Build limpo, zero warnings, todos os testes passando (ou falha
      preexistente documentada).
- [ ] Nenhum save `config/extinction_*.ini`, `.bak`/`.new`/`.refused-*`,
      `Directory.Build.props`, log ou `bin/`/`obj/` incluído.
- [ ] Nenhum `Console.WriteLine`, log por frame, entidade sem cleanup,
      task de ped reemitida por frame ou regra de gameplay só no manager.
- [ ] Config nova declarada no `ConfigSchema` e no ini distribuído.
- [ ] Docs/checklist/changelog coerentes com a mudança.

## Git (somente quando o usuario pedir)

- Nunca commitar direto em `main`; criar branch a partir de `develop`:
  `feature/*`, `bugfix/*`, `refactor/*`, `hotfix/*`, `release/*`.
- Nunca fazer merge sem autorização explícita.
- Conventional Commits: `type(scope): descricao` (ex.: `feat(zombies): ...`,
  `fix(events): ...`, `test(config): ...`).
- Nunca `git push --force`, `git reset --hard`, `git clean`, `git restore`,
  `git stash` ou descarte de alterações do usuário.
