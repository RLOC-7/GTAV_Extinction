# GTA V: Extinction

A modular, performant zombie-survival mod for GTA V Single-Player. Developed from
scratch in C# using ScriptHookVDotNet 3.

> **Status:** in development — v0.12.5 (Story Mode single-player)

## Requirements

- GTA V (Single-Player / Story Mode)
- [Script Hook V](http://www.dev-c.com/gtav/scripthookv/)
- [ScriptHookVDotNet](https://github.com/scripthookvdotnet/scripthookvdotnet) (v3 runtime,
  `ScriptHookVDotNet3.dll`)
- .NET Framework 4.8+
- Visual C++ Redistributable (x64)

## Building

Requires the .NET SDK 10 (pinned in `global.json`, roll-forward `latestFeature`;
MSBuild from Visual Studio 2022 also works) and the .NET Framework 4.8 reference
assemblies.

```
dotnet build Extinction.sln /p:Configuration=Debug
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
  Zombies/ Horde/      Zombie AI, spawn/despawn policy, hordes
  Survivors/           Followers, party orders, survivor AI
  World/               Events scheduler, airdrop, traffic, blackout
  Survival/ Loot/      Vitals, inventory, loot spots, crafting
  Shelter/ Progression/ Base, garage, storage, XP and rank
  Noise/ UI/ Debug/    Noise events, HUD/menus, debug commands + overlay
tests/Extinction.Tests Unit tests (xUnit) — run without GTA V
config/                External configuration files (extinction.ini)
docs/                  Architecture, roadmap and test checklist
```

See [docs/architecture.md](docs/architecture.md) for details.

## License

See [LICENSE](LICENSE).