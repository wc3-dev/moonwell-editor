<script lang="ts" module>
/** How wide a box of one line is: as its place, as its text, or as its cell in a table and at least as its text. */
const widths = {
  place: "w-full min-w-0",
  text: "min-w-[8ch] max-w-full field-sizing-content",
  cell: "w-full min-w-[6em] field-sizing-content",
};
</script>

<script lang="ts">
/** A text to type. One that can have several lines gets a box for them. */
import { tick } from "svelte";
import type { Attachment } from "svelte/attachments";
import type { HTMLInputAttributes } from "svelte/elements";
import { boxLook } from "./box.ts";
import { Draft } from "./draft.svelte.ts";
import { t } from "./text.ts";

type Props = {
  label: string;
  value: string;
  /** What it shows in place of its value until it has the cursor; null for the value. */
  resting?: string | null;
  /** What stands in the empty box. */
  placeholder?: string | undefined;
  /** Whether it can have several lines. */
  lines?: boolean;
  /** Takes another; gives false when it was refused. */
  onset: (value: string) => Promise<boolean>;
  /** What was refused is gone from the box. */
  dropped?: () => void;
  /** Gets the box itself, as it comes. */
  box?: Attachment<HTMLInputElement | HTMLTextAreaElement>;
  /** How it looks, by whether what was typed is refused. */
  look?: (wrong: boolean) => string;
  /** How wide it is. In its place, one of several lines is also as tall as they are; else it is three lines tall. */
  fit?: keyof typeof widths;
} & Pick<HTMLInputAttributes, "maxlength" | "spellcheck" | "disabled"> & { "data-field"?: string };

let {
  label,
  value,
  resting = null,
  placeholder,
  lines = false,
  onset,
  dropped,
  box,
  look = boxLook,
  fit = "place",
  spellcheck = false,
  ...rest
}: Props = $props();

let focused = $state(false);
// One with several lines stays while it has the cursor, though the text has one line by then: another box would not have it.
let kept = $state(false);
// A box of one line drops line ends, and one of several has its own.
const several = $derived(kept || lines || /[\r\n]/.test(value));
const shown = $derived(value.replace(/\r\n?/g, "\n"));
const instead = $derived(focused ? null : resting);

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
  spellcheck,
  oninput: (event: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) =>
    draft.type(event.currentTarget.value),
  onkeydown: (event: KeyboardEvent) => draft.key(event, several),
  onfocus: (event: { currentTarget: HTMLInputElement | HTMLTextAreaElement }) => {
    focused = true;
    // By the box itself: it can get the cursor back while what it is a value of goes, and its value cannot be read then.
    kept = event.currentTarget instanceof HTMLTextAreaElement;
    // All of it is selected when the user comes with Tab, and stays so when its value shows in place of what it is called.
    const { currentTarget } = event;
    const { selectionStart, selectionEnd, value: named } = currentTarget;
    if (resting !== null && selectionStart === 0 && selectionEnd === named.length) {
      void tick().then(() => currentTarget.select());
    }
  },
  onblur: () => {
    focused = false;
    kept = false;
    void draft.send();
  },
  ...rest,
});
</script>

{#if several}
  <textarea
    {...shared}
    class="block min-h-[4.5em] w-full min-w-0 resize-none px-1.5 {fit === 'place'
      ? 'max-h-80 [field-sizing:content]'
      : ''} {look(wrong)}"
    rows={fit === "place" ? undefined : 3}
    title={t("field.lines")}
    value={draft.text ?? shown}
    {@attach box}
  ></textarea>
{:else}
  <input
    {...shared}
    class="px-1.5 {widths[fit]} {look(wrong)}"
    autocomplete="off"
    title={instead === null ? undefined : value}
    value={draft.text ?? instead ?? shown}
    {@attach box}
  />
{/if}
