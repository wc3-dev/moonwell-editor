# Changelog

What changed in each version of the Moonwell Editor. The newest is first, and what is not released yet is at the top.

## Unreleased

### Added

- **Texture quality**, in Preferences: Medium and Low take much less of the graphics card's memory, for cards with 1 to 4 GB. High is as before.
- The status bar says when there is a **new version** of the editor, with a link to its page. GitHub is asked once a day at most, and told
  nothing about you, your computer or your maps. Nothing is downloaded. "Check GitHub for new versions" in Preferences turns it off.

### Changed

- Save Map As works also after another program has changed the map: the new map is as the map is open here, with your edits, and has none of
  the other program's changes but those in imported files. Reload was the only way before, and lost the edits. A campaign and its maps still
  have only that.
- A key that you gave a command yourself runs that one, also when another command has the same key by default.

### Fixed

#### Maps and saving

- Technology and upgrades are read only, with the reason, in protected maps that cannot keep them. They looked set, and were lost with the save.
- Allies start near each other again after start locations are moved or players are added.
- Reign of Chaos maps with abilities, buffs or upgrades of their own are marked for the expansion, as in World Editor.
- Units and items outside the playable area are marked as in World Editor.
- What stands in the mouth of a cave stays when the ground beside it changes.
- Start locations of players 17 to 20 and of neutral players have World Editor's colours on the minimap.
- The settings of maps from the beta of Reign of Chaos can be changed. Each change failed.
- A campaign's version counts up with each save that changes something, as in World Editor.
- A save of a campaign that was cut off is told also when you open only one of its maps.
- A very large map in a campaign takes about a third of the memory to save, and less than that to add. Where the computer has too little, the
  editor says so.

#### The editor

- A graphics card that is too weak for a map even in Classic no longer has it load again and again. After the third time the editor says so, and
  lets you try again.
- When WebView2 is missing or too old, the editor says so and where to get it, in place of an error that says nothing.

## 0.5.0 (2027-01-02)

### Added

- **Create Composite Map**, in the window of a new map, pieces the terrain of several maps together in a new one. **Join Terrain to This
  Map**, in the Tools menu, does so with the map you have open and others:
  - the maps are laid out in a window, where they can be dragged beside or over each other, turned, mirrored, cropped, copied and raised
    by cliff levels,
  - heights go over smoothly from one map to the next, as far as you choose, and cliffs and shores are made to fit,
  - between and around the maps the ground is flat and has the first tile of the new map's tileset, such as Dirt. Short slopes and ramps lead
    there from the maps' edges,
  - doodads and destructibles come along, with the maps' own types, models and textures. Two maps can have different ones by the same id or name,
  - you are asked whether the maps' imported files come along, and told how many they are. Without them, the doodads that need them are left
    out. Files are found in protected maps too,
  - gates, walls and bridges of a map that is turned or mirrored become those that lie the new way, such as "Gate (Vertical)" for "Gate (Horizontal)",
  - the maps that it is made of stay as they are. Their units, regions, triggers and settings do not come along,
  - the open map keeps all that is on it, in its place, but for the doodads that another map is laid over. One undo takes the others away again.
- **Campaign Editor**: Campaign is always in the top bar, last of the editors. A campaign (`.w3n`) stays open while you edit its maps, so you can
  go back and forth between the two, each with its own undo. With none open, New Campaign and Open Campaign are there:
  - the buttons of the campaign screen in a list, as the players see them, with chapter, title and map. They can be dragged into another order,
  - maps are added, replaced, exported, renamed, moved and taken out,
  - a map of the campaign opens with a double click, and a save puts it back into the campaign,
  - the campaign's own objects and imported files, in the same editors as a map's. Its maps have them too: a map's Object Editor
    has them in a folder of their own, and a value that is changed there counts in that map alone,
  - **Campaign Settings**, in the File menu where a map has Map Settings: name, difficulty, author, description and picture, the campaign screen with its background,
    cursor, sound and fog, and the Gameplay Constants and Game Interface that all its maps have,
  - a copy of such a map, and a test run, have the campaign's objects and files with them.
