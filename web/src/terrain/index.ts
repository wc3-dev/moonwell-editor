import { part } from "../bridge/index.ts";
import {
  editorIcons,
  type Fact,
  type PageSubject,
  type Shell,
  t,
  type View,
  view,
} from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { commandsOf, mapCommands } from "./commands.ts";
import TerrainContents from "./contents/TerrainContents.svelte";
import { gestures } from "./gestures.ts";
import TerrainInspector from "./inspector/TerrainInspector.svelte";
import MapBeside from "./MapBeside.svelte";
import { GroundEdits } from "./mapSettings/groundEdits.svelte.ts";
import SizeSection from "./mapSettings/SizeSection.svelte";
import TilesetSection from "./mapSettings/TilesetSection.svelte";
import TerrainShelf from "./shelf/TerrainShelf.svelte";
import TerrainStage from "./TerrainStage.svelte";
import TerrainToolbar from "./TerrainToolbar.svelte";
import { TerrainEditor } from "./terrain.svelte.ts";

const pageId = "showTerrain";

/** What of the map's settings is the ground's: its size and its tileset. `closed` is for when the settings close. */
type Ground = { size: View; tileset: View; closed: () => void };

/** The map's terrain as a subject: the map drawn, with what stands on it, and the tools that change it. */
export function terrain(shell: Shell, lists: ObjectLists): PageSubject & { ground: Ground } {
  const editor = new TerrainEditor(shell);
  const edits = new GroundEdits();
  return {
    of: "map",
    page: {
      id: pageId,
      keys: ["Ctrl+1"],
      name: t("terrain.page"),
      short: t("terrain.pageShort"),
      icon: editorIcons.terrain,
      place: editor.placeNow,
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
    everywhere: mapCommands(editor, shell, pageId),
    gestures,
    beforeSave: editor.gameMinimap.freshen,
    facts: () => factsOf(editor),
    mapBeside: (beside) => view(MapBeside, { editor, beside }),
    compositeMaker: {
      look: () => part("terrain").piece(),
      make: async (args) => {
        const notes = await part("terrain").composite(args);
        shell.show(pageId);
        return notes;
      },
    },
    ground: {
      size: view(SizeSection, { edits, editor }),
      tileset: view(TilesetSection, { edits, editor }),
      closed: edits.drop,
    },
  };
}

/** What there is to say of the ground of the map that is drawn. */
function factsOf({ drawn }: TerrainEditor): Fact[] {
  const { scene } = drawn;
  // A map without a terrain file has no corners.
  if (!scene || scene.columns === 0) return [];
  const { columns, rows } = scene;
  return [
    {
      name: t("terrain.fact.size"),
      value: t("terrain.fact.tiles", { across: columns - 1, up: rows - 1 }),
    },
    { name: t("terrain.fact.tileset"), value: scene.tilesetName },
  ];
}
