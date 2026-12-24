# moonwell-editor-core

The core of the Moonwell Editor, an editor for Warcraft III maps: everything that is done to a map. It opens map folders and
archives, reads the game's data, edits objects, undoes, and saves after a backup.

The editor is in three repositories, cloned side by side in one folder:

| Repository | Holds |
|---|---|
| [moonwell-editor-app](https://github.com/wc3-dev/moonwell-editor-app) | The Windows program people install |
| [moonwell-editor-web](https://github.com/wc3-dev/moonwell-editor-web) | The page it shows |
| **moonwell-editor-core** | This one: the open map, and the bridge the page talks to it over |

**It never holds** Windows code, or the page's texts.

## Work on it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). An installed Warcraft III is used where there is one: the tests that need it are reported as skipped elsewhere.

```powershell
dotnet test
```

To try the core with the page in a browser, start the development host here, then `npm run dev` in `moonwell-editor-web`:

```powershell
dotnet run --project tools/MoonwellEditor.DevHost -- --map C:\Maps\Arena
```

`--sample` in place of `--map` opens a copy of a small map with a little of the game's data, for a computer without the game.
It starts without any settings; otherwise the host uses your own, in `.moonwell` in your home, unless `--settings <folder>`
names others.

After a change to what crosses the bridge (a message, a type, a rule), write the bridge package again; a test fails until you do:

```powershell
dotnet run --project tools/MoonwellEditor.Contract
```

[docs/dev.md](docs/dev.md) says how the core is built up and how to add to it.

## Licence

[MIT](LICENSE)
