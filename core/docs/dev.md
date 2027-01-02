# How the core works

## Modules

One project for each module, under `src/`. A project sees only the projects and packages its own file lists, so the project
file is the list of what a module may use.

| Module | What it is | Uses |
|---|---|---|
| Bridge | The form of a message, and running messages in order | Nothing |
| Settings | The `.moonwell` folder: settings, hotkeys, themes, what the editor remembers | Nothing |
| Files | Map folders and archives, the game's data and pictures, the core's texts | The moonwell packages, War3Net |
| Session | The open map, and the campaign beside it: undo, what changed, saving | Files |
| Imports | The files the open map has besides its own: bringing them in, moving and removing them | Session, Files |
| Objects | Object data: trees, values, edits | Session, Files |
| Map script | What World Editor makes in a map's script for what is placed on it, in JASS and Lua, and what the script and the terrain both go by: ground heights, the names of placed things, the playable area. Knows nothing of the open map | Files, War3Net |
| Triggers | A map's triggers: the game's functions, the trigger files and their edits, the cards' places, and the code they put in the script. Knows nothing of the open map | Map script, Files, War3Net |
| Terrain rules | How the game draws a map's ground: cliffs, texture pieces, light, water. What World Editor's brushes and its pathing do. Knows nothing of the open map | Map script, Files, War3Net |
| Light | The open map's own lights of the day and the night | Session, Terrain rules, Files, the moonwell packages |
| Sounds | The open map's sounds and music, and the game's and the map's files that can become one | Session, Map script, Files, War3Net |
| Terrain | The open map's terrain and placed things, and the scene the page draws. New maps, and maps pieced together from others | Session, Objects and Light (to read; a composite map gets objects), Imports (for the files of a composite map), Terrain rules, Map script, Files |
| Map settings | The open map's settings: what World Editor's Scenario menu has, and its gameplay constants, interface and post processing | Session, Objects (to read), Terrain (which has the map's info), Map triggers (for the language of the script), Map script, Files, the moonwell packages, War3Net |
| Campaigns | The open campaign: its settings, its buttons and its maps | Session, Objects and Map settings (for its fields), Imports (for the files), Files, the moonwell packages, War3Net |
| Map triggers | Ties the triggers and the map's script to the open map: a save that changed what the script is made from writes it again | Session, Objects (to read), Triggers, Map script, Files |
| AI | The AIs of World Editor's AI Editor: their files, and the script that the game runs, made from one | Session, Objects and Imports (to read), Triggers, Map script, Files, the moonwell packages, War3Net |
| Terminal | The shells of the terminal, each in a console that the program hands over | Files, for its texts and the map's place |
| Play | The open map played in the game, as a copy of it | Session, Files |
| Core | Lists the subjects, and has the window's and that of newer versions. The app and the development host use this one | All of them |

Every module also uses the bridge, for its messages.

`tools/MoonwellEditor.Contract` writes the bridge package into `contract/`. `tools/MoonwellEditor.DevHost` serves the core to a
browser.

## A subject

What the editor does is split into subjects: the open map itself (`map`), new maps (`newMap`), its objects (`objects`), its
terrain (`terrain`), its settings (`mapSettings`), its lights (`light`), its imported files (`imports`), its sounds (`sounds`), its triggers (`triggers`), the
AIs of its computer players (`ai`), the game's data (`gameData`), pictures and models (`assets`), the user's settings (`settings`),
the window (`window`), newer versions of the editor (`updates`), the terminal's shells (`terminal`), and the map played in the game (`play`). Each is one class that derives
from `Subject` in its own module, and lists

- **commands**, what the page can ask: `Command.Of<ObjectArgs, ObjectView>("object", ...)` is `objects.object` on the wire;
- **events**, what it tells the page on its own;
- **files** the page loads by address, such as `/assets/icon?path=...`;
- **errors**, the enums of the codes it refuses a command with, also those of another module that it calls, such as `MapError` for a
  map that is not open. It throws a `RefusedException` with one of them; anything else thrown reaches the page as `failed`, which
  is a bug;
- **rules** the page needs too: static classes with constants and small tables.

`EditorCore` lists the subjects. Nothing else has to change for a new message.

A command runs on a background thread, never on the window's. The commands of the subjects that touch the map run one at a time,
in the order they came; each other subject has a line of its own (`Subject.TouchesMap`). So the code of a subject needs no
locks, and the page no queue.

Only what looks at something that can take long to answer, such as a server that is off, is in no line (`Command.Beside`): nothing waits
for it, nor does the window when it closes. It changes nothing, and any other command can run at the same time.

## The settings

`SettingsFolder` is the user's `.moonwell` folder: `settings.json`, `hotkeys.json`, `state.json`, the user's `themes\` and the
`schemas\` of all these.

- **The page reads and edits the texts.** `settings.files` gives them as they are, `settings.write` takes one whole. So comments
  and order stay, and what a setting means is written once, on the page. The core only looks up the few keys it needs before
  there is a page, or without one (`SettingsRules`).
- **People and other editors change the files too.** Every change on disk is told (`settings.changed`), the page's own writes
  included. A file that cannot be read is named as such, so that nobody takes it for a missing one and writes over it. It is tried
  again until it can be, and told then: no event comes when another program lets go of it. One that is not UTF-8 is read in the
  computer's old code page, and written as UTF-8.
- **No edit of a person is written over.** The page hears of a save only a moment later. So with a change to `settings.json` or
  `hotkeys.json` it sends the text that it was made from (`WriteArgs.From`). When the file has another one by then, it is not written: the
  page gets that text, and makes its change in it. One that could not be written, as another program has the file, is told of after a while
  (`SettingsFolder.Change`), and the page tries again then.
- **A file can be a symbolic link,** as one kept in a git folder. It stays one: what it leads to is written, and watched.
- **A folder that is deleted and made again is watched again** (`FolderWatch`), and all its files are told.
- **`state.json` is the editor's own** (`EditorState`). The page keeps one value of it at a time (`settings.keep`). The core reads the file
  again before each change, and one editor at a time does so (`StateTurn`), so two editors keep each other's values. Of a value that has much in it the page sends only what
  changed: the keys to it (`within`), or the item that comes into a list or goes (`settings.keepInList`).
- **A recent map can be on a server that is off,** and Windows takes many seconds to say so. `MapFinder` looks for all of them at once,
  and takes one that is not found within a second for gone.

The folder's formats are public: keys are added, never renamed or taken away.

A program must say which folder it uses (`EditorHost.SettingsFolder`), so that a test never writes to the user's own. The
variable `MOONWELL_EDITOR_HOME` names another one for the programs that use the user's. Their log of errors is then in it too, in `log`.

## The window

The page draws the title bar, so it works the window through the core: a program hands over an `IWindow`, and the subject
`window` passes on what the page asks of it. The development host has none.

The window starts in the colours of the last theme, and shows the page once that says it has painted (`window.painted`).

The window closes only when the page says so. It tells the page that the user wants it to (`window.closing`). The page answers
`window.hold` at once, asks the user about unsaved edits if there are any, and then sends `window.closeNow`, or nothing when the
user stays. A page that does not answer within three seconds is gone, and the window decides for itself.

## A newer version

`updates.look` answers with the newer version that is known by now, and asks GitHub for the latest release if it was not asked for a day
(`UpdatesSubject`). That runs beside everything else, and what comes of it is told by `updates.found`. It is the one thing that the editor
goes online for by itself, so:

- **Only the program asks** (`EditorHost.LatestRelease`). The tests have a server of their own, and the tools and the development host
  none.
- **The request has the program's name and nothing else**: no version, no cookies, no query. It goes to one address, and not on to another.
- **It counts as done before it is made** (`SettingsFolder.TakeTurn`), for all editors on the same settings. One that fails is that day's
  too, and nobody hears of it, nor does the log.
- **Of the answer only the three numbers of the version are used.** The address of the release's page is made of them, so nothing that an
  answer says can lead elsewhere.
- **It is not asked while `settings.json` has a mistake**, as the user may have said no in it.

## The log of errors

What goes wrong in the code itself is written to `errors.log` in `%LOCALAPPDATA%\MoonwellEditor\log`, with where it happened
(`ErrorLog`, mdlsvensson, 2026-12-28). A program that hands over no log (`EditorHost.Log`) writes nowhere: the tests, the tools and the
development host.

- **Only faults are in it**: whatever a message throws that is no `RefusedException` (`MessageRunner.Broke`), what the core does by itself
  behind the messages (`EditorCore.InBackground`), and why the game's data could not be loaded. A refusal is an answer, and the user has
  read it. Only of a command that is told is a refusal written down, as nobody hears of it.
- **The page sends its own** (`window.fault`), and the window adds those of its process and of the browser's.
- **It is made to be sent to somebody.** Each run names the versions once. The user's own folder is `%USERPROFILE%` in it. The paths of a
  map can be in it, but never the arguments of a message.
- **It stays small.** A fault that comes with every frame is written the 1st, the 10th, the 100th time. A run writes 500 at most. At 1 MB
  the file becomes `errors.old.log`.
- **`window.showLog` opens the folder**, from the Help menu.

## The terminal

A shell runs in a console (`IConsole`), and only Windows has one: the program hands over how to start one
(`EditorHost.Console`). The development host has none, so there the terminal says that it is only in the window.

- **What is typed is told, not asked** (`Command.Tell`): it comes too often to be answered. It goes ahead of a save that runs, as
  the subject touches no map.
- **Each shell is read on a thread of its own.** What it prints (`terminal.output`) can reach the page before the answer that it
  has started; its end (`terminal.exit`) comes after all it printed.
- **Each gets what is typed in a turn of its own** (`RunningShells.Then`), as a console takes a long text only as fast as it reads. Nothing waits
  for that but what is typed in the same shell later: not the other shells, nor the end of a tab or of the window.
- **No shell outlives what shows it.** A page that starts sends `terminal.closeAll`, as it has no tabs for the shells of the page
  before it. The rest end with the core.
- **The page is told the build of Windows** with each shell that starts, as the console of Windows 10 ends the rows of a long line
  as if they were lines.

## Playing the map

`play.start` writes a copy of the open map with the edits that are not saved (`OpenMap.Copy`), and starts the game with it.

- **The copy is an archive in the computer's folder for temporary files.** The game shows its menu for a map that is a folder
  (3.0.1), and waits for ever with one whose path has more than 173 characters. A map with no picture for the minimap gets a
  black one, as the game ends without.
- **It has the map's name,** and a number behind that when the folder has a map of the user's by it. The user can open a copy to have
  back what was not saved, and it is their map from then on.
- **Only the editor's own copies are written over and deleted** (`Copies`): those in the list beside them that are as the editor wrote
  them, and that it has not opened as a map since.
- **It is started with no window mode.** The game would keep it as the player's own.
- **One game at a time.** It keeps its map open, and two get in each other's way. So one that the editor started ends when the map
  is played again, and one that it did not start is left alone and the map not played.
- **The game goes on when the editor closes.** The tests hand over a game of their own (`EditorHost.Warcraft`).

## The open map

`OpenMap` knows no subject. Each subject that changes the map gives it a part (`IMapPart`), made in `EditorCore.PartsOf`:

- The part reads its files with `OpenMap.Read` when the map is opened. From then on the map *holds* them: a save is refused
  (`changedOnDisk`) once one is another file on disk.
- It changes what they hold inside `OpenMap.Do`, and adds each step it took with how to take it back. An edit that throws is
  taken back whole. There is one history for all parts.
- `Changes()` counts what differs from the last save. An edit that was changed back leaves nothing unsaved. To count takes long in
  a map with much object data, and a brush asks at each step: so a part is asked again only when it or the map's strings changed, or
  the part that holds some of what it counts (`CountsWith`).
- `Now` gives one of its files with the edits that are not saved, for another part that shows something of it: the lists for a
  trigger's parameter have the regions as they are now (`OpenMap.Now`). Such a list is made for each answer and never kept.
- `Follow` hears of the things that an edit of another part gave other names in the script (`OpenMap.Renamed`), and adds its
  steps to that edit. So the triggers go on using a renamed region, and one undo takes back both.
- `Forget` hears the same way of things that are gone (`OpenMap.Removed`), so that nothing is left that names one: a trigger's
  parameter holds nothing then, and a region has no sound.
- `Before` and `After` hear of every edit of another part, and of which object when it is one of the object data. `After` adds its
  steps to that edit. The terrain follows the types of what is placed so, as below.
- `FileUses` gives every place in it that names a file by its path, and `FollowFiles` hears of the map's files that an edit moved, took
  out, replaced or added (`OpenMap.FilesChanged`). It adds its steps to that edit, as `Follow` does. "What uses a file" below says more.
- `Write` puts its files into a save, and `Saved` hears that all is on disk.
- `TakeOver` hears after a "Save as" which part of the map before it goes on from, for what the files do not tell.

**When another Warcraft III folder is chosen,** the data in use stays until that one has loaded, and for good when it has none
(`GameDataState.Next`). A map's parts keep the data they were made with. So the open map is then read again (`MapSubject.ReadForGame`), unless
it has edits that are not saved: the page asks the user about those (`map.otherGame`). The folder in use, chosen again after a wrong one,
replaces nothing while the game there has the same build and language.

After every change the page hears `map.changed`, with a version for each part. A version is never used twice, whatever map is
open, so a page reads its part again when the version is another one than it has. What an edit can change of the map as a whole, its
name and its game data option, comes with it too (`MapState`); `MapInfo` has what stays until the map is read again.

### A save

1. Refuse it if a held file has other bytes on disk. A new date alone, as a copy or a sync gives a file, is no change.
2. Let each part put its files, in the order `EditorCore.PartsOf` lists them. A part sees what the ones before it put. The order
   matters: objects, then strings, then the imported files, then terrain, then the map's settings, then the lights, which put theirs in the same list of
   imports, then the sounds, and the script last, as it is made from the files before it. It is still written first
   (`SaveFiles.PutAhead`), so that a folder's save that stays half done makes it again the next time. After it comes only what a campaign
   has of its own, which counts its version up when the save changes anything. The mark of a melee map (below)
   comes right before the script (`OpenMap.Mark`), which goes by the standard values that the mark decides.
3. Leave out each file that equals the one on disk. Deleted (`SaveFiles.Remove`) are only an imported file that the user took out or moved, a
   new light's model that was undone, a text file with settings that has none left, and the script in the other language. That is done after
   everything else is written. Only one that stands where a new file has to be goes first, as a folder on disk cannot have the name of a file.
4. Write, all of it or nothing. A folder's files are all written beside their places first, as `.<name>.writing`, and then put in place one by
   one; when one cannot be, those before it are put back as they were (`FolderWrite`). An archive is written whole, checked, then put in
   place. No older copy of the map is kept (mdlsvensson, 2026-12-29). 0.3.0 left one of each save in `<map>.backup` beside the
   map; the editor does not touch those.

**A map that is saved as another one** (`map.saveAs`) is copied with what a save would write (`MapCopy.Write`), as an archive or a
folder, whichever it was. The copy is then opened in its place, so its undo history begins anew. The files of the map it was stay as
they were. An archive with files of no known name, or with one file for several languages, can only be another archive: a folder has
nothing to call them. A folder that becomes an archive goes without a file whose name has half a letter in it, as Windows allows, and the
note says which (`MissingFiles.CanArchiveHold`). All others are in its list of imports then (`SaveFiles.Packs`).

**It goes also once another program has changed the map,** which no save goes into any more, so that the edits have a way out. The copy is the
map as it is open here: `OpenMap.Remember` keeps the map's own files a moment after it was opened, as to read them all holds a large one up,
and each save goes on from there. What the other program changed of them is put back in the copy (`MapFiles.ChangedByOthers`), and the
parts and the script are made from them too (`MapAsOpened`). Imported files can be large, so they are as they are on disk then, which the
note says; one that is gone and that the map still uses is named, and nothing is written. Also refused is the map's own path, by any
name of it (`Disk.IsSameFile`), a map that was changed before its files were kept, and a campaign or a map in one, whose files are not. A
part's first edit after such a change is refused when its file is another one by then (`OpenMap.ReadToEdit`).

**A name in an archive is a hash of its bytes in UTF-8,** with the small ASCII letters as capitals and no others: so World Editor looks files
up. But it writes them under another hash, which differs for a name that is not ASCII, and then has lost the file at its next save
(3.0.1, 2026-12-30). War3Net did the same until 6.0.3-moonwell.4, by a third one. An archive with such files is read as if they were in their
places, and the next save puts them there (`OpenArchive.AddNames`).

A map from before World Editor 1.32 does not say its data version: an archive has it by its extension. So a copy of a Reign of Chaos map gets
`.w3m` where the user names no extension, as does the copy that is played (`MapOptions.ExtensionOf`), and the note says when it has another version.

**A map can be gone while it is open,** as when its folder is moved. It is not read again then, as a folder that is gone has none of the files
that a map can lack, and would be a map with nothing in it. A page that is loaded again gets what was known of it last.

**A file that cannot be read or named counts as one that is not there** (`MissingFiles`): a map's list of imports can name anything, and one
such file never keeps the others from being shown, saved or packed. The stores answer so for a name that no file of theirs can have.
Whoever can do without a file that cannot be read asks by `MissingFiles.OrNull`, or for many at once by `IMapStore.ReadReadable`. A
save replaces a damaged file of an archive and takes it away, without its bytes (`SaveFiles.IsDamaged`), so what was left of it is gone then.

**A map with damaged files opens and can be saved.** `OpenMap.Read` throws for such a file, with its name, and `OpenMap.IsDamaged` tells it
from one that another program has just then. What is in it shows as unreadable and cannot be edited, and a save carries it over as it is
stored. No part of the script that is made from it is touched, and the save's note says which file it was; the same goes for the triggers'
code when `war3map.wtg` or `war3map.wct` is the one. A file that the archive only lists, as its place is behind the archive's end, is left
out by a save, which the note names too (`IMapStore.LeftOut`).

A part can have files outside the map too, such as an AI (`SaveFiles.PutOutside`). They are written before the map's own, each through a
temporary file, and refuse the save as well when they changed on disk. What such a file has on disk is held only once something could be made
of it (`OutsideFiles.ReadAgain`). A map that is read again or saved as another one keeps them open (`IMapPart.KeepOpen`).

A folder's save that fails leaves the folder as it was. Only when another program holds a file that would have to be put back does the
map stay half saved: the message names those files, and the next save writes the rest. The user may undo what is in them. So a part compares what it puts with the disk (`SaveFiles.Before`), never only with what it saved last. While
`OpenMap.PartlySaved` says that a save stayed half done, `ImportsPart` goes over every path again that it changed in it, also over those
that are as they were.

**A save that is cut off,** as when the editor is killed or the computer goes off, cannot put anything back. A folder can then have files from
before and after it, with `.<name>.writing` for those that were not put in place. Beside an archive there is `<map>.saving`, the new one, or
`<map>.replacing`, the old one. A program that is killed right while the one takes the place of the other leaves both and no map at all.
Whoever opens the map is told what is there and where (`CutOffSave`), also when the map itself is gone, which the list of recent maps still
counts as there then. Opening deletes nothing and puts nothing back: only the user knows which one they want. The next save of an
archive deletes both, and the text says so. That of a folder goes over those of the files it writes.

**The mark of a melee map** is in the map's info, and under the data set Default the game reads other tables for a map that has it
(`MapOptions`). World Editor works it out at each save, and so does the editor (`MeleeMark`): it takes the mark off a map that gets
content of its own, gives it back to one that has none any more, and says so in the save's note. What counts, each asked of World Editor
3.0.1 alone (2026-12-29):

- **Triggers and variables:** anything but the one trigger "Melee Initialization" of a new map, on and with its eight actions, in one folder
  (`TriggerState.IsMelee`). The folder's name, the comments and the map's own script do not count.
- **Object data:** a custom object or a changed standard one, of any kind.
- **Units** of any player from 1 to 24. Those of Neutral Hostile and Neutral Passive and items do not count; the other two neutral players
  were not asked about, and are taken to be the same.
- **A start location with no room for a town** (`TownRoom`): 16 by 16 cells to build on, no destructable in them, and no gold mine nearer than
  750. A bridge counts as any destructable does (asked 2026-12-31), though it takes up no room for what else is placed. Other units and
  buildings do not count, nor does a map without a start location.
- **The info:** a data set other than Default, custom forces, fixed start locations, custom technology or upgrades, a hidden minimap, black masked
  areas. **Gameplay constants and interface texts**, but not a file of them without a value.

Each part answers for its own (`IMapPart.AgainstMelee`); the info and the two text files are in `MeleeInfo`. The mark stays as it is when
something cannot be read, as the triggers of a protected map, and in a save that has nothing else to write. All 472 maps of the install have
the mark that this gives them. The page hears that the standard values may be others (`ObjectsPart.ChangedBySave`). An edit of the info, its undo
and its redo leave the mark as the last save did, whatever that info says (`OpenMap.SetOptions`).

[archives.md](archives.md) says what War3Net does with real archives, and what a save must do so that none loses anything.

## Object data

`ObjectsPart` keeps the object files as they were read and edits them in place, so an undo gives back the same bytes. A file
War3Net cannot write back exactly is shown but never edited or written.

A value goes to the skin file when the game keeps the field there. A value equal to the standard one takes the map's away,
unless the standard one differs between graphics modes. A text kept as `TRIGSTR_n` changes that entry of `war3map.wts`, unless
something else uses the entry too: another object, the map's info, its triggers, its interface texts or its script. `objects.set`
takes several values of an object as one edit, and `null` for a standard one. It can add levels and give their values at once.
`objects.reset` takes away all that the map changes of an object, in each record of it that a file has, also at levels that it
no longer has: fewer levels leave the values of the others in the file, which show again once the object has as many.

An object can be given `ObjectRules.MostLevels` levels or variations. Of one that has more in its file, only so many are shown.
Past the last level that the game's data has, a value is the one the game goes on with there (`StandardObjects.ValueAt`).

The balance data that the map goes by (`war3map.w3i`) choose the standard values, and texts too: the game has some texts and icons
for one set of data alone, also by graphics mode (`SetTexts`). `StandardObject.ModesIn` gives a set's values by mode.

An ability's row in the game's table has numbers that no field shows, and tooltips name them all the same (`<ANia,DataA1>`). `ObjectView.OtherNumbers`
has them for that alone: they cannot be edited.

What is known of a field goes by its id or by the game's own tables, never by its label, which is in the language of the install.

An object file that the map does not have is written only when it says something, or has a new object in it. So a value that is
put back to the standard one leaves such a map as it was.

A new object is in the main and in the skin file, as World Editor writes it, and gets World Editor's next free id unless the
user typed one: a unit's begins with the letter of the one it is made from. An id is taken by any object of its kind, also by standard ones that no tree shows, so only the core can say.
Doodads and destructables share their ids (`ObjectRules.SharedIds`): `war3map.doo` has both in one list, with nothing but the id.

`objects.usedBy` names every object that lists this one in its own view, at any level. The whole view of each takes long, so
`Resolver.Lists` reads only the fields that can list objects. A test compares the two for every object of the game.

What World Editor shows beside the bare values is worked out from the game's data once: the lists it offers
(`gameData.choices`, with those `OfferedLists` makes for texts), and the names it shows a file by (`FileNames`).

Comments that name a person and a date, such as "(mdlsvensson, 2026-10-29)", are decisions: ask before going against one.

## The map as it is drawn

The page draws the map from three answers, in one of the game's graphics modes: `sd` (Classic), `hd` (Reforged) or `de`
(Definitive Edition).

- `terrain.scene`: textures, cliff models, water, light, bounds, fog, regions, cameras.
- `/terrain/ground`: the ground's corners and tiles as bytes, which `GroundBytes` lays out.
- `/terrain/things`: every placed thing with its model (World Editor's for what has none, `EditorModels`), scale, tint and
  selection circle, from the map's objects as they are now. So it depends on the versions of three parts: `terrain`, `objects` and
  `imports`, as models and pathing textures can be the map's own.
  What many things have alike is in it once (`ThingTable`). `terrain.things` answers the same, for when only the objects changed.

The two files are asked for by the number the scene has; the last few are kept. `terrain.lights` has what lights the map at another
hour of the day than the scene's, which is noon. It depends on the version of a part of its own, `light`.

The scene and its ground go by `imports` too: another texture of the water is found at another path. In Classic the ground has the
shadows of buildings and trees in it, so there it goes by `objects` as well.

A map may not have the mode asked for: its options list those it has. `MapModes` then picks the one the game shows it in, and
`scene.mode` says which that is. The things and the files that are asked for next go by that one.

Textures and models come from `/assets/file`: the map's own file first, then the game's in the mode.

No picture of more than 4096 by 4096 pixels is decoded, here (`Textures.MostPixels`) or in the page (`gl/pictureSize.ts`): a JPEG of any size
can be a small file, and would take all the memory. That is twice the game's largest, by the picture's own header. Icons of large pictures
are made two at once. A DDS that the graphics card takes as it is may be larger.

How the game does it was read from its files and seen in the game (3.0.1), and the comments say which. `Cliffs`, `TileLayers`
and `Ramps` say what covers a tile and which corners take whose texture, `DayLights` what light falls on it at an hour, `Water`
how the water and its shore look. `TerrainGrid` has the heights, which the map's script needs too.

### How it shows soon

A map in Definitive Edition has a thousand megabytes of textures, and the user is to see it at once.

- **What a map is drawn from is made before the page asks** (`EditorCore.DrawAhead`): as soon as the map is open, and a bit later
  for the other graphics modes, so a switch finds it ready. `TerrainPart.Drawn` keeps it for each mode until an edit.
- **The map to open first is read while the page loads** (`MapSubject.ReadAhead`), beside the line of the map's commands: none of
  them reaches it before `map.open`, and that waits until it is read.
- **A texture comes in two parts.** With `side`, `/assets/file` leaves out the images of a DDS that are longer (`ShortDds`). The
  header stays as it was, so the page knows by the length what is missing. It shows what is there, and asks for the whole later.
  The first image that is there has sides of whole blocks, or no graphics card would take it.
- **Only what is asked for is unpacked** (`PackedFiles`). The game's storage has its files in pieces of 256 KB, each packed by
  itself. Where a file is, `Moonwell.GameData` knows but does not tell, so `PackedFiles` reads its private fields. A version of
  that package with other fields would only make the editor slow, as Moonwell then reads each file whole: a test fails on it.

## The terrain as it is edited

`TerrainPart` reads its files when they are first asked for and holds them from the first edit on. `TerrainState` is the terrain
as it is now, with what the game makes of it (heights, cliffs, textures), worked out when asked for and kept until the terrain
changes.

Nothing of the map is changed in place. `TerrainPart.Do` gives a `TerrainEdit`, which hands out copies to change and puts them in
the map at once. At its end it adds what follows from the change, the same for every tool: things rise with the ground, those
that come to stand outside the playable area get the mark that World Editor gives them there, and lose it inside, blight
grows around new undead buildings and goes where it cannot lie any more, the pathing under what changed is worked out again (all other cells keep what World Editor wrote), and the map's info learns where
players start, near whom, and whether the map needs the expansion now. What came of it is a `TerrainStep`: every value before and after, which undo and redo put back.

A map needs the expansion for a hero's own attributes, a drop from one of its tables, and abilities, buffs or upgrades of its own
(`TerrainState.ObjectsNeedExpansion`), and then its units' file has the layout of The Frozen Throne. So an edit of such an object marks the map
too, in the same edit. World Editor looks at each save, and also takes the mark away again.

The pathing has the textures of the doodads and the bridges in it, so it follows their types too. An edit of the objects or of the
imported files that gives a placed one another texture works the cells out again under both, in the same edit (`TerrainPart.After`).
World Editor lays a texture where the file has the doodad, not where the game puts it on the grid. So the edit gives the doodad the
place on the new texture's grid in the file too (`ThingEdits.ToGrid`), and it blocks the ground that it is drawn on.
It comes from the ground, the doodads, their types and the playable area: while the file of one of the last three cannot be read,
all cells stay as they are (`TerrainState.PathingLacks`), the scene says so, and the map keeps its size.

A map of another size keeps its coordinates. What stays rises and sinks with its ground, as a ramp that is cut through is none, and
what lay beside the map already stays there. The doodads that belong to the cliffs (`TerrainState.SpecialDoodads`) are in a list of
their own in the file, by columns and rows from the map's corner, so they get new ones. Nothing else edits them.
Their pictures are in the pathing as well (`PlacedStamps.InPathing`): the mouth of a cave is walked into through its cliff. World Editor has some
closed, and nobody knows by what, so each stays as its map has it. In a composite map it is as in the map it comes from.

A placed thing, a region or a camera keeps its number as long as the map is open. Ascending numbers are the order in the file.

A region or camera that is renamed gets another name in the script, and so does a thing of another type, as its name has the
type in it. `TerrainPart` tells the other parts, but not while another region has the old name too: that one keeps it.

Things stay on the map. What would be placed off it is left out, a thing that is moved stops at the edge, and things that are
turned together all move back alike. One that is off the map already goes no further off it.

What has a pathing texture stands on a grid of 64, whatever place its file has. `ThingTypes` says where, which way it faces and how
large it is (`StandOf`, `LimitsOf`), and every edit starts from there, not from the file. The page has the same rules in
`terrain/limits.ts` and `terrain/change.ts`, and is told by `TypeLimits` what they go by, also for how a thing stands on the
water and on a slope. Three of them are this editor's own:

- Halfway between two quarters the next one counter-clockwise counts, for what is drawn as for the pathing (`PictureLie.QuartersOf`).
- Things that move together go as far as those on the grid can, so that they keep their places to each other.
- Things turn about the middle of all the squares that they cover. When that would leave them between two places of the grid, they go
  half a square up and to the right as their box comes to stand upright, and back as it comes to lie (`ThingEdits.HalfStep`): so four
  quarter turns bring them back. The texture of a building and of what has a facing of its own lies as before then. So one that is not
  square counts as a square as wide as it is across for such a turn, or the box would be another one for the turn back.

A type can keep a thing from facing the way it is turned, and the game makes items without a facing: what never turns
(`Turning.Never`) keeps what its file has. A tree still leans as asked for: `Tilts.Point` finds the angles for the way that its top is
to point. A building turns, though World Editor turns none but an ancient that was placed uprooted (mdlsvensson, 2027-01-01).

A new thing gets a creation number that none had since the map was opened, and that no trigger and no script names
(`TerrainState.NextCreation`): the name in the script is made of it, and would come to mean the new thing.

Things take up room (`Body`), as in World Editor (mdlsvensson, 2026-12-25): a building, a doodad or a destructable the cells of its
pathing texture, a unit or an item its circle, of which the square around it counts beside such a texture. `Crowding` finds what one would stand in. What would be placed or pasted there is left out, and
to move or turn something into another is refused (`TerrainError.Taken`), also when both are turned, unless the page says that they may
overlap. What stands in something already can be moved on. Numbers typed as a place are taken as they are. The page has the same rule
in `terrain/room.ts`, to show it before it asks: change both.

Nor does a thing stand on ground that World Editor does not put it on (mdlsvensson, 2026-12-30). `TypeLimits.Bars` has the bits of a
pathing cell that its type does not stand on, and `BarredGround` finds whether it covers such a cell: the same edits leave it out or are
refused then (`TerrainError.Barred`), also when things may overlap. All of this was tried in World Editor 3.0.1:

| What | Does not stand where |
| --- | --- |
| Units that walk, ride or hover, items | nothing walks: cliffs, deep water, some tiles |
| Units that swim too | cliffs are |
| Ships | no water is |
| Flyers | nothing flies: outside the playable area |
| Buildings | their "Placement Prevented By" says: most where nothing is built, some where nothing walks. None outside the playable area, which is all for the neutral ones without it |
| Shipyards | no water is, and nothing walks |
| Doodads and destructables | cliffs or water are, if their type is not placeable there |
| A random building | nothing flies: outside the playable area |
| Start locations | (they stand anywhere) |

The map's pathing has the cells of its doodads as well, which look like those of a cliff. They do not count here, as doodads take up room
themselves. A piece of the map that is pasted with its heights, cliffs or water is put down as it is, since the pathing is worked out anew
once the edit ends. This rule too is in `terrain/room.ts`.

The ground can also change under a thing. A stroke of a brush takes all things off the map that stand on ground barred to them as the
stroke left it, and so does a paste, in the same edit (`BarredGround.On`): nothing is moved or turned instead, and one undo brings back
both. That is World Editor's rule too (3.0.1, 2026-12-30). What counts is the stroke's end: a thing that a cliff went through and that
stands on its top by then stays. What is on a bridge or in the mouth of a cave stands on that, so the ground under it does not
count, as where something is placed there. The page says which part of a stroke is the last (`StrokeArgs.Last`), and `terrain.stroke`
answers what would go as the ground is by now, which the page shows in red. "Replace Tiles" takes nothing, here and there. On World Editor's own ground after some 30 strokes and a
paste, our rule took 331 of the 332 things that stood well before and went there. Ours differs on purpose in this:

- It goes by the tiles whose pathing the stroke changed. World Editor looks at all that is around the brush, so it also takes what stood
  badly before, on ground that the stroke left alone.
- It takes what stands on a cliff's side that only changed along with the ones beside it. World Editor left 4 such things of some 280.
- It leaves what only stands in something else, such as a farm in a farm, which World Editor takes: here things may overlap.

A building that grows blight has it around it as soon as it is put on the map, in the same edit (`TerrainEdit.GrowBlight`), as in World
Editor. All of this was tried in 3.0.1 (2026-12-30), and the same buildings put down in both gave the same corners and pathing:

- It is a building with the ability `Abgs` or `Abgl`, and all corners as far from it as the ability's area says get blight: 768 around most,
  960 around a Necropolis (`ThingTypes.BlightAround`). An ability made from one of the two does nothing.
- One that is moved, copied or pasted has it in its new place too. What it left behind stays, also when it is deleted. World Editor lays it
  on the way of a drag as well; here only where the building is dropped.
- `Blight` lays it, for the brush too: only on corners whose ground can all be built on (`Pathing.TakesBlight`), with rough dirt under it, and
  that on one in six of the corners two off. The tiles keep their variations.
- A cliff, water or a tile that comes to where it lies takes it off beside that alone: it stays on a plateau (`TerrainEdit.ClearBlight`).
- In the pathing it is a mark of its own on the cells nearest to its corners. The rest of those cells stays, whoever made them so.

A thing can name an item table, a random group or, as a waygate, a region. The edit that removes one of those takes it from the
things too, so none names what is not there: the script would not take such a thing. What was copied before names neither what
is gone when it is pasted, nor another that has its number by then. In another map their numbers mean something else. What is pasted
there names only what is the very same in both maps, as in two versions of one, and is in none of World Editor's groups. Any other waygate leads nowhere, and what was in a table or a group is the thing's own. A unit whose player the map does not have is neutral passive, and
one whose type it does not have is pasted as it is.

A thing has only the values that count for it in the game (`ThingTypes.ValuesOf`), and an edit of several leaves out for each what
it does not have. For a unit or an item that goes by its type: which one is a gold mine or a waygate, and whose colour it has, is said
in one place for the script, the map's picture and the page (`PlacedRules` in the map script). What a file has besides stays there.

A thing names its position in a random group by the place that it has there. So a position is taken out by an edit of its own
(`MapTables.RemovePosition`), which has the things that name a later one follow. What was copied before finds its own by the positions
that went since (`TerrainState.PositionsGone`). An item is picked from a position for items, and a unit or a building from any other.

Only units and destructables drop items. An earlier version gave some to a doodad too when it was selected with a tree, and
marked it as the script's to make, which can only make destructables: it was missing in the game. `Properties.Mend` puts such
doodads right when the terrain is read, and the next save writes them, whatever it is made for.

In a map from before World Editor 1.29 the neutral players have lower numbers. Only its file of units has those (`TerrainFiles`):
the edits and the page know the ones of `PlayerRules`.

What those numbers are, and whether what is placed has a skin and a camera local angles, goes by the map's info (`PlacedLayout`), and World
Editor misreads a file that is laid out otherwise. So an info that gets a later format takes the files of the units, the doodads and the
cameras along in the same edit, and back with its undo (`TerrainFiles.For`). When one of them cannot be written, the edit is refused.

A file that cannot be read, or that this map cannot be written, is never edited: `TerrainError.TerrainFile`. It still shows, if it
can be read. One that War3Net would not write back as it was counts as one that cannot be written (`TerrainFiles.Lossy`), such as one
with a name that is not UTF-8: that would be lost with the edit of another. It is looked at when the file is first edited. None of
some 660 maps has one. A pathing file for a map of another size counts as one that cannot be read. What needs all that
such a file holds is refused too: the minimap is made from the units, the doodads and the info, and a smaller map takes off what falls
outside.
So is what an older map's file has no room for, as a save would leave it out: a skin before 1.32, a camera's local angles before
1.31, a doodad's tilt before 2.0.4, an item table or a random group in an info older than those. What is pasted there has its type's own
skin, and stands upright.

Until World Editor 3.0 the cameras' file does not say which of two layouts it has, so `CamerasFile` goes by the map's info. In the
wrong one a camera can still be read, with the first letters of its name as angles.

A protected map can have a mark in the place of its regions' number, or an info that ends before its technology, upgrades and tables
(`TerrainPart.EndsEarly`), and War3Net writes both again so. The mark goes with the first region that is made. Tables are refused, as in a
file without room for them, and technology and upgrades are shown read only.

The minimap in the file goes with the ground, with what is placed on it, and with how both look: an edit of a placed type, of an
imported model or picture or of the light makes it old too (`TerrainPart.MinimapIsOld`). The page then makes the picture before the
save, and the save makes the marks. A save that has to go without one, as the page did not have all of the map yet, leaves the old one,
and `MinimapIsOld` says so until a later save has another. A picture knows what it was made of, so that an undo or a redo does not
leave one of another ground. An optimised or protected map has its units in the script alone: one whose units' file lacks a player's
start location keeps the marks that it has, and only what is placed since adds others (`KeptMarks`).

A name is one line of text (`MarkEdits.NeedOneLine`): the script has some of them in comments, and War3Net writes no NUL. A region
plays only a sound that the map has.
War3Net writes all other files back to the same bytes, so `TerrainOutputs` finds what to save by comparing bytes.

`ThingEdits`, `Properties`, `MarkEdits`, `WholeGround`, `MapSize`, `MapTables`, `Minimap`, `Strokes` and `TerrainClip` are what the
tools do, each a few functions on a `TerrainEdit`. What was copied stays when another map is opened: `TerrainSubject` has it.

The page does not read the map again after an edit. The scene has a number, and `terrain.changes` gives everything that changed
since that number, as it is now: the bytes of a part of the ground, the cliffs and the pathing there, the things that look
another way. When the ground is of another size or has other tiles, it gives a whole scene. `DrawnMap` in the tests is such a
page, and checks that it ends up with what a new page would read.

What the page sends bit by bit, as a brush's stroke or things placed in one drag, is one edit: `OpenMap.Do` joins those with the same key. Several
edits that one command makes, of whichever parts, are one by `OpenMap.Together`.

## The map's settings

`MapSettingsPart` has the four text files with settings, `Sheets` shows and edits what are single values, and `PlayerSettings` and
`TechnologySettings` have the rest. All numbers and names below are World Editor 3.0.1's (2026-12-31).

- **A sheet is a group of fields** (`SettingSheet`), in the form of an object's fields, so that the page edits them alike: Description,
  Options, Water, Loading Screen and Preferences by lists of our own (`InfoSettings`, `FileSettings`), Gameplay Constants, Game Interface
  and Post Processing by the game's tables.
- **What there is of the constants and the interface the game says** (`SettingTables`, Files): a row of `units/miscmetadata.slk` and
  `ui/skinmetadata.slk` each, with its type, its limits and its category. All 233 and 876 were compared with what World Editor lists, and so were
  their standard values. The constants have those of the map's data set, and change with it (`IMapPart.OptionsChanged`).
- **World Editor's limits are told and not kept to,** as with an object's fields: the game takes other values too. So are more decimals than
  the two or three of its boxes. It keeps both when it saves such a map again.
- **The settings in `war3map.w3i` are the terrain's,** which holds the map's info (`TerrainPart.EditInfo`). So one undo goes over both, and a
  save writes the info once. In what is not saved each of the two parts counts its own: the terrain the bounds, the tileset, the random
  groups and item tables and where the players start, the settings all the rest (`TerrainPart.SettingsDiffer`).
- **A map in an older format of the info gets the latest one** once it is given a setting that its own has no place for (`InfoFormat`), or a
  player above 12 in a map from before 1.29. All others keep theirs, where World Editor raises every map it saves.
- **A setting that counts for nothing in the map does not show** (`InfoSetting.Counts`), such as the fog's colour in a map without fog. World
  Editor greys those out. The prologue screen, which World Editor's dialogs have no more, is among the loading screen's for a map that has one.
- **Texts stand in the map's strings** (`SettingStrings`), as World Editor puts them, with `TRIGSTR_` and the number in the file. An entry is
  changed in its place, unless something else has the same one. Which texts of the interface do is said by the table (`stringExt`): a path
  stands in the file itself. So do the few texts of the constants, whatever their table says: World Editor shows an entry's name there as it is.
- **The text files are written as World Editor writes them** (`SettingsText`): UTF-8 without a mark, a line feed after each line, sections and
  keys in the order of their small letters, so `_` comes before letters, and a blank line after each section. What nobody knows stays, but for
  comments, which World Editor drops too. A file with nothing in it is taken out.
- **A file that is as it was stays to the last byte,** and one that is no text in UTF-8 is shown as unreadable and neither edited nor written.
- **All four are held from the first edit of one on,** also when that is a path which follows a moved file. So a save is refused once another
  program has changed any of them.
- **Players are added, named and removed one by one,** and a player who is in no force goes into the first. A player who is new gets a
  start location where a town can be (`StartLocations`, Terrain), or where no other one is when there is no room for a town. World Editor
  puts it anywhere.
- **Near whom each user starts is worked out where the map has no priorities of its own** (`StartPriorities`, Terrain), from the distances
  between the start locations, as World Editor does. It does so at each save; here it is done once a user starts somewhere else, comes or
  goes, so that any other edit leaves what the map has. A map has its own from the first one on that is set, and none any more when all are
  taken out.
- **Technology is what a player does not have** (`Unavailable`), **upgrades also what they have from the start.** Several players with the same are one
  entry in the info, and so are several levels, as World Editor writes them.
- **Weather that War3Net does not know is not offered** (`SettingChoices`), as it would write it and not read the map's info again. It knows all
  48 of World Editor's since 6.1.2-moonwell.10, but a later game can have others.

`tests/MoonwellEditor.MapSettings.Tests` has the files and the info after each kind of edit. Whether World Editor agrees was seen by giving
a map another value in every setting, saving it in World Editor, and comparing the two: the info, the four files, the strings and the script are the
same.

## Campaigns

A campaign (`.w3n`) is an archive like a map's, and is opened as one. So its objects, texts, imports, constants, undo and save are those of a map.
All names and numbers are World Editor 3.0.1's (2026-12-31), and were compared with campaigns that it saved.

- **A campaign is open beside a map, not in place of it.** `MapSubject` holds both, each with its own edits and undo. One is in front, which is
  the open map (`MapSubject.Current`) to every other subject, so none of them knows of two. `map.show` brings the other to the front. Events are
  of the one in front alone.
- **The two are kept right for each other.** A save of a map in the campaign is no change by another program to the campaign (`WroteBeside`).
  A save of the campaign's objects, texts or files has the map read again as it comes to the front, or the page is told that it has the old ones,
  when it has edits. The campaign cannot rename, replace or take out the map that is open (`mapIsOpen`).
- **Files of the map are found while the campaign is in front** (`EditorCore.FilesOfMap`), as the page may still be loading its models.
- **`CampaignStore` calls the archive's files what a map calls them:** `war3campaign.w3u` is read and written as `war3map.w3u`. What only a map has,
  such as a terrain, is not there, and `OpenMap.Info` says `isCampaign`.
- **`CampaignPart` has the rest,** which is `war3campaign.w3f`: the settings as two groups of fields, the buttons, and the maps' order. The maps
  themselves are files of the archive, which the imports leave out of their list and `CampaignPart` puts in and takes out.
- **A map in a campaign has a path that goes on from the campaign's,** `Saga.w3n\One.w3x` (`MapInCampaign`). It is read and written as a copy in a temporary
  folder, and each save puts that back. When another program has saved the campaign meanwhile, the copy is made again first.
- **Its maps lie in the archive unpacked** (`NewArchive`), as neither World Editor nor the game opens an archive that is packed inside another.
- **Such a map's object files say only what is other in it,** and World Editor and the game lay them over the campaign's, field by field.
  `CampaignObjects` joins the two when a file is read, and takes them apart again for a save, so no part of a map knows of it but the objects': it
  shows the campaign's in a folder of their own, takes their values as the standard ones, and deletes none.
- **A custom object of the map's is its own where the campaign has another by its id,** one made from another standard object. Ids start at `h000` in every
  map and campaign, so two can well meet. Nothing of the campaign's object is then joined with it, taken out of it or shown as its standard value.
- **A map's files come before the campaign's:** an import is looked for in the map, then in the campaign.
- **A copy of it has all of that itself** (`IMapStore.InCopy`), for Save As and for a test run: the game cannot be started with a campaign. An
  export is the map as it lies in the campaign, as World Editor's is.
- **An old campaign keeps its format** until it is given a setting that this has no place for, as a map's info does. World Editor raises each to
  version 3 as it saves it.

`tests/MoonwellEditor.Files.Tests` has the stores (`CampaignTests`), and `tests/MoonwellEditor.Core.Tests` what the page asks.

## The map's lights

A light of the game is a model that holds only lamps, whose animation is the day: the hour goes from its first frame to its last.
One lights the ground and the cliffs, another all that stands on them. A tileset has both, others in each graphics mode, and a map
can have either of its own. `LightDay` works out a lamp's value at an hour as the game animates any model, and `DayLights` makes a
`SceneLights` of a map's lights.

`LightPart` has the map's own. `war3map.w3l` names their models and says which are on, the models lie beside it, and
`war3map.imp` lists those that are on. The script names them too (`SurroundingsPart`), so it is written again when `war3map.w3l` is.
Files that another program has are read again with each question, as the sounds'.

- **The tileset's lights are those of one tileset everywhere** (`DayLights.TilesetOf`): the one that the map's info names for its light, else
  the info's own, and the ground's only without an info that can be read. The script goes by the info alone.
- **A model that cannot be read is the trouble of its own light alone,** and its file is never written over: the light gets a new one.

- **A light goes on from the one that lit the map**, so to turn it on changes nothing on the screen. One that is turned off keeps
  its model, and `war3map.w3l` its path, as in World Editor: on again, it is what it was. So the model of one that is off is saved too.
  Only one that is the tileset's still leaves nothing behind.
- **An edit changes only what it is about.** The models are Moonwell's `LightModel`, which gives a file back byte for byte, but
  for the values that were set. A point that is moved keeps the lines beside it straight where they were, and one that is made
  leaves the line where it was, also in a curve (`Timelines`). For a curved way of the sun no keys do that exactly: the new one meets
  the old way at the points and at two hours between each two, and is far less than a degree off elsewhere.
- **A point at midnight stays there,** or the value would have none until the first one after it.
- **World Editor can write the points of a value in another order** than that of their hours. `LightDay.TrackOf` has them in order for
  all that shows, changes and lights by them, and the file gets them so with the first edit of the value. What the game makes of such
  a line was not looked at.
- **A model with a value that cannot be read is no light** (`LightDay.Read`): it is not imported, and a map that has one is lit in the
  usual way, with a note.
- **Until a save only `LightPart` has the changes to a model,** which is an imported file as well. It hands them out by `IMapPart.Now`,
  so that Files exports and replaces the light as it is. It hears of every file at the path of a light (`FileChanges.IsAt`), also of a
  new one, and holds each model that it saves: a save is refused once another program has changed it. The model of a new light that is
  undone after a save goes with the next one, also when its file was moved or removed in between. What the user puts at its path stays.
- **A map can have a file at the path of the tileset's light,** which counts in place of the game's. An import of one is another version
  of `light` (`LightPart.After`).
- **The page has numbers for people** (`LightNumbers`): red, green and blue, where the model has blue first, and for the direction
  the lamp's place in the sky seen from above, where the model has a turn. A lamp stands a hair above the horizon at the least: the way
  from one point of that to the one across would be as short under the ground.
- A light is written as `.mdl` in the map, as World Editor does, and read from `.mdl` or `.mdx`. A map from elsewhere can name an `.mdx`: it
  stays while nothing in it changes, and a changed light gets a file of its own. An `.mdx` has no place for a sky in
  shadow that changes over the day: to export one that does is refused.
- **HD and Definitive Edition have a sky for the day and one for the night,** which go over into each other for 2.4 hours before 6
  and before 18, as measured in the game (3.0.1).

The tests have files that World Editor made of the same map (`tests/fixtures/we-lights`).

## The map's imported files

A map's files besides its own are those that World Editor lists in `war3map.imp` and shows in its Asset Manager. `ImportsPart` has
them, by their paths. Files that lie in the map without being listed are among them, as World Editor takes them too when it opens a
folder; its save drops them from an archive, so an edit lists them, and so does saving a folder as an archive.

- **Undo holds every file, and the memory none.** What is not in the map on disk is in the `Spool`, one file in the computer's folder
  for temporary ones, which Windows deletes when nothing uses it any more. That is a file that is not saved yet, and one that a save
  is about to take from the map while an undo can bring it back.
- **`Content` is what tells two files apart.** One that was moved has the very same, so a save knows what to write and what to delete
  without comparing bytes.
- **The folder is looked through only when the map is opened and after a save.** So before a path is given to a file, the disk is asked
  for that one (`IMapStore.Has`): a file that came there meanwhile is one of the map's from then on, and the path is taken. Undo and redo
  can put another in its place, as their steps do not know it, but no save writes that (`changedOnDisk`), and walked back they give it
  back. A part that
  finds something on disk without an edit tells the page by `OpenMap.Found`. So it does when the list, which another program had, can be
  read again.
- **An archive can have a file whose name nobody knows,** as after a protector. Asked for by its name it is there (`MapArchive.Has`), and is one
  of the map's files from then on.
- **A copy of the map takes nothing from it** (`SaveFiles.Copies`), nor does a save that fails (`IMapPart.NotSaved`): what it was to take away
  is read from the map still, where another program can change it.
- **A file keeps the name that the archive has it by** (`ImportsPart.State.Names`), when that is no tidy path, such as one with a space
  behind it. The page and the list have the tidy one, which the file gets with the next edit of it.
- **What cannot be written again is not moved:** a damaged file of an archive, which a save only carries over as it is stored, and one
  that an archive has for several languages. The damaged one can be replaced and removed, the other one neither.
- **A step has only the paths it changed,** never all of them: a save can bring files that no step knows, such as a new light's.
- **Another part brings its files in through `ImportsPart`:** `Put`, `Move` and `Remove` take the edit that is being made, so one undo
  takes back both. It does not touch the list itself.
- **`ReadImport` gives a file as it is now,** saved or not, on any thread, but for the changes to a light's model. `GameAssets` reads
  the map's files that way, so an icon shows as soon as it is imported. The sounds ask by `OpenMap.ReadImport`. A picture of the map
  is found by a path with another picture's extension too, as the game finds it.
- **A path is refused when the game or Windows could not have it** (`ImportPath`), and so is one of the map's own names. World Editor
  takes `war3map.w3i` without a word.
- **A file with one of the map's own names is no import, listed or not** (`ImportPath.IsOwn`). Lists have some: Blizzard's campaign maps
  have `conversation.json` there, and older maps a `war3mapMisc.txt` that was imported. A save leaves such a line as it is, but for that of
  `war3mapPostProcessing.txt`, which only this editor put there.
- A file for one graphics mode, for teenagers or for a language is in a folder of its own, such as `_HD.w3mod\`. `ImportPath` takes
  a path apart and puts it together again.
- A browser does not say where a file that is dropped on the page is. So the page sends what is in it, piece by piece
  (`imports.upload`), and then imports it by the number it got. The pieces go with the map that was open, and one that comes
  after that is refused: the rest of a file is no file.

A path in a map from elsewhere can lead out of the folder that files are exported to. `ImportPath.IsSafe` sees to that.

### What uses a file

Every part says which files it names (`IMapPart.FileUses`), and `FileUsers` has them by path, asked again only of a part that changed.
`imports.uses` gives them for the page, and `imports.move` those that still have the old path (`behind`).

- **A path has one key for all the ways to write it** (`FilePaths.Key`): in either letter case, with either slash, `.mdl` for `.mdx`,
  and one picture's extension for another's. For the question what a file is needed for, the icon for a button that is off counts as a
  use of the one it is made from, and a portrait as one of its model; not for what still has an old path (`FileUsers.OfPath`).
- **A sound's path stands for one file,** the first that the map has of `FilePaths.OfSound`: that of the very path, then `.wav`, `.mp3`,
  `.ogg` and `.flac`. It follows only that one, and none while the map has the very file for a language or a graphics mode.
- **A model with variations** is a file for each, with its number before the extension, and the object's field names none of them
  (`ModelVariations`). The field follows when all of them moved alike, and is told otherwise.
- **What follows a moved file** is the object data, the lights, the loading screens, the sounds, the map's text files with settings, and the
  values and variables of triggers. All of it is one step to undo.
- **What only is told:** the user's own code, in triggers and in the script; other models, whose textures are paths in them; a value of the
  text files with more than the one path in it; and whatever another program has changed on disk. `FileUse.Follows` says the first three.
- **Several files can have one path** in the object data, such as one for each graphics mode. The data only follow once none has it
  any more (`ImportsPart.Move`).
- **What the script names is told too, but for what others say of themselves:** the triggers, and the map's sounds and lights, as they
  were saved. A protected map has triggers in its script alone. A save writes the script, so `IMapPart.FileUsesVersion` is another
  number after it.
- **`FileUses` never holds a file** (`OpenMap.Read` does): only looking at what is used must not have a save refused.
- **The page is told which files changed** (`assets.changed`), before `map.changed`: icons and models that it has are wrong then.

## The map's sounds

`war3map.w3s` names each sound of the map: its name in the script, its file, and its values. A piece of music is one too, of
which only the name and the file count: the script has it as a text. `SoundPart` has them, and `GameSounds` what the game has: its
sound tables (`UI\SoundInfo\*.slk`), whose rows say how the files they name are played. To read those takes over a second, so it
happens when the first sound is asked for, once for each game folder.

- **The file is read again while another program has it** (`HeldValue`), with each question until an edit holds it.
- **A new sound is what World Editor would add** (`OwnSound`): with the values of its row, or for a file of the map with World
  Editor's own. It does not read the table of music and gives each piece the same values.
- **The file leaves out what is World Editor's usual value** (`SoundNumbers`), not what is the row's. The page gets the value.
- **A file from before World Editor 1.32 has no texts of a dialogue and no rows** (`SoundsFile`). Before 1.31 it left all values of a sound
  of the game's to its row, which the script alone names. So such a sound keeps the row that the script has for it, with what the user
  sets after that (`SoundRows`). World Editor loses it: saved by a later one, many of Blizzard's own maps have a volume of -1 and no row.
- **In the script a sound with a row gets the row's values** by one call, and then only those that differ (`SoundsPart`). In Lua
  World Editor has another rule for the texts of a dialogue than in JASS. `tests/fixtures/we-sounds` has a sound for each case, and
  the script World Editor wrote for them.
- **The script says how long a sound plays** (`SoundFile` reads it from the headers of the four kinds of file). An MP3 has the
  length that the game and World Editor work out from its first frame, which can be far from how long it plays. Some files have something
  else before it, so a frame that is not at the beginning counts only when another one follows it. What the script
  says already stays while the file is the same, as other versions measured other lengths. A file that is not there gets World
  Editor's 4 seconds, or none in a script that has none for it, as before 1.31. So does one of the game's that cannot be read: the save
  says which, and the next one measures it again.
- **The game keeps sounds under the name of another kind**: a path that ends in `.ogg` often is a FLAC file. So a path is compared
  without its extension, and what a file is comes from its first bytes.
- **A map's file comes before the game's of the same path,** and there the extension does not count either (`MapSoundFiles`), as
  seen in the game (3.0.1). So any of the four kinds can take the place of a sound, under the name that it has.
- **A sound names its file without the folder** that a file for one graphics mode, for teenagers or for a language is in. Of several
  the editor plays and measures Definitive Edition's first, then the one for all, and then any other.
- **Music of the game's is in the script by its row's name,** not by its path. So a piece that follows a map's file to another path is no
  longer the game's (`OwnSound.At`). A sound that does keeps the values of its row, but its file counts as one of the map's then.
- **An older map names the game's music as `.mp3`,** which the game has as `.ogg` now. The page gets the path that there is a file at
  (`GameSounds.PathOf`).
- **The triggers follow another name**, as with a region. `triggers.uses` tells which triggers and scripts name some things, by the
  names those have in the script, and which of them would miss a value without them. It knows nothing of sounds, so it works for
  regions and cameras too.

## A new map

`NewMapSubject` makes a map and gives its path; the page then opens it as any other. `BlankMap` (Map script) has two blank maps that World
Editor 3.0.1 saved, one with a JASS script and one with Lua. `NewMap` gives a copy of one the ground, the size and the tileset
asked for, through the same `TerrainEdit` as every other edit, so the script, the pathing and the info follow as in a save.
`MapCopy` writes it beside its place first, so what fails leaves nothing behind.

It has World Editor's margins, flags, heights and water, and is no melee map where no town can be at the start location, as after any save. The tests
compare it with maps that World Editor made (`tests/fixtures/we-new-maps`), file by file. Only what goes by chance differs, and the
minimap's picture, which is the ground's or the water's mean colour.

The user says where it goes in a dialog of the system's (`IDialogs.AskNewMap`), which asks before a map is replaced. Without one, as
in the development host, the page sends a path, and a map that is there already is never replaced.

### Composite maps

`newMap.composite` makes a composite map: a new one whose terrain is pieced together from others' (`CompositeMapMaker`). Those are only read, from the disk: what is
not saved of the open one is not in it. The page lays the pieces out, each a part of a map that can be mirrored, turned by quarters
and raised by cliff levels (`MapPiece`). `newMap.piece` tells it what a map is like, with a picture that the core makes itself
(`MapOverview`), as the page draws only the open map. The new map's minimap is made in the same way.

- **The pieces' parts are the playable area** (`PieceLayout`). A map is a multiple of 32 tiles, and what that leaves goes to the margins.
- **Around the parts, and in gaps between them, the ground is open** (`OpenGround`): flat, in the tileset's first tile, at the cliff level that
  most of the parts' edges have. It gets there in as few tiles as it can:
  - Heights fall off by half a level a tile. Nine in ten slopes in the install's maps are gentler.
  - To an edge at another cliff level go ramps, two tiles for each level, in the cliff type of the nearest piece. All that can be a ramp is
    flagged first, then the flags go where a ramp does not fit what is beside it (`Cliffs.LooseRamps`): a ramp's ground is a slope and a
    cliff's side has steps, so without a ramp's side between the two there is a hole. A cliff stays there.
  - No ramp is made that would lie on a piece. Of a piece only its outermost corners can change: they can become the end of a ramp.
  - Water at an edge gets a bank. A piece's tiles go on here and there by one corner, as the line between the tiles would be ruler-straight.
- **`terrain.composite` makes the open map a composite map** (`CompositeMapMaker.AddTo`). It is then the piece at the bottom
  (`CompositeMapMaker.Lay`), as it is now, and `terrain.piece` tells the page what that is like:
  - All of it stays, also what lies around its playable area, and its margins count only as far as they are wider than a new map's. Where it
    was out of bounds around the old playable area it is not in the new one (`PieceLayout.StaysBoundary`).
  - It gets its new size first (`MapSize`), so its things, regions and cameras keep their coordinates. Then it gets the composite ground,
    and what stands on it rises and sinks with that.
  - Its doodads and destructables go where another piece lies over them, and its units stay. What its seams bar goes, as after a paste.
  - Its tileset, its settings and its minimap are left alone: the next save brings the minimap's picture up to date.
  - Types, files and ground are edits of three parts that one undo takes back (`OpenMap.Together`), and a refusal leaves nothing behind.
- **Each corner is from one piece**, the top one that has it. `CompositeGround` lists the tiles and cliff types of all the maps, or
  only the used ones where all would be more than 16 tiles: more of them need version 12 of the terrain's file.
- **Along a seam the ground is made one:** heights go over from one side to the other within some tiles (`CompositeMapRules.Blend`), cliff
  levels follow so that no tile spans more than two, and land that is lower than the water beside it becomes a bank.
- **Doodads and destructables come along,** with nothing that they drop. Where two maps meet, the top one's stay, and those go
  that cannot stand there. Units, items, regions, cameras, triggers and settings stay behind.
- **A type that is another one in the map than in the piece becomes a custom one** (`ObjectsPart.Take`), so what the map has by its id stays
  as it is, and two maps can have different ones by one id. Two that are the same become one.
- **A type with a facing of its own is another one in a piece that is turned or mirrored** (`TurnedTypes`), as the game and World
  Editor face it by its type: Gate (Horizontal) becomes Gate (Vertical). Its pathing texture, turned, tells which standard type lies
  so. Where there is none, or the map changes the type, the new map gets a custom one with another facing.
- **The files that those types and the ground name come too,** and what these name in turn (`BroughtFiles`, Imports). Where two maps have
  different files by one name, the later map's gets another of the same length, as a model has its textures' names in places of
  a fixed size. A file that stands for one of the game's can be there only once: the first map's stays, and the user is told. The open map
  gets such a file for all of its ground and its doodads, so the user is told of those too.
- **They come only where the user wants them** (`MapPiece.Imports`, the same for all pieces of a map). `newMap.piece` says how many there are. Without
  them a doodad stays behind if its type needs a file that neither the map nor the game has (`BroughtFiles.Lacking`).
- **Many protected maps do not list their files.** An archive is asked for a file by its name, so those that the types, the ground and the
  files themselves name are looked up so (`ImportsPart.FindNamed`).

## The map's script

World Editor makes what is placed on a map in its script, so a save that changed the placed things writes those parts of the
script again. That includes the units' own values that the script has, such as a team colour. A part of the map that puts one of
`PlacedScript.SourceFiles` into a save has to do nothing more: `TriggersPart` comes after it and sees the change. Its `SavedScript`
knows from one save to the next what the script has, and `PlacedScript.Write` makes the new one from it (`ScriptSave`).

`PlacedPart.All` lists the parts: random groups, item tables, sounds and music, units and items, destructables, regions,
cameras, camera bounds, start locations, the players and forces, their technology and upgrades, and the fog, the water, the weather, the
lights and the sounds of the map's options or its tileset. Each says which files it is made from, writes
itself, and finds itself in a script.

- **A part is written only when the script has what World Editor would have written for the files as they were.** One that was
  changed by hand stays as it is, and the save says so. Spaces and blank lines do not count: World Editor's versions, and the
  JassHelper it can send a script through, each have their own.
  When most of what the script makes is in no file of the map, as in a protected one, the note does not send the user to World
  Editor: that would take it out.
- The rest of the script stays byte for byte, each line with the end it has (`LineEnds`).
- A name that something in the script still uses is never taken away: the part stays as it was then, and the save says which name
  it is. Comments and texts do not count as code (`ScriptCode`).
- **What stays behind the map's files is remembered** (`SavedScript`): each part, and the triggers, with what the script has
  them from. So a later save can write it once it fits, and says again why it is left out until then. That holds for a script that
  cannot be read or written, for the file of a sound that was replaced, and for the map of a "Save as" too. Of the triggers it is
  still known after the map was opened again (`KeptTriggers`, below). Of a part it is not: one left behind then stays so until
  World Editor saves the map.
- `Script` knows where World Editor has each part, and `Sections` is the one list of its parts and their functions. In Lua it
  writes no banners, so a function that is not in the list counts as the map's own. The map's own code can have a function or a
  banner like one of World Editor's too: that is told by the code's text in `war3map.wct`. When the script has older code than that
  file, it is told by how World Editor's own parts are (`Script.Own.cs`): what `main` calls in Lua, what is below a banner in JASS.
- **A function that was changed by hand still ends where its language ends it**: `LuaBlocks` counts Lua's blocks, and in JASS a comment
  can stand behind `endfunction`. One that does not end keeps what needs it out of the script, and the rest of the map is saved.
- The custom script items come right after `InitGlobals`, the parts that make things after them, then the map's own script, and
  the triggers right behind it. A map with no trigger on has no part for them. Before 1.31 there were no such items, so the first banner
  of custom code can come after the parts that make things.
- **Older World Editors wrote some lines of a unit otherwise** (`UnitWays`): a mana of 0 was set, and a custom ability without an order got
  none. A script goes on as it began.
- **The `native` lines of the user's own JASS come right behind the globals, one of each name** (`JassNatives`), as World Editor's
  JassHelper has them: the game takes them only before the first function, and none twice. One that only the script has stays.
- A unit, an item or a destructable has a variable only while a trigger names it, or the user's own text does. One that only
  something switched off names is declared and never set. A destructable is in the script only while a trigger names it or when
  it drops items.
- **An object's id can have any sign.** One with a `'` or a `\` is a number in the script (`RawCodes`), and the name of a placed
  thing has a `_` for each sign of its type's id (`TriggerNames.Type`).
- A unit or an item that is gone leaves the script even while a trigger names it, and the save says so. Once it is back on the map,
  as after an undo, its variable is set again: a save that does not write the triggers goes by what the script's code uses.
- **A destructable the script makes is marked in `war3map.doo`** (`ScriptMade`), or the game would make it too. The save sets
  and clears the marks, after the terrain has put the file, and only when the script takes the change: when it goes on making what
  it made, they stay as they were. So nothing else has to mind them. One that the script makes no more gets the mark of its place instead,
  as World Editor has another for those outside the playable area.

- **The heading of a JASS script names the map and its author** (`ScriptHeading`), which can be texts of the map's strings. So it is
  written also when only `war3map.wts` has another name. A Lua script has none.

`InstallScriptsTests` writes every part of the install's 273 maps, and of the campaign maps, and compares
it with what World Editor wrote for them. Its versions differ in some natives, such as an item's colour (`PlacedFiles`).
`TriggerNames`, `PlayableArea` and `TerrainGrid.GroundAt` are what the terrain uses too: each rule is there once.

The triggers' code (`TriggerCode`) goes in with the parts, as each uses what the other makes: a placed thing has a variable
because a trigger names it, and a region cannot lose its own while a trigger uses it. Code that cannot go in, such as that of a
trigger with an empty parameter, leaves the triggers in the script as they were, and the save says why. The trigger files are
saved all the same. More kinds of code stay out:

- The user's own JASS when the game cannot read it, or only JassHelper can (`TriggerScript.Check`): the map would not start. vJass is
  told by its own words, and all else is parsed, with the line in the note. War3Net's parser takes a `local` anywhere and a value from a
  function that returns nothing, which the game does not, and does not know the operator `%`, which it does.
- The user's own JASS that calls a function which neither the script nor the game has (`TriggerCode.Calls`).
- Two triggers whose names are one in the script, such as "Kill it" and "Kill_it", which World Editor allows (`TriggerScript.Of`).
- Code that names a region, a camera or a sound the script does not have (`TriggerCode.Needed`), as when that part stayed behind
  before the map was opened: the game would not start the map. In JASS that goes for every variable the code uses and nothing
  declares, such as one that was renamed (`TriggersPut.Undeclared`). Lua takes such a name for nothing, and Blizzard's own maps go by
  that, so there the code goes in, and the save names those that it did not lack before.
- Code of a protected map, which has its triggers in the script alone and would lose them. It is told by the names: most of the
  script's triggers are not in the trigger files from before. When those files could not be written either, the script is older
  than they are and the names may have changed since, so only the number of triggers counts.
- Code that would take the place of what only the script has, as a function that was put there by hand (`Script.LostTo`). The user's texts
  and variables from before tell what is theirs (`TriggerCode.Known`).
- Code for a script whose `main` still calls what the old triggers had. JassHelper writes a call as the function's own lines, with
  `// INLINED!!` behind them, and the save puts those calls back. What it made of a library cannot be told from other code.

**A map whose info says the other language gets a script in that one** (`SavedScript.Switch`): that of a blank map, with all parts and the
triggers written into it, and the script it had is taken out. One that lies there in the new language was not the map's: the new one takes
its place, and the save says so. World Editor does so only for a map without scripts of its own, and so does
the setting: a map with a script in its triggers, or a protected one, says why it cannot (`TriggersPart`). So does a map with code in a
custom script action that is on: it would be in the other script as it is, and the game cannot read that.

What of a script is in none of the map's other files is what `PlacedScript.Alone` finds: each line of code that neither its parts, nor its
triggers, nor a blank map's script have. The save looks for it too, as another program can have changed the info. A script that has such
code, or cannot be written, stays as it is, and the save's note says so, as the game does not start such a map.

A folder's save that fails can leave the script ahead of its files. `SavedScript` keeps the script and what it was made from as
they were before that save, and the next one starts from those, as if none had failed.

## The triggers

`TriggerDocument` is what a map's trigger files hold: `war3map.wtg` (the tree, the variables, the functions), `war3map.wct` (the
scripts) and `war3map.triggerlayout.json` (the editor's own: what the script kept, below, and where the cards are in versions of the
editor that have those on a grid, which this one only keeps). It is read whole and written whole. Files that
War3Net would not write back to the same bytes are shown and never edited, and so is a format from before World Editor 1.31. So are
all of a map's when one of them is text and `war3map.wct` is missing: the script alone has that text then.
Items of another program's file that share an id each get one of their own as it is read (`TriggerFiles.NumberTwins`), since
everything goes by the ids.

