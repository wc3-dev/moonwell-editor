import { tick } from "svelte";
import { type Command, type Shell, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { Layers } from "../mapView/index.ts";
import {
  kindsSwitched,
  navalSwitched,
  nextGrid,
  nextPathing,
  nextTerrain,
  type Switch,
  switched,
} from "./layers.ts";
import { objectOf } from "./menu.ts";
import type { TableKind } from "./tables.svelte.ts";
import type { TerrainDialog, TerrainEditor } from "./terrain.svelte.ts";

/** What changes the whole map: the Map menu, on every page. The dialogs are over the map, on the page of that id. */
export function mapCommands(editor: TerrainEditor, shell: Shell, pageId: string): Command[] {
  const ready = () => shell.map !== null;
  const showMap = async () => {
    shell.show(pageId);
    await tick();
  };
  const lists = (id: string, name: string, kind: TableKind): Command => ({
    id,
    name,
    keys: [],
    menu: "map.2",
    ready,
    run: async () => {
      await showMap();
      editor.showTables(kind);
    },
  });
  const opens = (id: string, name: string, dialog: TerrainDialog): Command => ({
    id,
    name,
    keys: [],
    menu: "map.1",
    ready,
    run: async () => {
      await showMap();
      editor.dialog = dialog;
    },
  });
  return [
    opens("mapBounds", t("terrain.menu.bounds"), "bounds"),
    opens("mapTileset", t("terrain.menu.tileset"), "tileset"),
    opens("findReplace", t("terrain.menu.findReplace"), "findReplace"),
    opens("mapHeights", t("terrain.menu.heights"), "heights"),
    lists("itemTables", t("terrain.tables.items"), "itemTable"),
    lists("randomGroups", t("terrain.tables.groups"), "randomGroup"),
    {
      id: "makeMinimap",
      name: t("terrain.menu.minimap"),
      keys: [],
      menu: "map.3",
      ready,
      run: async () => {
        await showMap();
        await editor.drawn.caughtUp();
        await editor.gameMinimap.make();
      },
    },
  ];
}

/** The page's commands. */
export function commandsOf(editor: TerrainEditor, shell: Shell, lists: ObjectLists): Command[] {
  return [
    ...thingCommands(editor, shell, lists),
    ...brushCommands(editor),
    ...layerCommands(editor),
    ...sightCommands(editor),
  ];
}

/** What is done with the things on the map, and the tools for them and for the ground. */
function thingCommands(editor: TerrainEditor, shell: Shell, lists: ObjectLists): Command[] {
  return [
    ...clipCommands(editor),
    ...turnCommands(editor),
    ...typeCommands(editor, shell, lists),
    ...toolCommands(editor),
    ...choiceCommands(editor),
    ...doodadCommands(editor),
  ];
}

/** Whether something is chosen that has values: a thing, a region, a camera, a table or a point of a light. */
const hasValues = ({ chosen, light, tables }: TerrainEditor): boolean =>
  chosen.numbers.length > 0 || chosen.mark !== null || tables.areChosen || light.chosen !== null;

function clipCommands(editor: TerrainEditor): Command[] {
  const { chosen, things } = editor;
  return [
    {
      id: "copy",
      menu: "edit.3",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: () => things.canCopy,
      boxHasIt: true,
      panelHasIt: true,
      run: things.copy,
    },
    {
      id: "paste",
      menu: "edit.3",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      boxHasIt: true,
      panelHasIt: true,
      run: things.paste,
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: () => hasValues(editor),
      boxHasIt: true,
      panelHasIt: true,
      run: editor.remove,
    },
    {
      id: "cutThings",
      menu: "edit.3",
      name: t("command.cutThings"),
      keys: ["Ctrl+X"],
      ready: () => chosen.numbers.length > 0,
      boxHasIt: true,
      panelHasIt: true,
      run: things.cut,
    },
  ];
}

/** Turning and mirroring what is chosen, or what is about to be pasted. */
function turnCommands({ chosen, clip, things }: TerrainEditor): Command[] {
  const turn = (id: string, name: string, keys: string[], run: () => unknown): Command => ({
    id,
    menu: "edit.4",
    name,
    keys,
    ready: () => chosen.numbers.length > 0 || clip.pasting,
    run,
  });
  return [
    // On some keyboards / is typed with Shift.
    turn("turnThing", t("command.turnThing"), ["/", "Shift+/"], things.turn),
    // The next five are on the number pad in World Editor.
    turn("turnThingBack", t("command.turnThingBack"), ["*", "Shift+*"], things.turnBack),
    turn("quarterLeft", t("command.quarterLeft"), ["Ctrl+/"], () => things.arrange("left")),
    turn("quarterRight", t("command.quarterRight"), ["Ctrl+*"], () => things.arrange("right")),
    turn("mirrorLeftRight", t("command.mirrorLeftRight"), ["Ctrl+-"], () =>
      things.arrange("mirrorX"),
    ),
    turn("mirrorUpDown", t("command.mirrorUpDown"), ["Ctrl++"], () => things.arrange("mirrorY")),
  ];
}

/** What goes by the type of the thing chosen. */
function typeCommands(editor: TerrainEditor, shell: Shell, lists: ObjectLists): Command[] {
  const { chosen, things } = editor;
  const object = () => {
    const [thing] = chosen.things;
    const kind = thing && shell.showObject && objectOf(thing, lists);
    return kind ? { kind, id: thing.typeId } : null;
  };
  return [
    {
      id: "placeMore",
      menu: "edit.6",
      name: t("command.placeMore"),
      keys: ["Ctrl+P"],
      ready: () => chosen.numbers.length > 0,
      run: () => chosen.things[0] && things.placeMore(chosen.things[0]),
    },
    {
      id: "showThingObject",
      menu: "edit.6",
      name: t("command.showThingObject"),
      keys: ["Ctrl+F1"],
      ready: () => object() !== null,
      run: () => {
        const shows = object();
        if (shows) shell.showObject?.(shows.kind, shows.id);
      },
    },
  ];
}

/** Taking tools in hand. The letters are those that World Editor has for its palettes. */
function toolCommands(editor: TerrainEditor): Command[] {
  const takes = (id: string, name: string, key: string, run: () => void): Command => ({
    id,
    name,
    keys: [key],
    run,
  });
  return [
    {
      id: "selectThings",
      name: t("command.selectThings"),
      keys: ["Space"],
      ready: () => editor.tools.group !== "select",
      run: () => editor.use("select"),
    },
    {
      id: "selectArea",
      name: t("command.selectArea"),
      keys: ["Shift+Space"],
      ready: () => editor.tools.group !== "selectArea",
      run: () => editor.use("selectArea"),
    },
    takes("terrainTools", t("command.terrainTools"), "T", () =>
      editor.use(editor.tools.nextBrushes),
    ),
    takes("placeDoodads", t("command.placeDoodads"), "D", () => editor.place("doodad")),
    takes("placeUnits", t("command.placeUnits"), "U", () => editor.place("unit")),
    takes("regionTools", t("command.regionTools"), "R", () => editor.use("regions")),
    takes("cameraTools", t("command.cameraTools"), "M", () => editor.use("cameras")),
    // L alone shows and hides the lighting.
    takes("lightTools", t("command.lightTools"), "Shift+L", () => editor.use("light")),
  ];
}

function choiceCommands(editor: TerrainEditor): Command[] {
  return [
    {
      id: "selectAll",
      menu: "edit.3",
      name: t("command.selectAll"),
      keys: ["Ctrl+A"],
      boxHasIt: true,
      panelHasIt: true,
      run: editor.things.chooseAll,
    },
    {
      id: "thingProperties",
      menu: "edit.6",
      name: t("command.thingProperties"),
      keys: ["Enter"],
      ready: () => hasValues(editor),
      run: editor.editValues,
    },
  ];
}

/** The height and the size of the doodads and destructables chosen. */
function doodadCommands({ chosen, things }: TerrainEditor): Command[] {
  const changes = (id: string, name: string, key: string, run: () => unknown): Command => ({
    id,
    menu: "edit.5",
    name,
    keys: [key],
    ready: () => chosen.doodads.length > 0,
    run,
  });
  return [
    changes("raiseThing", t("command.raiseThing"), "Ctrl+PageUp", things.raise),
    changes("lowerThing", t("command.lowerThing"), "Ctrl+PageDown", things.lower),
    changes("growThing", t("command.growThing"), "PageUp", things.grow),
    changes("shrinkThing", t("command.shrinkThing"), "PageDown", things.shrink),
  ];
}

/** World Editor's sizes and shapes of the brush, with its keys. */
function brushCommands({ tools }: TerrainEditor): Command[] {
  const ready = () => tools.hasBrush;
  const sizes = [1, 2, 3, 5, 8].map((size, at) => ({
    id: `brushSize${size}`,
    name: t("command.brushSize", { size }),
    keys: [`Ctrl+${at + 1}`],
    ready,
    run: () => tools.setBrush({ size }),
  }));
  return [
    ...sizes,
    {
      id: "roundBrush",
      name: t("terrain.shape.circle"),
      // On some keyboards [ and ] are typed with AltGr, which is Ctrl and Alt.
      keys: ["Ctrl+[", "Ctrl+Alt+["],
      ready,
      boxHasIt: true,
      run: () => tools.setBrush({ shape: "circle" }),
    },
    {
      id: "squareBrush",
      name: t("terrain.shape.square"),
      keys: ["Ctrl+]", "Ctrl+Alt+]"],
      ready,
      boxHasIt: true,
      run: () => tools.setBrush({ shape: "square" }),
    },
  ];
}

/** How the user looks at the map. The keys are World Editor's, but for the gizmo's: that has none. */
function sightCommands(editor: TerrainEditor): Command[] {
  const { chosen, look, lookAlong, sight, view } = editor;
  const hasThings = () => chosen.numbers.length > 0;
  return [
    { id: "frameChosen", menu: "view.6", name: t("command.frameChosen"), keys: ["F"], run: look },
    {
      id: "frameMap",
      menu: "view.6",
      name: t("command.frameMap"),
      keys: ["Home"],
      run: () => view.frameMap(),
    },
    {
      id: "gizmo",
      menu: "view.7",
      name: t("command.gizmo"),
      keys: ["Shift+G"],
      run: () => {
        sight.gizmo = !sight.gizmo;
      },
    },
    {
      id: "nextChosen",
      menu: "view.6",
      name: t("command.nextChosen"),
      // The key left of 1, or of Enter on a Swedish keyboard.
      keys: ["`", "Ö"],
      ready: hasThings,
      run: () => lookAlong(1),
    },
    {
      id: "previousChosen",
      menu: "view.6",
      name: t("command.previousChosen"),
      keys: ["Shift+~", "Shift+Ö"],
      ready: hasThings,
      run: () => lookAlong(-1),
    },
    {
      id: "snapCamera",
      menu: "view.6",
      name: t("command.snapCamera"),
      keys: ["Ctrl+Shift+C"],
      boxHasIt: true,
      run: () => view.snap(),
    },
    {
      id: "lockCamera",
      menu: "view.7",
      name: t("command.lockCamera"),
      keys: ["C"],
      run: sight.switchLock,
    },
    {
      id: "limitCamera",
      menu: "view.7",
      name: t("command.limitCamera"),
      keys: ["Ctrl+Shift+B"],
      boxHasIt: true,
      run: sight.switchLimit,
    },
    {
      id: "letterbox",
      menu: "view.7",
      name: t("command.letterbox"),
      keys: ["X"],
      run: () => {
        sight.letterbox = !sight.letterbox;
      },
    },
  ];
}

/** What the map shows, with the keys of World Editor's View menu. */
function layerCommands(editor: TerrainEditor): Command[] {
  const layer = (
    id: string,
    key: string | null,
    name: string,
    next: (now: Layers) => Layers,
  ): Command => ({
    id,
    menu: "view.5",
    name,
    keys: key ? [key] : [],
    boxHasIt: true,
    run: () => {
      editor.layers = next(editor.layers);
    },
  });
  const shows = (id: string, key: string | null, name: string, next: (now: Layers) => Layers) =>
    layer(id, key, t("command.layer", { layer: name }), next);
  const one = (id: string, key: string | null, name: string, of: Switch) =>
    shows(id, key, name, (now) => switched(now, of));
  return [
    layer("nextGrid", "G", t("command.nextGrid"), nextGrid),
    layer("nextPathing", "P", t("command.nextPathing"), nextPathing),
    shows("navalPathing", "N", t("command.layer.naval"), navalSwitched),
    layer("nextTerrain", "Ctrl+T", t("command.nextTerrain"), nextTerrain),
    // World Editor counts destructables among the doodads, and items and start locations among the units.
    shows("doodadLayer", "Ctrl+D", t("command.layer.doodads"), (now) =>
      kindsSwitched(now, "doodad", "destructable"),
    ),
    shows("unitLayer", "Ctrl+U", t("command.layer.units"), (now) =>
      kindsSwitched(now, "unit", "item", "startLocation"),
    ),
    one("regionLayer", "Ctrl+R", t("command.layer.regions"), "regions"),
    one("cameraLayer", "Ctrl+M", t("command.layer.cameras"), "cameras"),
    one("waterLayer", "W", t("command.layer.water"), "water"),
    one("shadowLayer", "S", t("command.layer.shadows"), "shadows"),
    one("lightLayer", "L", t("command.layer.lighting"), "lighting"),
    one("fogLayer", null, t("command.layer.fog"), "fog"),
    one("boundsLayer", "B", t("command.layer.bounds"), "bounds"),
  ];
}
