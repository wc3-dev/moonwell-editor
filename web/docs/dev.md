# How the page works

Svelte 5 and TypeScript, built with Vite. The classes in the markup are UnoCSS's, with the theme's colours by name
(`uno.config.ts`).

## Modules

Each folder in `src/` is a module. What another module may use of it is what its `index.ts` exports.

| Module         | What it is                                                                  | May also use                                                               |
| -------------- | --------------------------------------------------------------------------- | -------------------------------------------------------------------------- |
| `controls`     | Dialogs, menus, boxes, the page's texts, how a subject plugs into the shell | The bridge's types                                                         |
| `bridge`       | The connection to the core, and a function for each message                 | Controls                                                                   |
| `settings`     | The user's settings, hotkeys and themes, as the files in `.moonwell` say    | Controls, bridge                                                           |
| `lists`        | Every object's name, icon and folder, by kind, and a panel to pick one      | Controls, bridge, settings                                                 |
| `mapView`      | Draws the map and what stands on it                                         | Bridge                                                                     |
| `modelPreview` | One of the game's models, turning                                           | Controls, bridge, settings, map view                                       |
| `values`       | The rows and boxes of values, for the fields and the inspectors             | Controls, bridge, lists                                                    |
| `fields`       | The fields of an object or of the map's settings, and the boxes for them    | Controls, bridge, settings, lists, values, model preview                   |
| `tooltips`     | An object's tooltip as the game shows it, and the editor of its texts       | Controls, bridge, settings, lists, fields                                  |
| `objects`      | The object page: the tree, one object, and what is done with whole ones     | Controls, bridge, settings, lists, values, fields, model preview, tooltips |
| `sounds`       | The sound page: the map's sounds, the files that can become one, playing    | Controls, bridge, settings, values                                         |
| `terrain`      | The terrain page: the map in its view, and the tools that change it         | Controls, bridge, settings, lists, values, map view                        |
| `files`        | The files' page: the map's imported files in a table, and what names them   | Controls, bridge, settings, lists, values, model preview                   |
| `scripts`      | The script editor: the scripts that are open, in Monaco, which others share | Controls, bridge, settings                                                 |
| `functions`    | A function in words, and what a parameter of it can be set to               | Controls, bridge, lists                                                    |
| `triggers`     | The trigger page: the tree, what is selected in it, and dialogs             | Controls, bridge, settings, lists, functions, scripts                      |
| `ai`           | The AI page: the parts of an AI, its lists, and what can be added to them   | Controls, bridge, settings, lists, values, functions, scripts              |
| `mapSettings`  | The map's settings in their window: fields, players, forces, technology     | Controls, bridge, settings, lists, values, fields                          |
| `campaign`     | The Campaign Editor: a campaign's buttons and maps, and its settings' data  | Controls, bridge, settings, lists, values, fields                          |
| `console`      | What is wrong with the map, and the shells, in xterm.js                     | Controls, bridge, settings                                                 |
| `shell`        | Everything around the pages (below)                                         | Controls, bridge, settings                                                 |

`src/modules.test.ts` has the same list, and fails on any other import, on a new circle of modules, and on a message that is
another module's to send (see "The bridge"). `src/editor.ts` is the one file that uses everything: it lists the subjects, and hands
the shell its console. `src/main.ts` picks the connection and starts it.

The modules of the pages are laid out alike, as far as each has these parts:

- **`index.ts`** puts the `Subject` together and nothing else.
- **`editor.svelte.ts`** has the page without its markup. What it does is in parts of one thing each, which are made with the
  editor and stand in a property of it: `editor.items`, `editor.functions`.
- **`here.svelte.ts`** has what the page keeps of the map that is open, such as what is chosen. Another map gets a new one. It
  goes by the map's number (`OpenMap.id`), which stays when the map is read again or saved as another one. What goes by numbers that
  the core counts anew then, such as those of placed things and of sounds, is let go when `OpenMap.info` is another object.
- **`commands.ts`** lists the commands, and **`menus.ts`** what a right click offers.

What two pages need is in `controls`: the question whether to go on (`Confirm`), the box for a path where the core has no window
to ask in (`PathDialog`), the menu of a right click (`PopMenu`), the box of a new name (`RenameInput`) and of a filter
(`FilterBox`), and what a refusal says in the status bar (`sayWhy`, `tried`).

## Values

An object's fields and every inspector show a value the same way (mdlsvensson, 2026-12-27), and `values` has the parts of both.
The object editor's fields say how they look: what changes in one is changed in `values`, for all of them.

- **A value is a row** (`ValueRow`): its name, and its value right after the names. `NumberValue`, `TextValue`, `SelectValue`,
  `SwitchValue`, `ColorValue`, `ObjectValue` and `ShownValue` are a row with the box of one kind of value. The names are as wide as
  the CSS variable `--names` says, which the list around them sets.
- **A box has no edge of its own** until the mouse or the cursor is on it (`valueLook`, `typeLook`).
- **Rows stand in sections that fold** (`ValueSection`). Each page has one `Folding`, so what was closed stays closed when something
  else is selected.
- **The boxes themselves are in `controls`**, as `NumberInput` and `TextInput`. The rows of the dialogs and the shelves are there
  too, and their boxes have an edge.

## Subjects and the shell

The shell is everything around the pages: the top bar with the menus and the switch between the pages, where the areas are and
how large, the status bar, the start page, the command palette, the settings, and opening, saving and closing. It knows no
subject. A subject is a function that takes the `Shell` and gives a `Subject`: its page, by the areas below, its commands, and
what of it is changed and not saved (`controls/subject.ts`). `editor.ts` calls each one.

- **A newer version of the editor** is a link in the status bar (`Updates`), never a dialog, as nobody asked for it. The core says whether
  there is one, and the page what the user has done with it.
- **The settings are one window** (`SettingsWindow`) with a tab for the preferences and one for each subject that has settings and no
  page (`Subject.settings`), as those of the map (mdlsvensson, 2026-12-31). A subject opens it by `Shell.showSettings`. Its commands count
  while its tab shows, with undo, redo and save. What goes to the settings counts on every tab, and nothing else does. That window lets
  commands run with `commands`; any other dialog has all keys, also one that comes over it (`dialogHasKeys`).

- **A map and a campaign can be open beside each other,** and the user is at one of the two (`Opened`, `Session.at`). `Shell.map` is that one, and
  so is what the core answers for. A subject or a command can be of one of them alone (`of`): the shell shows no page of the other, and none of its
  commands is offered or has a key. What says nothing is of both, as the objects and the files are. The map's settings have sections for each
  (`sections.ts`), and their tab is called Campaign Settings there.
- **The switch at the top always has all pages:** the map's, and at its end the campaign's own. It turns to the other one of the two where it
  has to (`EditorShell.goTo`). A campaign has a switch of its own in the tool row, as its objects and files are other ones than the map's.
  Where no campaign is open, that place has what makes or opens one (`NoCampaign.svelte`).
- **What an editor remembers of a map is kept by the map's id** (`PerMap`), such as what is selected, so it is there again when the user comes
  back from the campaign. The history has the places of both, and back turns to the other one too.

- **A command** has an id, a name, its keys, and what it does. Once a subject has it, it is in the palette and in the list of
  hotkeys, and its key works while the subject's page shows. The id is its name in the user's `hotkeys.json`, so it never
  changes, and it has to be in that file's schema. Commands are listed in the order they have there. Of two that have the
  same key, the one that the user gave it runs, else the first. Subjects may share one, such as `copy`: then it has the same name
  in each, and the one whose page shows runs. The keys out of the box are in the schema and in [settings.md](settings.md) too, and a test compares them.
- **The keys are those that most editors of maps and games share** (mdlsvensson, 2026-12-27), and not World Editor's. What a
  button, a value in the inspector or a drag on the map does well has none. An id whose command is gone stays in the schema, which
  says so, as a user's file may have it.