- **Nothing goes so deep that the stack overflows**, which would end the program. War3Net's readers call themselves for what is in one
  another, and so does the code that shows and writes triggers. `FileReader` stops before the stack is full, and triggers with more than
  `Functions.MostInside` functions in one another count as a file that cannot be read; an edit that makes some is refused. JASS is
  looked through before War3Net's parser gets it (`ScriptCode.IsTooDeep`), and the script keeps what it had when it goes too deep.
- **An edit makes another `TriggerState`.** Neither a state nor anything in it ever changes, so undo puts the one before back.
  `TriggerEdits` copies a trigger before it changes something in it, and `Edit` keeps the state when nothing differs.
- **A function is found by its path**, which begins with its number: `#12`, and `#12/p2` is the third parameter of that (`Found`). The
  number stays through edits, moves and undo, and no other function gets it. So a message does to the function what the user chose,
  also when edits came between, such as those that waited for a save, and is refused when that function has gone. A place is named
  the same way, by the function whose block it is in and the one it is before (`FunctionPlace`). What the page keeps of a function,
  such as a block that is closed, it keeps by the number too. A function that is changed for another one is new.
  The way to a parameter in a function that is itself in a parameter (`#12/p0/p1`) does not say which function that is, so what sets
  one says its number too (`Holder`), and is refused when another has taken its place.
