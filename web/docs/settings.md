# Preferences

What Preferences in the Moonwell Editor shows is kept in a file you can open and edit: `settings.json`, in the editor's
`.moonwell` folder, and the hotkeys are kept in `hotkeys.json` beside it. This page is the reference for both files.
They keep their keys and meanings between versions, so one written today still works after an update.

Not in use now: `editor.experimental`. What the file says of it is kept.

## The .moonwell folder

In your home folder, `C:\Users\<name>\.moonwell\`:

```
.moonwell\
  settings.json   what Preferences shows, the theme, the code theme, the Warcraft III folder (this page)
  hotkeys.json    only the hotkeys that differ from the defaults (this page, further down)
  state.json      what the editor remembers on its own, such as the recent maps
  themes\         your own themes
  schemas\        the JSON schemas for the files above, written by the editor at every start
```

`settings.json` and `hotkeys.json` are for you to edit. `state.json` is the editor's own and may change between
versions; leave it alone. The folder can be copied to another PC or kept in git. `MOONWELL_EDITOR_HOME` names another
folder to use instead (for testing).

In the editor, **Preferences** shows the same values. Both ways change the same file:

- A change made in Preferences is edited into `settings.json`. Your comments (also the one after a value), the order of
  the keys, your indentation and your line ends stay as they are. Only a value that differs from the default is
  written: a setting put back to its default is removed from the file, and the `//` comment after it on its line goes
  with it (the comments above it stay). Of a key written twice, the last one counts.
- A change you save in the file reaches the editor at once, with no restart.

## The file

`settings.json` is JSON with comments and trailing commas allowed, as VS Code reads its own settings. The keys are flat
and dotted, grouped by area, as VS Code's are. A file the editor makes starts with a `$schema` line, which gives Rider
and VS Code suggestions and checks for every key below; keep it.

```jsonc
{
  "$schema": "./schemas/settings.schema.json",

  // A bigger interface for the laptop.
  "appearance.uiScale": 120,
  "appearance.theme": "nord",
  "appearance.codeTheme": "monokai",

  "game.folder": "D:/Games/Warcraft III",
  "objects.teamColor": "teal"
}
```

## Keys

