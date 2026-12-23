<script lang="ts">
/**
 * One field: its name, and its value in a box. Enter or leaving the box sends what was typed, Esc puts the value back. A
 * value the core refuses stays in the box, with the reason under it.
 */
import { onDestroy, untrack } from "svelte";
import type { FieldView } from "../bridge/index.ts";
import { t, typing } from "../controls/index.ts";

type Props = {
  field: FieldView;
  /** True to show the field's id after its name. */
  showId: boolean;
  /** False for an object that cannot be edited. */
  editable: boolean;
  /** Sends a value. Gives why it was refused, or null once the field has it. */
  onset: (value: string) => Promise<string | null>;
};

let { field, showId, editable, onset }: Props = $props();

const id = $props.id();

// What was typed and the field does not have yet; null shows the field's value.
let typed = $state<string | null>(null);
let problem = $state("");
// What was sent last, on its way or refused: leaving the box does not send it again.
let sent: string | null = null;
let onItsWay = false;
// Set while something is typed. It is registered as the user types, so a click right after already finds it.
let stopTyping: (() => void) | null = null;

function type(text: string | null): void {
  typed = text;
  if (text === null) {
    stopTyping?.();
    stopTyping = null;
  } else {
    stopTyping ??= typing(send);
  }
}

function putBack(): void {
  type(null);
  sent = null;
  problem = "";
}

async function send(): Promise<void> {
  if (typed === null || typed === sent) return;
  if (typed === field.value) {
    putBack();
    return;
  }
  const value = typed;
  sent = value;
  onItsWay = true;
  const refused = await onset(value);
  onItsWay = false;
  problem = refused ?? "";
  if (refused !== null) return;
  sent = null;
  // More may have been typed meanwhile.
  if (typed === value) type(null);
}

// Another value from elsewhere, such as an undo, takes the place of what was typed. Only this field's counts: an edit of
// another field makes this one anew with the same value, and must not take what is being typed here.
const value = $derived(field.value);
$effect(() => {
  value;
  untrack(() => {
    if (!onItsWay) putBack();
  });
});

onDestroy(() => stopTyping?.());

function oninput(event: { currentTarget: HTMLInputElement | HTMLTextAreaElement }): void {
  sent = null;
  type(event.currentTarget.value);
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Enter" && !event.shiftKey) {
    event.preventDefault();
    if (!event.isComposing) void send();
  } else if (event.key === "Escape" && (typed !== null || problem)) {
    event.preventDefault();
    event.stopPropagation();
    putBack();
  }
}

const box = $derived(
  `min-w-[8ch] max-w-full rounded-ui border px-1.5 py-px font-mono text-mono outline-none placeholder:text-faint focus:border-solid focus:border-accent focus:bg-field ${
    problem || field.warning
      ? "border-warning bg-warning-background"
      : "border-transparent bg-transparent hover:border-dashed hover:border-muted"
  } ${field.changed ? "text-changed" : "text-normal"}`,
);
const note = $derived(problem || field.warning);
const shared = $derived({
  "aria-labelledby": `${id}-name`,
  "aria-invalid": problem !== "",
  "aria-describedby": note ? `${id}-note` : undefined,
  readonly: !editable,
  maxlength: field.maxLength ?? undefined,
  placeholder: t("field.empty"),
  spellcheck: false,
  title: field.changed ? t("field.standard", { value: field.base }) : undefined,
});
</script>

<div
  class="grid min-h-6 grid-cols-[8px_minmax(140px,280px)_minmax(120px,1fr)] items-center border-b border-line-faint hover:bg-raised"
>
  <span class="h-full w-[3px] justify-self-center {field.changed ? 'bg-changed' : ''}"></span>
  <span class="flex items-center self-stretch border-r border-line-faint pr-2 pl-0.5" id="{id}-name">
    {field.label}
    {#if showId}<span class="ml-1.5 font-mono text-mono text-faint">{field.id}</span>{/if}
  </span>
  <span class="flex min-w-0 px-1">
    {#if field.value.includes("\n")}
      <!-- A text box of one line would drop the line ends. -->
      <textarea
        {...shared}
        class="{box} w-full resize-none"
        rows="3"
        value={typed ?? field.value}
        {oninput}
        {onkeydown}
        onblur={send}
      ></textarea>
    {:else}
      <input
        {...shared}
        class="{box} field-sizing-content"
        value={typed ?? field.value}
        {oninput}
        {onkeydown}
        onblur={send}
      />
    {/if}
  </span>
  {#if note}
    <span class="col-start-2 col-end-4 pr-2 pb-1.5 text-warning" id="{id}-note" role={problem ? "alert" : undefined}>
      {note}
    </span>
  {/if}
</div>
