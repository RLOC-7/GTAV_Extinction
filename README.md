# GTA V: Extinction

A modular, performant zombie-survival mod for GTA V Single-Player. Developed from
scratch in C# using ScriptHookVDotNet 3.

> **Status:** Phase 0 — Foundation

## Requirements

- GTA V (Single-Player / Story Mode)
- [Script Hook V](http://www.dev-c.com/gtav/scripthookv/)
- [ScriptHookVDotNet](https://github.com/scripthookvdotnet/scripthookvdotnet) (v3 runtime,
  `ScriptHookVDotNet3.dll`)
- .NET Framework 4.8+
- Visual C++ Redistributable (x64)

## Building

Requires the .NET SDK 9 (or MSBuild from Visual Studio 2022) and the .NET Framework
4.8 reference assemblies.

```
msbuild Extinction.sln /p:Configuration=Debug
dotnet test tests/Extinction.Tests
```

The built `Extinction.dll` (net48, SHVDN v3 API) is copied to the configured
`scripts` folder via a post-build target. The scripts folder path is defined in
`Directory.Build.props` (`GTAVScriptsDir`).

## Configuration

Runtime configuration lives in `config/extinction.ini` and is copied next to the
built DLL. Gameplay values are externalized so tuning does not require recompiling.

## Project layout

```
src/Extinction/        Mod assembly (SHVDN v3)
  Core/                Infrastructure: logger, configuration, game loop, context
  Debug/               Debug commands and overlay
tests/Extinction.Tests Unit tests (xUnit) — run without GTA V
config/                External configuration files
docs/                  Architecture and roadmap docs
```

See [docs/architecture.md](docs/architecture.md) for details.

## License

See [LICENSE](LICENSE).