# The window

The Moonwell Editor, an editor for Warcraft III maps: the Windows program people install.

**It never holds** what the user sees in the window, which is the page's, or anything about maps, which is the core's.

## Work on it

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node](https://nodejs.org) 24. The program is built from
[web](../web) and [core](../core).

Build the page, then start the window, with a map if you like (a folder or an archive):

```powershell
npm --prefix ../web install
npm --prefix ../web run build
```

```powershell
dotnet run --project src/MoonwellEditor.App -c Release -- "C:\Maps\Arena.w3x"
```

To see changes to the page as you make them, run `npm run dev` in `web` and point a Debug build at it:

```powershell
$env:MOONWELL_EDITOR_DEV_URL = "http://localhost:5173"; dotnet run --project src/MoonwellEditor.App
```

The tests open windows of their own, off the screen. They need WebView2, which Windows 11 has, but neither the built page nor
the game:

```powershell
dotnet test
```

[docs/dev.md](docs/dev.md) says how the window works.

## Licence

[MIT](../LICENSE)