| Key                         | What it is                                                                                                                                      | Values                                                                                                                                                                                                                                                                                                                       | Default                                                         |
| --------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------- |
| `appearance.theme`          | The editor theme.                                                                                                                               | A theme's id: the name of its file without `.json`, in the editor or in `themes\`.                                                                                                                                                                                                                                           | `"kanagawa-dragon"`                                             |
| `appearance.codeTheme`      | The theme scripts are drawn in.                                                                                                                 | One of the VS Code themes, by id (`"dark-plus"`, `"monokai"`, `"one-dark-pro"`), or `null`.                                                                                                                                                                                                                                  | `null`: Dark Plus, or Light Plus when the editor theme is light |
| `appearance.uiScale`        | The size of the whole interface, in percent.                                                                                                    | `80`, `100`, `120`                                                                                                                                                                                                                                                                                                           | `100`                                                           |
| `game.folder`               | The folder Warcraft III is installed in (the one with `.build.info`).                                                                           | A path, or `null`.                                                                                                                                                                                                                                                                                                           | `null`: the install the editor finds                            |
| `game.graphicsMode`         | Which graphics the icons and models are shown in.                                                                                               | `"sd"` (Classic), `"hd"` (Reforged), `"de"` (Definitive Edition)                                                                                                                                                                                                                                                             | `"de"`                                                          |
| `terrain.textureQuality`    | How fine the textures of the map are. Lower takes less of the graphics card's memory.                                                           | `"high"` (all that the game's files have), `"medium"` (at most 1024 pixels a side), `"low"` (at most 512)                                                                                                                                                                                                                    | `"high"`                                                        |
| `terrain.cameraControls`    | What moves the camera over the map besides the right button, which looks around and flies with W, A, S and D.                                   | `"mouse"` (the middle button pans, the wheel zooms), `"touchpad"` (two fingers pan, and zoom as they spread)                                                                                                                                                                                                                 | `"mouse"`                                                       |
| `terrain.worldEditorCircle` | Have the round brush for the ground, cliffs and water cover what World Editor's does, with steps for an edge. When `false` it is a true circle. | `true`, `false`                                                                                                                                                                                                                                                                                                              | `false`                                                         |
| `terrain.fpsCounter`        | Show over the map how many frames a second it is drawn.                                                                                         | `true`, `false`                                                                                                                                                                                                                                                                                                              | `false`                                                         |
| `objects.teamColor`         | The team colour models are shown in.                                                                                                            | A player colour's name, in player order: `"red"`, `"blue"`, `"teal"`, `"purple"`, `"yellow"`, `"orange"`, `"green"`, `"pink"`, `"gray"`, `"lightBlue"`, `"darkGreen"`, `"brown"`, `"maroon"`, `"navy"`, `"turquoise"`, `"violet"`, `"wheat"`, `"peach"`, `"mint"`, `"lavender"`, `"coal"`, `"snow"`, `"emerald"`, `"peanut"` | `"red"`                                                         |
| `objects.showHidden`        | List the objects World Editor does not show.                                                                                                    | `true`, `false`                                                                                                                                                                                                                                                                                                              | `false`                                                         |
| `editor.confirm`            | Ask before reloading the map, deleting an object or dropping unsaved changes. When `false` nothing is asked and unsaved changes are lost.       | `true`, `false`                                                                                                                                                                                                                                                                                                              | `true`                                                          |
| `editor.alphaNotice`        | Show the beta notice when the editor starts.                                                                                                    | `true`, `false`                                                                                                                                                                                                                                                                                                              | `true`                                                          |
| `editor.experimental`       | Turn on the experimental features.                                                                                                              | `true`, `false`                                                                                                                                                                                                                                                                                                              | `false`                                                         |
| `editor.reopenLastMap`      | Open the last map again when the editor starts, if it is still there.                                                                           | `true`, `false`                                                                                                                                                                                                                                                                                                              | `false`                                                         |
| `editor.checkForUpdates`    | Ask GitHub whether there is a newer version of the editor, and show it in the status bar.                                                       | `true`, `false`                                                                                                                                                                                                                                                                                                              | `true`                                                          |
| `terminal.shell`            | The shell a new terminal runs.                                                                                                                  | A shell's id (`"pwsh"`, `"bash"`, `"cmd"`), or `null`.                                                                                                                                                                                                                                                                       | `null`: the first one found                                     |

`editor.checkForUpdates` is the only thing that the editor goes online for by itself. It asks for the latest release when it starts, once
a day at most, and sends nothing about you, your computer or your maps. It never downloads or installs anything: the note in the
status bar leads to the release's page in your browser. A version that you dismiss there is not shown again.

`game.folder` is written by the editor when you choose a folder in Preferences and the game data in it has loaded. You can
also write it yourself: the editor loads that folder at once when it differs from the one in use.

The game data in use stays until another folder's has loaded, and for good when that folder has none. An open map is then read
again for the new data. When it has unsaved changes, the editor asks what happens to them first.

## When something is wrong

The editor never stops starting over this file.

- **A value it can't use** (`"appearance.uiScale": 90`, a team colour that is not a colour's name, the id of no code theme,
  a `true` in quotes) is ignored, and the default is used. Preferences shows a line saying which key and on which line of the
  file.
- **An unknown key** is kept as it is and gives no warning, so a file written for a newer editor still loads in an
  older one.
- **A file that can't be read as JSON** (a missing comma, a half-saved edit) keeps the settings the editor already
  has. Preferences shows the line of the first mistake, and the editor writes nothing to the file until it is fixed, so
  your edit is never written over. Save a fixed file and the editor reads it again.
- **A file the editor cannot open** (another program holds it) is not written to either, and Preferences says so. The editor
  tries again until it can, and then reads it. What you change in Preferences meanwhile is written then. At the start the
  defaults are used until that.
