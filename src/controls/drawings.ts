/** World Editor's small pictures, drawn anew in the theme's colours. The files in `drawings/` have the names of the game's. */
import type { Kind } from "../bridge/index.ts";
import Drawing from "./Drawing.svelte";
import camera from "./drawings/Actions-Camera.svg?raw";
import destructable from "./drawings/Actions-Destructibles.svg?raw";
import item from "./drawings/Actions-Item.svg?raw";
import playerGroup from "./drawings/Actions-PlayerGroup.svg?raw";
import scripts from "./drawings/Actions-Quest.svg?raw";
import region from "./drawings/Actions-Region.svg?raw";
import sound from "./drawings/Actions-Sound.svg?raw";
import area from "./drawings/Actions-UnitSelection.svg?raw";
import campaign from "./drawings/Editor-Campaign.svg?raw";
import triggers from "./drawings/Editor-Script.svg?raw";
import terrain from "./drawings/Editor-Terrain.svg?raw";
import ai from "./drawings/Editor-Toolbar-AIEditor.svg?raw";
import assets from "./drawings/Editor-Toolbar-ImportManager.svg?raw";
import objectManager from "./drawings/Editor-Toolbar-ObjectManager.svg?raw";
import objects from "./drawings/Editor-Unit.svg?raw";
import light from "./drawings/LightEditor-Light.svg?raw";
import ability from "./drawings/ObjectEditor-CustomAbility.svg?raw";
import buff from "./drawings/ObjectEditor-CustomBuff.svg?raw";
import doodad from "./drawings/ObjectEditor-CustomDoodad.svg?raw";
import upgrade from "./drawings/ObjectEditor-CustomUpgrade.svg?raw";
import type { Icon } from "./subject.ts";

const files = import.meta.glob<string>("./drawings/*.svg", {
  query: "?raw",
  import: "default",
  eager: true,
});

/** The name of a file without its folder and ending. The game does not tell upper and lower case apart. */
const nameOf = (path: string): string => /([^\\/]*)\.\w+$/.exec(path)?.[1]?.toLowerCase() ?? "";

const drawings = new Map(Object.entries(files).map(([path, svg]) => [nameOf(path), svg]));

/** The drawing of a picture by its path in the game; undefined for one that is not drawn. */
export const drawingOf = (path: string): string | undefined => drawings.get(nameOf(path));

/** A drawing as an icon: in the colour of the text beside it, or in its own colours. */
export function drawn(file: string, plain = true): Icon {
  // The file's line breaks would count as text of the button or the row that has the icon.
  const svg = file.replace(/>\s+/g, ">");
  return (internals, props) =>
    Drawing(internals, {
      svg,
      plain,
      get size() {
        return props.size;
      },
      get class() {
        return props.class;
      },
    });
}

/**
 * World Editor's icon of each of its editors, in the colour of the text beside it. That of the scripts is its quests', and that
 * of the sounds is the one of their functions.
 */
export const editorIcons = {
  terrain: drawn(terrain),
  triggers: drawn(triggers),
  sound: drawn(sound),
  objects: drawn(objects),
  scripts: drawn(scripts),
  campaign: drawn(campaign),
  ai: drawn(ai),
  objectManager: drawn(objectManager),
  assets: drawn(assets),
  light: drawn(light),
};

/** Its icon of each kind of object, the same way. World Editor has the ability's for a buff too, which has one of its own here. */
export const kindIcons: Record<Kind, Icon> = {
  unit: editorIcons.objects,
  item: drawn(item),
  destructable: drawn(destructable),
  doodad: drawn(doodad),
  ability: drawn(ability),
  buff: drawn(buff),
  upgrade: drawn(upgrade),
};

/** Its icons of categories of functions that stand for something else on the map's page too: a start location has the players'. */
export const mapIcons = {
  area: drawn(area),
  region: drawn(region),
  camera: drawn(camera),
  startLocation: drawn(playerGroup, false),
};