- **What is set to what it is already stays as it is**, with all that is in it (`FunctionMaker.Holds`): the function or variable of a
  parameter, and a function that is changed for itself. The page's lists start on what is there, so that Enter changes nothing.
- **What is pasted fits the triggers as they are then.** The copy of a function keeps the state it was made from, so `Paste` can
  tell what has become of the variables and triggers it names. A parameter holds nothing when its own is gone or of another type,
  as in the map's triggers. What was renamed since has its new name, and a file that moved its new path: a state knows what was
  (`TriggerState.Renamed`, `Moved`).
- **The core says what fits.** `ParameterTypes` holds what a parameter takes, by the game's types, and `Choices` lists it for one
  parameter: the page has no rules of its own. World Editor saved every value in the install's maps, so a test checks that each
  is offered.
- **What there is where a parameter stands is ready for it** (`AtHand`, `ReadyValues`): what the events tell, what the actions before
  it made, and what the loops around it go over, each made into the type that is asked for. The game's file does not say which event
  tells what, only hints to read, so `EventValues` has it by the events' names. Many events have a name of their own for the triggering
  unit, such as the dying unit (`AlsoTold`). A unit's own field offers it with the rest, and what is made of it is marked `Rare`, as it
  is there by the triggering unit already: the page shows that to who types it. An event that is not there is not known: then nothing
  is said to be empty. A test checks that each such value can be set.
