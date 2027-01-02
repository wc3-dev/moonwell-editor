# How the window works

| File | What it does |
|---|---|
| `Program.cs` | Reads the map to open from the arguments, opens the window, and has what nothing caught written down |
| `MainForm.cs` | The window: joins the page to the core, does what the page asks of it, and closes when nothing is lost |
| `BareWindow.cs` | The window's frame, without a title bar |
| `Questions.cs` | What the window asks the user itself, when no page can |
| `PageView.cs` | The page in its WebView2: loads it, passes on its texts and files, loads it again after a crash |
| `SharedFiles.cs` | Gives the page many of the core's files at once, in memory that both share |
| `PageSource.cs`, `PageOrigins.cs` | Where the page is, and which addresses are its own |
| `Dialogs.cs` | The system's dialogs, for the core |
| `ConsoleProcess.cs` | A console of Windows with a program in it, for the terminal's shells; `ConsoleProcess.Windows.cs` has the calls to Windows |

The window passes on every text between the page and the core and reads none of them. So a new message needs no change here.
What the page asks of the window itself, such as to be maximized, it asks the core, which has the window as an `IWindow`.

## The two addresses

- `https://app.moonwelleditor.localhost/` is the built page: the files of `web/dist`, copied to `wwwroot` beside the
  program. It ends in `localhost` as the browser would look for any other name on the network first, and show the page two seconds
  later.
- `https://game.moonwelleditor/` is the core's files, such as icons. Each request is answered by the core; one it has no file
  for gets a 404.

For the thousands of files that a map is drawn from, requests took the browser ten times as long as the core needs to find them.
So the page asks for those in a message to the window, `{"files": [[7, "/assets/file?path=..."]]}`, each with a number. As soon as
some are found, `SharedFiles` puts them into memory that the page shares, and says where in it each is.

The bridge can write files and start shells, so only the window's own pages may use it, and the window never leaves them: a link
to anywhere else does nothing. A new window that the page asks for never opens either. When the user clicked for it and it is a page
on the web (`http` or `https`), such as a link that a program printed in the terminal, it opens in the user's own browser.

## The title bar

The page draws it, as Windows cannot draw one as thin. The window keeps its frame but gives the page the bar's place
(`BareWindow`). The page marks its bar with `app-region: drag`, and WebView2 has the window treat that as its title bar:
dragging, snapping, a double click and the menu on a right click are Windows' own. The first pixels at the top are marked too,
over the buttons, and there the window says that they are its top edge.

A maximized window is as large as the screen without its taskbar. With a taskbar that hides itself that is the whole screen, and
Windows would take the window for a program in full screen, over which the taskbar never comes up. So the page ends two pixels
before an edge where one hides.

## The first moment

The window starts in the colours and at the scale the page had last (`EditorCore.LastLook`), and shows nothing else until the
page has painted: a light theme must not open on dark (mdlsvensson, 2026-11-03). WebView2 cannot do that alone. Whatever colour it
is given, it shows a dark grey of its own for a moment where Windows is dark. So `PageView` has a cover over it, which goes when
the page says that it has painted (`IWindow.ShowPage`), or after three seconds.

The window takes its size once Windows has made it, as only then it has a screen: the size goes by that screen's scaling, and is
never larger than the screen has room for. On a screen with another scaling it is scaled in proportion, and its least size is worked
out anew.

## Closing

The page decides. The window tells it that the user wants to close (`IWindow.Closing`), and it says at once that it has heard.
It sends what is typed, asks the user about unsaved edits, and says when the window may close. The window then waits until the
core has done all it was asked, so a save is never cut off.

A page that says nothing for three seconds hangs or is broken, and before there is one nobody can be asked. The window then asks
the user itself, if there are unsaved edits, and can save them, as the core has them. It tells what such a save warns of. What the
page says after that comes too late: `Hold` answers so, and `CloseNow` does nothing. Another close while the user is asked changes
nothing.

A minimized window with unsaved edits comes up again first, as the question would be where nobody sees it.

A dialog of the system's that is open is cancelled first (`Dialogs.Cancel`), as the core waits for its answer. One that asks
whether to replace a file is closed with that question.

It is the same whoever wants the window closed: the user, Windows as it shuts down, or another program.

The terminal's shells and what runs in them end with the window.

## A page that stops or hangs

The core is in the window's process, so the open map and its edits outlive the page: one that is loaded again shows them. Only
what is being typed is lost, and what runs in the terminal ends.

- **A page whose process ended** is loaded again at once, under the cover and in a WebView2 of its own, as the old one shows a
  page of the browser's. The third time within a minute the window asks the user instead: it would only stop again.