- **A key that is held** runs its command again and again, but for what switches something on and off (`Command.once`).
- **What the mouse does on a stage** is in the list of hotkeys too (`Subject.gestures`).
- **The menus are made of the commands** (`Command.menu`). A test fails on a command that is in none, but for those that only set
  the tool in hand, and those that go to one part of what another command shows, such as a section of the map's settings. What changes
  the whole map counts on every page (`Subject.everywhere`): what is done to it is in the Tools menu, and what it is, in its settings.
- **While another map opens** (`Shell.opening`), the core does what it is asked with that one, though the old one shows still. So the
  areas and the pages' dialogs take no key and no click then, no command of a page can run (`EditorShell.canRun`), and the window of the
  settings shows the preferences alone (`SettingsTab.ready`). What was typed goes before.
- **A dialog of the system's** takes a moment to come, and the core does nothing else to the map before it is closed. A message that
  opens one is sent in `inSystemDialog`, so that no second one waits behind it. The map that the program was started with waits for it to
  close (`noSystemDialog`).
- **Undo is a box's own** only while typing there is the last thing the user did (`boxHasIt: "typed"`, `shell/lastTyped.ts`): the
  browser has one list of what was typed for the whole page, and loses what the page writes into a box. In a dialog its keys do
  nothing else either, as they would change a box under it.
- **What there is to say of the map** as a whole, such as its size, is in `Shell.facts`: what its files say, and what the subjects
  know (`Subject.facts`). The terrain page shows it while nothing is chosen.
- **What one subject needs of another** it asks the shell for. `Shell.mapBeside` is the map, to show beside the page's own
  work: the page says what can be clicked there and what stands out, and gets what the user points at (`MapBeside`).
  `Shell.showObject` goes to an object, and `Shell.showSound` to one of the map's sounds. `Shell.usedBy` finds the triggers that use something on the map by its name in the
  script, and goes to one (`UsedByTriggers.svelte` shows them). `Shell.importer` brings the user's files into the map, or puts
  one in the place of another, while the page stays: what there is to ask shows over it (`Subject.dialogs`). A subject that can
  do it says so in its `Subject`; the types stand with the controls, so neither imports the other.
- **A place** is something the user looks at, such as an object. The subject hands it to `Shell.visit`, and back and forward go
  there again. What is to be as the user left it, such as how far it was scrolled, the place keeps itself (`leave`). A kind of
  object with none picked in it is a place too. One that can go says whether it is `there`, and is passed when it is not.
- **Every page counts for back and forward** (mdlsvensson, 2026-12-28), so the shell visits the one the user goes to: what it shows
  then (`Page.place`), or the page itself where that is nothing in particular. The first place on such a page takes over from it.
  On the terrain a place is a view of the map, which comes back as it was left. A jump, such as to what is chosen, comes to another.
  To fly or to use the minimap does not, as to scroll does not elsewhere.
- **What the user opened, closed or scrolled on a page** is kept in its editor, where it is to stay: the page's own parts go as soon as
  another page shows or their area is folded.
- **A page's icon in the top bar is World Editor's for that editor, drawn anew** (`editorIcons`), in the colour of the button's
  text. The editors that are not there yet have theirs too.
- **A page keeps the props it is made with** (`shell/SubjectView.svelte`): the subject's own state, which tells it of every change.
  Read from the shell, they would all be new after each edit of the map, and the next page's while this one still closes.
- **What a save warns of stays** (`Session.warnings`), such as that the map's script is not up to date: whole in the console, and
  as a number in the status bar until a save has nothing to warn of. A map that is saved to be left stays open then, or
  nobody would read it. A message (`say`) is gone after a moment, so nothing that the user has to act on goes there.
- **The keys of a list or a tree** are the same on every page, as each asks `goByKey` which row a key goes to: Home and End to the
  first and the last. `foldByKey` says whether one opens or closes a row.
- **A key with Alt or Ctrl** is no key of a list or a tree: Alt and Left go back. Bits UI's radio groups, toolbars and tabs take the
  arrows whatever is held, so those have `passOn`.
- **What takes every key it gets**, such as an editor of code, has `data-leaves-keys` around it. The window keeps the keys of the
  commands named there (`pages` for all that show one), or those that it keeps from any text box when none is.
- **A dialog and a menu** give the focus back where it was when they close. A key that is held as one opens or closes is one press:
  it does nothing more in what has the focus then (`controls/dialogs.ts`).
- **The buttons of a dialog** go from the main one to the one that leaves it. `Dialog` has that last one itself, called Cancel unless
  `leave` says otherwise, and `actions` has only the others. A dialog with a red button opens with the focus on Cancel.
- **Each tab of the settings** has a menu of its parts at the left (mdlsvensson, 2026-12-31). The arrow keys go through the menu, and the
  window is as large whichever part shows.
- **A panel under a button** (`Popover`) takes the focus from the button and gives it back. It leaves it in a text or a box that has it,
  such as the text that a colour is picked for.
- **What is open over the page closes for what comes.** A command, by its key too, closes the menus and the lists of choices before it
  runs; a dialog also closes the panels that would lie over it. A panel of the page itself stays under the dialog.
- **The window's buttons** are over the veil of a dialog, and a press on them leaves it open: the window can be moved out of the way,
  and closed.
- **The console** (`Console`) has the shelf's place while it is open, on every page and while no map is open. It stays on the page
  while it is hidden, as shells run in it, and has its setting among the general ones.
- **The window** has no title bar of its own: the page draws it, and works the window through the core (`shell/frame.svelte.ts`).
  When the user closes it, the page has to answer at once, and says when it may close: after a save that runs, if that went well. In a browser there is no window.

### Composite maps

The dialog that pieces maps together (`shell/compositeMap/`) shows them on a stage as they will lie. `pieces.ts` works out where each is,
in tiles, and turns and mirrors a piece as the core does. What the user laid out is in `Composite`, which the shell keeps, so it is still
there when the dialog was closed. While a map is dragged the stage keeps its scale and its place, and fits itself to all maps after that.

The same dialog, by the same title, makes a new map (Create Composite Map, in the dialog of a new map) and adds maps to the open one (Join
Terrain to This Map, in the Tools menu). For the second there is a `Composite` for each open map, with that map as its first piece (`isOpen`): it
can be moved, and nothing else. The terrain hands the shell what it takes (`Subject.compositeMaker`), as its messages are its own.

## The areas

Every page has the same areas, each in one place and for one thing (mdlsvensson, 2026-12-26). `Page` names those it has, and
`shell/Workspace.svelte` lays them out.

| Area       | Where           | What is in it                                                            |
| ---------- | --------------- | ------------------------------------------------------------------------ |
| Top Bar    | The first row   | Back and forward, the menus, the pages, the map's name                   |
| Contents   | Left            | What the map has, to pick from                                           |
| Toolbar    | Over the stage  | What the page is about, the tools and what makes something new, the view |
| Stage      | Middle          | The work itself, and over it only what belongs to a place on it          |
| Shelf      | Under the stage | How the tool in hand is set, and what the next click makes               |
| Inspector  | Right           | The values of what is selected                                           |
| Console    | Over the shelf  | Text that comes out of something: problems, warnings, shells             |
| Status Bar | The last row    | One line of how things are now                                           |

What the map has already is in the inspector, and what it does not have yet is on the shelf. For something new, the first yes is
its place:

1. A preference that is set once: the settings.
2. It has to be finished or cancelled first: a dialog, opened from a menu.
3. It acts on the whole map or the whole program: a menu.
4. It says which things the page is about, such as the kind of object or where sound files come from: the toolbar, first at the left.
5. It chooses the tool, or makes something new: the toolbar, after that.
6. It changes only how these show, or filters them: the toolbar, right.
7. It says what the next click makes: the shelf.
8. The map has it, and it can be picked: the contents.
9. It is a value of what is selected, or is done to it, such as to delete, move or export it: the inspector.
10. It is text that came out of something: the console.
11. One line says it: the status bar.

- **A control is in one area.** Menus, keys, the palette and a right click are other ways to it, and a right click is never the
  only one.
- **What is done to what is selected** stands at the top of the inspector (`InspectorHead`). A page without an inspector has it on the
  thing itself.
- **A toolbar's texts go before its buttons do.** A page leaves them out by the width that the toolbar has (`@container`), and a button
  without its text has it as its name still. What does not fit then goes on to a second row.
