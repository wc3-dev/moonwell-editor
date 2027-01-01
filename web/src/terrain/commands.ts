import { tick } from "svelte";
import type { Arrangement } from "../bridge/index.ts";
import { type Command, type Shell, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { Layers } from "../mapView/index.ts";
import { settings } from "../settings/index.ts";
import { kindsSwitched, type Switch, switched } from "./layers.ts";
import { objectOf } from "./menu.ts";
import type { TableKind } from "./tables.svelte.ts";
import type { TerrainDialog, TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";

/** What is done to the whole map: the Tools menu, on every page. The dialogs are over the map, on the page of that id. */
export function mapCommands(editor: TerrainEditor, shell: Shell, pageId: string): Command[] {
  const ready = () => shell.map !== null;
  const showMap = async () => {
    shell.show(pageId);
    await tick();
  };
  // In no menu (mdlsvensson, 2026-12-31): the contents of the page have them.
  const lists = (id: string, name: string, kind: TableKind): Command => ({
    id,
    name,
    keys: [],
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
    menu: "tools.1",
    ready,
    run: async () => {
      await showMap();
      editor.dialog = dialog;
    },
  });
  return [
    opens("findReplace", t("terrain.menu.findReplace"), "findReplace"),
    opens("mapHeights", t("terrain.menu.heights"), "heights"),
    lists("itemTables", t("terrain.tables.items"), "itemTable"),
    lists("randomGroups", t("terrain.tables.groups"), "randomGroup"),
    {
      id: "makeMinimap",
      name: t("terrain.menu.minimap"),
      keys: [],
      menu: "tools.2",
      ready,
      run: async () => {
        await showMap();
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
    ...standingCommands(editor),
    ...typeCommands(editor, shell, lists),
    ...toolCommands(editor),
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
      // With start locations alone it says why it copies nothing.
      ready: () => things.canCopy || chosen.numbers.length > 0,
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
    {
      id: "duplicateThings",
      menu: "edit.3",
      name: t("command.duplicateThings"),
      keys: ["Ctrl+D"],
      ready: () => things.canDuplicate,
      panelHasIt: true,
      run: things.duplicate,
    },
    {
      id: "selectAll",
      menu: "edit.3",
      name: t("command.selectAll"),
      keys: ["Ctrl+A"],
      boxHasIt: true,
      panelHasIt: true,
      run: things.chooseAll,
    },
  ];
}

/** Turning by quarters and mirroring what is chosen, or what is about to be pasted. */
function turnCommands({ chosen, clip, things }: TerrainEditor): Command[] {
  const turn = (id: string, name: string, how: Arrangement): Command => ({
    id,
    menu: "edit.4",
    name,
    keys: [],
    ready: () => chosen.numbers.length > 0 || clip.pasting,
    run: () => things.arrange(how),
  });
  return [
    turn("quarterLeft", t("command.quarterLeft"), "left"),
    turn("quarterRight", t("command.quarterRight"), "right"),
    turn("mirrorLeftRight", t("command.mirrorLeftRight"), "mirrorX"),
    turn("mirrorUpDown", t("command.mirrorUpDown"), "mirrorY"),
  ];
}

/** Whether things stand in others and on the ground, and hiding them for a while. */
function standingCommands(editor: TerrainEditor): Command[] {
  const { chosen, things } = editor;
  const hides = (id: string, name: string, key: string, run: () => void): Command => ({
    id,
    menu: "view.6",
    name,
    keys: [key],
    ready: () => chosen.numbers.length > 0,
    run,
  });
  return [
    {
      id: "overlap",
      menu: "edit.4",
      name: t("command.overlap"),
      keys: ["O"],
      once: true,
      run: things.switchOverlap,
    },
    {
      id: "dropToGround",
      menu: "edit.4",
      name: t("command.dropToGround"),
      keys: ["End"],
      ready: () => chosen.doodads.length > 0,
      run: things.drop,
    },
    hides("hideThings", t("command.hideThings"), "H", things.hide),
    hides("hideOthers", t("command.hideOthers"), "Alt+H", things.hideOthers),
    {
      id: "showHiddenThings",
      menu: "view.6",
      name: t("command.showHiddenThings"),
      keys: ["Shift+H"],
      ready: () => editor.hidden.size > 0,
      run: things.showHidden,
    },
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
      keys: [],
      ready: () => chosen.numbers.length > 0,
      run: () => chosen.things[0] && things.placeMore(chosen.things[0]),
    },
    {
      id: "showThingObject",
      menu: "edit.6",
      name: t("command.showThingObject"),
      keys: ["F12"],
      ready: () => object() !== null,
      run: () => {
        const shows = object();
        if (shows) shell.showObject?.(shows.kind, shows.id);
      },
    },
  ];
}

/**
 * Taking tools in hand. Those that choose are on the letters by the left hand, and the rest on the digits, in the order of the
 * toolbar. One key has Select and Move, as W is for the flight alone: it is often down before the right button is (mdlsvensson,
 * 2026-12-28).
 */
function toolCommands(editor: TerrainEditor): Command[] {
  const { tools, use } = editor;
  const takes = (
    id: string,
    name: string,
    key: string | null,
    group: () => ToolGroup,
  ): Command => ({
    id,
    name,
    keys: key === null ? [] : [key],
    ready: () => tools.group !== group(),
    run: () => use(group()),
  });
  return [
    {
      id: "selectThings",
      name: t("command.selectThings"),
      keys: ["Q"],
      once: true,
      run: () => use(tools.group === "select" ? "move" : "select"),
    },
    takes("moveThings", t("command.moveThings"), null, () => "move"),
    takes("rotateThings", t("command.rotateThings"), "E", () => "rotate"),
    takes("scaleThings", t("command.scaleThings"), "R", () => "scale"),
    takes("selectArea", t("command.selectArea"), "T", () => "selectArea"),
    takes("terrainTools", t("command.terrainTools"), "B", () => tools.lastBrushes),
    takes("groundTools", t("command.groundTools"), "1", () => "ground"),
    takes("cliffTools", t("command.cliffTools"), "2", () => "cliffs"),
    takes("waterTools", t("command.waterTools"), "3", () => "water"),
    takes("placeThings", t("command.placeThings"), "4", () => "place"),
    takes("regionTools", t("command.regionTools"), "5", () => "regions"),
    takes("cameraTools", t("command.cameraTools"), "6", () => "cameras"),
    takes("lightTools", t("command.lightTools"), "7", () => "light"),
  ];
}

/** The size of the brush, on the keys that most editors have for it, and how strong it is. */
function brushCommands({ strengthen, tools }: TerrainEditor): Command[] {
  const sizes = (id: string, name: string, key: string, by: number): Command => ({
    id,
    name,
    keys: [key],
    ready: () => tools.hasBrush,
    run: () => tools.growBrush(by),
  });
  const strengths = (id: string, name: string, key: string, by: number): Command => ({
    id,
    name,
    keys: [key],
    ready: () => tools.hasStrength,
    run: () => strengthen(by),
  });
  return [
    sizes("brushSmaller", t("command.brushSmaller"), "[", -1),
    sizes("brushLarger", t("command.brushLarger"), "]", 1),
    strengths("brushWeaker", t("command.brushWeaker"), "Shift+[", -1),
    strengths("brushStronger", t("command.brushStronger"), "Shift+]", 1),
  ];
}

/** How the user looks at the map. */
function sightCommands({
  filterContents,
  look,
  lookAtAll,
  sight,
  snapCamera,
}: TerrainEditor): Command[] {
  return [
    {
      id: "filterContents",
      menu: "view.3",
      name: t("command.filterContents"),
      keys: ["Ctrl+F"],
      run: filterContents,
    },
    { id: "frameChosen", menu: "view.6", name: t("command.frameChosen"), keys: ["F"], run: look },
    {
      id: "frameMap",
      menu: "view.6",
      name: t("command.frameMap"),
      keys: ["Home"],
      run: lookAtAll,
    },
    {
      id: "snapCamera",
      menu: "view.6",
      name: t("command.snapCamera"),
      keys: ["0", "Numpad0"],
      run: snapCamera,
    },
    {
      id: "limitCamera",
      menu: "view.7",
      name: t("command.limitCamera"),
      keys: [],
      once: true,
      run: () => {
        sight.limited = !sight.limited;
      },
    },
    {
      id: "lockCamera",
      menu: "view.7",
      name: t("command.lockCamera"),
      keys: [],
      once: true,
      run: () => {
        sight.locked = !sight.locked;
      },
    },
    {
      id: "letterbox",
      menu: "view.7",
      name: t("command.letterbox"),
      keys: [],
      once: true,
      run: () => {
        sight.letterbox = !sight.letterbox;
      },
    },
    {
      id: "fpsCounter",
      menu: "view.7",
      name: t("command.fpsCounter"),
      keys: [],
      once: true,
      run: () => {
        settings.fpsCounter = !settings.fpsCounter;
      },
    },
  ];
}

/** What the map shows. The grid and the pathing have keys, and the rest is in the menu alone. */
function layerCommands(editor: TerrainEditor): Command[] {
  const layer = (id: string, keys: string[], name: string, run: () => void): Command => ({
    id,
    menu: "view.5",
    name,
    keys,
    once: true,
    run,
  });
  const shows = (id: string, name: string, next: (now: Layers) => Layers) =>
    layer(id, [], t("command.layer", { layer: name }), () => {
      editor.layers = next(editor.layers);
    });
  const one = (id: string, name: string, of: Switch) => shows(id, name, (now) => switched(now, of));
  return [
    layer("nextGrid", ["G"], t("command.nextGrid"), () => editor.switchLast("grid")),
    layer("nextPathing", ["P"], t("command.nextPathing"), () => editor.switchLast("pathing")),
    // World Editor counts destructables among the doodads, and items and start locations among the units.
    shows("doodadLayer", t("command.layer.doodads"), (now) =>
      kindsSwitched(now, "doodad", "destructable"),
    ),
    shows("unitLayer", t("command.layer.units"), (now) =>
      kindsSwitched(now, "unit", "item", "startLocation"),
    ),
    one("regionLayer", t("command.layer.regions"), "regions"),
    one("cameraLayer", t("command.layer.cameras"), "cameras"),
    one("waterLayer", t("command.layer.water"), "water"),
    one("shadowLayer", t("command.layer.shadows"), "shadows"),
    one("lightLayer", t("command.layer.lighting"), "lighting"),
    one("fogLayer", t("command.layer.fog"), "fog"),
    one("boundsLayer", t("command.layer.bounds"), "bounds"),
  ];
}
