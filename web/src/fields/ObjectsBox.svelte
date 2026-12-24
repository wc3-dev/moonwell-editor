<script lang="ts">
/**
 * The objects a value holds, or the one: a click on one opens it, its × takes it out, and + picks another from a search of the
 * kinds it may be.
 */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import type { FieldView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { kindsOf, ObjectPicker } from "../lists/index.ts";
import type { FieldPanel } from "./panel.svelte.ts";
import { idsOf } from "./values.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  inCell: boolean;
  /** Sends a value. Without it the objects are only shown. */
  set?: ((value: string) => Promise<boolean>) | undefined;
};

let { panel, field, inCell, set }: Props = $props();

let button = $state<HTMLButtonElement>();
let picking = $state(false);

// What was sent, until it is answered: a quick second change is one of that.
let sent = $state<string | null>(null);

const ids = $derived(idsOf(sent ?? field.value));
const one = $derived(field.type === "objectRef");
const objects = $derived(
  ids.map((id) => ({
    id,
    kind: panel.lists.findIn(field.listOf, id)?.kind,
    name: panel.values.nameOf(field, id),
  })),
);

async function change(next: string[]): Promise<void> {
  const value = next.join(",");
  sent = value;
  await set?.(value);
  if (sent === value) sent = null;
}

function add(id: string): void {
  if (one) void change([id]);
  else if (!ids.includes(id)) void change([...ids, id]);
}
</script>

<span class="flex min-w-0 flex-wrap items-center gap-1 {inCell ? 'max-w-72 justify-center px-1 py-0.5' : ''}">
  {#each objects as { id, kind, name }, at (at)}
    <span
      class="inline-flex max-w-full items-center rounded-ui border bg-raised {field.warning
        ? 'border-warning'
        : 'border-line'} {field.changed ? 'text-changed' : 'text-normal'}"
    >
      {#if kind}
        <button
          type="button"
          class="min-w-0 truncate rounded-l-ui px-1.5 hover:text-accent-text"
          title={t("field.openObject", { name })}
          onclick={() => panel.open(kind, id)}
        >
          {name}
          {#if panel.showIds}<span class="font-mono text-mono text-faint">{id}</span>{/if}
        </button>
      {:else}
        <span class="px-1.5 font-mono text-mono text-muted">{id}</span>
      {/if}
      {#if set}
        <button
          type="button"
          class="px-0.5 text-faint hover:text-warning"
          aria-label={t("field.takeOut", { name })}
          onclick={() => change(ids.toSpliced(at, 1))}
        >
          <X size={12} />
        </button>
      {/if}
    </span>
  {/each}
  {#if set}
    <button
      type="button"
      class="inline-flex items-center rounded-ui border border-dashed border-line px-1 py-px text-muted hover:border-accent hover:text-normal focus:border-accent focus:outline-none"
      title={one ? t("field.choose") : t("field.add")}
      aria-label={one
        ? t("field.chooseFor", { field: field.label })
        : t("field.addTo", { field: field.label })}
      aria-haspopup="dialog"
      aria-expanded={picking}
      data-field="{field.id}:{field.level}"
      bind:this={button}
      onclick={() => (picking = !picking)}
    >
      <Plus size={13} />
    </button>
  {/if}
</span>

{#if picking && button}
  <ObjectPicker
    lists={panel.lists}
    kinds={kindsOf(field.listOf)}
    anchor={button}
    onpick={({ entry }) => add(entry.id)}
    onclose={() => (picking = false)}
  />
{/if}
