# Contributing

Found a fault, or want something? Open an [issue](https://github.com/wc3-dev/moonwell-editor/issues). For a larger change, open one
before you write it.

## Where a change goes

| Folder | Holds | Never holds | You need |
|---|---|---|---|
| [core](core) | Everything that is done to a map, and what may be done | Windows code, or the page's texts | .NET 10 SDK |
| [web](web) | Everything the user sees | Code that reads or writes a map file, or a rule about what an edit may do | Node 24 |
| [app](app) | The window, and what only Windows can do | What is the page's or the core's | Both, and Windows |

Most changes need only `core` and `web`, and no Windows program: the development host shows the page in a browser, with a small map
for a computer without the game. In two terminals:

```powershell
dotnet run --project core/tools/MoonwellEditor.DevHost -- --sample
```

```powershell
npm --prefix web install
npm --prefix web run dev
```

Then open <http://localhost:5173>.

Each folder's README says how to work on it, and its `docs/dev.md` how it is built up:
[core](core/docs/dev.md), [web](web/docs/dev.md), [app](app/docs/dev.md).

## A change to the bridge

The page and the core talk over the bridge, whose types the core writes for the page. After a change to a message, a type or a rule in
the core, write them again, and commit what comes out with your change:

```powershell
cd core; dotnet run --project tools/MoonwellEditor.Contract
```

The page has the new types at once. Put both sides into one pull request.

## Before a pull request

Run the tests of the folders you changed. After a change to the bridge, that is both `core` and `web`.

| Folder | Tests |
|---|---|
| `core` | `dotnet test` |
| `web` | `npm test` and `npm run check` |
| `app` | `dotnet test` |

GitHub runs all of them on every pull request. It has no Warcraft III, so the tests that need the game are skipped there: run the
core's on a computer with the game if you can.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-27)", are decisions: ask before going against one.
