import MountainSnow from "@lucide/svelte/icons/mountain-snow";
import { tick } from "svelte";
import { type Command, type Fact, type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { Layers } from "../mapView/index.ts";
import TerrainContents from "./contents/TerrainContents.svelte";
import TerrainInspector from "./inspector/TerrainInspector.svelte";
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
import TerrainShelf from "./shelf/TerrainShelf.svelte";
import TerrainStage from "./TerrainStage.svelte";
import TerrainToolbar from "./TerrainToolbar.svelte";
import type { TableKind } from "./tables.svelte.ts";
import { type TerrainDialog, TerrainEditor } from "./terrain.svelte.ts";

const pageId = "showTerrain";

/** The map's terrain as a subject: the map drawn, with what stands on it, and the tools that change it. */
export function terrain(shell: Shell, lists: ObjectLists): Subject {
  const editor = new TerrainEditor(shell);
  return {
    page: {
      id: pageId,
      keys: ["F3"],
      name: t("terrain.page"),
      short: t("terrain.pageShort"),
      icon: MountainSnow,
      toolbar: view(TerrainToolbar, { editor, shell }),
      contents: view(TerrainContents, { editor, lists, shell }),
      stage: view(TerrainStage, { editor, lists, shell }),
      shelf: view(TerrainShelf, { editor, lists }),
      inspector: view(TerrainInspector, { editor, lists, shell }),
    },
    changed: ({ parts }) =>
      [
        parts.terrain?.changes && t("terrain.changed"),
        parts.light?.changes && t("terrain.light.changed"),
      ]
        .filter(Boolean)
        .join(", "),
    commands: commandsOf(editor, shell, lists),
    everywhere: mapCommands(editor, shell),
    facts: () => factsOf(editor),
    pick: editor.pointing.ask,
  };
}

/** What there is to say of the ground of the map that is drawn. */
function factsOf({ drawn }: TerrainEditor): Fact[] {
  const { scene } = drawn;
  if (!scene) return [];
  const { columns, rows } = scene;
  return [
    {
      name: t("terrain.fact.size"),
      value: t("terrain.fact.tiles", { across: columns - 1, up: rows - 1 }),
    },
    { name: t("terrain.fact.tileset"), value: scene.tilesetName },
  ];
}

/** What changes the whole map: the Map menu, on every page. The dialogs are over the map. */
function mapCommands(editor: TerrainEditor, shell: Shell): Command[] {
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
    opens("replaceTiles", t("terrain.menu.replaceTiles"), "replaceTiles"),
    opens("replaceThings", t("terrain.menu.replaceThings"), "replaceThings"),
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
        await editor.makeMinimap();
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
  const { chosen, things } = editor;
  const hasThings = () => chosen.numbers.length > 0;
  /** Whether something is chosen that has values: a thing, a region, a camera, a table or a point of a light. */
  const hasValues = () =>
    hasThings() || chosen.mark !== null || editor.tables.areChosen || editor.light.chosen !== null;
  const turns = () => hasThings() || editor.clip.pasting;
  const object = () => {
    const [thing] = chosen.things;
    const kind = thing && shell.showObject && objectOf(thing, lists);
    return kind ? { kind, id: thing.typeId } : null;
  };
  const hasDoodads = () => chosen.doodads.length > 0;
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
      ready: hasValues,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.remove,
    },
    {
      id: "cutThings",
      menu: "edit.3",
      name: t("command.cutThings"),
      keys: ["Ctrl+X"],
      ready: hasThings,
      boxHasIt: true,
      panelHasIt: true,
      run: things.cut,
    },
    {
      id: "turnThing",
      menu: "edit.4",
      name: t("command.turnThing"),
      // On some keyboards / is typed with Shift.
      keys: ["/", "Shift+/"],
      ready: turns,
      run: things.turn,
    },
    // The next five are on the number pad in World Editor.
    {
      id: "turnThingBack",
      menu: "edit.4",
      name: t("command.turnThingBack"),
      keys: ["*", "Shift+*"],
      ready: turns,
      run: things.turnBack,
    },
    {
      id: "quarterLeft",
      menu: "edit.4",
      name: t("command.quarterLeft"),
      keys: ["Ctrl+/"],
      ready: turns,
      run: () => things.arrange("left"),
    },
    {
      id: "quarterRight",
      menu: "edit.4",
      name: t("command.quarterRight"),
      keys: ["Ctrl+*"],
      ready: turns,
      run: () => things.arrange("right"),
    },
    {
      id: "mirrorLeftRight",
      menu: "edit.4",
      name: t("command.mirrorLeftRight"),
      keys: ["Ctrl+-"],
      ready: turns,
      run: () => things.arrange("mirrorX"),
    },
    {
      id: "mirrorUpDown",
      menu: "edit.4",
      name: t("command.mirrorUpDown"),
      keys: ["Ctrl++"],
      ready: turns,
      run: () => things.arrange("mirrorY"),
    },
    {
      id: "placeMore",
      menu: "edit.6",
      name: t("command.placeMore"),
      keys: ["Ctrl+P"],
      ready: hasThings,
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
    // The letters World Editor has for its palettes.
    {
      id: "terrainTools",
      name: t("command.terrainTools"),
      keys: ["T"],
      run: () => editor.use(editor.tools.nextBrushes),
    },
    {
      id: "placeDoodads",
      name: t("command.placeDoodads"),
      keys: ["D"],
      run: () => editor.place("doodad"),
    },
    {
      id: "placeUnits",
      name: t("command.placeUnits"),
      keys: ["U"],
      run: () => editor.place("unit"),
    },
    {
      id: "regionTools",
      name: t("command.regionTools"),
      keys: ["R"],
      run: () => editor.use("regions"),
    },
    {
      id: "cameraTools",
      name: t("command.cameraTools"),
      keys: ["M"],
      run: () => editor.use("cameras"),
    },
    {
      id: "lightTools",
      name: t("command.lightTools"),
      // L alone shows and hides the lighting.
      keys: ["Shift+L"],
      run: () => editor.use("light"),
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
    {
      id: "thingProperties",
      menu: "edit.6",
      name: t("command.thingProperties"),
      keys: ["Enter"],
      ready: hasValues,
      run: editor.editValues,
    },
    {
      id: "raiseThing",
      menu: "edit.5",
      name: t("command.raiseThing"),
      keys: ["Ctrl+PageUp"],
      ready: hasDoodads,
      run: things.raise,
    },
    {
      id: "lowerThing",
      menu: "edit.5",
      name: t("command.lowerThing"),
      keys: ["Ctrl+PageDown"],
      ready: hasDoodads,
      run: things.lower,
    },
    {
      id: "growThing",
      menu: "edit.5",
      name: t("command.growThing"),
      keys: ["PageUp"],
      ready: hasDoodads,
      run: things.grow,
    },
    {
      id: "shrinkThing",
      menu: "edit.5",
      name: t("command.shrinkThing"),
      keys: ["PageDown"],
      ready: hasDoodads,
      run: things.shrink,
    },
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
  const { chosen, lookAlong, sight, view } = editor;
  const hasThings = () => chosen.numbers.length > 0;
  return [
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
    key: string,
    name: string,
    next: (now: Layers) => Layers,
  ): Command => ({
    id,
    menu: "view.5",
    name,
    keys: [key],
    boxHasIt: true,
    run: () => {
      editor.layers = next(editor.layers);
    },
  });
  const shows = (id: string, key: string, name: string, next: (now: Layers) => Layers) =>
    layer(id, key, t("command.layer", { layer: name }), next);
  const one = (id: string, key: string, name: string, of: Switch) =>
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
    one("fogLayer", "F", t("command.layer.fog"), "fog"),
    one("boundsLayer", "B", t("command.layer.bounds"), "bounds"),
  ];
}