- **No area opens, closes or changes size by itself.** The user folds them and drags their edges, in steps, and `Areas` keeps that for each
  page in `state.json`.
- **The Triggers page has no shelf and no inspector** (mdlsvensson, 2026-12-27): a trigger is a text, and what is in it is written
  and changed where it stands (see "The trigger page"). The map beside it comes only while the user points at something for an open
  value, over the stage, so that nothing under it moves.
- **The shelf follows the tool in hand,** never the other way round.
- **There is one selection.** Contents, stage and inspector show the same.
- **Esc goes one step back,** and what the next click would make goes first (mdlsvensson, 2026-12-26): it stops a paste or a drag,
  then lets go of the type to place, then takes the Select tool, then lets go of what is selected. On the Triggers page it
  closes the value that is open or the line that is written.

## Settings

The user's files are in `.moonwell` in their home. The core reads them, writes them and says when one has changed on disk; what
they mean is written here only. [settings.md](settings.md) and [themes.md](themes.md) describe them for the people who edit them.
**They are public:** a key is added, never renamed or removed.

- **People edit them too.** A change made on the page is edited into the file's latest text (`EditedFile`), so comments and
  order stay. A file with a mistake is never written to, and what was read last counts until it is mended. The page hears of
  another program's save only a moment later, so it sends the text that it made the change in as well (`changeFile`). When the
  file has another one by then, the core writes nothing and answers with that, and the change is made in it.
- **A setting is a property of `settings`.** To add one, give it its key, its default and a check in `settings.svelte.ts`, and
  add it to `schemas/settings.schema.json` and to settings.md. Only what differs from the default is in the file.
- **A theme needs four colours.** `themes/fill.ts` works out the others. `themes/page.ts` puts them on the page as the CSS
  variables that the classes' colours are made of.
- **A code theme is VS Code's own file**, from the package `tm-themes` (`settings/codeThemes/`). Monaco reads it as it is. The
  page has only its background, in the CSS variable `--code-bg`, for a script that Monaco has yet to show.
- **What the editor remembers by itself** is in `state.json` (`remember`), and never in the user's files. Another window of the
  editor changes that file too, and this page does not hear of it. So of a value with much in it, such as the favourites, only what
  changed is sent (`rememberInList`, or `remember` with the keys to it): the rest would be as it was when this page started.
- **A file that another program holds** is told as unreadable, and again once it can be read. What was changed meanwhile goes to
  the file then, and so does a change that could not be written.
- **A control has no value while the file's cannot be used** (`standsIn`), though the default shows: to pick the default is a change
  then, which takes the other out of the file.

Nothing flashes at the start. The page mounts nothing before it has the settings, and the theme is among them. The window shows
the background of the last theme (`shell/appearance.ts` keeps it) until the page says that it has painted (`Frame.appear`).

## The bridge

`part("objects").tree({ kind: "unit" })` sends `objects.tree` and gives the core's answer. A refused message throws a
`Refusal`, whose `code` says why and whose message can be shown. What comes too often to be answered, such as what is typed in a
terminal, is told instead (`tell`).

**What goes wrong in the page's own code goes to the core's log of errors** (`logFault`, mdlsvensson, 2026-12-28), whose
folder the Help menu opens. That is what nothing catches (`followFaults`), and what is shown to the user and is no refusal of the
core's (`errorText`). So an error that a `catch` neither shows nor expects is passed to `logFault` there. The built page's code is
packed, and the places in the log are of that. `npm run trace -- errors.log` prints the log with the files and lines of `src` in their
stead, in a checkout of the commit that the editor was built from.

**A module edits only what is its own.** It sends the messages of its own subjects, and of another's only those that read
something, such as the list of the map's files. `src/modules.test.ts` names both for each module. What a page needs done by another
one it asks the shell for (`Shell.importer`).

The types come from the core's bridge package, which `package.json` links to in `core/contract`, so a new
message is there as soon as the core has written it. Only the `bridge` module imports the package.

- **No queue.** The core runs what touches the map in the order it was sent.
- **The core says what changed.** After an edit, an undo or a redo it tells `map.changed`, with a version for each subject's
  part of the map. `FromMap` keeps the core's answers and asks again when the version is another one, so an edit does not have
  to say what is to be read again. What is the same in the new answer stays the same object (`keepSame`), so an edit draws
  anew only what it changed. What takes long to make, such as a model, follows a `$derived` of the values it is made from.
- **The core decides.** The page never works out from a text on screen what something is, and does not check first whether an
  edit is allowed: it sends it, and shows the refusal.
- **A map that is read again may have other files at the same paths,** and so has one whose imported files were edited: the core
  names those (`assets.changed`). `readings` counts both. The address of an icon has that number in it, as a browser goes on
  showing the picture that it has of an address, and what else is made of a map's own file is made again when it changes. The map
  view is loaded anew only when it has asked for one of the files that changed (`MapView.shows`).

- **A file is read with `read`,** which hands its bytes to a function; they are gone once that returns. In the app they are in
  memory that it shares with the page (`sharedFiles.ts`), many files at a time, and those that show first come first.
  `readGameFile` is for the files of the map and the game. What the browser shows by itself, such as an icon, has an `address`.

The connection is handed to the page: WebView2 in the app, a WebSocket to the core's development host in a browser
(`VITE_CORE=localhost:6000` for another address than `localhost:5174`). A browser refuses to read a file once some thousands wait, so
the page asks the development host for few at a time.

## The map view

`MapView` (`mapView/mapView.ts`) draws the map with WebGL2 on a canvas of its own. It knows no page and no Svelte.

- **It has the only copy of the scene.** A page hands it what the core said, the whole map (`show`) or what an edit changed
  (`change`), and what the user wants to see (`layers`, `choose`, `outline`). It asks the view what is under the mouse (`under`).
- **An edit writes only what it changed.** What the ground is drawn by is on the card as textures, and an edit writes some of
  their rows (`gl/land.ts`). So are the copies of the models (`gl/batches.ts`, `gl/copies.ts`), and the light of the cliffs
  (`gl/seams.ts`). So nothing blinks, and a step of the brush takes some 20 ms on a map with 45,000 things (measured 2026-12-24).
- **The renderer can be made again at any time.** The graphics card may take the canvas's context away, and a map that is read
  again, or needs other files for its ground or its water, needs another. `GlHost` then makes a new `MapRenderer` from the view's
  `Shown`, so everything it draws has to be in there.
- **A graphics card that is lost twice within two minutes** has too much to do. The terrain page then sets the graphics mode to Classic, in the
  user's settings too, and says so over the map (`terrain/card.svelte.ts`). A map that could not be put on the card because that was just
  going is asked for again once it is back (`DrawnMap.cardBack`). When it is lost three times in Classic too, the map is not drawn
  until the user has it try again (`MapView.rests`). The browser itself would give the page no WebGL any more
  from the second time on: the window has it not do that (`PageView` in the app).
- **Textures are most of what a map takes of the card's memory.** Each shows with its smaller images first, and gets the larger ones later
  (`gl/textureFile.ts`), as large as the user's Texture quality lets them be (`MapView.textureSide`).
- **It lives as long as the page does.** `attach` puts its canvas in an element, and it draws only while it is in one. What it
  has loaded stays, so coming back from another page shows the map at once.

`gl/renderer.ts` says what is drawn in which order; each layer has a file with its shaders. `gl/layerTextures.ts` loads the
textures that the layers wait for. A program's uniforms are a list of names beside its shaders, and `uniformsOf` finds them
(`gl/uniforms.ts`), so a name that is not in the list does not compile. All of it goes into `gl/target.ts`, which has four samples
a pixel and shows on the canvas when the frame is done. Classic (`sd`) blends the textures' colours as they are. Reforged and
Definitive Edition light and blend in linear colour (`gl/canvas.ts`), and there each solid surface gives the way it faces beside
its colour, for the dark where surfaces meet. How the game draws was measured in its own pictures: the comments say in which
version, and which numbers are read from its files.

