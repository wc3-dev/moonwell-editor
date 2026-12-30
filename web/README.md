# moonwell-editor-web

The page of the Moonwell Editor, an editor for Warcraft III maps: everything the user sees.

The editor is in three repositories, cloned side by side in one folder:

| Repository                                                              | Holds                                                  |
| ----------------------------------------------------------------------- | ------------------------------------------------------ |
| [moonwell-editor-app](https://github.com/wc3-dev/moonwell-editor-app)   | The Windows program people install                     |
| **moonwell-editor-web**                                                 | This one: the page it shows                            |
| [moonwell-editor-core](https://github.com/wc3-dev/moonwell-editor-core) | The open map, and the bridge the page talks to it over |

**It never holds** code that reads or writes a map file, or a rule about what an edit may do: the core has those.

## Work on it

You need [Node](https://nodejs.org) 24, and `moonwell-editor-core` cloned beside this repository. .NET is needed only to try the
page, not for its tests.

```powershell
npm install
```

```powershell
npm test
```

```powershell
npm run check
```

To try the page, start the development host in `moonwell-editor-core` (`--sample` opens a small map, `--map <path>` one of
yours), then the page's server here, and open <http://localhost:5173>:

```powershell
dotnet run --project ../moonwell-editor-core/tools/MoonwellEditor.DevHost -- --sample
```

```powershell
npm run dev
```

`npm run build` writes the page to `dist/`, where the app takes it from.

The development host uses your own settings, unless `--settings <folder>` names other ones. `--sample` starts without any.

[docs/dev.md](docs/dev.md) says how the page is built up and how to add to it. [docs/settings.md](docs/settings.md) and
[docs/themes.md](docs/themes.md) are the reference of the files a user may edit.

## Licence

[MIT](LICENSE)
