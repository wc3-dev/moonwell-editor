<script lang="ts">
/** The toolbar of the terrain page: the groups of tools, one of which is in hand, and how the map shows. */
import Clock from "@lucide/svelte/icons/clock";
import { nameWithKey, type Shell, t } from "../controls/index.ts";
import { noon } from "./drawnMap.svelte.ts";
import { clock } from "./light/values.ts";
import { choicesOf, groupLooks } from "./looks.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";
import ViewMenu from "./ViewMenu.svelte";

let { editor, shell }: { editor: TerrainEditor; shell: Pick<Shell, "keyOf"> } = $props();

const groups = choicesOf(groupLooks);
/** The command that takes the tools of a group. */
const commands: Record<ToolGroup, string> = {
  select: "selectThings",
  selectArea: "selectArea",
  move: "moveThings",
  rotate: "rotateThings",
  scale: "scaleThings",
  ground: "groundTools",
  cliffs: "cliffTools",
  water: "waterTools",
  place: "placeThings",
  regions: "regionTools",
  cameras: "cameraTools",
  light: "lightTools",
};
</script>

<div class="flex min-w-0 flex-[1_1_0] flex-wrap gap-0.5" role="group" aria-label={t("terrain.tools")}>
  {#each groups as { of, name, icon: Icon } (of)}
    {@const on = editor.tools.group === of}
    {#if of === "ground"}
      <span class="mx-1 h-4 w-px shrink-0 self-center bg-line" aria-hidden="true"></span>
    {/if}
    <button
      type="button"
      class="tool-button {on ? 'text-accent-text' : 'text-muted hover:text-normal'}"
      title={nameWithKey(shell, name, commands[of])}
      aria-label={name}
      aria-pressed={on}
      onclick={() => editor.toggle(of)}
    >
      <Icon size={16} />
    </button>
  {/each}
</div>
{#if editor.sight.hour !== noon}
  <button
    type="button"
    class="flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-2 font-mono text-mono text-accent-text hover:bg-hover"
    title={t("terrain.hour.backToNoon")}
    onclick={() => editor.showHour(noon)}
  >
    <Clock size={12} />{clock(editor.sight.hour)}
  </button>
{/if}
<ViewMenu {editor} />
