<script lang="ts">
/** Where the changed fields are, beside the scroll bar, as a code editor marks changed lines. A click on one goes there. */
import { tick } from "svelte";
import { t } from "../controls/index.ts";
import type { FieldPanel } from "./panel.svelte.ts";

let { panel }: { panel: FieldPanel } = $props();

/** How far down the fields it is, in percent. */
type Mark = { top: number; name: string; element: Element };
let marks = $state.raw<Mark[]>([]);

function measure(list: HTMLElement): void {
  // One that does not show has no height to go by.
  if (list.scrollHeight === 0) {
    marks = [];
    return;
  }
  const { top } = list.getBoundingClientRect();
  marks = [...list.querySelectorAll("[data-changed]")].map((element) => {
    const at = element.getBoundingClientRect().top - top + list.scrollTop;
    const name = element.getAttribute("aria-label") ?? element.textContent?.trim() ?? "";
    return { top: (at / list.scrollHeight) * 100, name, element };
  });
}

$effect(() => {
  const { list, categories } = panel;
  if (!list || categories.length === 0) {
    marks = [];
    return;
  }
  // A category that opens or closes, and a value that gets another line, move what is under them.
  const observer = new ResizeObserver(() => measure(list));
  observer.observe(list);
  let gone = false;
  void tick().then(() => {
    if (gone) return;
    for (const child of list.children) observer.observe(child);
    measure(list);
  });
  return () => {
    gone = true;
    observer.disconnect();
  };
});
</script>

<div class="pointer-events-none absolute inset-y-0 right-0 w-2" aria-hidden="true">
  {#each marks as { top, name, element }, at (at)}
    <button
      type="button"
      tabindex="-1"
      class="pointer-events-auto absolute right-0 h-[3px] w-full rounded-[1px] bg-changed/80 hover:bg-changed"
      style:top="{top}%"
      title={t("fields.mark", { field: name })}
      onclick={() => element.scrollIntoView({ block: "center" })}
    ></button>
  {/each}
</div>