- **A line of a few words becomes a function** (`Shorthand`): `add 50 gold killing owner`. It tries the functions whose titles,
  sentences and other names (`OftenUsed`) have some of the words, gives the rest of the words to their parameters by what each takes,
  and puts the reading first that leaves the least unsaid and the fewest words over: words of a function's sentence that the line lacks
  count against it (`FunctionWords`), so "hide boss" does not hide the hero glow. A line that is the whole title of a function, or the
  whole sentence that a new one has, means that function before all others, also with its category in front as the editor shows it
  ("Quest - Destroy Quest"). A title of one word that several have, as "Create", does not count. A line that begins with a title and goes on
  with values is likelier that function too. "Set" stands for the "Change" of a title, and `OftenUsed.AlsoTitled` has what else people say in place
  of one: World Editor has nothing that creates a timer, so that starts one, and to end the game is a victory or a defeat. Of two values that
  could each be the other, the first is the one that the sentence has first, and of a comparison that is there, what is typed is the right side. A number can have commas
  (`10,000`, `0,5`), and is a point too where one is wanted. A line can begin with a value too, so a function
  is also found by the words behind the first ("player 1 leaves the game"), and each comparison is tried. A text is what stands between the
  words that say something else, small words too, and a custom script all behind its name, as it is typed. Set Variable is tried for each type
  of the variables that a word can name, and without "set" only where the line begins with a variable's whole name. An array has its index
  right behind it, as in the sentences (`hero[1]`, `hero[index]`); one that is no whole number and no value is told. What a function waits for
  is read as a condition of its own ("wait until boss is dead"), and a line that is a call of JASS (`call DoIt()`) is a custom script. A
  reading whose values do not go together is left out, and the others stay. What it cannot read is told and never left out in silence: the sign of a sum, as there are none yet. It makes no edit: the page shows what it means,
  and sends the one that the user takes with its values (`GivenValue`), so that all of it is one step to undo.
