<script lang="ts">
/**
 * The value that is open, in place of its word: a box to type in, with everything it can be in a list right under it. Enter takes the
 * one that is lit and Tab goes on to the next value; Esc leaves it as it is. A number or a text starts in the box, and what is typed
 * there counts once the box is left too.
 */
import { tick, untrack } from "svelte";
import type { GivenValue } from "../bridge/index.ts";
import { Popover, t, typing } from "../controls/index.ts";
import type { OpenInTrigger, TriggerEditor } from "./editor.svelte.ts";
import type { Way } from "./functionActions.ts";
import { bare, type Offers, offersOf, typedIn, typedValue } from "./offers.ts";
import ValuePanel from "./ValuePanel.svelte";

type Props = { editor: TriggerEditor; open: OpenInTrigger };

let { editor, open }: Props = $props();

const mostObjects = 80;

const { functions, lists } = $derived(editor);
const { trigger, held } = $derived(open);
const { path } = untrack(() => held);
const holder = untrack(() => open.function.id);
const choices = $derived(editor.choicesOf(trigger, held.path));
const name = $derived(held.name || t("parameter.index"));

/** What stands in the box before anything is typed: the value itself, when it can be typed. */
const start = $derived(held.kind === "value" && choices && !choices.object ? held.typed : "");
let touched = $state(false);
let written = $state("");
const text = $derived(touched ? written : start);
let refused = $state("");
let busy = false;

const wanted = $derived(touched ? text : "");
const objects = $derived.by(() => {
  const kind = choices?.object;
  return kind && wanted.trim() ? lists.search([kind], wanted, mostObjects) : [];
});
const { offers, more } = $derived<Offers>(
  choices ? offersOf(held, choices, wanted, objects, touched) : { offers: [], more: {} },
);
/** The one that is lit, by its key: the first until the arrow keys go on. */
let lit = $state("");
const at = $derived(
  Math.max(
    offers.findIndex(({ key }) => key === lit),
    0,
  ),
);
const problem = $derived(
  refused ||
    editor.choicesProblem(trigger, held.path) ||
    (choices?.object ? lists.problem(choices.object) : ""),
);

let box: HTMLInputElement | HTMLTextAreaElement | undefined = $state();
const list = $props.id();

/** What is typed, once it is a value of its own and not the one that was there. */
function typed(): GivenValue | null {
  const value = choices && touched ? typedIn(choices, text, held.typed) : null;
  return value === null || value === start ? null : typedValue(value);
}

// Whatever else is asked for first, such as another value or a save, has what is typed go before it.
$effect(() => {
  if (!touched) return;
  return typing(() => {
    const value = typed();
    touched = false;
    if (value)
      void functions.send(trigger, path, holder, value).then((why) => why && editor.warn(why));
  });
});

function type(typed: string): void {
  touched = true;
  written = typed;
  lit = "";
  refused = "";
}

async function take(value: GivenValue | null, way: Way): Promise<void> {
  if (busy) return;
  busy = true;
  const before = touched;
  // It goes now, and not once more as the box does.
  touched = false;
  refused = (await functions.set(value, way)) ?? "";
  busy = false;
  if (refused) touched = before;
}

/** Takes the one that is lit; with nothing typed and none picked, the value stays. */
function takeLit(way: Way): void {
  const offer = offers[at];
  if (offer) void take(offer.value, way);
  else if (!wanted) void take(null, way);
}

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  // The keys are the box's: neither the lines nor the grid under it get them.
  if (!event.ctrlKey && !event.metaKey) event.stopPropagation();
  const { key } = event;
  if (key === "Escape") {
    touched = false;
    functions.closeParameter();
  } else if (key === "Tab" && event.shiftKey) functions.step(-1);
  else if (key === "Tab" && !touched && at === 0) functions.step(1);
  else if (key === "Tab") takeLit("tab");
  else if (key === "Enter" && event.shiftKey && choices?.lines) return;
  else if (key === "Enter") takeLit("enter");
  else if (key === "ArrowDown" || key === "ArrowUp") {
    lit = offers[at + (key === "ArrowDown" ? 1 : -1)]?.key ?? offers[at]?.key ?? "";
  } else if (key === "Backspace" && text === "" && open.around.length > 1) {
    functions.openBeside(open.around.at(-1)?.path ?? "");
  } else return;
  event.preventDefault();
}

function begin(input: HTMLInputElement | HTMLTextAreaElement): void {
  box = input;
  input.focus({ preventScroll: true });
  // A card stands where the grid has it.
  if (input.closest("[data-lines]")) input.scrollIntoView?.({ block: "nearest" });
}

// What stands there at first is chosen, so that typing replaces it.
$effect(() => {
  if (start && box && !untrack(() => touched)) {
    box.value = start;
    box.select();
  }
});

// What is lit in the list shows on the map, once the user goes along it.
$effect(() => {
  editor.map.look(lit === "" ? null : (offers[at]?.value ?? null));
  return () => editor.map.look(null);
});

async function focus(): Promise<void> {
  await tick();
  box?.focus({ preventScroll: true });
}

const shared = $derived({
  role: "combobox",
  "aria-label": name,
  "aria-expanded": true,
  "aria-controls": list,
  "aria-activedescendant": offers[at] ? `${list}-${at}` : undefined,
  "aria-invalid": refused !== "",
  "data-value-box": "",
  placeholder: editor.map.preview || bare(held.text),
  spellcheck: false,
  autocomplete: "off",
  value: text,
  oninput: ({ currentTarget }: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) =>
    type(currentTarget.value),
  onkeydown,
  class: `nodrag nopan mx-px inline-block max-w-full min-w-16 rounded-[4px] border bg-deep px-[5px] align-baseline text-mono leading-[16px] text-normal outline-none [field-sizing:content] placeholder:text-muted ${
    refused ? "border-warning" : "border-accent"
  }`,
} as const);
</script>

{#if choices?.lines}
  <textarea rows="1" {...shared} class="{shared.class} max-h-60 resize-none" {@attach begin}></textarea>
{:else}
  <input {...shared} {@attach begin} />
{/if}
{#if box}
  <Popover
    label={name}
    anchor={box}
    large
    has={(target) => target.closest("[data-map-beside]") !== null}
    onclose={() => {
      // A click elsewhere: what was typed counts.
      const value = typed();
      if (value) void take(value, "click");
      else if (!busy) functions.closeParameter();
    }}
  >
    <ValuePanel
      {editor}
      {open}
      {choices}
      {offers}
      {more}
      {at}
      {list}
      {problem}
      {text}
      isTyping={touched && wanted.trim() !== ""}
      ontake={(value) => void take(value, "click")}
      ontype={(typed) => {
        type(typed);
        void focus();
      }}
    />
  </Popover>
{/if}
