# How the window works

| File | What it does |
|---|---|
| `Program.cs` | Reads the map to open from the arguments, and opens the window |
| `MainForm.cs` | The window: joins the page to the core, and closes when nothing is lost |
| `PageView.cs` | The page in its WebView2: loads it, passes on its texts and files, loads it again after a crash |
| `PageSource.cs`, `PageOrigins.cs` | Where the page is, and which addresses are its own |
| `Dialogs.cs` | The system's dialogs, for the core |

The window passes on every text between the page and the core and reads none of them. So a new message needs no change here.

## The two addresses

- `https://app.moonwelleditor/` is the built page: the files of `moonwell-editor-web/dist`, copied to `wwwroot` beside the
  program.
- `https://game.moonwelleditor/` is the core's files, such as icons. Each request is answered by the core; one it has no file
  for gets a 404.

The bridge can write files, so only the window's own pages may use it, and the window never leaves them: a link to anywhere
else, or to a new window, does nothing.

## Closing

Closing the window first asks the page for what is typed and not sent yet: it raises `beforeunload` in it, which the page
answers by sending it. Then it waits until the core has done all it was asked, so a save is never cut off, and asks the user when
edits would be lost. A page that hangs is waited for three seconds. The Task Manager closes the window without any of this.

## The same bridge on both sides

`npm run build` puts the id of the bridge it was built for into the page (`dist/bridge.id`). A Release build refuses a page that
was built for another bridge than the core's. A Debug build does not check.

Until the first release the program is built from the folders beside this one, and from nothing else.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-27)", are decisions: ask before going against one.

## Trying the program

To look into the page of a running program, open WebView2's debugging port and attach Chrome's DevTools
(`chrome://inspect`) to it. Give a program you only try out a data folder of its own, so it shares nothing with one in use:

```powershell
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=9333"; $env:WEBVIEW2_USER_DATA_FOLDER = "$env:TEMP\moonwell-try"
```

A save writes a backup beside the map first. Still, try things out on a copy.
