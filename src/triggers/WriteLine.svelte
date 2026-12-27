<script lang="ts">
/**
 * A line that is written in the trigger itself: a new event, condition or action, or other words for one. It takes a few words in any
 * order, such as `add 50 gold killing owner`, and shows under them what they mean before Enter does it. With nothing typed yet the
 * game's functions are there by their category.
 */
import { tick, untrack } from "svelte";
import type { Meaning } from "../bridge/index.ts";
import { errorText } from "../bridge/index.ts";
import { Popover, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { isOf, listKinds, type Taken, type Way } from "./functionActions.ts";
import type { Writing } from "./here.svelte.ts";
import { addsName } from "./menus.ts";
import WritePanel from "./WritePanel.svelte";

type Props = { editor: TriggerEditor; writing: Writing };

let { editor, writing }: Props = $props();

const { catalog, functions } = $derived(editor);
const { any, kind: list, replaces } = untrack(() => writing.place);
/** Null for an event, a condition or an action. */
const kind = any ? null : list;
const name = replaces
  ? t("triggers.changeFunction")
  : kind
    ? addsName(kind)
    : t("command.addFunction");
const hints = {
  event: t("triggers.write.event"),
  condition: t("triggers.write.condition"),
  action: t("triggers.write.action"),
};
const id = $props.id();

/** How tall the panel is at most, in pixels. */
const panelHeight = 400;

let box: HTMLInputElement | undefined = $state();
let meanings = $state.raw<Meaning[]>([]);
/** Whether those are of the text that is typed now. */
let reading: Promise<void> = Promise.resolve();
let refused = $state("");
/** The category whose functions show; "" for those that are used most. */
let category = $state("");
/** The place of the one that is lit. */
let at = $state(0);
let busy = false;

const isTyping = $derived(writing.text.trim() !== "");

/** The functions to pick from while nothing is typed. */
const offered = $derived.by(() => {
  const all = (catalog?.functions ?? []).filter((each) => isOf(each, kind));
  if (category) {
    return all
      .filter((each) => each.category === category)
      .toSorted((one, other) => one.title.localeCompare(other.title));
  }
  return all
    .filter(({ often }) => often !== null)
    .toSorted(
      (one, other) =>
        listKinds.indexOf(one.kind) - listKinds.indexOf(other.kind) ||
        (one.often ?? 0) - (other.often ?? 0),
    );
});
const count = $derived(isTyping ? meanings.length : offered.length);
const lit = $derived(Math.min(at, Math.max(count - 1, 0)));

$effect(() => {
  const { text } = writing;
  void writing.pointed;
  refused = "";
  if (text.trim() === "") {
    meanings = [];
    return;
  }
  let isLast = true;
  reading = untrack(() => functions.meanings(writing)).then(
    (found) => {
      if (!isLast) return;
      meanings = found;
      at = 0;
    },
    (error: unknown) => {
      if (isLast) refused = errorText(error);
    },
  );
  return () => {
    isLast = false;
  };
});

async function take(index: number, way: Way): Promise<void> {
  if (busy) return;
  busy = true;
  // What is typed last may not have been read yet.
  await reading;
  const taken = isTyping ? meanings[index] : bareOf(index);
  if (taken) refused = (await functions.take(writing, taken, way)) ?? "";
  busy = false;
}

function bareOf(index: number): Taken | undefined {
  const entry = offered[index];
  return entry && { kind: entry.kind, name: entry.name, values: [], test: null, changes: false };
}

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  const { key } = event;
  if (key === "Escape") functions.stopWriting();
  else if (key === "Enter") void take(lit, "enter");
  else if (key === "Tab" && !event.shiftKey) void take(lit, "tab");
  else if (key === "ArrowDown") at = Math.min(lit + 1, count - 1);
  else if (key === "ArrowUp") at = Math.max(lit - 1, 0);
  else {
    if (!event.ctrlKey && !event.metaKey) event.stopPropagation();
    return;
  }
  event.preventDefault();
  event.stopPropagation();
}

function begin(input: HTMLInputElement): void {
  box = input;
  input.focus({ preventScroll: true });
  // On a card the grid brings it into view.
  const lines = input.closest("[data-lines]");
  if (!lines) return;
  input.scrollIntoView?.({ block: "nearest" });
  // The panel goes under it, and not over the lines that were just written.
  const under = window.innerHeight - input.getBoundingClientRect().bottom;
  if (under < panelHeight) lines.scrollBy?.(0, panelHeight - under);
}

// A name that was clicked on the map is in the line, and the user types on.
$effect(() => {
  if (writing.pointed.length > 0) void tick().then(() => box?.focus({ preventScroll: true }));
});
</script>

<input
  class="nodrag nopan block w-full scroll-mt-24 rounded-[4px] border bg-deep px-2 py-[3px] text-normal outline-none placeholder:text-faint {refused
    ? 'border-warning'
    : 'border-accent'}"
  role="combobox"
  aria-label={name}
  aria-expanded="true"
  aria-controls={id}
  aria-activedescendant={count > 0 ? `${id}-${lit}` : undefined}
  placeholder={kind ? hints[kind] : t("triggers.write.any")}
  spellcheck="false"
  autocomplete="off"
  data-write-line
  bind:value={writing.text}
  {onkeydown}
  {@attach begin}
/>
{#if box && catalog}
  <Popover
    label={name}
    anchor={box}
    large
    has={(target) => target.closest("[data-map-beside]") !== null}
    onclose={() => !busy && functions.stopWriting()}
  >
    <WritePanel
      {editor}
      {catalog}
      {kind}
      list={id}
      meanings={isTyping ? meanings : null}
      {offered}
      bind:category
      bind:at={() => lit, (index) => (at = index)}
      {refused}
      ontake={(index) => void take(index, "click")}
    />
  </Popover>
{/if}
