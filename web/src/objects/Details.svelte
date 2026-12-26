<script lang="ts">
/** One object: its name, where it comes from, and its fields, which alone scroll. */
import Lock from "@lucide/svelte/icons/lock";
import type { ObjectView } from "../bridge/index.ts";
import { t, tCount } from "../controls/index.ts";
import { Fields } from "../fields/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

let { editor, object }: { editor: ObjectEditor; object: ObjectView } = $props();

const { panel } = $derived(editor);
// A field changed at three levels is one field changed.
const changed = $derived(
  new Set(object.fields.filter((field) => field.changed).map(({ id }) => id)).size,
);
</script>

<div class="flex min-h-0 flex-1 flex-col">
  <div class="shrink-0 px-2 py-[5px]">
    <h1 class="m-0 flex min-w-0 items-baseline gap-2 text-title font-semibold text-normal">
      <span class="truncate">{object.name}</span>
      <span class="font-mono text-mono font-normal text-muted">{object.id}</span>
    </h1>
    <div class="text-muted">
      {#each object.chain as { name, id }, at (at)}
        {#if at > 0}<span class="mx-1">›</span>{/if}
        {#if !id}
          <span>{name}</span>
        {:else if at === object.chain.length - 1}
          <b class="font-semibold {kindLooks[object.kind].color}">{name}</b>
        {:else}
          <button
            type="button"
            class="font-semibold text-soft hover:text-normal hover:underline"
            onclick={() => editor.open(object.kind, id)}
          >
            {name}
          </button>
          <span class="font-mono text-mono">{id}</span>
        {/if}
      {/each}
      · {changed === 0 ? t("details.unchanged") : tCount("details.changed", changed)}
    </div>
    {#if object.readOnly !== null}
      <p class="mt-2 mb-0 flex items-center gap-1.5 text-warning">
        <Lock size={14} class="shrink-0" />
        {t("details.readOnly", { reason: object.readOnly })}
      </p>
    {/if}
  </div>

  <Fields {panel} />
</div>
