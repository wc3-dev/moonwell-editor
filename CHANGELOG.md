# Changelog

What changed in each version of the Moonwell Editor. The newest is first, and what is not released yet is at the top.

## Unreleased

About 200 fixes since 0.3.1. The ones you are most likely to notice:

### Added

- Imported files can have names in any language, such as `Färg.txt` or `英雄.mdx`, in a map saved as an archive. World Editor (3.0.1) stores such files so that neither it nor the game finds them again. The editor still finds them, and its next save puts them right.
- Maps with damaged files, a damaged list of files or checksums can be opened. A save leaves a damaged file as it is, and the editor says which ones they are.
- TGA textures in a map are drawn.
- Lines typed in the Trigger Editor are understood in many more wordings, such as "unpause boss", "set wave to 5" or "boss is not dead".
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
- A save as an archive or a folder says what the map would lose by it.

### Fixed

#### Maps and saving

- The open map and its changes stay when its folder is moved or gone, and when the game folder is chosen again.
- A Reign of Chaos map keeps its data version when it is played or saved as another map.
- What is placed, and the game's own sounds, are written into the scripts of maps from older World Editors as those wrote them.
- Your own JASS that the game would refuse, such as a call of a function that is nowhere, is left out of the map's script.
- Where an object has two values for one field the last one counts, as in World Editor.
- Playing a map deletes only the editor's own copies of played maps, and none that you have opened or saved.

#### Terrain Editor

- What is pasted or turned together keeps its places, its cliffs and the water around it.
- The ground under a doodad is blocked anew when its type gets another pathing texture.
- Shadows are drawn for all of a map and from high up, and regions, the grid and other marks show over water.
- Foam follows a shore that was changed.
- Particles, fades and stepped animations of models play as their files have them.
- Animations no longer jump back now and then where a model's parts go round at speeds of their own, as the Arcane Sanctum's rings do.
- A click picks what is in front, also through see-through parts.
- Regions and cameras stay on the map, and a slip of the mouse in a click moves nothing.
- Animations and waves stay smooth when the editor is open for days.

#### Object Editor

- What is typed while another object loads goes to the object that it was typed for.
- A new object that has the id of a deleted one shows its own values.
- Texts of the game that only name another text, such as attack types, are shown in full.
- `<`, `>` and commas in a tooltip's text are no longer taken for a placeholder.

#### Trigger Editor and Script Editor

- What is typed in a line or a box stays through a save, and the cursor with it.
- Quick clicks and renames count as they were made, also while the editor is still busy with the one before.
- Your own function or comment that is gone no longer keeps the triggers out of the script.
- The triggers of a map open also when the file with their layout is damaged.
- The Script Editor no longer shows the last script while the next one loads.

#### Sound Editor, Files and AI Editor

- Older maps play the game's music, which they name by its former `.mp3` files.
- An imported file that is moved is kept until a save has it in its new place.
- Files that another program puts into a map's folder, or takes out of it, are kept apart from your own imports.
- An AI keeps its targets with another race, and its attacks with a custom one.

#### Settings, themes and hotkeys

- Two open editors, or another program that writes the settings, no longer undo each other's changes.
- A settings file that is a link stays one, and one in an old encoding is read right.
- Text and buttons can be read in every theme that comes with the editor, and the terminal's cursor can be seen.
- `Ctrl+Z` in a box takes back what was typed there first, and then goes on with the changes of the map.
- Arrow keys and `Tab` stay in the toolbar, grid or dialog that they are used in.
- The scroll bar of Preferences and other dialogs starts under the title bar and no longer runs beside it.

## 0.3.1 (2026-12-29)

### Removed

- Saves no longer keep backups beside the map. The `.backup` folders that 0.3.0 made are left alone and can be deleted.

## 0.3.0 (2026-12-29)

The first beta of the editor as it was written anew. It opens maps as `.w3x` and `.w3m` files and as folders, and has a Terrain Editor, Object Editor, Trigger Editor, Script Editor, Sound Editor, Files and an AI Editor, and a terminal, themes and hotkeys. 0.3.1 took its place the same day.

## 0.2.2 and before

The editor before it was rewritten. Its code is in this repository's [history](https://github.com/wc3-dev/moonwell-editor/tree/v0.2.2).
