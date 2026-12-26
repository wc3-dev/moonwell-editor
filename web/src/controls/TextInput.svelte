<script lang="ts">
/** A text to type. One that can have several lines gets a box as tall as they are. */
import type { Attachment } from "svelte/attachments";
import { boxLook } from "./box.ts";
import { Draft } from "./draft.svelte.ts";
import { t } from "./text.ts";

type Props = {
  label: string;
  value: string;
  /** What stands in the empty box. */
  placeholder?: string;
  /** Whether it can have several lines. */
  lines?: boolean;
  /** Takes another; gives false when it was refused. */
  onset: (value: string) => Promise<boolean>;
  /** What was refused is gone from the box. */
  dropped?: () => void;
  /** Gets the box itself, as it comes. */
  box?: Attachment<HTMLInputElement | HTMLTextAreaElement>;
};

let { label, value, placeholder, lines = false, onset, dropped, box }: Props = $props();

// A box of one line drops line ends, and one of several has its own.
const several = $derived(lines || /[\r\n]/.test(value));
const shown = $derived(value.replace(/\r\n?/g, "\n"));

let wrong = $state(false);
const draft = new Draft({
  value: () => shown,
  send: async (typed) => {
    wrong = !(await onset(typed));
    return !wrong;
  },
  dropped: () => {
    wrong = false;
    dropped?.();
  },
});

const shared = $derived({
  "aria-label": label,
  "aria-invalid": wrong,
  placeholder,
  spellcheck: false,
  value: draft.text ?? shown,
  oninput: (event: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) =>
    draft.type(event.currentTarget.value),
  onkeydown: (event: KeyboardEvent) => draft.key(event, several),
  onblur: draft.send,
});
</script>

{#if several}
  <textarea
    {...shared}
    class="block max-h-80 min-h-[4.5em] w-full min-w-0 resize-none px-1.5 [field-sizing:content] {boxLook(wrong)}"
    title={t("field.lines")}
    {@attach box}
  ></textarea>
{:else}
  <input {...shared} class="w-full min-w-0 px-1.5 {boxLook(wrong)}" autocomplete="off" {@attach box} />
{/if}
