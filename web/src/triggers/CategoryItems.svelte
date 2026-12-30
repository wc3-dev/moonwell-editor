<script lang="ts">
/** What the stage shows of a category: what is in it, each of which a click goes to. */
import type { TreeItem } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import ItemHeader from "./ItemHeader.svelte";
import { itemIcons } from "./looks.ts";

let { editor, item }: { editor: TriggerEditor; item: TreeItem } = $props();

const inside = $derived(editor.tree?.items.filter(({ parent }) => parent === item.id) ?? []);
</script>

<div class="h-full overflow-auto bg-panel px-4 pt-3 pb-4 text-soft">
  <ItemHeader {editor} {item} />
  {#each inside as { id, kind, name, enabled } (id)}
    {@const Icon = itemIcons[kind]}
    <button
      type="button"
      class="flex w-full items-center gap-2 rounded-ui px-2 py-[3px] text-left hover:bg-hover hover:text-normal {enabled
        ? ''
        : 'text-faint'}"
      onclick={() => editor.select(id)}
    >
      <Icon size={15} class="shrink-0" />
      <span class="truncate">{name}</span>
    </button>
  {:else}
    <p class="m-0 text-muted">{t("triggers.emptyCategory")}</p>
  {/each}
</div>
