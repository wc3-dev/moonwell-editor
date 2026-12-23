# How the page works

Svelte 5 and TypeScript, built with Vite. The classes in the markup are UnoCSS's, with the theme's colours by name
(`uno.config.ts`).

## Modules

Each folder in `src/` is a module. What another module may use of it is what its `index.ts` exports.

| Module     | What it is                                                        | May also use                    |
| ---------- | ----------------------------------------------------------------- | ------------------------------- |
| `controls` | Dialogs, the page's texts, and how a subject plugs into the shell | The bridge's types              |
| `bridge`   | The connection to the core, and a function for each message       | Controls                        |
| `lists`    | Every object's name, icon and folder, by kind                     | Controls, bridge                |
| `fields`   | What a field is, and the box that edits it                        | Controls, bridge, lists         |
| `mapView`  | Draws the map and what stands on it                               | Bridge                          |
| `objects`  | The object page: the tree, and one object's fields                | Controls, bridge, lists, fields |
| `terrain`  | The terrain page: the map in its view, its layers and the minimap | Controls, bridge, map view      |
| `shell`    | The header, the status bar, the keys, and opening and saving      | Controls, bridge                |

`src/modules.test.ts` has the same list, and fails on any other import. `src/editor.ts` is the one file that uses everything:
it lists the subjects. `src/main.ts` picks the connection and starts it.

## Subjects and the shell

The shell knows no subject. A subject is a function that takes the `Shell` and gives a `Subject`: its page and its commands
(`controls/subject.ts`). `editor.ts` calls each one.

A command has an id, which is its name in the user's `hotkeys.json`, a name, its keys, and what it does. The command of the
page that shows comes before one of the shell with the same key.

## The bridge

`part("objects").tree({ kind: "unit" })` sends `objects.tree` and gives the core's answer. A refused message throws a
`Refusal`, whose `code` says why and whose message can be shown. A page module sends only its own subject's messages.

The types come from the core's bridge package, which `package.json` links to in the repository beside this one, so a new
message is there as soon as the core has written it. Only the `bridge` module imports the package.

- **No queue.** The core runs what touches the map in the order it was sent.
- **The core says what changed.** After an edit, an undo or a redo it tells `map.changed`, with a version for each subject's
  part of the map. `FromMap` keeps the core's answers and asks again when the version is another one, so an edit does not have
  to say what is to be read again.
- **The core decides.** The page never works out from a text on screen what something is, and does not check first whether an
  edit is allowed: it sends it, and shows the refusal.

The connection is handed to the page: WebView2 in the app, a WebSocket to the core's development host in a browser
(`VITE_CORE=localhost:6000` for another address than `localhost:5174`).

## The map view

`MapView` (`mapView/mapView.ts`) draws the map with WebGL2 on a canvas of its own. It knows no page and no Svelte.

- **It has the only copy of the scene.** A page hands it what the core said (`show`, `setPathing`) and what the user wants to
  see (`layers`, `highlight`, `mark`), and asks what is under the mouse (`under`). An edit changes the view's copy and nothing
  else.
- **The renderer can be made again at any time.** The graphics card may take the canvas's context away. `GlHost` then makes a
  new `MapRenderer` from the view's `Shown`, so everything it draws has to be in there.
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

## What is typed

A box registers itself while it holds something typed that is not sent (`typing`). A save, and opening another map, call
`sendTyped` first, so nothing typed is lost.

## Texts

Every text the page writes is in `controls/strings.json`, by a key named for where it shows. A test fails on a key that is
missing, not used, or filled with other values than its text has.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-29)", are decisions: ask before going against one.

## Tests

They run without a core. `bridge/testing.ts` has two stand-ins:

- `editAUnit()` answers from a conversation the real core was recorded in (the bridge package's `samples/`).
  `src/editor.test.ts` walks through the whole page with it.
- `FakeCore` answers what the test says.

A test of anything that shows needs `// @vitest-environment jsdom` as its first line.
