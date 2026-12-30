<script lang="ts">
/**
 * The map beside the triggers. When the user has it stay, it has its own part of the stage. Else it lies over a part of it for as
 * long as the open value can be pointed at, on the side where the value is not, so that nothing under it moves.
 */
import { tick } from "svelte";
import { t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

type Props = { editor: TriggerEditor; stage: HTMLElement | undefined };

let { editor, stage }: Props = $props();

const { map } = $derived(editor);
let isLeft = $state(false);

/** How much of the stage it takes, as its class says. */
const part = 0.45;

$effect(() => {
  const path = editor.parameter?.held.path;
  if (!path || map.stays) return;
  void tick().then(() => {
    const box = stage?.querySelector("[data-value-box]")?.getBoundingClientRect();
    const all = stage?.getBoundingClientRect();
    if (!box || !all) return;
    // It stays where it is until the value is under it, as the user goes from one to the next.
    const [left, right] = [
      box.left < all.left + all.width * part,
      box.right > all.right - all.width * part,
    ];
    if (isLeft ? left : right)
      isLeft = right && !left ? true : box.left - all.left > all.right - box.right;
  });
});

/** The box that is open has the cursor again once something on the map was pressed. */
function giveBack(): void {
  void tick().then(() => {
    const box = stage?.querySelector<HTMLElement>("[data-value-box], [data-write-line]");
    box?.focus({ preventScroll: true });
  });
}
</script>

{#if map.shows && map.view}
  {@const { component: Map, props } = map.view}
  <div
    class={map.stays
      ? "w-[45%] shrink-0 border-l border-line"
      : `absolute inset-y-0 z-10 w-[45%] border-line shadow-[0_0_24px_rgb(0_0_0/0.5)] ${isLeft ? "left-0 border-r" : "right-0 border-l"}`}
    role="region"
    aria-label={t("triggers.map")}
    data-map-beside
    onpointerup={giveBack}
  >
    <Map {...props} />
  </div>
{/if}