The package `war3-model` reads the files. `mapView/model/mdx.ts` takes the cameras out of them before that, as the package
refuses a whole file for a camera's track that it does not know, and the view has no use for them. The paths in an MDX file are
UTF-8, which the package does not know either, so they are made right after it.

What a model shows is worked out in `mapView/model/`, from its file alone and without WebGL: which animation it plays, where its
bones are in each frame, how its layers look and what its emitters give off (`mapModel`). `gl/models.ts` draws the copies of it,
with `modelStore.ts` for what is on the card (all models' vertices in `vertices.ts`, their animations' frames in `frames.ts`),
`dressed.ts` for the textures of its layers, `modelPass.ts` for the geosets,
`castPass.ts` for their shadows and `particles.ts` for the particles. Nothing is kept of a particle between frames: the clock says
where each one is. A shader never gets the clock itself, but how far into its round something is: the numbers there have so few digits
that all would go in steps once the page is open for days.

A model is sampled over a loop, and its parts can go round by themselves in times that have nothing to do with each other: the Arcane
Sanctum's in 14 of them. So that none is cut off where the loop ends, each goes a little faster or slower than in the game (`loopOver`),
by at most 5 % where the loop can be long enough for that.

The light is that of an hour, which the page says (`MapView.light`), noon until then. Another one is only other numbers and, in
Reforged and Definitive Edition, another environment map, so no model or ground is loaded again (`gl/lights.ts`). Before dawn and
dusk the day's map and the night's go over into each other, as in the game: `MixedSky` draws one between the two. A picture of the
map is always taken at noon: the minimap must not get dark with the hour.

What has no model of its own has World Editor's, and the core says which: a start location its ring, a random type its question
mark, and a type that is not there a checkered box. A thing that shows nothing here has that box over it, see-through, to be seen
and picked by (`helperOf` in `gl/batches.ts`): one whose model is missing, cannot be read, or has neither a geoset nor particles
that show, where Classic has nothing to show for it either. Most fires and smokes are only particles, and are picked by those.
Around what is chosen lies the game's selection circle (`gl/chosenCircles.ts`), as large as the thing's type says, or as its model
is where the type says nothing. HD's and Definitive Edition's are at least as large as Classic's then (`gl/classicReach.ts`): many
of their trees are narrower. A type can have another scale in Classic, which the core tells with its limits.

A region is painted on the ground, the cliffs and the water (`gl/regions.ts`): see-through in its colour, with a border half a cell
wide and a stronger mark at each corner (`regionParts.ts`), which the mouse goes by too. A texture says which regions are in each
cell of the map, and another where each one's edges are, so the shaders draw the edges smooth from any distance. In Classic each
surface paints the regions, the pathing and the grid itself. In Reforged and Definitive Edition the fog is a pass of its own, and the
water shows what is behind it, so there the ground and the cliffs are painted after the fog (`gl/overlayPass.ts`), where the target
has marked that one of them is what is seen (`Target.paintable`).

`ModelView` (`mapView/modelView.ts`) shows one model by itself on a small canvas, for the pages that let the user pick or look at
one. It draws with the same `ModelLayer`, so a model looks as it does on the map. A page may have only so many WebGL contexts:
`attach` gives a function that hands the context back, and it is to be called when the preview goes.

`ModelPictures` (`mapView/modelPictures.ts`) draws small pictures of models the same way, one after another on one canvas, for
the lists of doodads and destructables, which have no icons in the game's data. `TypePictures` (`terrain/typePictures.svelte.ts`)
asks for those in view and keeps them as long as they are right (`TypePictures.rightFor`): what shows one asks again once they are not.

The effects of Reforged and Definitive Edition (fires, runes, glows) are files of another program, PopcornFX, whose format
is closed. `model/effectParts.ts` describes those most used anew, as particles fitted to pictures of Definitive Edition, by the
names of their files, and `model/effects.ts` puts them into the models. An effect without a description is not drawn. A model
that would show nothing without one is drawn as Classic has it, much fainter.

What is solid is drawn before what blends. Among what blends the order counts, and is the game's (`gl/turns.ts`).

A texture unit belongs to one thing, so a pass does not undo another's:

| Units  | What is read there                                                     |
| ------ | ---------------------------------------------------------------------- |
| 0 to 6 | The layer's own, 3 the models' frames. What loads is made in the first |
| 7      | The sun's shadow map                                                   |
| 8      | The pathing                                                            |
| 9      | The cliffs' joined normals                                             |
| 10     | The dark outside the playable area, and Classic's baked shadows        |
| 11, 12 | The sky's two cube maps                                                |
| 13     | The table of how much a surface mirrors                                |
| 14, 15 | The copies of a layer's models, and the list of those a view sees      |
| 16, 17 | The regions of each cell, and the list of them                         |

A shader may read sixteen textures at least, but from any of the units, of which WebGL2 has at least thirty-two.
WebGL refuses to draw into a texture that a program in use could read, so passes read the target's copies.

A whole map in Definitive Edition is ten million triangles a frame. What makes that slow is seldom the graphics card, but what
it is told:

- **Bind nothing that a draw can read for itself.** To go on to another vertex array costs some 7 microseconds a draw, to another
  texture 3 to 5, and the draw itself half of one (measured 2027-01-01). So all models' vertices lie in one
  vertex array (`gl/vertices.ts`), all their animations' frames in one texture (`gl/frames.ts`), and all copies of a layer's batches in
  one (`CopySheet`): a draw is told by numbers where its own are. Only what a layer shows is a texture of its own.
- **Draw at once what differs in nothing else.** The shadows need no textures but for what has holes, so most of them go in a few
  calls (`gl/multiDraw.ts`), with what each draw goes by in a buffer (`recordedGlsl`). Where the browser cannot do that, they are drawn
  one by one.
- **Draw no shadow that nobody sees.** What the sun sees is more than what the camera does: only what can throw a shadow on something in
  view is drawn for it (`castingPlanes` in `gl/culling.ts`).
- **Write to it rarely, and much at once.** Each write costs the browser some 40 microseconds, however little it writes, and has
  it look again at every draw that reads the buffer. What a model's copies are is written once. Which of them a view sees goes
  in one write (`gl/copies.ts`), and only once the view has moved (`gl/sight.ts`).
- **Set few uniforms a draw.** What a layer is goes in one (`gl/posed.ts`).
- **Draw nothing twice.** Only the shadows need another view, and their shaders work out nothing but how far away things are.
- **Make nothing in what runs for every copy.** A camera that moves has all copies of the map looked through, twice (`seen`).
- **`flat` between the shaders** is as fast as the rest only because of `takeFirstCorner` (`gl/host.ts`).

### How a map shows soon

All that a map needs is asked for at once, what is nearest to the camera first, and shows as it arrives. A map in Definitive
Edition has thousands of files, so what each costs the page counts.

- **A large texture shows with its small images first** (`gl/textureFile.ts`). The same texture gets the others once nothing else
  is waited for.
- **Workers read the models** (`model/modelReader.ts`), so the page goes on meanwhile.
- **The shader programs are started ahead** (`MapView.prepare`), while the core has yet to say what is on the map. A context has
  each once, whatever is drawn with it, and nothing deletes it. `shaders` names the sources of one, so that it is among them.
- **While a map loads it is drawn every 150 ms at most,** but at once when the camera moves. To draw as often as the screen shows
  it made it load for a third longer.
- **To ask the card something can take long then:** `getParameter` and `readPixels` wait until it has done all that it was given.
  So what it says of itself is asked once, and a picture is read back through a buffer (`Target.pixels`).

The browser's performance timeline has how long it took: `map ground` until the ground shows, `map models` until all does.

## The terrain page

`TerrainEditor` (`terrain/terrain.svelte.ts`) is the page without its markup. It is put together from parts that each do one
thing (`Kit` is what they share):

- **`DrawnMap` keeps the view in step with the core.** It asks for the whole map once, and after an edit, an undo or a redo for
  what has changed since. After an import it asks for the scene again, as only the core knows what it was made of, and in Classic after
  an edit of the objects too, whose shadows are in the ground; the view keeps what it has loaded, unless it shows a file that changed.
  It asks for one thing at a time, so edits that come faster than they are drawn are drawn together.
  `caughtUp` ends once the last one shows.
