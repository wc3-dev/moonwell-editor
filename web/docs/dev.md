# How the page works

Svelte 5 and TypeScript, built with Vite. The classes in the markup are UnoCSS's, with the theme's colours by name
(`uno.config.ts`).

## Modules

Each folder in `src/` is a module. What another module may use of it is what its `index.ts` exports.

| Module         | What it is                                                                  | May also use                                                       |
| -------------- | --------------------------------------------------------------------------- | ------------------------------------------------------------------ |
| `controls`     | Dialogs, menus, boxes, the page's texts, how a subject plugs into the shell | The bridge's types                                                 |
| `bridge`       | The connection to the core, and a function for each message                 | Controls                                                           |
| `settings`     | The user's settings, hotkeys and themes, as the files in `.moonwell` say    | Controls, bridge                                                   |
| `lists`        | Every object's name, icon and folder, by kind, and a panel to pick one      | Controls, bridge, settings                                         |
| `mapView`      | Draws the map and what stands on it                                         | Bridge                                                             |
| `modelPreview` | One of the game's models, turning                                           | Controls, bridge, settings, map view                               |
| `fields`       | An object's fields: what each is, and the boxes that edit them              | Controls, bridge, settings, lists, model preview                   |
| `tooltips`     | An object's tooltip as the game shows it, and the editor of its texts       | Controls, bridge, settings, lists, fields                          |
| `objects`      | The object page: the tree, one object, and what is done with whole ones     | Controls, bridge, settings, lists, fields, model preview, tooltips |
| `terrain`      | The terrain page: the map in its view, and the tools that change it         | Controls, bridge, settings, lists, map view                        |
| `scripts`      | The script editor: the scripts that are open, in Monaco                     | Controls, bridge, settings                                         |
| `triggers`     | The trigger page: the tree, a category's cards on a grid, and dialogs       | Controls, bridge, settings, lists, scripts                         |
| `terminal`     | The shells in a panel under the pages, in xterm.js                          | Controls, bridge, settings                                         |
| `shell`        | Everything around the pages (below)                                         | Controls, bridge, settings                                         |

`src/modules.test.ts` has the same list, and fails on any other import. `src/editor.ts` is the one file that uses everything:
it lists the subjects, and hands the shell its panel. `src/main.ts` picks the connection and starts it.

## Subjects and the shell

The shell is everything around the pages: the title bar with back and forward, the header and its menu, the status bar, the
start page, the command palette, the settings, and opening, saving and closing. It knows no subject. A subject is a function
that takes the `Shell` and gives a `Subject`: its page, with what it has in the header, its commands, and what of it is
changed and not saved (`controls/subject.ts`). `editor.ts` calls each one.

- **A command** has an id, a name, its keys, and what it does. Once a subject has it, it is in the palette and in the list of
  hotkeys, and its key works while the subject's page shows. The id is its name in the user's `hotkeys.json`, so it never
  changes, and it has to be in that file's schema. Commands are listed in the order they have there, and the first of two that
  have the same key runs. Subjects may share one, such as `copy`: then it has the same name in each, and the one whose page
  shows runs. The keys out of the box are in the schema and in [settings.md](settings.md) too, and a test compares them.
- **What a subject has to say of the map**, such as how many custom objects it has, is a row in the settings' map tab (`facts`).
- **What one subject needs of another** it asks the shell for. `Shell.pick` has the user point at something on the map, and
  `Shell.showObject` goes to an object. A subject that can do it says so in its `Subject`; the types stand with the controls, so
  neither imports the other.
- **A place** is something the user looks at, such as an object. The subject hands it to `Shell.visit`, and back and forward go
  there again. What is to be as the user left it, such as how far it was scrolled, the place keeps itself (`leave`). A kind of
  object with none picked in it is a place too.
- **A page that has nothing to show** says why (`Page.empty`), and its button in the header is off.
- **A page keeps the props it is made with** (`shell/SubjectView.svelte`): the subject's own state, which tells it of every change.
  Read from the shell, they would all be new after each edit of the map, and the next page's while this one still closes.
- **What a save warns of stays** (`Session.warnings`), such as that the map's script is not up to date: whole in a list over the
  status bar, and in the bar itself until a save has nothing to warn of. A map that is saved to be left stays open then, or
  nobody would read it. A message (`say`) is gone after a moment, so nothing that the user has to act on goes there.
- **What takes every key it gets**, such as an editor of code, has `data-leaves-keys` around it. The window keeps the keys of the
  commands named there, or those that it keeps from any text box when none is.
- **A dialog and a menu** give the focus back where it was when they close. A key that is held as one opens or closes is one press:
  it does nothing more in what has the focus then (`controls/dialogs.ts`).
- **A panel** (`Panel`) shows under every page, also while no map is open. There is one. The key that shows and hides it works
  everywhere, and it has an entry in the menu and its setting among the general ones.
