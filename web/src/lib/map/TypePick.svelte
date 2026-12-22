<script lang="ts">
/** A type to choose: a button with its name that opens a search of the kinds' objects and the choices given. */
import type { Kind } from "../api.ts";
import { getEditor } from "../app/editor.svelte.ts";
import { t } from "../text.ts";
import Popover from "../ui/Popover.svelte";
import { boxClass } from "./dock.ts";
import { choiceOf, matching, type TypeChoice } from "./types.ts";

type Props = {
  /** The kinds whose objects it offers. */
  kinds: readonly Kind[];
  /** The type's id; "" for none. */
  value: string;
  onpick: (id: string) => void;
  label: string;
  /** Other choices, before the kinds' (the ids picked by chance). */
  others?: readonly TypeChoice[];
  /** What it shows for no type, which can be chosen too; without it a type must be. */
  none?: string;
};

let { kinds, value, onpick, label, others = [], none }: Props = $props();

const { objects } = getEditor();
let button = $state<HTMLButtonElement>();
let open = $state(false);
let query = $state("");
/** The most choices the list shows. */
const most = 60;

$effect(() => {
  for (const kind of kinds) void objects.ensureTree(kind);
});

const all = $derived([
  ...others,
  ...kinds.flatMap((kind) => (objects.listed(kind) ?? []).map(choiceOf)),
]);
const found = $derived(open ? matching(all, query) : []);
const name = $derived(
  value
    ? (all.find((each) => each.id === value)?.name ?? value)
    : (none ?? t("terrain.chooseType")),
);

function pick(id: string): void {
  open = false;
  query = "";
  button?.focus();
  if (id !== value) onpick(id);
}
</script>

<button
  type="button"
  class="{boxClass} flex items-center gap-2 text-left"
  aria-label={label}
  aria-expanded={open}
  title={value ? `${name} · ${value}` : name}
  bind:this={button}
  onclick={() => (open = !open)}
>
  <span class="min-w-0 flex-1 truncate {value ? '' : 'text-faint'}">{name}</span>
  {#if value}<span class="font-mono text-mono text-faint">{value}</span>{/if}
</button>
{#if open && button}
  <Popover anchor={button} onclose={() => (open = false)}>
    <!-- svelte-ignore a11y_autofocus -->
    <input
      class="{boxClass} w-[300px]"
      placeholder={t("terrain.placeFilter")}
      aria-label={t("terrain.placeFilter")}
      autofocus
      bind:value={query}
      onkeydown={(event) => {
        if (event.key === "Enter" && found[0]) {
          event.preventDefault();
          pick(found[0].id);
        }
      }}
    />
    <div class="mt-1 flex max-h-[260px] flex-col overflow-auto" role="listbox" aria-label={label}>
      {#if none !== undefined && !query.trim()}
        <button
          type="button"
          role="option"
          aria-selected={value === ""}
          class="rounded-ui px-2 py-0.5 text-left text-faint hover:bg-hover"
          onclick={() => pick("")}>{none}</button
        >
      {/if}
      {#each found.slice(0, most) as each (each.id)}
        <button
          type="button"
          role="option"
          aria-selected={each.id === value}
          class="flex items-center gap-2 rounded-ui px-2 py-0.5 text-left hover:bg-hover {each.id === value
            ? 'text-accent-text'
            : ''}"
          onclick={() => pick(each.id)}
        >
          <span class="min-w-0 flex-1 truncate">{each.name}</span>
          <span class="font-mono text-mono text-faint">{each.id}</span>
        </button>
      {/each}
      {#if found.length > most}
        <p class="m-0 px-2 py-0.5 text-small text-faint">{t("terrain.moreTypes", { count: found.length - most })}</p>
      {/if}
    </div>
  </Popover>
{/if}