- **Close Map** and **Close Campaign**, in the File menu.
- **FPS counter**, in the View menu, shows over the map how many frames a second it is drawn.
- **Map Settings**, in the File menu (Ctrl+.), with everything that World Editor's Scenario menu sets. They are a tab of the Settings window,
  beside Preferences, with a menu at its left:
  - the map's name, suggested players, description and author,
  - its options, fog, camera zoom, water, weather, light and sound environment, graphics modes and data set,
  - the loading screen with its texts, and the prologue screen of a map that has one,
  - the players, with their names, races, controllers and fixed start locations; the forces with what each shares; and whom each
    player is to start near or far from,
  - the units, items, abilities and upgrades that each player can have. A whole folder, or all the rows you choose, can be set in one click,
    and an upgrade level by level,
  - the map's size and its tileset, which had a window each,
  - the script language. A save writes the script again in the other language, as long as the map has no custom script of its own.
- **Gameplay Constants**: all 233 of World Editor's, such as the experience heroes need, the damage tables, upkeep and the day's length.
- **Game Interface**: all 876 of World Editor's texts, icons, pictures, models, sounds and music.
- **Post processing**: all 32 values of World Editor's dialog.
- All settings have a filter, "Changed only", favourites, copy and paste, undo, and a way back to the standard value, as the fields of the
  Object Editor do. Icons, pictures, models and music are picked from the game's and the map's own.

### Changed

- Maps are drawn faster in Reforged and Definitive Edition, and look the same: large ones about twice as fast once much of them shows, and
  ones with thick forests up to half again as fast.
- Preferences is a tab of the Settings window. It has a menu at its left in place of tabs, and stays the same size whichever part shows.
- The Map menu is the Tools menu, with Find and Replace, Cliff Levels and Heights, and Update Minimap. The item tables and random groups are
  in the contents of the Terrain Editor, where they were too.
- Buildings can be turned again, and placed with the facing you choose. The ground they take up stays the same, as in the game.
- With the variable `MOONWELL_EDITOR_HOME`, which names another folder for the settings, the log of errors is in that folder too, in `log`.

### Fixed

