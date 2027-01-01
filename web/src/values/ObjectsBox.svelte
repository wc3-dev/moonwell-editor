<script lang="ts">
/**
 * The objects a value holds, or the one: a click on one opens it, its × takes it out, and + picks another from a search of the
 * kinds it may be. The second click of a double click does nothing, as the next object has slid under the mouse by then.
 */
import { untrack } from "svelte";
import type { Kind } from "../bridge/index.ts";
import { icons, t } from "../controls/index.ts";
import { fullName, type ObjectLists, ObjectPicker } from "../lists/index.ts";

type Props = {
  lists: ObjectLists;
  label: string;
  /** The kinds they may be. */
  kinds: readonly Kind[];
  ids: readonly string[];
  /** Whether it holds one at most. */
  one?: boolean;
  /** Takes others. Without it the objects are only shown. */
  onset?: ((ids: string[]) => unknown) | undefined;
  /** Goes to an object. Without it a click on one does nothing. */
  onopen?: ((kind: Kind, id: string) => void) | null | undefined;
  /** What an object is called, where that is not its name with its suffix. */
  nameOf?: (id: string) => string;
  /** Whether there is always one, so that it is not to be taken out but only to be another. */
  keeps?: boolean;
  /** Whether the search is open at first. */
  asks?: boolean;
  /** Whether each shows its id. */
  showIds?: boolean;
  /** Whether World Editor warns of the value. */
  wrong?: boolean;
  /** Whether the map changes the value. */
  changed?: boolean;
  /** Whether it is in a cell of a grid. */
  inCell?: boolean;
  "data-field"?: string;
};

let {
  lists,
  label,
  kinds,
  ids: held,
  one = false,
  onset,
  onopen,
  nameOf,
  keeps = false,
  asks = false,
  showIds = false,
  wrong = false,
  changed = false,
  inCell = false,
  ...rest
}: Props = $props();

let button = $state<HTMLButtonElement>();
let picking = $state(untrack(() => asks));

// What was sent, until it is answered: a quick second change is one of that.
let sent = $state.raw<readonly string[] | null>(null);

const ids = $derived(sent ?? held);
const objects = $derived(
  ids.map((id) => {
    const kind = kinds.find((each) => lists.find(each, id));
    const entry = kind && lists.find(kind, id);
    return { id, kind, name: nameOf?.(id) ?? (entry ? fullName(entry) : id) };
  }),
);

async function change(next: string[]): Promise<void> {
  sent = next;
  try {
    await onset?.(next);
  } finally {
    if (sent === next) sent = null;
  }
}

function add(id: string): void {
  if (one) void change([id]);
  else if (!ids.includes(id)) void change([...ids, id]);
}
</script>

<span class="flex min-w-0 flex-wrap items-center gap-1 {inCell ? 'max-w-72 justify-center px-1 py-0.5' : ''}">
  {#each objects as { id, kind, name }, at (at)}
    <span
      class="inline-flex max-w-full items-center rounded-ui border bg-raised {wrong
        ? 'border-warning'
        : 'border-line'} {changed ? 'text-changed' : 'text-normal'}"
    >
      {#if kind && onopen}
        <button
          type="button"
          class="min-w-0 truncate rounded-l-ui px-1.5 hover:text-accent-text"
          title={t("field.openObject", { name })}
          onclick={({ detail }) => detail < 2 && onopen(kind, id)}
        >
          {name}
          {#if showIds}<span class="font-mono text-mono text-faint">{id}</span>{/if}
        </button>
      {:else if kind}
        <span class="min-w-0 truncate px-1.5" title={name}>{name}</span>
      {:else}
        <span class="px-1.5 font-mono text-mono text-muted">{id}</span>
      {/if}
      {#if onset && !keeps}
        <button
          type="button"
          class="px-0.5 text-faint hover:text-warning"
          aria-label={t("field.takeOut", { name })}
          onclick={({ detail }) => detail < 2 && change(ids.toSpliced(at, 1))}
        >
          <icons.x size={12} />
        </button>
      {/if}
    </span>
  {/each}
  {#if onset}
    <button
      type="button"
      class="inline-flex items-center rounded-ui border border-dashed border-line px-1 py-px text-muted hover:border-accent hover:text-normal focus:border-accent focus:outline-none"
      title={one ? t("field.choose") : t("field.add")}
      aria-label={one ? t("field.chooseFor", { field: label }) : t("field.addTo", { field: label })}
      aria-haspopup="dialog"
      aria-expanded={picking}
      bind:this={button}
      onclick={() => (picking = !picking)}
      {...rest}
    >
      <icons.plus size={13} />
    </button>
  {/if}
</span>

{#if picking && button}
  <ObjectPicker
    {lists}
    {kinds}
    anchor={button}
    onpick={({ entry }) => add(entry.id)}
    onclose={() => (picking = false)}
  />
{/if}
