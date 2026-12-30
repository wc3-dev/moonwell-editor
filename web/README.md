# The page

The page of the Moonwell Editor, an editor for Warcraft III maps: everything the user sees.

**It never holds** code that reads or writes a map file, or a rule about what an edit may do: the core has those.

## Work on it

You need [Node](https://nodejs.org) 24. .NET is needed only to try the page, not for its tests.

```powershell
npm install
```

```powershell
npm test
```

```powershell
npm run check
```

To try the page, start the core's development host (`--sample` opens a small map, `--map <path>` one of yours), then the
page's server here, and open <http://localhost:5173>:

```powershell
dotnet run --project ../core/tools/MoonwellEditor.DevHost -- --sample
```

```powershell
npm run dev
```

`npm run build` writes the page to `dist/`, where the app takes it from.

The development host uses your own settings, unless `--settings <folder>` names other ones. `--sample` starts without any.

[docs/dev.md](docs/dev.md) says how the page is built up and how to add to it. [docs/settings.md](docs/settings.md) and
[docs/themes.md](docs/themes.md) are the reference of the files a user may edit.

## Licence

[MIT](../LICENSE)
