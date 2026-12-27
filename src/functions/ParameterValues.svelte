<script lang="ts">
/**
 * The parameter that is open: World Editor's ways to fill it (a preset, a variable, a function, a value) and, for a thing or a
 * point of the map, a click there. Each choice is sent at once, and undo takes it back. Over them is the sentence it stands
 * in, whose other parameters are a click away, and under it that of the function it holds, with the parameters inside it.
 */
import Crosshair from "@lucide/svelte/icons/crosshair";
import type { Attachment } from "svelte/attachments";
import type { MapPick, ParameterChoices, ParameterKind } from "../bridge/index.ts";
import { TextInput, t } from "../controls/index.ts";
import { fullName, iconPath, type Listing, type ObjectLists } from "../lists/index.ts";
import FoundList from "./FoundList.svelte";
import type { OpenParameter } from "./parameters.ts";
import Word from "./Word.svelte";
import Words from "./Words.svelte";

type Way = Exclude<ParameterKind, "none">;

type Props = OpenParameter & {
  lists: ObjectLists;
  /** What it can be set to; null until that is there. */
  choices: ParameterChoices | null;
  /** Why that is not there; "" when it is or will be. */
  problem: string;
  /** Sets it. Gives why the core refused the value, or null. */
  onset: (way: Way, value: string) => Promise<string | null>;
  /** Opens another parameter: one inside it, around it or beside it. */
  onopen: (path: string) => void;
  /** Goes back to what is around it. */
  onleave: () => void;
  /** Has the user point at something on the map; undefined where there is no map to point at. */
  onpick?: ((what: MapPick) => unknown) | undefined;
  /** Gets the first box, as it comes. */
  box?: Attachment<HTMLInputElement | HTMLTextAreaElement> | undefined;
};

let {
  held,
  function: holder,
  around,
  lists,
  choices,
  problem: missing,
  onset,
  onopen,
  onleave,
  onpick,
  box,
}: Props = $props();

const mostObjects = 100;

const { path, kind, value } = $derived(held);
const title = $derived(held.name || t("parameter.index"));

const ways = $derived(choices ? waysOf(choices) : []);
let picked = $state<Way | null>(null);
const way = $derived(picked ?? (ways.find((each) => each.way === kind) ?? ways[0])?.way);

let filter = $state("");
let refused = $state("");
/** Whether what it can hold is in a list, with a box that narrows it. */
const isListed = $derived(way !== undefined && (way !== "value" || Boolean(choices?.object)));

const listed = $derived.by((): Listing[] => {
  if (!choices || way === undefined) return [];
  if (way === "value") {
    if (!choices.object) return [];
    return lists.search([choices.object], filter, mostObjects).map(({ entry }) => ({
      key: entry.id,
      name: fullName(entry),
      note: entry.id,
      icon: iconPath(entry),
    }));
  }
  const all = { preset: choices.presets, variable: choices.variables, function: choices.functions };
  const wanted = filter.trim().toLowerCase();
  return all[way]
    .filter(({ text }) => text.toLowerCase().includes(wanted))
    .map(({ value, text }) => ({ key: value, name: text }));
});
/** The one that it holds now; "" for none of these. */
const now = $derived(kind === way ? value : "");
/** The one that the arrow keys are on: at first the one it holds. */
let at = $derived(now);
const problem = $derived(
  refused || missing || (way === "value" && choices?.object ? lists.problem(choices.object) : ""),
);

function waysOf({ presets, variables, functions, value }: ParameterChoices) {
  const all: { way: Way; name: string; there: boolean }[] = [
    { way: "preset", name: t("parameter.preset"), there: presets.length > 0 },
    { way: "variable", name: t("parameter.variable"), there: variables.length > 0 },
    { way: "function", name: t("parameter.function"), there: functions.length > 0 },
    { way: "value", name: t("parameter.value"), there: value },
  ];
  return all.filter(({ there }) => there);
}