- Things pasted together with their ground stand where the new ground allows it, and the preview shows so: a farm pasted with grass onto bricks is no longer left out, and a unit no longer lands on a cliff or in deep water that was there already.
- A save of a map folder leaves a file alone whose name is that of another with `.writing` behind it, such as `foo.blp.writing`.
- A map folder with a link back to a folder that it is in, such as a junction to the map itself, can be saved as another map, and a folder with one can be imported. That failed, or went on without an end.
- Triggers go into a Lua script right where its `config` function comes before them: with a trigger that waits for a variable, the save broke the script.
- What you type in the box of an icon or a model after going there with Tab takes the place of its path, and is no longer added after it.
- "Chance to Miss" of Curse shows the value that the map has, and can be changed, reset and undone.
- Units and items on a bridge stay when the ground under it is raised, lowered or painted, and when a piece of the map is pasted with its bridge.
- A double click on the × of something in a list takes out that one alone, and no longer the next one too.
- When a save was cut off, as by a crash, the editor says so when you open the map, and where the files are that it left.
- A map that opens just as the graphics card stops is drawn once the card is back, and no longer stays at "Drawing the map…".
- A map with triggers or code nested very deeply no longer closes the editor.
- A map opens and saves at once whose strings file or script has texts without an end, or thousands of empty lines. It took minutes.
- A map with huge pictures no longer takes all the memory: pictures of more than 4096 by 4096 pixels are not shown.
- A file in a map that unpacks to more than 256 MB is named as damaged and left as it is, so that it cannot use up the computer's memory.
- A map with a start location on a bridge, or too near one for a town, no longer counts as a melee map after a save, as in World Editor.
- Units and items placed in a map with Frozen Throne data that stopped being a melee map are in the game.
- A map can be saved when a file of the game cannot be read, as after an update of the game beside the editor.
- A save is no longer told as failed when another program, such as a virus scanner, opens the map right after it.
- The model of a map's own light is no longer lost after undo, save, redo and save.
- Two triggers whose names are the same in the script, such as "Kill it" and "Kill_it", no longer break the map's script: it stays as it was, and the save names both.
- A line break in the name of a trigger, a script or a random group no longer breaks the map's script.
- Maps open that did not, or only in part: with a broken number in the random groups, with a start location of a player that does not exist, with two item tables of one number, and with a unit or doodad whose type id begins with a letter such as ä.
- Typed lines such as "show boss", "stop boss" and "set game time 12" are read as what they say.
- An object that names its model or icon without an extension finds it also when the file gets a new name with a dot in it.
- Replacing many imported files at once is faster.
- Doodads can be placed on a bridge over blighted ground.
- Caves in cliffs stay open when something beside them is edited. Units could not go in there any more.
- What you choose while the editor still deletes an object, draws a region or makes a camera stays chosen.
- A model is no longer black when its DDS texture has fewer images than it says.
- The map no longer stands still for a unit with a huge selection scale, a model whose animation lasts for days, or hundreds of missing models.
- Looking through a camera with a distance of 0 shows what it sees.
- Preferences and the console open by their keys also on a keyboard with other letters there, such as a Russian one.
- A setting put back to its default stays so when another program saves the file at that moment.
- Half a letter in a settings file no longer keeps the editor from starting.
- A very long paste in one shell no longer holds up the others, nor closing a tab or the window.
- The game's data loads again when the editor's own copy of it on the computer is damaged. It failed at every start.
- When the graphics card was lost and the map is drawn without it, which is slow, the editor says so.
- A map folder can be saved after you give it a light of its own where the old one had a name that Windows cannot have.
- An object that a map has twice is back at its standard values after one reset.
- Ground added to a map beside blight has blight in the game too.
- New units, doodads and regions get numbers that the script can use in a map where one has the highest number there is.
- A comment with an unusual line end in the settings file no longer makes the editor ignore the file.
- What is dragged into a tooltip from a web page leaves nothing of that page in it.

## 0.4.2 (2026-12-31)

### Fixed

- Maps show in Reforged and Definitive Edition also with an older WebView2, such as version 131, where the graphics stopped each time.
- Cliffs show the textures that a map has for them as `ReplaceableTextures\Cliff\Cliff0.blp` and `Cliff1.blp`, in every graphics mode. In Reforged and Definitive Edition its `Cliff0_diffuse` and `Cliff1_diffuse` there come first.
- Two regions or two cameras whose names become one name in the script, such as "Spawn 1" and "Spawn_1", no longer break the map's script.
- A new text for an object leaves a sound's dialogue and its speaker as they are, also when they shared that text.
- A point can be added to a light's direction also where a point beside it has a direction of only zeros.
- A save no longer puts an entry without a name in the map's list of imports for a light that has no file.

## 0.4.1 (2026-12-31)

### Added

- A region can have the four rains with a splash, "Ashenvale Rain (Heavy, Splash)" and the like.

### Changed

- In the Trigger Editor, the event's own name for the triggering unit, such as "Dying unit" or "Attacked unit", is listed under "From this trigger" and no longer among the functions. A value made of it, such as "Unit-type of (Dying unit)", is found by typing its name.
- The files of the browser that shows the editor are in `%LOCALAPPDATA%\MoonwellEditor\app\Browser`. The folder `WebView2` beside it is of 0.4.0 and before, and can be deleted once you no longer use those.

### Fixed

- In the Trigger Editor, `Tab` and `Shift+Tab` go to every value of a line, also to those inside another: from "Unit-type of (Triggering unit)" to "Triggering unit", and then to the next. `Enter` still takes a value with all that is in it.
- A map that has one of those rains, in a region or everywhere, is read whole: its regions could not be edited.
- Player 24's start location has World Editor's colour on the minimap.
- The map no longer stays white, with a small sad face, when the graphics card stops. It comes back by itself, and shows in Classic when Reforged or Definitive Edition stop the card twice within two minutes.

## 0.4.0 (2026-12-30)

About 200 fixes since 0.3.1, and these changes:

### Added

