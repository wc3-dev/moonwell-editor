<script lang="ts">
/** The toolbar of the terrain page: the groups of tools, one of which is in hand, and how the map shows. */
import { nameWithKey, type Shell, t } from "../controls/index.ts";
import { choicesOf, groupLooks } from "./looks.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";
import ViewMenu from "./ViewMenu.svelte";

let { editor, shell }: { editor: TerrainEditor; shell: Pick<Shell, "keyOf"> } = $props();

const groups = choicesOf(groupLooks);
/** The commands that take the tools of a group. */
const commands: Record<ToolGroup, string[]> = {
  select: ["selectThings"],
  selectArea: ["selectArea"],
  ground: ["terrainTools"],
  cliffs: ["terrainTools"],
  water: ["terrainTools"],
  place: ["placeDoodads", "placeUnits"],
  regions: ["regionTools"],
  cameras: ["cameraTools"],
};
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("terrain.tools")}>
  {#each groups as { of, name, icon: Icon } (of)}
    {@const on = editor.tools.group === of}
    <button
      type="button"
      class="tool-button {on ? 'text-accent-text' : 'text-muted hover:text-normal'}"
      title={nameWithKey(shell, name, ...commands[of])}
      aria-label={name}
      aria-pressed={on}
      onclick={() => editor.toggle(of)}
    >
      <Icon size={16} />
    </button>
  {/each}
</div>
<ViewMenu {editor} />
