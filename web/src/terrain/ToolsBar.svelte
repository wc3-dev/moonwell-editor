<script lang="ts">
/** The groups of tools in the header, and the menu of what changes the whole map. */
import Wrench from "@lucide/svelte/icons/wrench";
import { Menu, type MenuItem, nameWithKey, type Shell, t } from "../controls/index.ts";
import { choicesOf, groupLooks } from "./looks.ts";
import type { TerrainDialog, TerrainEditor } from "./terrain.svelte.ts";
import type { ToolGroup } from "./tools.svelte.ts";

let { editor, shell }: { editor: TerrainEditor; shell: Pick<Shell, "keyOf"> } = $props();

const groups = choicesOf(groupLooks);
/** The commands that take the tools of a group. */
const commands: Record<ToolGroup, string[]> = {
  select: ["selectThings"],
  ground: ["terrainTools"],
  cliffs: ["terrainTools"],
  water: ["terrainTools"],
  place: ["placeDoodads", "placeUnits"],
  regions: ["regionTools"],
  cameras: ["cameraTools"],
};

let menu = $state.raw<HTMLElement | null>(null);

const opens = (dialog: TerrainDialog, name: string): MenuItem => ({
  name,
  run: () => {
    editor.dialog = dialog;
  },
});
const items: MenuItem[] = [
  opens("bounds", t("terrain.menu.bounds")),
  opens("tileset", t("terrain.menu.tileset")),
  opens("replaceTiles", t("terrain.menu.replaceTiles")),
  opens("replaceThings", t("terrain.menu.replaceThings")),
  opens("heights", t("terrain.menu.heights")),
  "line",
  opens("itemTables", t("terrain.menu.itemTables")),
  opens("randomGroups", t("terrain.menu.randomGroups")),
  "line",
  { name: t("terrain.menu.minimap"), run: () => editor.makeMinimap() },
];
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
<span class="toolbar-rule h-5 w-px shrink-0" aria-hidden="true"></span>
<button
  type="button"
  class="tool-button shrink-0 text-muted hover:text-normal"
  title={t("terrain.wholeMap")}
  aria-label={t("terrain.wholeMap")}
  aria-haspopup="menu"
  aria-expanded={menu !== null}
  onclick={(event) => (menu = menu ? null : event.currentTarget)}
>
  <Wrench size={16} />
</button>
{#if menu}
  <Menu label={t("terrain.wholeMap")} {items} at={menu} onclose={() => (menu = null)} />
{/if}