- Imported files can have names in any language, such as `Färg.txt` or `英雄.mdx`, in a map saved as an archive. World Editor (3.0.1) stores such files so that neither it nor the game finds them again. The editor still finds them, and its next save puts them right.
- Maps with damaged files, a damaged list of files, odd names in that list or checksums can be opened. A save leaves a damaged file as it is, and the editor says which ones they are.
- TGA textures in a map are drawn.
- Lines typed in the Trigger Editor are understood in many more wordings, such as "unpause boss", "set wave to 5" or "boss is not dead". Comparisons can be typed with their signs, and a line can begin with a value.
- Tooltips show more of the numbers that they name: casting times, durations, what an upgrade gives, the second attack, and values of an ability that have no field of their own.

### Changed

- Turning the view to the side with `Alt` and a drag, or with `4` and `6` on the number pad, goes the other way round, as in Blender.
- With the right button held the camera flies up with `Space` and down with `C`, no longer with `E` and `Q`.
- Hotkeys work while the right button is held, such as those of the tools. Only the keys that fly the camera are the flight's.
- Select and Move have a button each in the Terrain Editor's toolbar again. `Q` still goes from one to the other.
- Things are placed, moved and pasted only where World Editor puts them, by the map's pathing. Units and items stay off cliffs, deep water and other ground that nothing walks on, ships stay in the water, and most buildings stand only where one can build. Trees and doodads go on cliffs and into water as their type allows.
- A brush that turns the ground into a cliff, water, the map's boundary or a tile that nothing is built on takes the things off the map that cannot stand there, as in World Editor, and so does pasting ground. They show red until you let go of the button, and one undo brings back both.
- No building is placed outside the playable area, as in World Editor.
- Undead buildings have blight around them once they are placed, pasted or moved, as in World Editor. One undo takes back both.
- The blight brush leaves out what World Editor's does: water, the ground beside cliffs, and tiles that nothing is built on. A cliff drawn on blight clears it only beside the cliff.
- Items take up room, as in World Editor: none is placed in a unit, a building, a tree or another item.
- Buildings have no facing to set and are not turned, as in World Editor. Only an ancient that was placed uprooted is.
- With a type in hand to place, a click on something that is there does not choose it: the type still shows, red where it has no room.
- A look through a camera leans with the camera's roll, as in World Editor.
- Water is refused on ground that is too low to show it.
- A save as an archive or a folder says what the map would lose by it, such as files with one name for several languages.
- A map saved under a name without an extension gets the one that fits its format, `.w3m` or `.w3x`. The editor says when another extension changes the data version.
- "New Availability" of an upgrade's effect is chosen from a list, no longer typed as a number.

### Fixed

#### Maps and saving

- The open map and its changes stay when its folder is moved or gone, and when the game folder is chosen again.
- A Reign of Chaos map keeps its data version when it is played or saved as another map.
- What is placed, and the game's own sounds, are written into the scripts of maps from older World Editors as those wrote them.
- Your own JASS that the game would refuse, such as a call of a function that is nowhere, is left out of the map's script.
- Where an object has two values for one field the last one counts, as in World Editor.
- Playing a map deletes only the editor's own copies of played maps, and none that you have opened or saved.
- Playing a map folder with a dot in its name keeps the whole name.
- One damaged sound or light no longer takes the others with it, out of the editor or out of the script.
- Sounds, lights and imports that another program held for a moment show once they can be read, and a save does not lose them.
- Maps can be saved that list files with nothing in them, as protected maps do, that have files of no known name, or that have a custom script file with a damaged length.
- A map that the editor is started with opens also when a dialog is open just then.
- An edit made while the editor saves and closes is asked about too.
- A save from another page no longer waits up to five seconds for the map to be drawn.
- Dialogue sounds in a Lua map get the right minus sign in the script in every language of Windows.
- `%%` in the custom script of a map is written as `%`, as in World Editor.

#### Terrain Editor

