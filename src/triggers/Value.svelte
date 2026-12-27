<script lang="ts">
/**
 * A value in a sentence: a button that opens it, which turns the word into a box. One that is made of others has those as buttons
 * inside it, so that `Owner of (Killing unit)` opens as a whole, or the unit alone.
 */
import type { FunctionView, ParameterView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { bare } from "./offers.ts";
import Value from "./Value.svelte";
import ValueBox from "./ValueBox.svelte";

type Props = {
  /** The trigger it is in. */
  trigger: number;
  /** The function on the card, or on the line, that it is in. */
  function: FunctionView;
  parameter: ParameterView;
  editor: TriggerEditor;
  /** Whether it is inside another value. */
  inner?: boolean;
};

let { trigger, function: function_, parameter, editor, inner = false }: Props = $props();

const open = $derived.by(() => {
  const { parameter: open } = editor;
  return open?.trigger === trigger && open.held.path === parameter.path ? open : null;
});
const isMissing = $derived(parameter.kind === "none");

/** What it is made of, when there is something to click both inside it and beside that. */
const parts = $derived.by(() => {
  const { function: made, index, value } = parameter;
  const all = made
    ? made.sentence
    : index
      ? [
          { text: `${value}[`, parameter: null },
          { text: index.text, parameter: index },
          { text: "]", parameter: null },
        ]
      : [];
  const values = all.some((part) => part.parameter);
  return values && all.some((part) => !part.parameter && part.text) ? all : null;
});
/** The words between the values open the whole of it. A comparison has only spaces there. */
const isWord = $derived.by(() => {
  const words = parts?.some((part) => !part.parameter && part.text.trim() !== "");
  return (text: string) => !words || text.trim() !== "";
});
const text = $derived(bare(parameter.text));
const first = $derived(parts?.findIndex((part) => !part.parameter && isWord(part.text)));

const show = () => editor.functions.openParameter(trigger, function_, parameter.path);

/** Has the focus again once its box is gone, on a card: the opened trigger has the keys of its lines. */
function rest(word: HTMLElement): void {
  $effect(() => {
    if (editor.opened || editor.here.rests !== parameter.path || editor.item?.id !== trigger)
      return;
    editor.here.rests = null;
    word.focus({ preventScroll: true });
  });
}

const look = $derived(
  inner
    ? `rounded-[3px] px-px ${isMissing ? "text-warning" : ""} underline decoration-dotted decoration-muted underline-offset-3 enabled:hover:bg-hover`
    : `mx-px rounded-[4px] border bg-raised px-[5px] text-mono leading-[16px] enabled:hover:border-accent ${
        isMissing ? "border-warning text-warning" : "border-line text-normal"
      }`,
);
</script>

{#if open}
  {#key `${open.function.id} ${parameter.path}`}<ValueBox {editor} {open} />{/key}
{:else if parts}<span
    class={inner
      ? ""
      : "mx-px rounded-[4px] border border-line bg-raised box-decoration-clone px-[3px] py-px text-mono text-normal has-[>button:hover]:border-accent"}
    role="group"
    aria-label={text}
    >{#each parts as part, at (at)}{#if part.parameter}<Value
          {trigger}
          function={function_}
          parameter={part.parameter}
          {editor}
          inner
        />{:else if !isWord(part.text)}{part.text}{:else}<button
          type="button"
          class="rounded-[3px] px-px text-left whitespace-pre-wrap enabled:hover:bg-hover"
          disabled={editor.readOnly}
          tabindex={at === first ? 0 : -1}
          aria-label={at === first ? text : undefined}
          aria-hidden={at === first ? undefined : "true"}
          data-parameter={at === first ? `${trigger} ${parameter.path}` : undefined}
          onclick={show}
          {@attach at === first && rest}>{part.text}</button
        >{/if}{/each}</span
  >{:else}<button
    type="button"
    class="max-w-full text-left {look}"
    disabled={editor.readOnly}
    data-parameter="{trigger} {parameter.path}"
    onclick={show}
    {@attach rest}>{text}</button
  >{/if}