- **What the user works with** knows nothing of the mouse: the tools and how each is set (`Tools`), what is chosen (`Chosen`),
  what is being pasted (`Clip`), and what the map has to offer them (`Offers`). What does not show is not chosen, nor found by the
  mouse: things of a kind that is hidden, and those the user has hidden by themselves (`TerrainEditor.shows`), and regions and
  cameras while their layer is off. What the user has hidden by themselves is the page's alone: the core knows nothing of that, it
  takes up room as ever, and the game's minimap has it. A region that is drawn and a camera that is made show their layer again
  (`showMarks`).
- **A hand is what the left button does** (`hands/`): it paints, chooses and drags, places, draws regions, pastes. `Mouse` hands
  each press to the one in use, and what that gives back follows the mouse until the button is up. A new tool that drags is a
  new hand. The wheel with Ctrl or Shift is the hand's too, where it has a use for it; else it moves the view.
- **The mouse is at two points of the map** (`Spot`), which differ over water: on the ground, where things stand and cameras look, and
  on what shows, where regions and all outlines lie. Each hand goes by the one that what it works on lies on. When the view moves
  under a still mouse, both are found anew (`Mouse.viewMoved`). A camera is found by where its cross is on the view, as that can be
  drawn high over the ground (`MapView.cameraUnder`), and dragged on the level of that. Past the map's edge there is neither point,
  so a drag of a region, of a piece of the ground or of a brush goes on by itself up to the edge (`hands/edge.ts`).
- **What a click would choose** of the regions and cameras is what `MarksHand.at` finds, which the menu and a double click ask too
  (`TerrainEditor.markUnder`).
- **A brush tool stands for its opposite too** (`groundTools.ts`), so Raise is Lower with Ctrl, or with the switch on the shelf for
  who does not hold it (mdlsvensson, 2026-12-27). With Shift any tool for the ground's height smooths. What a stroke does is settled
  as the button goes down; the core knows only the tools themselves.
- **A stroke takes things off the map that its ground is barred to, when the button is let go.** Until then they are red: the core's
  answer to each part of a stroke says which (`hands/brush.svelte.ts`). The last part says that it is the last, and can have no points.
  It is not sent when the mouse leaves the map, as the stroke goes on where it comes back.
- **There are two round brushes for the ground:** a true circle, and by a setting World Editor's (`Tools.brush`; mdlsvensson,
  2026-12-27). The core has each by its name (`BrushShape`) and says which corners it covers; `brushOutline` draws the same.
- **Move, Rotate and Scale put a gizmo on the things chosen,** which takes a press before what is under it (`hands/gizmo.svelte.ts`).
  Each has its own parts, and Select has none (mdlsvensson, 2026-12-27); else the four are the same tool.
  Select and Move have a button each and one key, and each press of it takes the other of the two (mdlsvensson, 2026-12-30). `W` is
  no command's: the camera flies with it, and it is often down before the right button is (mdlsvensson, 2026-12-28).
  It is at the middle of a thing's body by its mass (`MapView.middleOf`), so a spear or a banner hardly moves it, or between
  several things, and looks as Godot's does. The arrow up is there while nothing but doodads and destructables is chosen. It
  goes up from the middle as the others do (mdlsvensson, 2026-12-27), so from the game's camera it lies over the arrow to the north. It
  is shorter, and the shorter of two such lines is on top (`linesOf`), so both heads show and can be held. The two standing rings
  tilt doodads and destructables, and are there only in a map whose file has room for that (`Scene.tilts`). The handles of Scale
  lie along the thing's own axes, as its scales do; of several, the first one's.
  `gizmo.ts` works out where its parts are on the view and what a drag of one does, without the page; `Gizmo.svelte` draws them
  over the map. A click that slips moves nothing. A drag of a thing itself does the same through `change.ts`: ghosts show where
  the things are going, the button's release sends one edit, and the ghosts stay until the view has it. With Shift copies go, and
  the things stay (`terrain.duplicate`, which leaves alone what was copied to be pasted). They go no further than the map's edge,
  all alike, and by whole steps of the grid once one of them keeps to it; the core moves things by the same rules. What a type
  keeps its things to comes with each of them (`PlacedThing.limits`), and `limits.ts` has what follows from it: which way one
  faces, where on the grid it stands, how large it is, how high it stands on the ground or the water, and how it leans with a
  slope. What is dragged, placed and pasted shows by these same functions, so that a click makes what it showed.
- **An edit goes by what the page has of the map, so it waits for the one before** (`Kit.inTurn`): until that is made and drawn. What
  it works on is kept from when it was asked for (`Chosen.hold`), and a copy that took its place meanwhile counts for it. Undo and
  redo wait in the same line, and a save, a reload or a test of the map comes after all of it (`controls/inTurn.ts`). An edit
  that is made in its turn must not wait for another one: that one's turn never comes. A drag starts from where the last one
  leaves the things (`Kit.coming`).