- What is pasted or turned together keeps its places, its cliffs and the water around it. It shows where it will stand, also beside a building or a bridge.
- What is pasted into another map no longer joins a World Editor group of that map.
- `Ctrl` and the wheel turn a paste once for each notch, and the right way, also with a touchpad.
- After a delete in the list of the map's contents the arrow keys go on from there. `Down` no longer chooses all things of the first type, which a second `Delete` then took off the map.
- The ground under a doodad is blocked anew when its type gets another pathing texture.
- Things with very large pathing textures of your own are not placed in each other.
- Doodads and destructibles that are free to turn are placed with the facing you choose.
- Blight is also laid under a doodad that blocks everything.
- A tree outside the playable area gets World Editor's mark back once it no longer drops items.
- The minimap is made anew when a placed type is reset.
- `Ctrl` and a click on a doodad or tree with Place keeps the player for new units.
- Shadows are drawn for all of a map and from high up, and regions, the grid and other marks show over water.
- Foam follows a shore that was changed.
- Custom models show textures that have accented, Cyrillic or Chinese letters in their names.
- Flying low outside the camera bounds no longer cuts a hole in the ground.
- Particles, fades and stepped animations of models play as their files have them.
- Animations no longer jump back now and then where a model's parts go round at speeds of their own, as the Arcane Sanctum's rings do.
- A click picks what is in front, also through see-through parts, and the upper one of two regions of the same size.
- Regions and cameras stay on the map, and a slip of the mouse in a click moves nothing.
- A camera made from the view has the right height also where the ground was just changed.
- Going back to an older view of the map shows that view, and the cross on a trigger's point always shows.
- A half-made item set or ability of a chosen unit can be given up without changing the others, and stays while another value is set.
- Quick changes of item tables, random groups and lights all count.
- Units and destructibles that are chosen together have a "Life %" each that says whose it is.
- A light keeps its direction when its height goes to 90, and the sun no longer passes under the ground between two points.
- Turning on a light of the map's own keeps the light as it was, also in a map without readable info.
- A light from an `.mdx` file that is changed is saved as an `.mdl` file, and the file of a light that is undone goes too.
- The color picker of the grid closes without an error.
- Animations and waves stay smooth when the editor is open for days.

#### Object Editor

- What is typed while another object loads goes to the object that it was typed for.
- A new object that has the id of a deleted one shows its own values.
- Texts of the game that only name another text, such as attack types, are shown in full.
- `<`, `>` and commas in a tooltip's text are no longer taken for a placeholder.
- The tooltip of a custom ability shows the numbers of the original where its text names that one, as in the game.
- What is typed at the start of a line in a colored tooltip keeps the color.
- A model picked for a tree or doodad with variations is for all of them.
- A damage or bounty range that is typed twice in a row is the last one typed.
- A new unit gets an id with the first letter of its base, such as `o` for an Orc unit.
- Fields that list several models take no file with a comma in its name, which would be read as two.
- Texts are there at all levels that an object has in another data set.
- Editing objects is fast in maps with tens of thousands of texts.

#### Trigger Editor and Script Editor

- What is typed in a line or a box stays through a save, and the cursor with it. A line that is taken during a save no longer brings its trigger back.
- A click on another value opens it, and a click into the comment or the filter keeps the cursor there.
- What is typed right after `Enter` or `Tab` goes into the box that opens next.
- `Enter` takes what a line says now. On a line that you are changing it keeps the function, if nothing else is typed.
- The keys go on working in the lines after an undo or a delete, and `Delete` goes on with the next line and not with the whole trigger.
- Texts keep their own parentheses, and a text can be only spaces.
- The arrow keys turn the dial of a direction as often as they are pressed, and the box for an order opens once.
- Two quick clicks on the arrow of a category leave the open trigger where it is, and a held key switches a trigger once.
- Quick clicks and renames count as they were made, also while the editor is still busy with the one before. A double click on New Variable makes two.
- A variable can be changed whose name differs from another's only in capitals.
- An action is pasted with the path that its imported file has now.
- New triggers are made at once in maps that have many.
- Your own function or comment that is gone no longer keeps the triggers out of the script. Nor does a function in a comment, a text over several lines, a JASS function called like a variable, or the operator `%`.
- The note about a variable that your own Lua changes also comes where its name stands right behind `..`.
- The triggers of a map open also when the file with their layout is damaged.
- The Script Editor no longer shows the last script while the next one loads, keeps what is typed right after the map is saved as another one, and indents after a `constant function`.