- **The window** has no title bar of its own: the page draws it, and works the window through the core (`shell/frame.svelte.ts`).
  When the user closes it, the page has to answer at once, and says when it may close. In a browser there is no window.

## Settings

The user's files are in `.moonwell` in their home. The core reads them, writes them and says when one has changed on disk; what
they mean is written here only. [settings.md](settings.md) and [themes.md](themes.md) describe them for the people who edit them.
**They are public:** a key is added, never renamed or removed.

- **People edit them too.** A change made on the page is edited into the file's latest text (`EditedFile`), so comments and
  order stay. A file with a mistake is never written to, and what was read last counts until it is mended.
- **A setting is a property of `settings`.** To add one, give it its key, its default and a check in `settings.svelte.ts`, and
  add it to `schemas/settings.schema.json` and to settings.md. Only what differs from the default is in the file.
- **A theme needs four colours.** `themes/fill.ts` works out the others. `themes/page.ts` puts them on the page as the CSS
  variables that the classes' colours are made of.
- **A code theme is VS Code's own file**, from the package `tm-themes` (`settings/codeThemes/`). Monaco reads it as it is. The
  script boxes on the trigger cards have one colour per kind of word from it, in the CSS variables `--code-…`.
- **What the editor remembers by itself** is in `state.json` (`remember`), and never in the user's files.

Nothing flashes at the start. The page mounts nothing before it has the settings, and the theme is among them. The window shows
the background of the last theme (`shell/appearance.ts` keeps it) until the page says that it has painted (`Frame.appear`).

## The bridge

`part("objects").tree({ kind: "unit" })` sends `objects.tree` and gives the core's answer. A refused message throws a
`Refusal`, whose `code` says why and whose message can be shown. A page module sends only its own subject's messages. What
comes too often to be answered, such as what is typed in a terminal, is told instead (`tell`).

The types come from the core's bridge package, which `package.json` links to in the repository beside this one, so a new
message is there as soon as the core has written it. Only the `bridge` module imports the package.

- **No queue.** The core runs what touches the map in the order it was sent.
- **The core says what changed.** After an edit, an undo or a redo it tells `map.changed`, with a version for each subject's
  part of the map. `FromMap` keeps the core's answers and asks again when the version is another one, so an edit does not have
  to say what is to be read again. What is the same in the new answer stays the same object (`keepSame`), so an edit draws
  anew only what it changed. What takes long to make, such as a model, follows a `$derived` of the values it is made from.
- **The core decides.** The page never works out from a text on screen what something is, and does not check first whether an
  edit is allowed: it sends it, and shows the refusal.
- **A map that is read again may have other files at the same paths.** `readings` counts how often one was read. The address of
  an icon has that number in it, as a browser goes on showing the picture that it has of an address, and what else is made of a
  map's own file is made again when it changes.

The connection is handed to the page: WebView2 in the app, a WebSocket to the core's development host in a browser
(`VITE_CORE=localhost:6000` for another address than `localhost:5174`).

## The map view

`MapView` (`mapView/mapView.ts`) draws the map with WebGL2 on a canvas of its own. It knows no page and no Svelte.

- **It has the only copy of the scene.** A page hands it what the core said, the whole map (`show`) or what an edit changed
  (`change`), and what the user wants to see (`layers`, `choose`, `outline`). It asks the view what is under the mouse (`under`).
- **An edit writes only what it changed.** What the ground is drawn by is on the card as textures, and an edit writes some of
  their rows (`gl/land.ts`). So are the copies of the models (`gl/batches.ts`, `gl/copies.ts`), and the light of the cliffs
  (`gl/seams.ts`). So nothing blinks, and a step of the brush takes some 20 ms on a map with 45,000 things (measured 2026-12-24).
- **The renderer can be made again at any time.** The graphics card may take the canvas's context away, and a map that is read
  again, or looks another way, needs another. `GlHost` then makes a new `MapRenderer` from the view's `Shown`, so everything it
  draws has to be in there.
- **It lives as long as the page does.** `attach` puts its canvas in an element, and it draws only while it is in one. What it
  has loaded stays, so coming back from another page shows the map at once.

`gl/renderer.ts` says what is drawn in which order; each layer has a file with its shaders. All of it goes into
`gl/target.ts`, which has four samples a pixel and shows on the canvas when the frame is done. Classic (`sd`) blends the
textures' colours as they are. Reforged and Definitive Edition light and blend in linear colour (`gl/canvas.ts`), and there
each solid surface gives the way it faces beside its colour, for the dark where surfaces meet. How the game draws was measured
in its own pictures: the comments say in which version, and which numbers are read from its files.

