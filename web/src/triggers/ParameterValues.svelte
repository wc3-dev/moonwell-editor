<script lang="ts">
/**
 * The parameter that is open: World Editor's ways to fill it (a preset, a variable, a function, a value) and, for a thing or a
 * point of the map, a click there. Each choice is sent at once, and undo takes it back. Over them is the sentence it stands
 * in, whose other parameters are a click away, and under it that of the function it holds, with the parameters inside it.
 */
import Crosshair from "@lucide/svelte/icons/crosshair";
import type {
  FunctionView,
  ParameterChoices,
  ParameterKind,
  ParameterView,
} from "../bridge/index.ts";
import { boxLook, t } from "../controls/index.ts";
import { fullName, iconPath, type Listing } from "../lists/index.ts";
import type { OpenParameter, TriggerEditor } from "./editor.svelte.ts";
import FoundList from "./FoundList.svelte";

type Props = { editor: TriggerEditor } & OpenParameter;

let { editor, trigger, held, function: holder, around }: Props = $props();

type Way = Exclude<ParameterKind, "none">;

const mostObjects = 100;

const { functions, lists } = $derived(editor);
const { path, kind, value } = $derived(held);
const choices = $derived(editor.choicesOf(trigger, path));
const title = $derived(held.name || t("triggers.parameter.index"));

const ways = $derived(choices ? waysOf(choices) : []);
let picked = $state<Way | null>(null);
const way = $derived(picked ?? (ways.find((each) => each.way === kind) ?? ways[0])?.way);

let filter = $state("");
let typed = $derived(held.typed);
let refused = $state("");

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
  refused ||
    editor.choicesProblem(trigger, path) ||
    (way === "value" && choices?.object ? lists.problem(choices.object) : ""),
);

function waysOf({ presets, variables, functions, value }: ParameterChoices) {
  const all: { way: Way; name: string; there: boolean }[] = [
    { way: "preset", name: t("triggers.parameter.preset"), there: presets.length > 0 },
    { way: "variable", name: t("triggers.parameter.variable"), there: variables.length > 0 },
    { way: "function", name: t("triggers.parameter.function"), there: functions.length > 0 },
    { way: "value", name: t("triggers.parameter.value"), there: value },
  ];
  return all.filter(({ there }) => there);
}

async function set(way: Way, value: string): Promise<void> {
  refused = (await functions.setParameter(trigger, path, way, value)) ?? "";
  // What was typed can have become something else: the name of an order is a function that gives it.
  if (!refused && picked === way) picked = null;
}

// A box left as it opened changes nothing.
function sendTyped(): void {
  if (kind !== "value" || typed !== held.typed) void set("value", typed);
  else refused = "";
}

/** Puts the cursor in the box, once the user asks for the value. */
function firstBox(box: HTMLInputElement): void {
  if (!editor.asksValue) return;
  editor.asksValue = false;
  box.focus();
  box.select();
}

/** Esc empties the box, then goes back to the parameter around this one, and from the outermost to its word on the card. */
function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape") return;
  event.stopPropagation();
  if (filter) {
    filter = "";
    return;
  }
  const word = `[data-parameter="${trigger} ${path}"]`;
  if (!functions.closeParameter()) {
    document.querySelector<HTMLElement>(word)?.focus({ preventScroll: true });
  }
}
</script>

{#snippet words({ sentence }: FunctionView)}
  {#each sentence as { text, parameter }, index (index)}
    {#if parameter}{@render word(parameter)}{:else}{text}{/if}
  {/each}
{/snippet}

{#snippet word(parameter: ParameterView, name = parameter.name)}
  <button
    type="button"
    class="rounded-ui px-0.5 text-left {parameter.path === path
      ? 'bg-accent-background text-normal'
      : `underline decoration-dotted underline-offset-2 hover:bg-hover ${parameter.kind === 'none' ? 'text-warning' : 'text-accent-text'}`}"
    title={name}
    aria-current={parameter.path === path ? "true" : undefined}
    onclick={() => functions.openBeside(parameter.path)}>{parameter.text}</button
  >
{/snippet}

<!-- svelte-ignore a11y_no_static_element_interactions (its boxes and buttons have the keys, but for Esc) -->
<div class="flex min-h-0 flex-1 flex-col gap-2" {onkeydown}>
  <div class="flex items-baseline gap-2 text-small text-faint">
  <h2 class="m-0 flex min-w-0 flex-wrap items-baseline gap-x-1 text-small font-normal">
    {#each around as { name, path } (path)}
      {#if path}
        <button type="button" class="hover:text-normal" onclick={() => functions.openBeside(path)}>{name}</button>
      {:else}<span>{name}</span>{/if}
      <span aria-hidden="true">›</span>
    {/each}
    <span class="text-normal">{title}</span>
</h2>
    {#if choices?.type && choices.type !== title}<span class="ml-auto shrink-0">{choices.type}</span>{/if}
  </div>
  <p class="m-0 text-soft">{@render words(holder)}</p>

  <div class="flex flex-wrap items-center gap-0.5 border-t border-line-faint pt-2" role="group" aria-label={title}>
    {#each ways as each (each.way)}
      <button
        type="button"
        class="rounded-ui px-1.5 py-0.5 {way === each.way
          ? 'bg-accent-background text-accent-text'
          : 'text-muted hover:bg-hover hover:text-normal'}"
        aria-pressed={way === each.way}
        onclick={() => (picked = each.way)}
      >
        {each.name}
      </button>
    {/each}
    {#if choices?.pick && editor.pick}
      {@const what = choices.pick}
      <button
        type="button"
        class="ml-auto rounded-ui p-1 text-muted hover:bg-hover hover:text-normal"
        title={t("triggers.parameter.pick")}
        aria-label={t("triggers.parameter.pick")}
        onclick={() => void functions.pick(trigger, path, what)}
      >
        <Crosshair size={14} />
      </button>
    {/if}
  </div>

  {#if held.function && way === "function"}
    <p class="m-0 text-normal">{@render words(held.function)}</p>
  {:else if held.index && way === "variable"}
    <p class="m-0 text-normal">
      {value}[{@render word(held.index, t("triggers.parameter.index"))}]
    </p>
  {/if}

  {#if way === "value" && !choices?.object}
    <input
      class="w-full px-1.5 {boxLook(refused !== '')}"
      aria-label={t("triggers.parameter.value")}
      spellcheck="false"
      autocomplete="off"
      bind:value={typed}
      onchange={sendTyped}
      {@attach firstBox}
    />
  {:else if way}
    {#key way}
      <FoundList
        label={title}
        finds={way === "value" ? t("triggers.parameter.search") : t("triggers.parameter.filter")}
        bind:text={filter}
        items={listed}
        bind:at
        chosen={now}
        ontake={(key) => void set(way, key)}
        onclick={(key) => void set(way, key)}
        none={filter ? t("triggers.parameter.noMatch") : ""}
        box={firstBox}
      />
    {/key}
  {/if}
  {#if problem}<p class="m-0 text-warning" role="alert">{problem}</p>{/if}
</div>
