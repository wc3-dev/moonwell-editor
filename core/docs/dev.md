# How the core works

## Modules

One project for each module, under `src/`. A project sees only the projects and packages its own file lists, so the project
file is the list of what a module may use.

| Module | What it is | Uses |
|---|---|---|
| Bridge | The form of a message, and running messages in order | Nothing |
| Files | Map folders and archives, the game's data and pictures, the core's texts | The moonwell packages, War3Net |
| Session | The open map: undo, what changed, saving, backups | Files |
| Objects | Object data: trees, values, edits | Session, Files |
| Map script | What the map's script and its terrain both go by: ground heights, the names of placed things | War3Net |
| Terrain rules | How the game draws a map's ground: cliffs, texture pieces, light, water. Knows nothing of the open map | Map script, Files, War3Net |
| Terrain | The open map's terrain and placed things, and the scene the page draws | Session, Objects (to read), Terrain rules, Map script, Files |
| Core | Lists the subjects. The app and the development host use this one | All of them |

Every module also uses the bridge, for its messages.

`tools/MoonwellEditor.Contract` writes the bridge package into `contract/`. `tools/MoonwellEditor.DevHost` serves the core to a
browser.

## A subject

What the editor does is split into subjects: the open map itself (`map`), its objects (`objects`), its terrain (`terrain`), the
game's data (`gameData`), pictures and models (`assets`). Each is one class that derives from `Subject` in its own module, and lists

- **commands**, what the page can ask: `Command.Of<SetArgs, ObjectView>("set", ...)` is `objects.set` on the wire;
- **events**, what it tells the page on its own;
- **files** the page loads by address, such as `/assets/icon?path=...`;
- **errors**, the enums of the codes it refuses a command with. It throws a `RefusedException` with one of them; anything else
  thrown reaches the page as `failed`, which is a bug;
- **rules** the page needs too: static classes with constants and small tables.

`EditorCore` lists the subjects. Nothing else has to change for a new message.

A command runs on a background thread, never on the window's. The commands of the subjects that touch the map run one at a time,
in the order they came; each other subject has a line of its own (`Subject.TouchesMap`). So the code of a subject needs no
locks, and the page no queue.

## The open map

`OpenMap` knows no subject. Each subject that changes the map gives it a part (`IMapPart`), made in `EditorCore.PartsOf`:

- The part reads its files with `OpenMap.Read` when the map is opened. From then on the map *holds* them: a save is refused
  (`changedOnDisk`) once one is another file on disk.
- It changes what they hold inside `OpenMap.Do`, and adds each step it took with how to take it back. An edit that throws is
  taken back whole. There is one history for all parts.
- `Changes()` counts what differs from the last save. An edit that was changed back leaves nothing unsaved.
- `Write` puts its files into a save, and `Saved` hears that all is on disk.

After every change the page hears `map.changed`, with a version for each part. A version is never used twice, whatever map is
open, so a page reads its part again when the version is another one than it has.

### A save

1. Refuse it if a held file is another one on disk.
2. Let each part put its files, in the order `EditorCore.PartsOf` lists them. A part sees what the ones before it put. The order
   matters: objects, then strings; terrain and triggers come after them, as the map's script is made from the files before it.
3. Leave out each file that equals the one on disk. No file is ever deleted.
4. Back up: the replaced files of a folder (the newest ten saves are kept), or the whole archive (the newest five), in
   `<map>.backup` beside the map.
5. Write. A folder's files go one by one, each through a temporary file. An archive is written whole, checked, then put in
   place.

[archives.md](archives.md) says what War3Net does with real archives, and what a save must do so that none loses anything.

## Object data

`ObjectsPart` keeps the object files as they were read and edits them in place, so an undo gives back the same bytes. A file
War3Net cannot write back exactly is shown but never edited or written.

A value goes to the skin file when the game keeps the field there. A value equal to the standard one takes the map's away,
unless the standard one differs between graphics modes. A text kept as `TRIGSTR_n` changes that entry of `war3map.wts`, unless
something else uses the entry too.

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-29)", are decisions: ask before going against one.

## The map as it is drawn

The page draws the map from three answers, in one of the game's graphics modes: `sd` (Classic), `hd` (Reforged) or `de`
(Definitive Edition).

- `terrain.scene`: textures, cliff models, water, light, bounds, fog, regions, cameras.
- `/terrain/ground`: the ground's corners and tiles as bytes, which `GroundBytes` lays out. It is asked for by the number the
  scene has; the last few are kept.
- `terrain.things`: every placed thing with its model, scale and tint, from the map's objects as they are now. So it depends on
  the versions of two parts, `terrain` and `objects`.

A map may not have the mode asked for: its options list those it has. `MapModes` then picks the one the game shows it in, and
`scene.mode` says which that is. The things and the files that are asked for next go by that one.

Textures and models come from `/assets/file`: the map's own file first, then the game's in the mode.

How the game does it was read from its files and seen in the game (3.0.1), and the comments say which. `Cliffs`, `TileLayers`
and `Ramps` say what covers a tile and which corners take whose texture, `DayLights` what light falls on it, `Water` how the
water and its shore look. `TerrainGrid` has the heights, which the map's script needs too.

Nothing edits the terrain yet. `TerrainPart` reads its files when they are first asked for, and does not hold them.

## The bridge package

`contract/` is committed, and the page links to it, so working on the page needs no .NET:

- `index.d.ts`: every message by subject, and every type they carry, with the docs of the C# types;
- `index.js`: the rules both sides keep;
- `samples/`: real conversations between a page and the core, which the page's tests answer from;
- `bridge.id`: a hash of all of it. The app refuses to build a release from a page and a core with different ones.

It is written from the same objects that run the messages, so it cannot say anything else than what the core does.

Arguments are read strictly: a missing one, one of another type, or a `null` where none is taken is a `badRequest`.

## Tests

One project per module, under `tests/`, plus `MoonwellEditor.TestSupport` with what they share.

- `[InstallFact]` marks a test that reads the installed game. It is reported as skipped where there is none.
- `Grids` makes small terrains, `InstallMaps` opens Blizzard's own maps, and `TestGame.Files` has the game's files.
- `TempMap` copies a map from `tests/fixtures`, so a test can change it. The `we-*` maps were saved by World Editor itself. Each
  folder's `SOURCE.md` says where it came from.
- `TestGame.Export` is a small export of the game's data with a few objects of each kind, for tests that run anywhere.

`strings.json` holds every text of the core. A test fails when a text is missing or no longer used.
