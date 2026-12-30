<script lang="ts">
/**
 * The toolbar of the terrain page: the groups of tools, one of which is in hand, and how the map shows. Select and Move have one
 * button, which shows the one that is in hand (mdlsvensson, 2026-12-28).
 */
import { icons, nameWithKey, type Shell, t } from "../controls/index.ts";
import { noon } from "./drawnMap.svelte.ts";
import { clock } from "./light/values.ts";
import { choicesOf, groupLooks } from "./looks.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";
import ViewMenu from "./ViewMenu.svelte";

let { editor, shell }: { editor: TerrainEditor; shell: Pick<Shell, "keyOf"> } = $props();

const groups = $derived.by(() => {
  const { select, move, ...others } = groupLooks;
  const [shown, other] = editor.tools.group === "move" ? [move, select] : [select, move];
  const again = t("terrain.group.again", { tool: other.name });
  return choicesOf<Exclude<ToolGroup, "move">>({ select: { ...shown, hint: again }, ...others });
});
/** The command that takes the tools of a group. */
const commands: Record<Exclude<ToolGroup, "move">, string> = {
  select: "selectThings",
  selectArea: "selectArea",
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
  {#each groups as { of, name, icon: Icon, hint } (of)}
    {@const on = editor.tools.group === of || (of === "select" && editor.tools.group === "move")}
    {#if of === "ground"}
      <span class="mx-1 h-4 w-px shrink-0 self-center bg-line" aria-hidden="true"></span>
    {/if}
    <button
      type="button"
      class="tool-button {on ? 'text-accent-text' : 'text-muted hover:text-normal'}"
      title={[nameWithKey(shell, name, commands[of]), hint].filter(Boolean).join("\n")}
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
    <icons.clock size={12} />{clock(editor.sight.hour)}
  </button>
{/if}
<ViewMenu {editor} />
