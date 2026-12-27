---
name: Extinction Config Schema
description: Adiciona ou altera chaves do config/extinction.ini com defaults, clamps, declaracao no ConfigSchema, documentacao e testes de integridade.
---

# Extinction — Configuracao + ConfigSchema

Use esta skill ao criar ou mudar qualquer valor ajustavel do mod.

## Fontes da verdade

- Defaults e leitura: `src/Extinction/Core/Configuration.cs` (acessores
  `GetBool/GetInt/GetDouble/GetString/GetEnum`, seções e `Reload()`).
- Forma declarada: `src/Extinction/Core/ConfigSchema.cs` (`Add`, `Flag`, `Text`,
  `Num`, `Chance`, `Ms`, `Dist`, `Allowed`).
- Arquivo distribuído: `config/extinction.ini` (documentar a chave e o default
  na seção correta).
- Testes: `tests/Extinction.Tests/ConfigSchemaTests.cs`,
  `ContentIntegrityTests.cs` e o `*ConfigTests`/`*PolicyTests` do domínio.

## Passos

1. Escolha a seção existente correta. Se a chave for por tipo/zona/etc., use
   a seção com padrão (`[Type.*]`, `[Zone.*]`, `[Event.*]`, `[Recipe.*]`, ...).
   `[Type.*]` herda chaves de IA não definidas do baseline `[Zombie]`.
2. Leia a chave com default explícito no loader/config do domínio e aplique
   clamp no ponto de leitura (`Math.Max`, `Math.Min`, limites de chance 0..1).
   Chaves de spawn/modelo podem ser lidas no `Initialize`; chance, cooldown e
   multiplicadores devem ser lidos ao vivo quando o sistema permitir.
3. Declare a chave em `ConfigSchema.Build()` na seção correspondente:
   - `Flag("Chave")` para bool;
   - `Text("Chave", "A", "B")` para texto (lista de permitidos opcional);
   - `Num("Chave", min, max)` para número; use `Chance`, `Ms` ou `Dist` para
     faixas convencionais;
   - seção nova: `Add("Nome")`; seção padrão: `Add("Nome.*")`; seção livre
     (loot/trader/receitas): `Add("Nome.*", allowExtra: true)`.
4. Adicione a chave e um comentário curto com o default em
   `config/extinction.ini`, mantendo o arquivo sem chaves desconhecidas.
5. Atualize/adicione testes:
   - `ShippedIniAuditsClean` precisa continuar passando (schema + ini em sincronia);
   - adicione caso em `ConfigSchemaTests` para a nova chave/valor inválido se
     ela tiver regra própria;
   - teste o comportamento da política/loader com o valor novo.
6. Valide:
   - `dotnet build Extinction.sln -c Debug -p:TreatWarningsAsErrors=true`
   - `dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~ConfigSchema"`
   - `dotnet test tests/Extinction.Tests --filter "FullyQualifiedName~ContentIntegrity"`
   - `dotnet test tests/Extinction.Tests`

## Armadilhas

- `ConfigSchemaTests.ShippedIniAuditsClean` falha se o ini do repositório tiver
  chave não declarada, seção desconhecida, valor inválido ou fora da faixa.
- `Configuration` guarda valores por seção/key case-insensitive; preserve os
  nomes exatos usados no código e no schema.
- Nunca edite `config/extinction_*.ini` (saves do jogador, gitignored). Só o
  arquivo `config/extinction.ini` versionado é alterado aqui.
- Não use `Console.WriteLine`; avisos de config vão pelo `Logger` com
  throttle/uma vez no boot.
- Mudança de config que altera comportamento deve refletir em
  `docs/architecture.md`, `docs/manual-test-checklist.md` e `TUTORIALS.md`
  quando aplicável.
