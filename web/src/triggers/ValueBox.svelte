<script lang="ts">
/**
 * The value that is open, in place of its word: a box to type in, with everything it can be in a list right under it. Enter takes the
 * one that is lit and Tab goes on to the next value; Esc leaves it as it is. A number or a text starts in the box, and what is typed
 * there counts once the box is left too. What is typed after one is taken is for the box that opens next.
 */
import { onDestroy, tick, untrack } from "svelte";
import type { GivenValue, ParameterChoices } from "../bridge/index.ts";
import { Popover, t, typing } from "../controls/index.ts";
import type { OpenInTrigger, TriggerEditor } from "./editor.svelte.ts";
import type { Way } from "./functionActions.ts";
import { giveWay } from "./giveWay.ts";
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
const start = $derived(choices ? startOf(choices) : "");
const here = untrack(() => editor.here);
const { ahead } = here;
here.ahead = "";
let written = $state(ahead);
let touched = $state(ahead !== "");
/** Whether what is typed was sent. It shows until the page has it, and is not sent once more. */
let isSent = $state(false);
const text = $derived(touched ? written : start);
let refused = $state("");
/** Whether one was taken, until the core has answered. */
let busy = false;
/** What is typed meanwhile; null for nothing. */
let next = $state.raw<string | null>(null);
/** What the box shows. */
const shown = $derived(next ?? text);
/** Goes up with everything that is typed or sent, so that an answer knows whether it is to the last. */
let turn = 0;
let isGone = false;
onDestroy(() => {
  isGone = true;
});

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

/** The value itself as a text, when it can be typed. */
function startOf({ object }: ParameterChoices): string {
  return held.kind === "value" && !object ? held.typed : "";
}

/** What is typed, once it is a value of its own and not the one that was there. */
function typed(choices: ParameterChoices | null, text: string): GivenValue | null {
  const value = choices && typedIn(choices, text, held.typed);
  return value === null || value === (choices && startOf(choices)) ? null : typedValue(value);
}

// Whatever else is asked for first, such as another value or a save, has what is typed go before it.
$effect(() => (touched && !isSent ? typing(send) : undefined));

/** Sends what is typed, and leaves it in the box. */
function send(): void {
  if (!touched || isSent) return;
  const text = written;
  const value = typed(choices, text);
  if (value) void sendNow(value);
  else if (!choices) {
    // What it can be is yet to come, as during a save. It is a value of its own only by that.
    isSent = true;
    const mine = ++turn;
    void functions.choices(trigger, path).then((choices) => {
      const value = typed(choices, text);
      if (value) void sendNow(value, mine);
      else if (mine === turn) isSent = false;
    });
  }
}

async function sendNow(value: GivenValue, mine = ++turn): Promise<void> {
  if (mine === turn) isSent = true;
  const why = await functions.send(trigger, path, holder, value);
  if (why && (isGone || mine !== turn)) editor.warn(why);
  if (mine !== turn) return;
  refused = why ?? "";
  settle();
}

/** The core has answered to what was sent last: the page has it now, or it stays to be mended. */
function settle(): void {
  if (!refused) touched = false;
  isSent = false;
}

function type(typed: string): void {
  if (busy) {
    next = typed;
    return;
  }
  turn++;
  touched = true;
  isSent = false;
  written = typed;
  lit = "";
  refused = "";
}

async function take(value: GivenValue | null, way: Way): Promise<void> {
  if (busy) return;
  busy = true;
  turn++;
  // It goes now, and not once more as the box does.
  isSent = true;
  const putBack = way === "away" ? null : box && giveWay(box);
  refused = (await functions.set(value, way, () => next ?? "")) ?? "";
  busy = false;
  next = null;
  settle();
  void putBack?.();
}

/** Takes the one that is lit; with nothing typed and none picked, the value stays, as does one that was sent. */
async function takeLit(way: Way): Promise<void> {
  let putBack: (() => Promise<void>) | undefined;
  if (!choices && touched) {
    busy = true;
    putBack = box && giveWay(box);
    await functions.choices(trigger, path);
    busy = false;
    if (isGone) return;
  }
  const offer = offers[at];
  if (isSent && at === 0) void take(null, way);
  else if (offer) void take(offer.value, way);
  else if (!wanted) void take(null, way);
  else {
    // Nothing is taken, so what came after it is no value's either.
    next = null;
    void putBack?.();
  }
}

/** The user has gone to something else, and what was typed counts. */
function leave(): void {
  if (busy) return;
  const value = isSent ? null : typed(choices, text);
  if (value) void take(value, "away");
  else {
    send();
    functions.closeParameter();
  }
}

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  // The keys are the box's: the lines under it get none of them.
  if (!event.ctrlKey && !event.metaKey) event.stopPropagation();
  const { key } = event;
  if (key === "Escape") {
    touched = false;
    functions.closeParameter();
  } else if (key === "Tab" && event.shiftKey) functions.step(-1);
  else if (key === "Enter" && event.shiftKey && choices?.lines) return;
  else if (key === "Tab" || key === "Enter") {
    const isAsItWas = !touched && at === 0;
    if (key === "Tab" && isAsItWas && !busy) functions.step(1);
    else if (!busy) void takeLit(key === "Tab" ? "tab" : "enter");
  } else if (busy) return;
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
  input.scrollIntoView?.({ block: "nearest" });
}

// What stands there at first is chosen, so that typing replaces it. What comes in its place later leaves the cursor alone.
let isFirst = true;
$effect(() => {
  if (!start || !box || !isFirst) return;
  isFirst = false;
  if (turn > 0 || untrack(() => touched)) return;
  box.value = start;
  box.select();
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
  placeholder: editor.map.preview || bare(held),
  spellcheck: false,
  autocomplete: "off",
  value: shown,
  oninput: ({ currentTarget }: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) =>
    type(currentTarget.value),
  onkeydown,
  class: `mx-px inline-block max-w-full min-w-16 rounded-[4px] border bg-deep px-[5px] align-baseline text-mono leading-[16px] text-normal outline-none [field-sizing:content] placeholder:text-muted ${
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
    waits
    has={(target) => target.closest("[data-map-beside]") !== null}
    onclose={leave}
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
      ontype={(typed, byKey) => {
        type(typed);
        if (!byKey) void focus();
      }}
    />
  </Popover>
{/if}