- **A page that does not answer** may only be busy, and nobody can know which. WebView2 says so once, 16 seconds after the first
  click or key it did not take, and never says that it is over. So the window asks the user whether to wait or to load the page
  again, and asks once more after a while. A script that waits in the page ends when it is free, and the question goes with it.
- **The browser's process for the graphics card** starts again by itself when it ended, and the page draws the map anew. From the second
  time on the browser would keep the card from the page for good, which `PageView` has it not do (`BrowserArguments`). On a computer
  without a card it still gives up after the third time.

## The log of errors

The program makes the log (`ErrorLog`, in the core) and hands it to the core: `errors.log` in `%LOCALAPPDATA%\MoonwellEditor\log`. The core
and the page write their own faults. The window adds what is only known here:

- **what nothing in the program caught** (`Program.Follow`). It asks the user whether to go on, as WinForms does by itself;
- **a process of the browser's that ended or hangs**, with its reason and exit code (`PageView.Broke`), and a page that could not be loaded.

It is there with a program that is only tried out too, as it goes by none of the variables below.

## The terminal

The core runs the shells, and this program gives it the console they run in (`ConsoleProcess`): a pseudo console of Windows
(ConPTY), as other terminals use. What a shell prints and reads goes through two pipes as text with colour codes, which the page
draws and sends.

## The same bridge on both sides

`npm run build` puts the id of the bridge it was built for into the page (`dist/bridge.id`). A Release build refuses a page that
was built for another bridge than the core's. A Debug build does not check.

The program is built from the folders beside this one, and from nothing else.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-27)", are decisions: ask before going against one.

## A program to keep

Build the page first, then publish the program:

```powershell
npm --prefix ../web install
npm --prefix ../web run build
dotnet publish src/MoonwellEditor.App -c Release -r win-x64 --self-contained false
```

It is then in `src/MoonwellEditor.App/bin/Release/net10.0-windows/win-x64/publish`, about 40 MB. Copy the whole folder to move
it. The computer it runs on needs the .NET 10 Desktop Runtime, which the SDK has. Without it Windows says so and links to the download
(mdlsvensson, 2026-12-29: people install it themselves). It needs WebView2 123 or newer too, which Windows keeps up to date by itself. Where
there is none, or an older one, the window says so and where to get it (`PageView.LeastVersion`).

## A release

1. Set the version in `Directory.Build.props` here and in the core, and in the page's `package.json`. Write the core's bridge package again
   (`dotnet run --project tools/MoonwellEditor.Contract`), which has the version too, and run `npm install` in the page. In `CHANGELOG.md`,
   "Unreleased" becomes the version with its date. The workflow compares them all with the tag.
2. Push it, and put a tag, such as `v0.4.0`, on the commit once its tests are green. Before that, the workflow "Release" with `main` makes the same
   zip to try out, and no release.
3. Run the workflow "Release" on GitHub with that tag. It runs the tests, makes the
   zip, looks whether all is in it and whether it starts (`tools/check-package.ps1`), and drafts the release, called "Moonwell Editor Beta 0.4.0".
   Nobody sees a draft until it is published. GitHub's computers have no game, and skip a third of the core's tests: run them here too, on the same commit.
4. Before publishing, try the draft's own zip on a computer with the game: `tools/try-package.ps1 -Zip <zip> -Map <map>` opens a copy of the map
   where nobody sees it, looks whether it is drawn, renames it, saves it and opens it again. It takes half a minute, and leaves two pictures to
   look at. Any map does, but one of the game's own shows the most, such as Lost Temple.

`tools/pack.ps1` makes the zip, there and here: `artifacts/MoonwellEditor-<version>-win-x64.zip`, about 12 MB, with its SHA-256. The `.pdb` files
are in a zip beside it, which the workflow keeps for 90 days.

The licences go with every copy of the program: ours, `THIRD-PARTY-NOTICES.txt` for the .NET packages, and `wwwroot/THIRD-PARTY-NOTICES.txt` for the page's.
A test fails when a package or its version is not in the first one; the page's build writes the second.

## Trying the program

To look into the page of a running program, open WebView2's debugging port and attach Chrome's DevTools (`chrome://inspect`) to
it. Give a program you only try out folders of its own for the browser's data and the settings, so it shares nothing with one in
use:

```powershell
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=9333"; $env:WEBVIEW2_USER_DATA_FOLDER = "$env:TEMP\moonwell-try"; $env:MOONWELL_EDITOR_HOME = "$env:TEMP\moonwell-try\.moonwell"
```

A save keeps nothing of what the map was before, so try things out on a copy.
