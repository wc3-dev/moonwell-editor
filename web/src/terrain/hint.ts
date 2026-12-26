/** What the mouse does with the tools in hand, for the status bar. */
import { t } from "../controls/index.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";

const brush = t("terrain.hint.brush");
const hints: Record<ToolGroup, string> = {
  select: t("terrain.hint.select"),
  selectArea: t("terrain.hint.selectArea"),
  ground: brush,
  cliffs: brush,
  water: brush,
  place: t("terrain.hint.place"),
  regions: t("terrain.hint.regions"),
  cameras: t("terrain.hint.cameras"),
};

export function hintOf({ clip, pointing, tools }: TerrainEditor): string {
  // The map itself says what to point at.
  if (pointing.what) return "";
  if (clip.pasting) return t("terrain.hint.paste");
  if (tools.group === "place" && !tools.placing.typeId) return t("terrain.hint.placeNothing");
  return hints[tools.group];
}
