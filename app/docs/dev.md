# How the window works

| File | What it does |
|---|---|
| `Program.cs` | Reads the map to open from the arguments, and opens the window |
| `MainForm.cs` | The window: joins the page to the core, does what the page asks of it, and closes when nothing is lost |
| `BareWindow.cs` | The window's frame, without a title bar |
| `PageView.cs` | The page in its WebView2: loads it, passes on its texts and files, loads it again after a crash |
| `PageSource.cs`, `PageOrigins.cs` | Where the page is, and which addresses are its own |
| `Dialogs.cs` | The system's dialogs, for the core |
| `ConsoleProcess.cs` | A console of Windows with a program in it, for the terminal's shells |

The window passes on every text between the page and the core and reads none of them. So a new message needs no change here.
What the page asks of the window itself, such as to be maximized, it asks the core, which has the window as an `IWindow`.

## The two addresses

- `https://app.moonwelleditor/` is the built page: the files of `moonwell-editor-web/dist`, copied to `wwwroot` beside the
  program.
- `https://game.moonwelleditor/` is the core's files, such as icons. Each request is answered by the core; one it has no file
  for gets a 404.

The bridge can write files and start shells, so only the window's own pages may use it, and the window never leaves them: a link
to anywhere else, or to a new window, does nothing.

## The title bar

The page draws it, as Windows cannot draw one as thin. The window keeps its frame but gives the page the bar's place
(`BareWindow`). The page marks its bar with `app-region: drag`, and WebView2 has the window treat that as its title bar:
dragging, snapping, a double click and the menu on a right click are Windows' own. The first pixels at the top are marked too,
over the buttons, and there the window says that they are its top edge.

## The first moment

The window starts in the colours and at the scale the page had last (`EditorCore.LastLook`), and shows nothing else until the
page has painted: a light theme must not open on dark (mdlsvensson, 2026-11-03). WebView2 cannot do that alone. Whatever colour it
is given, it shows a dark grey of its own for a moment where Windows is dark. So `PageView` has a cover over it, which goes when
the page says that it has painted (`IWindow.ShowPage`), or after three seconds.

## Closing

The page decides. The window tells it that the user wants to close (`IWindow.Closing`), and it says at once that it has heard.
It sends what is typed, asks the user about unsaved edits, and says when the window may close. The window then waits until the
core has done all it was asked, so a save is never cut off.

A page that says nothing for three seconds hangs or is broken, and before there is one nobody can be asked. The window then asks
the user itself, if there are unsaved edits. The Task Manager closes it without any of this.

The terminal's shells and what runs in them end with the window.

## The terminal

The core runs the shells, and this program gives it the console they run in (`ConsoleProcess`): a pseudo console of Windows
(ConPTY), as other terminals use. What a shell prints and reads goes through two pipes as text with colour codes, which the page
draws and sends.

## The same bridge on both sides

`npm run build` puts the id of the bridge it was built for into the page (`dist/bridge.id`). A Release build refuses a page that
was built for another bridge than the core's. A Debug build does not check.

Until the first release the program is built from the folders beside this one, and from nothing else.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-27)", are decisions: ask before going against one.

## A program to keep

Build the page first, then publish the program:

```powershell
dotnet publish src/MoonwellEditor.App -c Release -r win-x64 --self-contained false
```

It is then in `src/MoonwellEditor.App/bin/Release/net10.0-windows/win-x64/publish`, about 10 MB. Copy the whole folder to move
it. The computer it runs on needs the .NET 10 Desktop Runtime, which the SDK has.

## Trying the program

To look into the page of a running program, open WebView2's debugging port and attach Chrome's DevTools (`chrome://inspect`) to
it. Give a program you only try out folders of its own for the browser's data and the settings, so it shares nothing with one in
use:

```powershell
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=9333"; $env:WEBVIEW2_USER_DATA_FOLDER = "$env:TEMP\moonwell-try"; $env:MOONWELL_EDITOR_HOME = "$env:TEMP\moonwell-try\.moonwell"
```

A save writes a backup beside the map first. Still, try things out on a copy.