- **Things do not stand in each other, nor on ground that is barred to them** (`room.ts`, the core's rules once more). What is dragged stays where it last had room, and
  what is about to be placed or pasted is red where it has none. Things that are turned together can come to stand in each other
  too. A switch on the shelf lets them (`Tools.overlap`), but nothing onto barred ground, such as a unit onto a cliff (`isBarred`). A drag with a type in
  hand places another as soon as there is room (`hands/place.svelte.ts`), and sends each at once; the core makes one edit of them.
  A click with a type in hand never chooses what is there: where it cannot place, it does nothing (mdlsvensson, 2026-12-30).
- **A region is dragged by what is painted of it** (`hands/marks.svelte.ts`): its border or a corner gives it another size, the rest
  moves it, and the pointer says which. An edge goes to the grid of the core's as it is dragged, and only the edges that were held are
  sent: the others can be about to change. A whole region keeps its size, also one that another program put beside that grid. With Shift or Ctrl a drag draws a box, which chooses the regions whose edges it
  touches. Several move, change and go as one edit (`setRegions`, `removeMarks`).
- **Select chooses regions and cameras too** (mdlsvensson, 2026-12-27), a region by its border alone, as other things stand in it.
  There are things chosen or marks, never both. The gizmo of Move has a region or camera go along its arrows (`Guided`).
  By it and by the arrow keys they go no further than the map's edge, but one that is off the map already is not taken back (`roomFrom`).
- **The selection circles** show what is chosen, and are faint under a gizmo.
- **How the user looks at the map** is in `Sight`, whatever map is open: whether the camera stays by its bounds, how fast it flies, the
  colour of the grid, and the hour it is lit at, which is noon whenever the editor starts. The bars of the game's cinematics show
  by themselves while the view is the one through a camera of the map, as that is now (`TerrainEditor.looksThrough`), and have a
  switch for every other view. While the camera is locked at the game camera's distance and angles (`MapView.locked`), it only goes
  over the ground, but for a look through a camera of the map (`MapView.look`), which lasts until the next move (mdlsvensson,
  2026-12-27).
- **The contents** (`contents/`) list everything on the map by kind and type. A map can have 45,000 things, so the groups are made
  anew only when things came, went or changed type (`DrawnMap.roster`), and only while something shows them. A click on a type only
  opens or closes it (mdlsvensson, 2026-12-28): its menu, a click with Ctrl and the arrow keys choose all of it. The keys go on from the
  line picked last. Once that is gone they go on from where it was, so that Delete, Down and Delete take one thing after the other, and
  once it was folded away from the line that it is in.
- **What is picked from a list** goes through `Picks`: it is chosen with a tool that can work on it, and its kind shows again when
  it was hidden (`TerrainEditor.showKinds`), as when something of it is placed or pasted. While another page has the user point at something, that page gets it.
- **The game's minimap** is made from how the map looks (`GameMinimap`): when the user asks for it, and before the map is saved or
  played. It waits until all of the map has loaded (`MapView.allLoaded`), a save no longer than a few seconds: without a picture then,
  the core has the next save ask for one.
- **The map's item tables and random groups** (`Tables`) are in the contents too, where new ones are made, and their values in the
  inspector. They are on no place of the map, so they are only chosen while nothing on it is. The page sends all of them with each
  change, made from what it sent last, also before the core has answered that. Only a position that is taken out of a group goes
  by a message of its own: things name one by its place.
- **The map's lights** are the Light tool's (`light/`). What it works on is no place of the map but an hour, so its lines are on the
  shelf, and the mouse does nothing on the map. The point chosen is in the inspector, and the map shows at its hour
  (`LightTool`). A drag of a point, and a colour while it is picked, show on the map at once and are one undo: the page sends the
  latest of what came meanwhile, and shows the point where the mouse has it until the core's answer does. The tileset's light can
  be looked at, but not changed until the map has its own.
  The core has a point by its place in the list, which another edit can give to the next one. So the tool counts its own edits, and
  after any other change to the light, as by an undo, it finds the point chosen by its hour again, or chooses none, and ends the drag
  or the picking of a colour (`LightTool.follow`). What it does after an answer it does only while the user has not chosen another
  point or hour since.
- **A tool is always in hand:** Select when no other is. It chooses things, and Select Area a piece of the map with its ground and
  all that stands on it.
- **What is done with what is chosen** (`ThingActions`, `MarkActions`) is the same for a key, a button and the menu.
- **The map shows beside another page too** (`MapBeside.svelte`), in the same view, as there is one of them. It has no tools there. The
  view goes to what the other page is about, and is back where it was when the map's own page shows again, or where a place of that
  was which the user goes back to.
- **The camera is the view's own** (`mapView/steering.ts`), and moves as in the editors of today's engines (mdlsvensson,
  2026-12-27). While the right button is held it looks around and flies; so the menu of a right click takes Ctrl on the map, and
  nowhere else. The keys of the flight go by their place on the keyboard. The commands have all others meanwhile (mdlsvensson,
  2026-12-30), and those of the flight with Ctrl or Alt. A key that no command has with Shift counts without it, as Shift is there to
  fly faster. The flight ends when a command takes the focus elsewhere.
- **The camera looks at a point of the ground,** by which it pans, zooms and turns. What moves it goes through `MapView.move`: it
  looks no further than a bit outside the map's camera bounds, unless the user lets it (`MapView.limited`). A flight goes through
  `MapView.fly`, which keeps the eye over the ground and finds the point anew from where the eye is. Where the middle of the view has
  no ground near by, as when it looks at the horizon, that is a point in the air (`MapView.aloft`), and the camera keeps its height
  until it looks at the ground again. A look through a camera of the map can be at such a point too, and `MapView.over` is how high it
  is, also over ground that an edit has raised or lowered since. What moves the camera elsewhere from there (`frame`, `frameMap`,
  `moveOver`) has it look down again. A map that is drawn anew and another page leave it where it is (`MapView.remember`).
- **A notch of the wheel** is what Chromium says it is (`mapView/wheel.ts`): some wheels turn by parts of one, and how far the page is
  to scroll for one goes by the page's scale and by a setting of Windows. What turns by the wheel does so once for each whole one.
- **The shelf** (`shelf/`) shows how the tools in hand are set and what they make, **the inspector** (`inspector/`) what is chosen,
  and **the dialogs** (`dialogs/`) are for what is done to the whole map. Its size and its tileset are among the map's settings
  (`mapSettings/`, which `editor.ts` hands on). The shelf and the dialogs are made of the rows in `controls/`
  and `parts/`, and the inspector of those in `values/`.
- **The values of the things chosen** (`ChosenValues`) are for all of them at once. The core says which values they have and in
  which they differ (`terrain.properties`), as it would take a message for each otherwise. It names only values that count in the
  game, such as the gold of a unit that is a mine, so a row shows by `values.has` and asks for no type. A change is sent at once, is
  one undo, and shows before the core has answered, so that two quick ones do not undo each other. What is half made, such as an
  ability with no type yet, waits until it is whole, here and in the map's tables. It lies over what the map has, so it goes as soon
  as the map has another value than it was made from, as after an undo. What the core refuses says why at the value, or in the status
  bar when that is off the page by then.
- **A dialog keeps what the user changed and nothing else**, and shows the map's own values for the rest. It sends all of it in
  one message, so it is one undo, and stays open with what is wrong when the core refuses it.

## The sound page

`SoundEditor` (`sounds/editor.svelte.ts`) is what the page shows and does, with `SoundFiles` for the files and `Playing` for what
plays. The contents have the map's sounds and its music, and the stage the files that can become one, by their folders: the game's
sounds, its music, or the map's own files.

- **There is one selection**: some of the map's sounds, or some files. A sound that is chosen has its file shown on the stage, and
  the inspector then has the sound's values. "Use as sound" takes the files chosen, or those of the sounds chosen.
- **The user's own files come in by the files' page** (`Shell.importer`), and are then chosen on the stage, to make sounds or music
  of. Another file can take the place of the one chosen. One of the game's is replaced for this map alone, for all that plays it.
- **Several sounds take a value at once**, as one edit. Where they differ the box is empty.
- **`Player` plays one sound at a time** with the browser's own `<audio>`, which plays all four kinds of file (tried in WebView2,
  2026-12-26). One of the map's sounds plays with its volume, pitch and looping, also while they change. Where it stands, its
  channel and its effect are the game's alone. It stops with the page.
- **A delete asks only when a trigger uses the sound**, as an undo brings it back, and not at all when the settings have it ask
  nothing.
- **What is chosen can go**, with an undo or on the files' page. `SoundEditor.sounds` and `SoundFiles.chosen` leave out what the map
  does not have any more, and all that is done with what is chosen goes by them, not by `Here`.
- **What the user did last stays**, as on the files' page: what became a sound or came in is chosen only while they are where they were
  when it began (`Here.moment`), and are not typing.
- **A file is offered by the name that the map has for it**, without the folder for its graphics mode or language, and once.

## The trigger page

`TriggerEditor` (`triggers/editor.svelte.ts`) is what the page shows. What is done with the items of the tree is in `ItemActions`,
and with the functions of a trigger in `FunctionActions`. The core sends what is in a category (`CardView`) with its sentences
written and its names looked up, and what a parameter can be set to, so the page has no rule about functions of its own.

- **What is selected in the tree has the whole stage** (mdlsvensson, 2026-12-28): a trigger its lines (`OpenTrigger.svelte`), a script,
  a comment or a variable what can be changed of it (`OpenItem.svelte`), and a category a list of what is in it
  (`CategoryItems.svelte`). There was a grid of cards before, which is in the history at `550176a`. The core still keeps where
  the cards stood, in `war3map.triggerlayout.json`, and the page asks for none of it.
- **`zone` says where the user is,** in the tree or on the stage: the selection shows strong in the tree only while they are there,
  and a name is typed where they are.
- **What the page keeps of a map** (the selection, the filter, which blocks are closed) is in `here`, and starts anew with another
  map. Nothing of it is in the map. The core gives the id of an item whose making was undone to a new one, which starts with
  nothing of the other's.
- **What was selected can go,** with a delete or an undo. The nearest category that it was in at last is selected then (`Here.around`).
- **A function is named by the path that the core gave it,** in every message: it begins with the function's number, so it is right
  whatever was edited since the page was drawn. Where one goes is named by the function that it is before (`placeBeside`). A value is
  sent with the id of the function that it is one of (`holder`), as the way to it does not say which that is.
- **What goes into a closed block opens it,** and those around it (`FunctionActions`): a line that is written, one that is pasted, and
  one that is dragged.
- **A trigger is lines below each other** (mdlsvensson, 2026-12-26): its events, conditions and actions, as those who come from World
  Editor know them. The lines have keys of their own, so that a trigger can be written without the mouse.
- **Values are in the accent's colour, and the words around them in the text's** (mdlsvensson, 2026-12-29): in the lines, and in the
  panel of a line that is written, where one that the user has said is in a box as in the lines, and one still to fill in is not.
  Each block has a line of its own from its title down to its last function, and the button that adds to it is beside the title.
