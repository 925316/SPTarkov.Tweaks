# Speedloader

A server-side mod for SPT 5.0.x: faster ammo loading, adjustable raid time limits, bigger ammo stacks, skill progression tuning, and hideout/money/propital tweaks.

Current version: `1.3.0` (requires SPT `5.0.x`).

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build

Double-click `build.bat`, or run:

```powershell
dotnet build SPTarkov.Speedloader.sln -c Release
```

Output goes to `Build\Release\SPT_Runtime\user\mods\Speedloader`.

## Install

- Copy the `SPT_Runtime` folder from `Build\Release` into your server root, or
- Copy only the `Speedloader` folder into `<server root>\SPT_Runtime\user\mods\`

Settings live in `Speedloader\db\config.json`. Every section has an `Enabled` switch; a missing or broken file falls back to built-in defaults instead of stopping the server.

## License

[AGPL-3.0](LICENSE)

## Post

[sp-mod.com](https://sp-mod.com/mod/2458/belastweaks)