What a model shows is worked out in `mapView/model/`, from its file alone and without WebGL: which animation it plays, where
its bones are in each frame, how its layers look and what its emitters give off (`mapModel`). `gl/models.ts` draws the copies
of it, with `modelStore.ts` for what is on the card, `modelPass.ts` for the geosets, `castPass.ts` for their shadows and
`particles.ts` for the particles. Nothing is kept of a particle between frames: the clock says where each one is.

What has no model of its own has World Editor's, and the core says which: a start location its ring, a random type its question
mark, and a type that is not there a checkered box. A thing that shows nothing here (most fires and smokes are only particles)
has that box over it, see-through, to be seen and picked by (`helperOf` in `gl/batches.ts`). Around what is chosen lies the
game's selection circle (`gl/circles.ts`), as large as the thing's type says, or as its model is where the type says nothing.

`ModelView` (`mapView/modelView.ts`) shows one model by itself on a small canvas, for the pages that let the user pick or look at
one. It draws with the same `ModelLayer`, so a model looks as it does on the map. A page may have only so many WebGL contexts:
`attach` gives a function that hands the context back, and it is to be called when the preview goes.

The effects of Reforged and Definitive Edition (fires, runes, glows) are files of another program, PopcornFX, whose format
is closed. `model/effectParts.ts` describes those most used anew, as particles fitted to pictures of Definitive Edition, by the
names of their files, and `model/effects.ts` puts them into the models. An effect without a description is not drawn. A model
that would show nothing without one is drawn as Classic has it, much fainter.

What is solid is drawn before what blends. Among what blends the order counts, and is the game's (`gl/turns.ts`).

A texture unit belongs to one thing, so a pass does not undo another's:

| Units  | What is read there                                                             |
| ------ | ------------------------------------------------------------------------------ |
| 0 to 6 | The layer's own. Each binds the first; what loads between frames is made there |
| 7      | The sun's shadow map                                                           |
| 8      | The pathing                                                                    |
| 9      | The cliffs' joined normals                                                     |
| 10     | The dark outside the playable area, and Classic's baked shadows                |
| 11, 12 | The sky's two cube maps                                                        |
| 13     | The table of how much a surface mirrors                                        |
| 14, 15 | A model's copies, and the list of those a view sees                            |

WebGL refuses to draw into a texture that a program in use could read, so passes read the target's copies.

A whole map in Definitive Edition is ten million triangles a frame. What makes that slow is seldom the graphics card, but what
it is told:

- **Write to it rarely, and much at once.** Each write costs the browser some 40 microseconds, however little it writes, and has
  it look again at every draw that reads the buffer. What a model's copies are is written once. Which of them a view sees goes
  in one write (`gl/copies.ts`), and only once the view has moved (`gl/sight.ts`).
- **Set few uniforms a draw.** What a layer is goes in one (`gl/posed.ts`).
- **Draw nothing twice.** Only the shadows need another view, and their shaders work out nothing but how far away things are.
- **`flat` between the shaders** is as fast as the rest only because of `takeFirstCorner` (`gl/host.ts`).

## The terrain page

`TerrainEditor` (`terrain/terrain.svelte.ts`) is the page without its markup. It is put together from parts that each do one
thing (`Kit` is what they share):

- **`DrawnMap` keeps the view in step with the core.** It asks for the whole map once, and after an edit, an undo or a redo for
  what has changed since. It asks for one thing at a time, so edits that come faster than they are drawn are drawn together.
  `caughtUp` ends once the last one shows.
- **What the user works with** knows nothing of the mouse: the tools and how each is set (`Tools`), what is chosen (`Chosen`),
  what is being pasted (`Clip`), and what the map has to offer them (`Offers`). Things of a kind that is hidden are not chosen.
- **A hand is what the left button does** (`hands/`): it paints, chooses and drags, places, draws regions, pastes. `Mouse` hands
  each press to the one in use, and what that gives back follows the mouse until the button is up. A new tool that drags is a
  new hand.
- **The things chosen have a gizmo** that moves and turns them, and takes a press before what is under it (`hands/gizmo.svelte.ts`).
  `gizmo.ts` works out where its parts are on the view and what a drag of one does, without the page; `Gizmo.svelte` draws them
  over the map. A drag of a thing itself does the same through `change.ts`: ghosts show where the things are going, the button's
  release sends one edit, and the ghosts stay until the view has it. They go no further than the map's edge, all alike; the core
  keeps things on the map by the same rule.
- **What is done with what is chosen** (`ThingActions`, `MarkActions`) is the same for a key, a button and the menu.
- **The camera is the view's own** (`mapView/steering.ts`). The middle button moves it, or with the setting for a touchpad the
  right one, whose drag then opens no menu (`controls/rightPress.ts`).
- **The panels beside the map** (`docks/`) show how the tools in hand are set, and **the dialogs** (`dialogs/`) are for what
  changes the whole map and for the properties of things. Both are made of the rows in `parts/`.