- **What the stage shows is a place** for back and forward.
- **A value is changed in its sentence** (`Value.svelte`; mdlsvensson, 2026-12-27). A click turns its word into a box
  (`ValueBox.svelte`) with a panel under it: a quick control for some types, and a list of all that it can be. `offers.ts` says what
  is in the list and what the typed text finds. `TriggerEditor.parameter` is the one that is open with those around it. When an undo
  takes the function away that it was one of, it is the one around it. The value or line that is open goes with the function that it is
  in or under (`dropGone`), and the lines have the keys then, unless the user has gone to something else. While values are filled in
  one after the other, `Here.filling` says which are passed and where it ends. Tab goes to every value in the order they are read, each
  before those that it is made of, and Enter takes a value with all that is in it. A text can be empty on purpose, and is offered so: one
  that holds nothing keeps the triggers out of the script.
- **A new line is written in the trigger** (`WriteLine.svelte`), and `Here.writing` is where it goes. The core reads what is typed and
  says what it can mean (`meanings`), each with its values, and that goes back as it is when the user takes it. The next line or value
  opens only when this one is still the one that is written once the core has answered.
- **What is typed after a value or a line was taken** is for the box that opens next, as the core can take a moment: the box selects its
  text, so that the keys replace it, and hands on what they made (`Writing.next`, `Here.ahead`).
- **A press beside the open box closes it only once it is over** (`Popover.waits`). The lines move as the box goes, and the browser clicks
  nothing that has moved away from under the mouse.
- **`setVariable` has all of a variable in it,** its name too. So each change of one goes through `ChosenVariable.set`, a new name typed
  in the tree or the heading as well: it knows what is on its way.
- **The core says what is ready for a value** (`ParameterChoices.ready`): what the events tell, what the actions before made, and what
  a loop goes over, made into the type that is asked for. A function that none of the events tells anything for is marked `empty`. It
  is offered last and not hidden, as another trigger can run this one.
- **The map beside the triggers** (`TriggerMap`) shows what the line in hand names and what it would make (`spots.ts`). What a click
  gives a value is the core's answer too (`ParameterChoices.clicks`), with an empty place in it for what is clicked.
- **The icon of a category of functions is World Editor's picture drawn anew** (`CategoryIcon.svelte`), or the picture itself for
  one that is not drawn.
- **What a variable starts with** is in its box as text (`typed`) and goes back as the file has it (`initial`) with every other change.
- **A change that would hold the map's script back is asked about** first (`controls/Emptied.svelte`): a delete, and a variable's other type.
  The core says which triggers it would leave without a value (`emptiedByDelete`, `emptiedBySetVariable`).
- **A function that is dragged** goes to the innermost place that takes its kind (`drag.svelte.ts`). The room between two functions
  is theirs, half of it each, so none is let go between them.
- **A script here is in the script editor's Monaco** (`CodeArea`; mdlsvensson, 2026-12-29), and is the same document there: its undo, its
  caret and its place go along. Here it takes no focus as it shows (`takesFocus`), as the user may be going through the tree. The map's
  own script is what the page opens on, so Monaco starts with the page.

## The files' page

World Editor's Asset Manager: the files that the map has besides its own. `FilesEditor` puts its parts together: what the table
shows and what is chosen in it (`FilesTable`), the dialogs (`Questions`), what comes in (`Importing`) and what gets another path
(`Moving`). `table.ts` works out the folders and the rows.

- **A folder is one of the files' names,** as object data have them. What a file is for (a graphics mode, teenagers, a language) is a
  folder in the map too, and shows as a column.
- **Nothing is done with a file that does not show.** What is chosen and then filtered out is not deleted with the rest.
- **A file is chosen by its path,** which a move changes. So both paths are chosen until the list has the new one.
- **What the user did last stays.** The core can answer late, so a move, a delete or an import goes to its files only while the user is
  where they were when it began (`FilesTable.moment`), and never sends what is typed. An import does not while something is typed at
  all. The inspector's boxes are made anew when other files are chosen (`choices`), and not when those chosen get other paths.
- **Files dropped on the page have no path on the computer.** `dropped.ts` hands the core what is in them, in pieces, and then they are
  imported as any other. The browser forgets a drop once its event is over, so its entries are taken at once.
- **An import ends with its map** (`Importing`): the core has nothing of the pieces any more once another map is open, or this one is
  read again or saved as another one.
- **Two windows of the editor** can have a map each, and files can be dragged from one to the other. So what a drag carries has a type
  of the page's own, and no other page takes it.
- **Pictures and models show by the file's whole path,** folder for its graphics mode and all: that is this very file whatever mode the
  user has chosen.
- **A field of an object is offered them before the game's** (`fields/FilePicker.svelte`): the pictures and models that show in the
  graphics mode the user has chosen, but for those that the game finds by another's name, such as a portrait.
- **What an edit leaves behind it says in a dialog,** as the user has to act on it: files that were not imported or written, and
  places that still have a moved file's old path. What comes while one is open waits for its turn (`Questions`).

## The AI page

`AiEditor` (`ai/editor.svelte.ts`) is what the page shows: the AIs in the open map and those of files beside it, and the part of
one that is picked. What is done with whole AIs and their files is in `AiFiles`, with the lines of a list in `Lines`, and with the
condition that shows in `Condition`.

- **Every list is one table** (`LinesTable.svelte`): `rows.ts` says what stands in it, and the inspector (`LineValues.svelte`) has the
  values of the line selected. While no wave is selected, it has how the attacks go as a whole.
- **The shelf is there for a list only** (`Page.shelf`; `shelfButtons.ts`), and has what the list can have one more of. Before
  something is typed that is what the AI's race has, which the core says (`ai.types`).
- **Conditions show and take their parameters as triggers do** (`functions`): those with a name, and the custom one that a line
  can have. `Condition.asked` is the one that shows. A click on a word opens its parameter, and Esc goes back out of it.
- **A new AI is in the map,** and so is what is added to it from a file. "General" says what the script of one is, and what starts it.
- **The list of AIs is asked for again** when a file is opened or closed too, which is no change of the map (`AiFiles.opened`).
- **An AI has a number of the page's own** (`AiNumbers`), as its path, which is its id for the core, changes with an edit, an undo or a move
  on the Files page. When one path is gone from the list and one is new, that is the same AI. What the page keeps goes by the number:
  which AI is open, and the places for back and forward. When the one that is open goes, the one before it shows, with its first part.
- **What is selected is of one list of one AI** (`Selected.spot`), and goes along with its lines when an undo or a redo moves them
  (`selection.ts`). Lines have no ids: they are told apart by what is in them.
- **A script that no AI is beside is a text** (`AiScripts`), as somebody wrote it: it stands after the AIs in the contents, and shows in
  the script editor's Monaco. While one shows no AI does (`AiEditor.entry`), so nothing of what is done with those can be done with
  it. To rename, replace or remove one is for the Files page.
- **One thing at a time is done to the lines** (`Lines.#inTurn`), as their places are right only once the last edit shows. A line that is
  added waits for the one before it. A move does not wait, it is left out: so a key held down goes on when the last step shows.

## The map's settings

The map's settings have no page, but a tab in the window of the settings, which the File menu opens (mdlsvensson, 2026-12-31).
`MapSettingsEditor` (`mapSettings/editor.svelte.ts`) is what that shows: one section of the settings (`sections.ts`). A section is a sheet of
fields, one of players, forces, start priorities and the three kinds of technology, or one of the ground. An edit counts at once, as on a
page, so there is nothing to confirm. Each section has a command of its own, in no menu.

- **The map's size and its tileset are the terrain page's** (`terrain/mapSettings/`), as they are made of the map as it is drawn. They can take
  ground away, so an edit of them waits for Apply (`GroundEdits`): also while another section shows, until the window closes. It is gone
  once the map has another size or tileset than it was made from.
- **A sheet shows as an object's fields do** (`Fields`): the core gives its settings in the same form (`HasFields`). What is said of a kind
  of object, such as its favourites and hidden categories, is said of a sheet by its name. Its categories stand as they come.
- **A sheet has lists of its own** (`FieldsHost.choices`) besides those of the game's data.
- **Real numbers show with all their decimals** where three would leave some out: many constants are smaller than that.
- **A long list is made in blocks** (`Later.svelte`), each once it comes near what shows. The Game Interface has 876 rows, which take half
  a second at once. A block with a changed field is made from the start, for its mark beside the scroll bar.