/** Gives whether the core took it. */
async function set(way: Way, value: string): Promise<boolean> {
  refused = (await onset(way, value)) ?? "";
  // What was typed can have become something else: the name of an order is a function that gives it.
  if (!refused && picked === way) picked = null;
  return !refused;
}

/** Shows another way to fill it. What was refused was of the one before. */
function pick(way: Way): void {
  picked = way;
  refused = "";
}

/** Esc empties the box over the list, then goes back to what is around the parameter. */
function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape") return;
  event.stopPropagation();
  if (isListed && filter) filter = "";
  else onleave();
}
</script>

<!-- svelte-ignore a11y_no_static_element_interactions (its boxes and buttons have the keys, but for Esc) -->
<div class="flex min-h-0 flex-1 flex-col gap-2" {onkeydown}>
  <div class="flex items-baseline gap-2 text-small text-faint">
  <h2 class="m-0 flex min-w-0 flex-wrap items-baseline gap-x-1 text-small font-normal">
    {#each around as { name, path } (path)}
      {#if path}
        <button type="button" class="hover:text-normal" onclick={() => onopen(path)}>{name}</button>
      {:else}<span>{name}</span>{/if}
      <span aria-hidden="true">›</span>
    {/each}
    <span class="text-normal">{title}</span>
</h2>
    {#if choices?.type && choices.type !== title}<span class="ml-auto shrink-0">{choices.type}</span>{/if}
  </div>
  <p class="m-0 text-soft"><Words function={holder} open={path} {onopen} /></p>

  <div class="flex flex-wrap items-center gap-0.5 border-t border-line-faint pt-2" role="group" aria-label={title}>
    {#each ways as each (each.way)}
      <button
        type="button"
        class="rounded-ui px-1.5 py-0.5 {way === each.way
          ? 'bg-accent-background text-accent-text'
          : 'text-muted hover:bg-hover hover:text-normal'}"
        aria-pressed={way === each.way}
        onclick={() => pick(each.way)}
      >
        {each.name}
      </button>
    {/each}
    {#if choices?.pick && onpick}
      {@const what = choices.pick}
      <button
        type="button"
        class="ml-auto rounded-ui p-1 text-muted hover:bg-hover hover:text-normal"
        title={t("parameter.pick")}
        aria-label={t("parameter.pick")}
        onclick={() => void onpick(what)}
      >
        <Crosshair size={14} />
      </button>
    {/if}
  </div>

  {#if held.function && way === "function"}
    <p class="m-0 text-normal"><Words function={held.function} open={path} {onopen} /></p>
  {:else if held.index && way === "variable"}
    <p class="m-0 text-normal">
      {value}[<Word parameter={held.index} name={t("parameter.index")} open={path} {onopen} />]
    </p>
  {/if}

  {#if way === "value" && !isListed}
    <TextInput
      label={t("parameter.value")}
      value={held.typed}
      lines={choices?.lines}
      onset={(typed) => set("value", typed)}
      dropped={() => (refused = "")}
      {box}
    />
    {#if choices && choices.files.length > 0}
      <div class="flex min-h-0 flex-col overflow-auto" role="group" aria-label={t("parameter.files")}>
        {#each choices.files as file (file)}
          <button
            type="button"
            class="h-[22px] shrink-0 truncate rounded-ui px-1.5 text-left {held.typed === file
              ? 'bg-selection text-normal'
              : 'text-soft hover:bg-hover'}"
            title={file}
            aria-pressed={held.typed === file}
            onclick={() => void set("value", file)}
          >
            {file}
          </button>
        {/each}
      </div>
    {/if}
  {:else if way}
    {#key way}
      <FoundList
        label={title}
        finds={way === "value" ? t("parameter.search") : t("parameter.filter")}
        bind:text={filter}
        items={listed}
        bind:at
        chosen={now}
        ontake={(key) => void set(way, key)}
        onclick={(key) => void set(way, key)}
        none={filter ? t("parameter.noMatch") : ""}
        {box}
      />
    {/key}
  {/if}
  {#if problem}<p class="m-0 text-warning" role="alert">{problem}</p>{/if}
</div>
