<script lang="ts">
/** A comment, in a box as tall as its text. What is typed is sent as in any box: when it is left, or when a save asks. */
import { untrack } from "svelte";
import { t, typedText } from "../controls/index.ts";

type Props = {
  value: string;
  disabled: boolean;
  /** The cursor goes in it as it comes. */
  focus?: boolean;
  /** Its height, which goes with its text between two bounds. */
  class: string;
  onsend: (text: string) => void;
};

let { value, disabled, focus = false, class: height, onsend }: Props = $props();

function typing(box: HTMLTextAreaElement): () => void {
  const typed = typedText(
    () => box.value,
    (text) => onsend(text),
  );
  $effect(() => {
    const text = value;
    if (!typed.holds()) box.value = text;
  });
  box.addEventListener("input", typed.changed);
  box.addEventListener("change", typed.send);
  if (untrack(() => focus)) box.focus({ preventScroll: true });
  return typed.send;
}
</script>

<textarea
  class="block w-full resize-none rounded-[5px] border border-line bg-raised px-1.5 py-1 text-normal outline-none [field-sizing:content] focus:border-accent disabled:opacity-60 {height}"
  aria-label={t("triggers.comment")}
  placeholder={t("triggers.comment")}
  {disabled}
  {@attach typing}
></textarea>