- **Players, forces and priorities are one answer of the core's** (`MapPlayers`), and the technology another (`Technology`).
- **The technology is one table,** of the objects as the Object Editor's tree has them by the players. A cell of a folder counts what is in it
  (`tally.ts`), and a click on it sets all of it as the filter leaves it. A click on a row that is chosen is for all rows that are.
  A second click right after waits for the first, and goes on from what that made.

## The script editor

The map's own script, and those that the user opened from the trigger page, in one Monaco editor with a document for each. It is
loaded when the first script shows on any page, as Monaco is most of the page's size.

- **The map's own script is always open** (mdlsvensson, 2026-12-29), first in the list and without a button that closes it. So the
  page always has something to show, and that is what shows while no other script is open (`withRoot`).
- **A page can start Monaco only once,** so the trigger page and the AI page have the same one (`SharedCode`). `CodeArea` is where a
  script shows. Each script says what it is of and where its text goes (`Script`), and the first one of another map closes the
  documents of the one before. While the one to show is not there, none does (`awaited`), or what is typed would go to the one before.
- **It runs on VS Code's own services** (monaco-languageclient's extended mode), so a language server can join later. JASS and the
  code themes go in as extensions (`scripts/monaco/setup.ts`).
- **All the packages `@codingame/monaco-vscode-…` have one version**, the one that `monaco-languageclient` asks for, and
  `vscode` is another name for one of them. Move them together.
- **A document is a file** in VS Code's file system, which is in memory. A model made in another way is disposed by VS Code.
  VS Code keeps the undo of one that is closed for the next one at its path, so another map's scripts are in another folder.
- **What was sent shows until the map has it** (`SentTexts`), here and on the trigger page alike, as both send through
  `ScriptEditor.send`. The map's own text is an older one until then, and to put that in the document would move the caret and take
  the letters typed since. An answer has the new text when it was asked for after that was sent (`FromMap.isAfter`).
- **Enter takes no word that is offered** (`acceptSuggestionOnEnter`): a line of JASS or Lua mostly ends in one. Tab does.

## The console

A row of tabs: what is wrong with the map, what came of playing it once it was played (`Play`), and one for each shell of the
terminal. A shell is run by the core, and has a screen, which is xterm.js's and is loaded with the first one.

- **A shell starts once its screen is there** (`Terminals.start`), as it has to know how wide that is. What it prints before the
  core has answered is kept until then.
- **It runs until its tab closes,** also while the console is hidden or another map opens. That map gets a shell of its own, once
  a shell shows, unless the user goes to one of the others before. A page that is loaded again ends those of the page before, as
  it has no tabs for them.
- **The screen knows that Windows' console prints to it** (`windowsPty` in `xterm.ts`). Both have to take a larger console alike, or
  lines that were printed are lost. The core says which build of Windows it is as a shell starts (`Screen.runsOn`): the console of
  Windows 10 ends each row of a long line as a line of its own, which xterm.js puts together again.
- **Its text can always be read.** xterm.js moves a colour that cannot be told from what is behind it (`minimumContrastRatio`), as in
  VS Code's terminal, whose themes the editor's are made of.
- **A character is as wide as the shell counts it** (`widths.ts`): two columns for an emoji, which xterm.js by itself gives one.
- **A link that a program prints** opens as a new window, which the app hands to the user's own browser.
- **Only the app's window has shells.** In a browser the core says so.

## What is typed

A box keeps what is typed into it in a `Draft` until it is sent, and registers itself for as long (`typing`). Every command, opening
another map, going to another page, a press on the map and choosing another thing call `sendTyped` first, so nothing typed is
lost, or goes to what is chosen next. The arrows beside a number leave the focus where it is, so a `NumberBox` that they changed
sends once anything else is pressed. An editor of code registers itself with `typedText`, which also sends when it is left, and
the box of a new name in a tree with `renameBox` (`RenameInput`). What a box sends has to reach the core at once, with nothing
awaited before it: the save is sent right after.

A value that is refused stays in its box, with the reason under it. An object's field can be off the page by then, or go with the
refused value in it, as when another object is picked: the status bar says the reason then (`fields/refusals.svelte.ts`). So it does
for a value of a trigger, a variable or an AI's condition.

Until the page has what was sent, the control shows an older value. So what is set next goes by the last one sent (`Underway`): to set
the old value again is a change, and `*2` starts from the new one. `onset`, `onpick` and `onchange` give the promise of their edit for
that. What else sets an object's field, such as a double click on its row, asks `FieldPanel.newest`. The box of a field says which object
it is of: it can send what is typed as it is taken away, when the next object is there already.

A page with thousands of boxes stops, so of an object's levels only those in sight are drawn (`fields/LevelGrid.svelte`), as of
the rows of a tree (`LongList`). The one selected is drawn wherever it is: with its box, what is typed in it would be gone.
The first level and the last are always drawn too, as Tab goes from one row's last to the next one's first.

## Icons

The page draws its icons itself, each as an SVG that `Drawing.svelte` shows. There are two folders of them in `controls/`:

- `drawings/` has the pictures that those who come from World Editor know, drawn anew: its editors (`editorIcons`), its kinds of
  object (`kindIcons`) and its categories of functions. Each has the name of the game's file. A few stand for something else on
  the page too (`mapIcons`). A buff has a drawing of its own, as World Editor has the ability's for it, and a comment among the
  functions has the speech bubble of one among the triggers.
- `icons/` has all others (`icons`), in the same style: what the buttons do and what stands in the lists. See first whether one
  that is there will do, in either folder: what is the same thing has the same icon wherever it shows. For a new one, add its
  SVG there and its name in `icons.ts`. A test fails on one that nothing uses.

- **A drawing is 16 units wide, as it shows in 16 pixels.** What it is of is solid, and a thin line is 1.333 units thick and goes
  along the middle of a pixel. One of `icons/` that only shows smaller, such as in 14 pixels, has its edges on those pixels
  instead.
- **Look at a new one in the sizes of its places, on a screen at 100 %**: most lists show them in 12 or 13 pixels. A gap or
  something cut out that is less than a pixel wide there turns grey, so leave out what does not fit.
- **The corners of `icons/` are round**: by 1 to 2 units on a large shape, and by about half a unit on a small one or an
  arrowhead.
- **It is in the theme's colours only**, and a test fails on any other. Where the place has a colour of its own, such as a
  button, all of it has the colour of the text (`plain`).

## Texts

Every text the page writes is in `controls/strings.json`, by a key named for where it shows. A test fails on a key that is
missing, not used, or filled with other values than its text has. The names of what the page is made with are in
`shell/About.svelte`: add a new package there, with its licence.

`npm run build` puts the licence texts of all that it packs into `dist/THIRD-PARTY-NOTICES.txt`, and stops at a package that has none with
it: `tools/notices.ts` says where its text goes then. Monaco's packages have none, so a new version of them needs VS Code's texts again.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-29)", are decisions: ask before going against one.

## Tests

They run without a core. `bridge/testing.ts` has two stand-ins:

- `editAUnit()` answers from a conversation the real core was recorded in (the bridge package's `samples/`), as do the others
  beside it. `src/editor.test.ts` walks through the whole page with it.
- `FakeCore` answers what the test says.

`shell/testing.ts` starts the whole shell on a `FakeCore`, with the files of a `.moonwell` folder that the test writes
(`showWindow`). `terrain/desk.svelte.testing.ts` opens the terrain page on a small flat map, with a mouse whose place on the page
is its place on the map (`openTerrain`). `controls/testing.ts` shows every area of a page without the window (`showPage`).

A test of anything that shows needs `// @vitest-environment jsdom` as its first line. jsdom has no layout, no WebGL, no Monaco
and no xterm.js: how the map and the script editor look and feel is to be tried in a browser, and the terminal
in the app's window. Only the shaders go to a real browser, which compiles them (`mapView/gl/compile.test.ts`): Chrome or Edge where
it is installed, or the one that `CHROME_PATH` names. Without one the test is skipped, but fails on GitHub.