- **A typed value is one the script can have** (`ParameterTypes.IsValue`), as it goes in there as it stands: a number, the id of an
  object. A whole number can be an id between single quotes, as that of a skin is. An order is a number there, so the name of one
  becomes the function `Order(name)`, as World Editor has it. A text can have several lines (`ParameterTypes.HasLines`), with World
  Editor's line ends in the file.
- **What an edit would empty is told before it is made** (`TriggerDocument.Emptied`). A variable or trigger that goes, or a variable
  of another type, leaves the parameters that named it without a value, and one such holds all the triggers back from the script. So
  the page asks for the triggers it would be in, and then asks the user.
- A thing on the map is named by what the script calls it (`gg_rct_Spawn_Point`). `IMapNames` tells the names the user gave.
- **A parameter goes on naming what is renamed**, a thing on the map too, also in what is switched off. The user's own code stays
  as it is, but for a trigger's own name in its text. Triggers that cannot be edited stay too, and the save says what the script
  still uses. To rename a thing on the map reads the triggers only when their file has the old name.
- **What is deleted stays in the file as a number** (`ItemIds.Deleted`): `war3map.wtg` counts all the items there ever were, and lists
  those that are gone. No new item gets such a number.

`TriggersPart` has the document of the open map, read when the page first asks for something of it, and `TriggersSubject` its
messages. Each edit is one step to undo.

