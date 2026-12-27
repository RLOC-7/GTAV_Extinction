---
name: Extinction Save Persistence
description: Adiciona ou evolui saves versionados do Extinction (config/extinction_*.ini) com escrita atomica, backup .bak, SaveVersion, SaveMigration e testes, sem commitar saves.
---

# Extinction — Persistencia de saves

Use esta skill ao criar um save novo ou alterar um save existente.

## Infraestrutura existente

- `src/Extinction/Core/SaveFiles.cs`:
  - `SaveVersion` atual e `WriteAtomic(path, content)` (copia o arquivo atual
    para `.bak`, grava `.tmp` e troca; nunca sobrescreve save de versão futura
    no disco, estaciona em `.refused-vN.ini`);
  - `TryReadText`, `TryReadBackupText`, `ReadVersion`, `IsSupportedVersion`,
    `IsFutureVersionOnDisk`.
- `src/Extinction/Core/SaveMigration.cs`: normaliza saves legados e deve ganhar
  um ramo por nova versão, nunca upgrades espalhados nos loaders.
- Saves ficam em `config/extinction_<feature>.ini` (gitignored). Nunca commite
  `config/extinction_*.ini`, `.bak`, `.new`, `.refused-*` nem `.tmp`.

## Passos

1. Crie/estenda a classe pura `<Feature>Save` (serialize + tryParse) sem tipos
   `GTA.*`, com campos públicos/simples e cultura invariante para números.
2. Inclua `SaveVersion=<Core.SaveFiles.SaveVersion>` no conteúdo serializado.
3. No manager/loader, siga o padrão de carga:
   - tente o principal (`TryReadText`) e aceite se `IsSupportedVersion`;
   - senão tente `TryReadBackupText` e aceite se `IsSupportedVersion`;
   - senão use defaults e logue um aviso único;
   - aplique `SaveMigration.Migrate(text)` antes do parse;
   - recuse versão futura (não sobrescreva).
4. Grave sempre com `SaveFiles.WriteAtomic(path, content)`.
5. Se o formato mudar de forma incompatível, incremente `SaveVersion` e
   adicione o ramo de migração em `SaveMigration.Migrate`, com teste cobrindo
   o formato antigo e o novo.
6. Testes em `tests/Extinction.Tests/<Feature>SaveTests.cs`:
   - round-trip de todos os campos (incluindo valores padrão/ausentes);
   - save antigo/legado sem `SaveVersion=` migrado;
   - arquivo corrompido/ausente cai para `.bak` ou defaults;
   - versão futura recusada e arquivo preservado;
   - arquivos temporários sempre limpos no `finally` (use `Path.GetTempPath()`).
7. Valide:
   - `dotnet build Extinction.sln -c Debug -p:TreatWarningsAsErrors=true`
   - `dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~<Feature>Save"`
   - `dotnet test tests/Extinction.Tests`

## Exemplos reais

- `src/Extinction/Survival/SurvivalSave.cs` + `SurvivalSaveTests.cs`
- `src/Extinction/Survival/SurvivalManager.cs` (carga/escrita)
- `src/Extinction/World/VehicleGarageSave.cs` +
  `VehicleGarageSaveTests.cs`
- `src/Extinction/Debug/SystemMenuHud.cs` (save de toggles)
- `tests/Extinction.Tests/SaveFilesTests.cs`, `SaveMigrationTests.cs`

## Checklist

- [ ] `SaveVersion=` presente e texto puro/testável.
- [ ] Leitura principal → `.bak` → defaults com aviso único.
- [ ] `SaveMigration` cobre formato antigo quando `SaveVersion` mudar.
- [ ] Escrita somente via `SaveFiles.WriteAtomic`.
- [ ] Nenhum arquivo `config/extinction_*.ini` modificado ou adicionado ao git.
