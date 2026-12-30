<script lang="ts">
/**
 * A line that is written in the trigger itself: a new event, condition or action, or other words for one. It takes a few words in any
 * order, such as `add 50 gold killing owner`, and shows under them what they mean before Enter does it. With nothing typed yet the
 * game's functions are there by their category.
 */
import { tick, untrack } from "svelte";
import type { FunctionKind, Meaning } from "../bridge/index.ts";
import { errorText } from "../bridge/index.ts";
import { Popover, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { isOf, listKinds, type Taken, type Way } from "./functionActions.ts";
import { giveWay } from "./giveWay.ts";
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
/** What the text that is typed now means: none when the core cannot say. */
let reading: Promise<Meaning[]> = Promise.resolve([]);
/** Whether those are the ones that show. */
let isRead = true;
let refused = $state("");
/** Whether one was taken, until the core has answered. */
let busy = false;

/** The function that another one is to take the place of. The lists start on it, so that Enter changes nothing. */
const changed = untrack(() => (replaces ? functions.changedBy(writing) : null));
const isChanged = (each: { kind: FunctionKind; name: string } | undefined): boolean =>
  each !== undefined && each.kind === changed?.kind && each.name === changed.name;
/** The category whose functions show; "" for those that are used most. */
let category = $state(untrack(() => catalog?.functions.find(isChanged)?.category ?? ""));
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
/** The place of the one that is lit. */
let at = $state(0);
/** Whether the user has gone to one in the lists. */
let hasGone = false;

const isTyping = $derived(writing.text.trim() !== "");
const count = $derived(isTyping ? meanings.length : offered.length);
const lit = $derived(Math.min(at, Math.max(count - 1, 0)));

$effect(() => {
  const { text } = writing;
  void writing.pointed;
  refused = "";
  if (text.trim() === "") {
    meanings = [];
    if (!hasGone) at = untrack(() => Math.max(offered.findIndex(isChanged), 0));
    return;
  }
  let isLast = true;
  isRead = false;
  reading = untrack(() => functions.meanings(writing)).then(
    (found) => {
      if (isLast) {
        meanings = found;
        at = 0;
        isRead = true;
      }
      return found;
    },
    (error: unknown) => {
      if (isLast) refused = errorText(error);
      return [];
    },
  );
  return () => {
    isLast = false;
  };
});

/** The one in the list at a place. */
const listed = (index: number): Taken | undefined => (isTyping ? meanings[index] : bareOf(index));

/** Takes the one that is lit. What is typed last may not have been read yet: then it is the best that this can mean. */
function takeLit(way: Way): void {
  const picked = !isTyping || isRead ? listed(lit) : reading.then(([best]) => best);
  const isSame = replaces && !isTyping && (!hasGone || isChanged(offered[lit]));
  if (isSame && way === "enter") functions.stopWriting();
  else void take(picked, way);
}

async function take(
  picked: Taken | undefined | Promise<Taken | undefined>,
  way: Way,
): Promise<void> {
  if (busy) return;
  busy = true;
  const putBack = box && giveWay(box);
  const taken = await picked;
  if (taken) refused = (await functions.take(writing, taken, way)) ?? "";
  busy = false;
  writing.next = null;
  void putBack?.();
}

function bareOf(index: number): Taken | undefined {
  const entry = offered[index];
  return entry && { kind: entry.kind, name: entry.name, values: [], test: null, changes: false };
}

function go(index: number): void {
  at = index;
  hasGone = true;
}

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  const { key } = event;
  if (key === "Escape") functions.stopWriting();
  else if (key === "Enter") takeLit("enter");
  else if (key === "Tab" && !event.shiftKey) takeLit("tab");
  else if (key === "ArrowDown") go(Math.min(lit + 1, count - 1));
  else if (key === "ArrowUp") go(Math.max(lit - 1, 0));
  else {
    if (!event.ctrlKey && !event.metaKey) event.stopPropagation();
    return;
  }
  event.preventDefault();
  event.stopPropagation();
}

function type(text: string): void {
  if (busy) writing.next = text;
  else writing.text = text;
}

function begin(input: HTMLInputElement): void {
  box = input;
  input.focus({ preventScroll: true });
  input.scrollIntoView?.({ block: "nearest" });
  // The panel goes under it, and not over the lines that were just written.
  const under = window.innerHeight - input.getBoundingClientRect().bottom;
  if (under < panelHeight) input.closest("[data-lines]")?.scrollBy?.(0, panelHeight - under);
}

// A name that was clicked on the map is in the line, and the user types on.
$effect(() => {
  if (writing.pointed.length > 0) void tick().then(() => box?.focus({ preventScroll: true }));
});
</script>

<input
  class="block w-full scroll-mt-24 rounded-[4px] border bg-deep px-2 py-[3px] text-normal outline-none placeholder:text-faint {refused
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
  bind:value={() => writing.next ?? writing.text, type}
  {onkeydown}
  {@attach begin}
/>
{#if box && catalog}
  <Popover
    label={name}
    anchor={box}
    large
    waits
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
      bind:at={() => lit, go}
      {refused}
      ontake={(index) => void take(listed(index), "click")}
    />
  </Popover>
{/if}
