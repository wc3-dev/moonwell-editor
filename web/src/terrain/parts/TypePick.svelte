<script lang="ts">
/** The type of something: a button with its name, that opens a search of the types there are. */
import X from "@lucide/svelte/icons/x";
import { untrack } from "svelte";
import type { Kind } from "../../bridge/index.ts";
import { IconButton, t } from "../../controls/index.ts";
import {
  fullName,
  iconPath,
  type Listed,
  type ObjectLists,
  ObjectPicker,
  Picture,
} from "../../lists/index.ts";
import { boxLook } from "./box.ts";

type Props = {
  lists: ObjectLists;
  label: string;
  kind: Kind;
  /** The type's id; "" for none. */
  value: string;
  onpick: (id: string) => void;
  /** What else there is to pick: the ids that stand for one picked by chance. */
  others?: readonly Listed[];
  /** What it shows for no type. */
  none?: string;
  /** Whether it can go back to no type. */
  clears?: boolean;
  /** Whether the search is open at first. */
  asks?: boolean;
};

let {
  lists,
  label,
  kind,
  value,
  onpick,
  others,
  none = t("field.choose"),
  clears = false,
  asks = false,
}: Props = $props();

let button = $state<HTMLButtonElement>();
let open = $state(untrack(() => asks));

const entry = $derived(
  others?.find((other) => other.entry.id === value)?.entry ?? lists.find(kind, value),
);
const name = $derived(value === "" ? none : entry ? fullName(entry) : value);
/** What a screen reader calls the button: what it is for, and what it shows. */
const said = $derived(name.startsWith(label) ? name : `${label}: ${name}`);
</script>

<span class="flex min-w-0 items-center gap-1">
  <button
    type="button"
    class="flex min-w-0 flex-1 items-center gap-1.5 px-1.5 text-left hover:border-muted {boxLook()}"
    aria-label={said}
    aria-haspopup="dialog"
    aria-expanded={open}
    title={name}
    bind:this={button}
    onclick={() => (open = !open)}
  >
    {#if entry}<Picture path={iconPath(entry)} class="size-4" />{/if}
    <span class="min-w-0 flex-1 truncate {value ? '' : 'text-faint'}">{name}</span>
    {#if entry}<span class="font-mono text-mono text-faint">{value}</span>{/if}
  </button>
  {#if clears && value !== ""}
    <IconButton name={t("terrain.takeOut")} icon={X} size={13} onclick={() => onpick("")} />
  {/if}
</span>
{#if open && button}
  <ObjectPicker
    {lists}
    kinds={[kind]}
    {others}
    anchor={button}
    onpick={({ entry }) => onpick(entry.id)}
    onclose={() => (open = false)}
  />
{/if}