**What the script kept is in the editor's own file too** (`CardLayout`, `KeptTriggers`), as the script does not tell whether its
triggers are older ones of the map or those of a protected map. A save that leaves the triggers out of the script writes it, and
the one that gets them in takes it away. Until then every save tries again, also after the map was opened anew. The key is `kept`,
beside `version` and `cards`:

- `script`: the SHA-256 of the script. The rest counts only while the map has that very one: World Editor makes a new one.
- `triggers`: the variables of the triggers that the map's files had when the script was made.
- `code`: the SHA-256 of what those put in it, so triggers that were changed back are not behind; `null` when they could not go in
  either.
- `functions`: the names of the user's own functions that those put in it, so one that the user renamed or deleted since does not pass for
  somebody else's. Only there when there are some; without it, or when it is no list of names, none are known.

The triggers are shown and edited without that file when it is damaged, and it stays as it is until there is something to write in it. The
save's note says then that what it had is lost.

The form of that file is public, as other versions of the editor read it: keys are added, never renamed or taken away.

`TriggerCatalog` is the game's `UI\TriggerData.txt`, which says what each function takes and how it reads. War3Net needs it to
read a map's triggers at all.

World Editor compiles a trigger when it saves, and switches one with an error off. `TriggerJass` refuses the same: its list has a
few functions that the game's script has not, or that take something else there (`ScriptTypes.Takes`), and a JASS map with one
does not start.

