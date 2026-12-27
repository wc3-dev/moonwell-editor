<script lang="ts">
/** A comment, in a box as tall as its text. What is typed is sent as in any box: when it is left, or when a save asks. */
import { on } from "svelte/events";
import { t, typedText } from "../controls/index.ts";

type Props = {
  value: string;
  disabled: boolean;
  /** Whether the user asked for it, until it has the cursor. */
  asked?: boolean;
  /** Its height, which goes with its text between two bounds. */
  class: string;
  onsend: (text: string) => void;
};

let { value, disabled, asked = $bindable(false), class: height, onsend }: Props = $props();

function typing(box: HTMLTextAreaElement): () => void {
  const typed = typedText(
    () => box.value,
    (text) => onsend(text),
  );
  $effect(() => {
    const text = value;
    if (!typed.holds()) box.value = text;
  });
  // Not `change`: the browser tells of none for a text that is again as it was when the cursor came, and a save may have had
  // another one go meanwhile.
  const stops = [on(box, "input", typed.changed), on(box, "blur", typed.send)];
  $effect(() => {
    if (!asked) return;
    asked = false;
    box.focus({ preventScroll: true });
  });
  return () => {
    typed.send();
    for (const stop of stops) stop();
  };
}
</script>

<textarea
  class="block w-full resize-none rounded-[5px] border border-line bg-raised px-1.5 py-1 text-normal outline-none [field-sizing:content] focus:border-accent disabled:opacity-60 {height}"
  aria-label={t("triggers.comment")}
  placeholder={t("triggers.comment")}
  {disabled}
  {@attach typing}
></textarea>
