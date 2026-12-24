import MountainSnow from "@lucide/svelte/icons/mountain-snow";
import { type Command, type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { nextGrid, nextPathing } from "./layers.ts";
import TerrainPage from "./TerrainPage.svelte";
import ToolsBar from "./ToolsBar.svelte";
import { TerrainEditor } from "./terrain.svelte.ts";

/** The map's terrain as a subject: the map drawn, with what stands on it, and the tools that change it. */
export function terrain(shell: Shell, lists: ObjectLists): Subject {
  const editor = new TerrainEditor(shell);
  return {
    page: {
      id: "showTerrain",
      keys: ["F3"],
      name: t("terrain.page"),
      icon: MountainSnow,
      view: view(TerrainPage, { editor, lists, shell }),
      tools: view(ToolsBar, { editor, shell }),
    },
    changed: ({ parts }) => (parts.terrain?.changes ? t("terrain.changed") : ""),
    commands: commandsOf(editor),
    pick: editor.pointing.ask,
  };
}

function commandsOf(editor: TerrainEditor): Command[] {
  const { chosen, things } = editor;
  const hasThings = () => chosen.numbers.length > 0;
  const hasDoodads = () => chosen.doodads.length > 0;
  return [
    {
      id: "copy",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: () => things.canCopy,
      boxHasIt: true,
      panelHasIt: true,
      run: things.copy,
    },
    {
      id: "paste",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      boxHasIt: true,
      panelHasIt: true,
      run: things.paste,
    },
    {
      id: "deleteObject",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: () => hasThings() || chosen.mark !== null,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.remove,
    },
    {
      id: "cutThings",
      name: t("command.cutThings"),
      keys: ["Ctrl+X"],
      ready: hasThings,
      boxHasIt: true,
      panelHasIt: true,
      run: things.cut,
    },
    {
      id: "turnThing",
      name: t("command.turnThing"),
      // On some keyboards / is typed with Shift.
      keys: ["/", "Shift+/"],
      ready: () => hasThings() || editor.clip.pasting,
      run: things.turn,
    },
    {
      id: "selectThings",
      name: t("command.selectThings"),
      keys: ["Space"],
      ready: () => editor.tools.group !== "select",
      run: () => editor.use("select"),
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
      id: "selectAll",
      name: t("command.selectAll"),
      keys: ["Ctrl+A"],
      boxHasIt: true,
      panelHasIt: true,
      run: things.chooseAll,
    },
    {
      id: "thingProperties",
      name: t("command.thingProperties"),
      keys: ["Enter"],
      ready: hasThings,
      run: () => {
        editor.dialog = "properties";
      },
    },
    {
      id: "raiseThing",
      name: t("command.raiseThing"),
      keys: ["Ctrl+PageUp"],
      ready: hasDoodads,
      run: things.raise,
    },
    {
      id: "lowerThing",
      name: t("command.lowerThing"),
      keys: ["Ctrl+PageDown"],
      ready: hasDoodads,
      run: things.lower,
    },
    {
      id: "growThing",
      name: t("command.growThing"),
      keys: ["PageUp"],
      ready: hasDoodads,
      run: things.grow,
    },
    {
      id: "shrinkThing",
      name: t("command.shrinkThing"),
      keys: ["PageDown"],
      ready: hasDoodads,
      run: things.shrink,
    },
    // World Editor's keys.
    {
      id: "nextGrid",
      name: t("command.nextGrid"),
      keys: ["G"],
      boxHasIt: true,
      run: () => {
        editor.layers = nextGrid(editor.layers);
      },
    },
    {
      id: "nextPathing",
      name: t("command.nextPathing"),
      keys: ["P"],
      boxHasIt: true,
      run: () => {
        editor.layers = nextPathing(editor.layers);
      },
    },
  ];
}