World Editor makes a variable for a placed thing when a parameter names it or the text of a trigger does, in a comment too. It makes
none for the user's other code, which then fails; the editor makes one for each thing that code uses.

The game tells of no change in an array. An event that waits for a variable which becomes one has none to wait for any more.

In Lua, the game tells of a change of a variable only when that is a field of its table `globals`. So the variables whose changes an
event waits for are written that way everywhere, and declared in a call at the end of the script. The map's own Lua has to use
`globals.udg_Name` for one itself: World Editor leaves the user's texts as they are, and so does `TriggerScript`. `OwnNames` finds where
a text does not, and a note says so after the save.

`TriggerScript` makes what World Editor writes for the triggers, in JASS (`TriggerJass`) and for a Lua map from that. The names of
helper functions, blank lines and the order are World Editor's too: every map of the install gets its own script back to the
character, but one, where World Editor wrote a helper nothing uses. So do the campaign maps, but for the few that the test names.
A trigger that is text may have no `InitTrig_` function: in JASS nothing calls it then, as when JassHelper made the script.
To compare more Lua maps, put some that World Editor saved in a folder and name it in `MOONWELL_LUA_MAPS`.

## The AIs

`MoonwellEditor.Ai` has what World Editor's AI Editor has: an AI made of lists, in a `.wai` file, from which a script (`.ai`) is made that the
game runs.

