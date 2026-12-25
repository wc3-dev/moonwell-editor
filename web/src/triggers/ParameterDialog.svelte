<script lang="ts">
/**
 * A parameter: World Editor's ways to fill it (a preset, a variable, a function, a value) and, for a thing or a point of the
 * map, a click there. Each choice is sent at once, and undo takes it back. The parameters of the function it holds and the
 * index of an array are links, which open on top of it. Each parameter has a dialog of its own.
 */
import Crosshair from "@lucide/svelte/icons/crosshair";
import type { Snippet } from "svelte";
import type { ParameterChoices, ParameterKind, ParameterView } from "../bridge/index.ts";
import { Dialog, t } from "../controls/index.ts";
import { fullName, iconPath, Picture } from "../lists/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

type Props = { editor: TriggerEditor; trigger: number; parameter: ParameterView };

let { editor, trigger, parameter }: Props = $props();

type Way = Exclude<ParameterKind, "none">;

const mostObjects = 40;

const { functions, lists } = $derived(editor);
const { path, kind, value } = $derived(parameter);
const choices = $derived(editor.choicesOf(trigger, path));
const title = $derived(parameter.name || t("triggers.parameter.index"));

const ways = $derived(choices ? waysOf(choices) : []);
let picked = $state<Way | null>(null);
const way = $derived(picked ?? (ways.find((each) => each.way === kind) ?? ways[0])?.way);

let filter = $state("");
let typed = $derived(parameter.typed);
let refused = $state("");

const listed = $derived.by(() => {
  if (!choices || way === undefined || way === "value") return [];
  const all = { preset: choices.presets, variable: choices.variables, function: choices.functions };
  const wanted = filter.trim().toLowerCase();
  return all[way].filter(({ text }) => text.toLowerCase().includes(wanted));
});
const objects = $derived(
  choices?.object ? lists.search([choices.object], filter, mostObjects) : [],
);
const problem = $derived(refused || editor.choicesProblem(trigger, path));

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
  if (kind !== "value" || typed !== parameter.typed) void set("value", typed);
  else refused = "";
}
</script>

{#snippet inner(parameter: ParameterView, name?: string)}
  <button
    type="button"
    class="rounded-ui underline decoration-dotted underline-offset-2 hover:bg-accent-background {parameter.kind === 'none'
      ? 'text-warning'
      : 'text-accent-text'}"
    title={name}
    onclick={() => functions.openInner(parameter.path)}>{parameter.text}</button
  >
{/snippet}

{#snippet findBox(name: string)}
  <input
    class="w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
    placeholder={name}
    aria-label={name}
    bind:value={filter}
  />
{/snippet}

{#snippet option(way: Way, choice: string, content: Snippet)}
  {@const isIt = kind === way && value === choice}
  <button
    type="button"
    role="option"
    aria-selected={isIt}
    class="flex w-full items-center gap-2 px-2 py-[3px] text-left {isIt
      ? 'bg-accent-background text-normal'
      : 'text-soft hover:bg-hover'}"
    onclick={() => void set(way, choice)}
  >
    {@render content()}
  </button>
{/snippet}

<Dialog {title} note={choices?.type} oncancel={() => functions.closeParameter(path)} wide>
  <div class="flex flex-col gap-2">
    <div class="flex items-center gap-1" role="group" aria-label={title}>
      {#each ways as each (each.way)}
        <button
          type="button"
          class="rounded-ui px-2 py-1 {way === each.way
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
          class="ml-auto inline-flex items-center gap-1 rounded-ui px-2 py-1 text-muted hover:bg-hover hover:text-normal"
          onclick={() => void functions.pick(trigger, path, what)}
        >
          <Crosshair size={14} />
          {t("triggers.parameter.pick")}
        </button>
      {/if}
    </div>

    <p class="m-0 min-h-[20px] text-normal">
      {#if parameter.function}
        {#each parameter.function.sentence as part, at (at)}
          {#if part.parameter}{@render inner(part.parameter)}{:else}{part.text}{/if}
        {/each}
      {:else if parameter.index}
        {value}[{@render inner(parameter.index, t("triggers.parameter.index"))}]
      {:else if kind === "none"}
        <span class="text-warning">{t("triggers.parameter.none")}</span>
      {:else}
        {parameter.text}
      {/if}
    </p>

    {#if way === "value" && choices?.object}
      {@const { object } = choices}
      {@render findBox(t("triggers.parameter.search"))}
      <div class="h-[260px] overflow-auto rounded-ui border border-line" role="listbox" aria-label={title}>
        {#each objects as { entry } (entry.id)}
          {#snippet shown()}
            <Picture path={iconPath(entry)} class="size-4" />
            <span class="truncate">{fullName(entry)}</span>
            <span class="ml-auto font-mono text-mono text-faint">{entry.id}</span>
          {/snippet}
          {@render option("value", entry.id, shown)}
        {:else}
          <p class="m-0 p-2 text-muted">{lists.problem(object) || (filter && t("triggers.parameter.noMatch"))}</p>
        {/each}
      </div>
    {:else if way === "value"}
      <input
        class="w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
        aria-label={t("triggers.parameter.value")}
        spellcheck="false"
        bind:value={typed}
        onchange={sendTyped}
      />
    {:else if way}
      {@render findBox(t("triggers.parameter.filter"))}
      <div class="h-[260px] overflow-auto rounded-ui border border-line" role="listbox" aria-label={title}>
        {#each listed as { value, text } (value)}
          {#snippet shown()}{text}{/snippet}
          {@render option(way, value, shown)}
        {:else}
          <p class="m-0 p-2 text-muted">{t("triggers.parameter.noMatch")}</p>
        {/each}
      </div>
    {/if}
    {#if problem}<p class="m-0 text-warning" role="alert">{problem}</p>{/if}
  </div>
</Dialog>