- **A file with nothing in it** (empty, or only comments) is no settings: every default.
- **A file that is not there** is every default. The first change you make in Preferences creates it.
- **A theme id with no theme** (a theme file you removed, or a VS Code theme's id from before the editor had its own
  themes) shows the default theme. The id stays in the file, and the theme comes back when a theme with that id does.
- **A change the editor can't save** (the disk is full, the folder is locked) is kept for the session, and Preferences says
  that it was not saved. The editor tries again until it can.
- **A file that another program saves just as you change something in Preferences** keeps what that program wrote, and your
  change is made in it.

## hotkeys.json

What Preferences shows under Hotkeys is kept in `hotkeys.json`, in the same folder. It holds only the commands whose keys differ
from the defaults, by the command's id, each with its list of keys. It is JSON with comments and trailing commas
allowed, like `settings.json`, and a file the editor makes starts with a `$schema` line that gives Rider and VS Code
suggestions for every id below; keep it.

```jsonc
{
  "$schema": "./schemas/hotkeys.schema.json",

  // Save with F8 instead.
  "save": ["F8"],
  "kindUnit": ["Alt+1"],

  // No key for Undo.
  "undo": []
}
```

It is edited the same two ways as `settings.json`. A key set there is edited into the file, and your
comments, the order of the commands, your indentation and your line ends stay as they are. A command put back to its
default keys (its Back button, or **Reset all hotkeys**) is taken out of the file, with the `//` comment after it on
its line. A change you save in the file reaches the editor at once.

### The keys

A command's value is a list of keys, and the list replaces the command's default keys: `"redo": ["Ctrl+Y"]` leaves
redo with only that one. **An empty list, `[]`, takes a command's default key away** and gives it none:
`"undo": []` leaves undo with no key.

