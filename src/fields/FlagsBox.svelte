<script lang="ts">
/**
 * The flags a value holds: a button with their labels, which opens all of them to tick (mdlsvensson, 2026-10-27). Each tick is
 * sent at once. A bit World Editor does not list is not offered, and stays in the value (mdlsvensson, 2026-10-28).
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import type { ChoiceList, FieldView } from "../bridge/index.ts";
import { Popover, t } from "../controls/index.ts";
import { flagsOf, flagsValue } from "./values.ts";

type Props = {
  field: FieldView;
  list: ChoiceList;
  /** What the value says. */
  text: string;
  look: string;
  inCell: boolean;
  set: (value: string) => Promise<boolean>;
};

let { field, list, text, look, inCell, set }: Props = $props();

let button = $state<HTMLButtonElement>();
let open = $state(false);
let boxes = $state<HTMLElement>();

// What was sent, until all of it is answered: a second tick is one more on top of the first.
let sent = $state<string | null>(null);
let waiting = 0;

const flags = $derived(flagsOf(list, sent ?? field.value));
const offered = $derived([
  ...list.entries.filter((entry) => !entry.hidden),
  // What the list does not know can be taken out.
  ...flags
    .filter((flag) => !list.entries.some((entry) => entry.value === flag))
    .map((value) => ({
      value,
      label: list.store === "int" ? t("field.bit", { bit: Math.log2(Number(value)) }) : value,
    })),
]);

async function tick(flag: string, on: boolean): Promise<void> {
  sent = flagsValue(list, on ? [...flags, flag] : flags.filter((each) => each !== flag));
  waiting++;
  await set(sent);
  waiting--;
  if (waiting === 0) sent = null;
}
</script>

<button
  type="button"
  class="dropdown flex min-w-0 cursor-pointer items-center gap-1 py-px pr-1 pl-1.5 text-left focus:border-solid focus:border-accent focus:outline-none {inCell
    ? 'w-full max-w-56'
    : 'max-w-full'} {look}"
  title={text || t("value.none")}
  aria-label={field.label}
  aria-haspopup="dialog"
  aria-expanded={open}
  data-field="{field.id}:{field.level}"
  bind:this={button}
  onclick={() => (open = !open)}
>
  <span class="grid min-w-0 flex-1">
    <span class="col-start-1 row-start-1 truncate {text ? '' : 'text-faint'}">{text || t("value.none")}</span>
    {#if open}
      <!-- The list is under the whole button, so the button is as wide as its widest entry, with its box and value. -->
      {#each offered as { value, label } (value)}
        <span class="invisible col-start-1 row-start-1 truncate pl-8" aria-hidden="true">{label} {value}</span>
      {/each}
    {/if}
  </span>
  <ChevronDown size={12} class="shrink-0 text-faint" />
</button>

{#if open && button}
  <Popover
    label={field.label}
    anchor={button}
    dropdown
    first={() => boxes?.querySelector("input")}
    onclose={() => (open = false)}
  >
    <div class="flex flex-col" role="group" aria-label={field.label} bind:this={boxes}>
      {#each offered as { value, label } (value)}
        <label class="flex cursor-pointer items-center gap-2 px-1 py-0.5 hover:bg-selection hover:text-normal">
          <input
            type="checkbox"
            checked={flags.includes(value)}
            onchange={(event) => tick(value, event.currentTarget.checked)}
          />
          <span class="flex-1">{label}</span>
          <span class="font-mono text-mono text-faint">{value}</span>
        </label>
      {/each}
    </div>
  </Popover>
{/if}