- **A dialog keeps what the user changed and nothing else**, and shows the map's own values for the rest. It sends all of it in
  one message, so it is one undo, and stays open with what is wrong when the core refuses it.

## The trigger page

`TriggerEditor` (`triggers/editor.svelte.ts`) is what the page shows and does. The core sends each card with its sentences
written and its names looked up, and what a parameter can be set to, so the page has no rule about functions of its own.

- **One thing is selected**, in the tree and on the grid. `zone` says where the user is: the selection shows strong there and
  faint on the other side, and the keys act there.
- **What the page keeps of a map** (the selection, the filter, which blocks are closed, how each grid was left) is in `here`, and
  starts anew with another map. Nothing of it is in the map but where the cards stand and which are folded, in
  `war3map.triggerlayout.json`. The core gives the id of an item that was deleted to a new one, which starts with nothing of the
  other's.
- **The grid is Svelte Flow**, which pans, zooms and drags. `layout.ts` says where the cards go: one that was never moved stands
  in a column. Moving one card keeps the places of all, so nothing else jumps.
- **A function that is dragged** goes to the innermost place that takes its kind (`drag.svelte.ts`).
- **A script on a card is in CodeMirror** (`ScriptBox.svelte`), not in Monaco, which puts a click in the wrong place when CSS
  scales it. JASS has a parser of the page's own there (`jass.ts`).

## The script editor

The scripts that the user opened from the trigger page, in one Monaco editor with a document for each. It is loaded when the
first one opens, as Monaco is most of the page's size.

- **It runs on VS Code's own services** (monaco-languageclient's extended mode), so a language server can join later. JASS and the
  code themes go in as extensions (`scripts/monaco/setup.ts`).
- **All the packages `@codingame/monaco-vscode-…` have one version**, the one that `monaco-languageclient` asks for, and
  `vscode` is another name for one of them. Move them together.
- **A document is a file** in VS Code's file system, which is in memory. A model made in another way is disposed by VS Code.
- **What was sent shows until the map has it** (`ScriptEditor.text`). The map's own text is an older one until then, and to put
  that in the document would move the caret and take the letters typed since.

## The terminal

A panel of tabs. Each has a shell, which the core runs, and a screen, which is xterm.js's and is loaded with the first one.

- **A shell starts once its screen is there** (`Terminals.start`), as it has to know how wide that is. What it prints before the
  core has answered is kept until then.
- **It runs until its tab closes,** also while the panel is hidden or another map opens. That map gets a shell of its own, once
  the panel shows. A page that is loaded again ends those of the page before, as it has no tabs for them.
- **The screen knows that Windows' console prints to it** (`windowsPty` in `xterm.ts`). Both have to take a larger panel alike, or
  lines that were printed are lost.
- **Only the app's window has shells.** In a browser the core says so.

## What is typed

A box keeps what is typed into it in a `Draft` until it is sent, and registers itself for as long (`typing`). A save, opening
another map, going to another page, a press on the map and choosing another thing call `sendTyped` first, so nothing typed is
lost, or goes to what is chosen next. The arrows beside a number leave the focus where it is, so a `NumberBox` that they changed
sends once anything else is pressed. An editor of code registers itself with `typedText`, which also sends when it is left, and
the box of a new name in a tree with `renameBox`. What a box sends has to reach the core at once, with nothing awaited before it:
the save is sent right after.

A page with thousands of boxes stops, so of an object's levels only those in sight are drawn (`fields/LevelGrid.svelte`), as of
the rows of a tree (`LongList`). The one selected is drawn wherever it is: with its box, what is typed in it would be gone.

## Texts

Every text the page writes is in `controls/strings.json`, by a key named for where it shows. A test fails on a key that is
missing, not used, or filled with other values than its text has. The names of what the page is made with are in
`shell/About.svelte`: add a new package there, with its licence.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-29)", are decisions: ask before going against one.

## Tests

They run without a core. `bridge/testing.ts` has two stand-ins:

- `editAUnit()` answers from a conversation the real core was recorded in (the bridge package's `samples/`), as do the others
  beside it. `src/editor.test.ts` walks through the whole page with it.
- `FakeCore` answers what the test says.

`shell/testing.ts` starts the whole shell on a `FakeCore`, with the files of a `.moonwell` folder that the test writes
(`showWindow`). `terrain/desk.svelte.testing.ts` opens the terrain page on a small flat map, with a mouse whose place on the page
is its place on the map (`openTerrain`).

A test of anything that shows needs `// @vitest-environment jsdom` as its first line. jsdom has no layout, no WebGL, no Monaco
and no xterm.js: how the map, the grid of cards and the script editor look and feel is to be tried in a browser, and the terminal
in the app's window.