A key is written as its modifiers and its key joined by `+`: `Ctrl+Shift+N`, `F2`, `Alt+ArrowLeft`, `Delete`. The
modifiers are `Ctrl`, `Alt` and `Shift`, and they come in that order, before the key. A letter is a capital (`Ctrl+S`,
not `Ctrl+s`). Any other key is named as the browser names it: `F1` to `F12`, `Delete`, `Enter`, `Space`,
`ArrowLeft`, `ArrowRight`, `ArrowUp`, `ArrowDown`, or the character itself (`1`, `` ` ``, `Ö`). The digits of the number
pad are keys of their own, `Numpad0` to `Numpad9`. A digit, `[` and `]` also match the key that has their place on an
American keyboard, when no command has the character it writes: `[` is the `Å` of a Swedish one. So does a letter on a
keyboard that writes others, such as a Russian or a Greek one: `Ctrl+S` is the key that writes `ы` there. A key written another way
never matches. The easiest way to get one right is to set it in Preferences and look at the file.

When two commands have the same key, one that this file gives it runs before one that has it by default. Else it is the one
earlier in the table below. Preferences shows the clash. Commands of two different pages can share a key, as one page shows
at a time.

### The mouse and the keys of the map

These are not in `hotkeys.json`. The right button needs the pointer over the map, and the keys need the map to have the focus.

| On the map                              | What it does                                                                       |
| --------------------------------------- | ---------------------------------------------------------------------------------- |
| Right button held                       | Looks around from where the camera is                                              |
| Right button held, with `W` `A` `S` `D` | Flies ahead, left, back and right; with `Space` up, `C` down, `Shift` faster       |
| Right button held, with the wheel       | Sets how fast it flies                                                             |
| Right button held, with any other key   | Does what the key does elsewhere                                                   |
| `Ctrl` and a right click                | Opens the menu                                                                     |
| Middle button dragged                   | Pans                                                                               |
| `Alt` and the left button dragged       | Turns the view round what is chosen, else round what it looks at                   |
| Wheel                                   | Zooms                                                                              |
| Two fingers, on a touchpad              | Pan, and zoom as they spread                                                       |
| A click, or a box dragged               | Chooses; with `Ctrl` or `Shift` one more or one less                               |
| A click on a border or a cross          | Chooses the region or the camera whose it is; a drag then moves it                 |
| A drag of what is chosen                | Moves it                                                                           |
| `Shift` and a drag of the things chosen | Moves a copy of them, also with the arrows of the gizmo; not of regions or cameras |
| `Ctrl` and a drag of a gizmo            | Moves by half a tile, lifts by 16, turns by 15 degrees, or sizes by tenths         |
| `Ctrl` and a drag, with a brush         | Does the opposite: lowers, roughens, or takes away                                 |
| `Shift` and a drag, with a brush        | Smooths, with any brush for the ground's height                                    |
| `Shift` and the wheel, with a brush     | Makes the brush larger or smaller                                                  |
| `Ctrl` and the wheel, with a brush      | Makes the brush stronger or weaker; not on a touchpad                              |
| `Ctrl` and a click, with Place          | Takes the type of the thing there, to place more of it                             |
| `Ctrl` and the wheel, with Place        | Turns what the next click places by 15 degrees; not on a touchpad                  |
| `Ctrl` and the wheel, while pasting     | Turns what is pasted by a quarter; not on a touchpad                               |
| `Shift` and a click, while pasting      | Puts it down, and goes on pasting                                                  |
| Double click                            | Goes to the values of what is chosen                                               |
| Arrows                                  | Move what is chosen by half a tile, else pan                                       |
| Number pad `1` `3` `7`                  | Look from the front, the right and the top; with `Ctrl` from the other side        |
| Number pad `2` `4` `6` `8`              | Turn the view by 15 degrees; with `Ctrl` they pan                                  |
| Number pad `9`, `+`, `-`, `.`           | Turn to the other side, zoom in, zoom out, look at what is chosen                  |

### The commands

| Id                    | What it does                                                                     | Keys out of the box      |
| --------------------- | -------------------------------------------------------------------------------- | ------------------------ |
| `save`                | Save Map                                                                         | `Ctrl+S`                 |
| `saveAs`              | Save Map As                                                                      | `Ctrl+Shift+S`           |
| `undo`                | Undo                                                                             | `Ctrl+Z`                 |
| `redo`                | Redo                                                                             | `Ctrl+Y`, `Ctrl+Shift+Z` |
| `newObject`           | New object based on the standard one                                             | `Ctrl+Shift+N`           |
| `copyObject`          | Duplicate this custom object                                                     | `Ctrl+D`                 |
| `copy`                | Copy what is selected                                                            | `Ctrl+C`                 |
| `duplicateThings`     | Duplicate what is chosen on the map                                              | `Ctrl+D`                 |
| `paste`               | Paste                                                                            | `Ctrl+V`                 |
| `rename`              | Rename what is selected                                                          | `F2`                     |
| `deleteObject`        | Delete what is selected                                                          | `Delete`                 |
| `quarterLeft`         | Turn what is chosen or pasted a quarter left, about its middle                   | none                     |
| `quarterRight`        | Turn what is chosen or pasted a quarter right, about its middle                  | none                     |
| `mirrorLeftRight`     | Mirror what is chosen or pasted left and right                                   | none                     |
| `mirrorUpDown`        | Mirror what is chosen or pasted up and down                                      | none                     |
| `overlap`             | Let things stand in each other on the map, or not                                | `O`                      |
| `dropToGround`        | Put the doodads and destructibles chosen on the ground                           | `End`                    |
| `hideThings`          | Hide what is chosen on the map                                                   | `H`                      |
| `hideOthers`          | Hide all but what is chosen on the map                                           | `Alt+H`                  |
| `showHiddenThings`    | Show what was hidden on the map                                                  | `Shift+H`                |
| `selectThings`        | The Terrain Editor's Select tool, and its Move tool when pressed again           | `Q`                      |
| `moveThings`          | Move what is chosen on the map (the Terrain Editor's Move tool)                  | none                     |
| `rotateThings`        | Turn what is chosen on the map (the Terrain Editor's Rotate tool)                | `E`                      |
| `scaleThings`         | Size the doodads chosen on the map (the Terrain Editor's Scale tool)             | `R`                      |
| `selectArea`          | Choose an area of the map with all in it (the Terrain Editor's Select Area tool) | `T`                      |
| `terrainTools`        | The tools for the ground, the cliffs or the water, whichever were used last      | `B`                      |
| `groundTools`         | The tools for the ground                                                         | `1`                      |
| `cliffTools`          | The tools for cliffs                                                             | `2`                      |
| `waterTools`          | The tools for water                                                              | `3`                      |
| `placeThings`         | Place things on the map                                                          | `4`                      |
| `regionTools`         | The tools for regions                                                            | `5`                      |
| `cameraTools`         | The tools for cameras                                                            | `6`                      |
| `lightTools`          | The tool for the map's light                                                     | `7`                      |
| `selectAll`           | Choose everything                                                                | `Ctrl+A`                 |
| `placeMore`           | Place more of what is chosen on the map                                          | none                     |
| `showThingObject`     | Show what is chosen on the map in the Object Editor                              | `F12`                    |
| `cutThings`           | Cut the things chosen on the map                                                 | `Ctrl+X`                 |
| `brushSmaller`        | Make the brush a size smaller                                                    | `[`                      |
| `brushLarger`         | Make the brush a size larger                                                     | `]`                      |
| `brushWeaker`         | Make the brush weaker                                                            | `Shift+[`                |
| `brushStronger`       | Make the brush stronger                                                          | `Shift+]`                |
| `nextGrid`            | Show or hide the map's grid, as it showed last                                   | `G`                      |
| `nextPathing`         | Show or hide the map's pathing, of the ground or of ships as it showed last      | `P`                      |
| `doodadLayer`         | Show or hide the doodads and destructibles                                       | none                     |
| `unitLayer`           | Show or hide the units, items and start locations                                | none                     |
| `regionLayer`         | Show or hide the regions                                                         | none                     |
| `cameraLayer`         | Show or hide the cameras                                                         | none                     |
| `waterLayer`          | Show or hide the water                                                           | none                     |
| `shadowLayer`         | Show or hide the shadows                                                         | none                     |
| `lightLayer`          | Show or hide the lighting                                                        | none                     |
| `fogLayer`            | Show or hide the fog                                                             | none                     |
| `boundsLayer`         | Show or hide the playable area and camera bounds                                 | none                     |
| `mapSettings`         | Map Settings                                                                     | `Ctrl+.`                 |
| `mapDescription`      | The map's name, players, description and author                                  | none                     |
| `mapOptions`          | The map's options                                                                | none                     |
| `mapWater`            | The map's water                                                                  | none                     |
| `loadingScreen`       | The map's loading screen                                                         | none                     |
| `mapPreferences`      | The map's preferences                                                            | none                     |
| `postProcessing`      | The map's post processing                                                        | none                     |
| `mapPlayers`          | The map's players                                                                | none                     |
| `mapForces`           | The map's forces                                                                 | none                     |
| `startPriorities`     | Where players start near or far from each other                                  | none                     |
| `mapTechtree`         | The units and items that each player can have                                    | none                     |
| `mapAbilities`        | The abilities that each player can have                                          | none                     |
| `mapUpgrades`         | The upgrades that each player can have                                           | none                     |
| `mapConstants`        | The map's gameplay constants                                                     | none                     |
| `mapInterface`        | The map's game interface                                                         | none                     |
| `campaignDescription` | The campaign's name, difficulty, author, description and picture                 | none                     |
| `campaignScreen`      | The campaign's background, cursor, sound and fog                                 | none                     |
| `mapBounds`           | Map Size                                                                         | none                     |
| `mapTileset`          | Modify Tileset                                                                   | none                     |
| `findReplace`         | Find and Replace                                                                 | none                     |
| `mapHeights`          | Cliff levels and heights                                                         | none                     |
| `itemTables`          | The map's item tables                                                            | none                     |
| `randomGroups`        | The map's random groups                                                          | none                     |
| `makeMinimap`         | Update Minimap                                                                   | none                     |
| `play`                | Play the map as it is now in Warcraft III                                        | `F5`                     |
| `stopGame`            | Close the game that Play started                                                 | `Shift+F5`               |
| `frameChosen`         | Look at what is chosen on the map, else at what is under the mouse               | `F`                      |
| `frameMap`            | See the whole map                                                                | `Home`                   |
| `snapCamera`          | Look as the game's camera does, or through the map's camera that is chosen       | `0`, `Numpad0`           |
| `lockCamera`          | Keep the view at the game camera's distance and angles, or not                   | none                     |
| `limitCamera`         | Keep the view in the map's camera bounds, or not                                 | none                     |
| `letterbox`           | Show or hide the bars of the game's cinematics over the map                      | none                     |
| `fpsCounter`          | Show or hide how many frames a second the map is drawn                           | none                     |
| `contentsPanel`       | Show or hide Contents                                                            | `Ctrl+B`                 |
| `shelfPanel`          | Show or hide the Shelf                                                           | `Ctrl+J`                 |
| `inspectorPanel`      | Show or hide the Inspector                                                       | `Ctrl+Alt+B`             |
| `stageOnly`           | Leave only the stage and its toolbar, or bring back what was beside it           | `F11`                    |
| `newItem`             | Open the menu of new triggers, categories, comments, scripts and variables       | `Ctrl+Shift+N`           |
| `newTrigger`          | New trigger                                                                      | none                     |
| `newCategory`         | New category                                                                     | none                     |
| `newComment`          | New comment                                                                      | none                     |
| `newScript`           | New custom script                                                                | none                     |
| `newVariable`         | New variable                                                                     | none                     |
| `addFunction`         | Find a new event, condition or action for the trigger selected                   | `Shift+A`                |
| `newEvent`            | New event of the trigger selected                                                | none                     |
| `newCondition`        | New condition of the trigger selected                                            | none                     |
| `newAction`           | New action of the trigger selected                                               | none                     |
| `enableTrigger`       | Enable or disable the trigger selected                                           | none                     |
| `initiallyOn`         | Have the trigger selected be on when the game starts, or not                     | none                     |
| `triggersMap`         | Show or hide the map beside the triggers                                         | `Ctrl+Shift+M`           |
| `useAsSound`          | Make a sound of the file selected                                                | none                     |
| `useAsMusic`          | Make music of the file selected                                                  | none                     |
| `playSound`           | Play the sound selected, or stop it                                              | `Space`                  |
| `openAi`              | Open an AI file                                                                  | none                     |
| `closeAi`             | Close the AI file                                                                | none                     |
| `addAi`               | Add the AI to the map                                                            | none                     |
| `removeAi`            | Remove the AI from the map                                                       | none                     |
| `copyAi`              | Save a copy of the AI                                                            | none                     |
| `exportAi`            | Export the AI's script                                                           | none                     |
| `filterContents`      | Filter Contents (Terrain, Triggers, Sounds)                                      | `Ctrl+F`                 |
| `duplicateLine`       | Duplicate the lines selected                                                     | `Ctrl+D`                 |
| `lineUp`              | Move the lines selected up                                                       | `Alt+ArrowUp`            |
| `lineDown`            | Move the lines selected down                                                     | `Alt+ArrowDown`          |
| `filterFields`        | Filter the fields                                                                | `Ctrl+F`                 |
| `fieldIds`            | Show field ids                                                                   | none                     |
| `resetField`          | Put the field selected back to the standard                                      | none                     |
| `importFiles`         | Import files                                                                     | `Ctrl+I`                 |
| `importFolder`        | Import a folder                                                                  | `Ctrl+Shift+I`           |
| `replaceFile`         | Replace the file                                                                 | none                     |
| `exportFiles`         | Export the files chosen                                                          | `Ctrl+E`                 |
| `addMaps`             | Add Maps (Campaign Editor)                                                       | `Ctrl+I`                 |
| `addButton`           | Add Button (Campaign Editor)                                                     | none                     |
| `openCampaignMap`     | Open the campaign's map that is selected                                         | none                     |
| `filterFiles`         | Filter the files                                                                 | `Ctrl+F`                 |
| `back`                | Back                                                                             | `Alt+ArrowLeft`          |
| `forward`             | Forward                                                                          | `Alt+ArrowRight`         |
| `settings`            | Preferences                                                                      | `Ctrl+,`                 |
| `commandPalette`      | Open the command palette                                                         | `Ctrl+Shift+P`           |
| `showHotkeys`         | See every hotkey, and what the mouse does (Preferences)                          | `F1`                     |
| `terminal`            | Show or hide the terminal                                                        | `` Ctrl+` ``, `Ctrl+Ö`   |
| `console`             | Show or hide the Console                                                         | none                     |
| `newMap`              | New Map                                                                          | `Ctrl+N`                 |
| `newCampaign`         | New Campaign                                                                     | none                     |
| `compositeMap`        | Create Composite Map                                                             | none                     |
| `compositeOpenMap`    | Join Terrain to This Map                                                         | none                     |
| `openArchive`         | Open Map                                                                         | `Ctrl+O`                 |
| `openFolder`          | Open Folder                                                                      | `Ctrl+Shift+O`           |
| `openCampaign`        | Open Campaign                                                                    | none                     |
| `closeMap`            | Close Map                                                                        | none                     |
| `closeCampaign`       | Close Campaign                                                                   | none                     |
| `reload`              | Reload Map from Disk                                                             | none                     |
| `openErrorLog`        | Open error log folder                                                            | none                     |
| `about`               | About Moonwell Editor                                                            | none                     |
| `showTerrain`         | Show the Terrain Editor                                                          | `Ctrl+1`                 |
| `showTriggers`        | Show the Trigger Editor                                                          | `Ctrl+2`                 |
| `showObjects`         | Show the Object Editor                                                           | `Ctrl+3`                 |
| `showSounds`          | Show the Sound Editor                                                            | `Ctrl+4`                 |
| `showScripts`         | Show the Script Editor                                                           | `Ctrl+5`                 |
| `showFiles`           | Show the Files                                                                   | `Ctrl+6`                 |
| `showAi`              | Show the AI Editor                                                               | `Ctrl+7`                 |
| `showCampaign`        | Show the Campaign Editor                                                         | `Ctrl+8`                 |
| `nextPage`            | Show the next page                                                               | `Ctrl+Tab`               |
| `previousPage`        | Show the page before                                                             | `Ctrl+Shift+Tab`         |
| `kindUnit`            | Show units                                                                       | none                     |
| `kindItem`            | Show items                                                                       | none                     |
| `kindDestructable`    | Show destructibles                                                               | none                     |
| `kindDoodad`          | Show doodads                                                                     | none                     |
| `kindAbility`         | Show abilities                                                                   | none                     |
| `kindBuff`            | Show buffs/effects                                                               | none                     |
| `kindUpgrade`         | Show upgrades                                                                    | none                     |
| `changedOnly`         | Show changed fields only                                                         | none                     |
| `clearFilters`        | Clear the filters                                                                | none                     |
| `collapseAll`         | Collapse all categories                                                          | none                     |
| `expandAll`           | Expand all categories                                                            | none                     |

### When something is wrong

As for `settings.json`, the editor never stops starting over this file, and Preferences says what is wrong, with
the line.

- **A command that does not exist** (a typo in an id) is skipped, with a warning. Unlike `settings.json`, an unknown id
  is not kept silently: a hotkey that does nothing is a mistake worth showing.
- **A value that is not a list of strings** (`"save": "Ctrl+S"`, a number in the list) is skipped, with a warning, and
  the command keeps its default keys. The editor leaves that line as it is when it saves another command.
- **A file that can't be read as JSON** keeps the hotkeys the editor already has. Preferences shows the line of the
  first mistake, and the editor writes nothing to the file until it is fixed, so your edit is never written over. Save
  a fixed file and the editor reads it again.
- **A file the editor cannot open** (another program holds it) is not written to either, and Preferences says so. The
  editor tries again until it can, and then reads it. What you change there meanwhile is written then. At the start
  the default keys are used until that.
- **A file with nothing in it, or no file** is every default. The first key you set in Preferences creates it.
- **A change the editor can't save** (the disk is full, the folder is locked) is kept for the session, and Preferences says
  that it was not saved. The editor tries again until it can.
