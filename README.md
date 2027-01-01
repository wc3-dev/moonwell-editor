# Moonwell Editor

An editor for Warcraft III maps, for Windows. Get it from the [releases](https://github.com/wc3-dev/moonwell-editor/releases).
[CHANGELOG.md](CHANGELOG.md) says what changed in each.

| Folder | Holds |
|---|---|
| [app](app) | The Windows program people install |
| [web](web) | The page it shows |
| [core](core) | The open map, and the bridge the page talks to it over |

## Build it

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node](https://nodejs.org) 24. Build the page, then
start the program, with a map if you like (a folder or an archive):

```powershell
npm --prefix web install
npm --prefix web run build
```

```powershell
dotnet run --project app/src/MoonwellEditor.App -c Release -- "C:\Maps\Arena.w3x"
```

[CONTRIBUTING.md](CONTRIBUTING.md) says how to change it.

## History

Until 0.3.1 the three folders were repositories of their own. The editor before it was rewritten, up to 0.2.2, is in the
[history](https://github.com/wc3-dev/moonwell-editor/tree/v0.2.2) too.

The commits up to 2027-01-01 were put together by the time they were made, with the messages of all. The single ones up to 0.4.2
are still there at the tags of the releases.

## Licence

[MIT](LICENSE)