- `AiFile` reads and writes a `.wai`. `AiData` is all that it holds, and what the editor does not edit stays in it, so a file that is
  read and written is the same to the last byte.
- `AiEdits` has every edit, from one `AiData` to the next. `AiPart` holds the AIs with the open map. Those in files the map's save
  writes too. To open or to close a file is no edit, but to close one without its changes is, so undo brings them back. What is in the
  folder of the map is never one of those: it goes into the map, a script that is exported there too.
- `MapAis` has those in the map. Each is an imported file, so `ImportsPart` holds it, and an edit puts another in its place. An edit is made
  of what was read, so it is refused once the file is another one on disk (`ImportsPart.ReadToEdit`). What an edit made is kept as it is
  and not read again from the file: the page knows the functions of its conditions by their numbers. Beside the AI is
  its script, which follows every edit in the same step. A script that is not the one made of its AI is somebody's own: edits leave it
  until the user has it made anew (`AiScriptState`). While none can be made of the AI, only a script that was made since the map was
  opened is known to be the editor's.
- **A script that no AI is beside is a text** (`MapAiScripts`), such as those that Blizzard wrote for its campaigns: no list can be made
  of one. An edit keeps the file's line ends and its encoding (`AiScriptText`), and is refused once the file is another one on disk
  than the page was given.
- **Nothing starts an AI by itself,** as in World Editor. A trigger does, with the path of its script, and the trigger editor offers those
  of the map (`ParameterChoices.Files`).
- **A condition is a function as in a map's triggers** (`LoneCondition`). It takes the functions of the game's `AIEditorData.txt` and
  those that `TriggerData.txt` marks for AIs (`_UseWithAI`). The others are known, so a file that has one can be read, but not offered
  (`CatalogFunction.Offered`).
- **A condition that is not complete can be saved,** and no script can be made of it. World Editor makes one with `ERROR` in it, which
  the game cannot run. Ours stays as it was before, and the page says why.
- `AiScript` writes the script, the same as World Editor's to the character: for every AI in `tests/fixtures/we-ai`, and for those that
  Blizzard left in the install with a script beside them. Where a name has a quote or a backslash, World Editor's script does not
  compile, and ours does.
- World Editor's own rules that are easy to miss: the groups are in the script by their names, letter by letter, while the file has
  them in the user's order. How many a building line asks for is one more than the lines before it do (`AiCounts`). A condition that is
  off counts as if it were on. A hero that is missing ends the list of skills.
- A new AI is one that World Editor made, for each race (`New/`).

## The bridge package

`contract/` is committed, and the page links to it, so working on the page needs no .NET:

- `index.d.ts`: every message by subject, and every type they carry, with the docs of the C# types;
- `index.js`: the rules both sides keep;
- `samples/`: real conversations between a page and the core, which the page's tests answer from;
- `bridge.id`: a hash of all of it. The app refuses to build a release from a page and a core with different ones.

It is written from the same objects that run the messages, so it cannot say anything else than what the core does.

Arguments are read strictly: a missing one, one of another type, or a `null` where none is taken is a `badRequest`.

JSON has no infinity and no NaN. One that a map's file has crosses as 0, so that the rest of the answer crosses too
(`FiniteFloats`).

An answer can be 1000 levels deep, which is a text joined from 240 pieces in a trigger (`Functions.MostInside`). .NET code that reads one needs that
`MaxDepth` too.

## Tests

One project per module, under `tests/`, plus `MoonwellEditor.TestSupport` with what they share.

- `[InstallFact]` marks a test that reads the installed game. It is reported as skipped where there is none.
- `Grids` makes small terrains, `InstallMaps` opens Blizzard's own maps, and `TestGame.Files` has the game's files.
- `ExportCopy` is a copy of that export whose files a test can change.
- `TempMap` copies a map from `tests/fixtures`, so a test can change it. The `we-*` maps were saved by World Editor itself. Each
  folder's `SOURCE.md` says where it came from.
- `TestGame.Export` is a small export of the game's data with a few objects of each kind, for tests that run anywhere.

`strings.json` holds every text of the core. A test fails when a text is missing or no longer used.