#### Lines typed in the Trigger Editor

- The plain function comes before a longer one, and a whole title before all others: "hide boss" hides the boss, and "destroy quest" destroys a quest.
- Numbers such as `.5`, `1.5s` and `10,000` and points with decimals are read as they are typed, and one that is too large no longer spoils the line.
- Comments, custom scripts and messages keep all of their words.
- `hero[1]` keeps its index, "this trigger" is the trigger, and the right unit gets the order, does the damage or sees the text.
- A variable is known by its whole name, also when another one starts with the same word or is called like a word of the line.
- What is typed on a condition changes its right side, such as "greater than 10".

#### Sound Editor, Files and AI Editor

- Older maps play the game's music, which they name by its former `.mp3` files.
- An imported file that is moved is kept until a save has it in its new place.
- Undoing an import never deletes a file that another program put in its place, and such a file is noticed also after Play.
- Exporting several files goes on after one that cannot be read.
- Of two files with one name in the same drop the second is left out, and the editor says so.
- Icons, textures and models show anew when files come into the map's folder or leave it.
- The Files page says only of what really loses its file that it does, counts files that kept triggers use, and stays where it is scrolled to.
- A sound stays chosen when it is renamed and the filter hides its new name, and Rename works for the one that shows.
- A sound of the game's whose replaced file is moved counts as the map's own.
- Files that another program puts into a map's folder, or takes out of it, are kept apart from your own imports.
- An AI keeps its targets with another race, and its attacks with a custom one.
- A new attack group or condition of an AI no longer takes over waves or lines that named one that is gone.
- Setting a value in a condition of an AI leaves the box open, and an undo leaves the line chosen.
- Save a Copy, Export Script and Remove from Map work right after a new path was typed for an AI.
- The arrow keys go on past a script in the list of the AI Editor.
- Closing an AI and changing its race ask nothing when confirmations are off.

#### Settings, themes and hotkeys

- Two open editors, or another program that writes the settings, no longer undo each other's changes. A change made while another program holds the file is written once it lets go.
- The game folder you chose counts also when the settings could not be read at the start, and Preferences no longer says that the defaults are in use then.
- The default theme or the shell that runs can be picked in place of a value that is none.
- A settings folder named with a backslash at its end is watched like any other.
- A settings file that is a link stays one, and one in an old encoding is read right.
- Text and buttons can be read in every theme that comes with the editor, and the terminal's cursor can be seen.
- Long lines in the terminal are copied as one on Windows 10.
- `Ctrl+Z` in a box takes back what was typed there first, and then goes on with the changes of the map. In a dialog it changes nothing on the page behind.
- A value that is set back right after a change is kept, and a number box that is emptied is not marked as wrong.
- Back and forward pass over what was deleted, and go to the right page after a reload. `Alt` and the arrows work from a toolbar too.
- The command palette runs the command that fits best, and takes a letter that is its own hotkey.
- A key pressed in a question no longer becomes a hotkey.
- `F11` brings back every panel that it hid.
- Arrow keys and `Tab` stay in the toolbar, grid or dialog that they are used in.
- The scroll bar of Preferences and other dialogs starts under the title bar and no longer runs beside it.

## 0.3.1 (2026-12-29)

### Removed

- Saves no longer keep backups beside the map. The `.backup` folders that 0.3.0 made are left alone and can be deleted.

## 0.3.0 (2026-12-29)

The first beta of the editor as it was written anew. It opens maps as `.w3x` and `.w3m` files and as folders, and has a Terrain Editor, Object Editor, Trigger Editor, Script Editor, Sound Editor, Files and an AI Editor, and a terminal, themes and hotkeys. 0.3.1 took its place the same day.

## 0.2.2 and before

The editor before it was rewritten. Its code is in this repository's [history](https://github.com/wc3-dev/moonwell-editor/tree/v0.2.2).
