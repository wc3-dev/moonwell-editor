<script lang="ts">
/**
 * Where a button is on the game's command card, four wide and three high (mdlsvensson, 2026-10-27): a click on a place sets
 * its X and Y as one edit. Any other place, such as -11 for a button that does not show, is typed in the fields.
 */
import LayoutGrid from "@lucide/svelte/icons/layout-grid";
import { IconButton, Popover, t } from "../controls/index.ts";
import type { ButtonPlace } from "./rows.ts";

type Props = {
  place: ButtonPlace;
  onpick: (x: number, y: number) => void;
};

let { place, onpick }: Props = $props();

let button = $state<HTMLButtonElement>();
let open = $state(false);
let card = $state<HTMLElement>();

const places = [0, 1, 2].flatMap((y) => [0, 1, 2, 3].map((x) => ({ x, y })));
const [x, y] = $derived([Number(place.x.value), Number(place.y.value)]);
const name = $derived(place.x.label.replace(/\s*\(X\)$/, ""));
</script>

<IconButton
  name={t("card.pick", { field: name })}
  title={t("card.pickTitle")}
  icon={LayoutGrid}
  {open}
  bind:element={button}
  onclick={() => (open = !open)}
/>

{#if open && button}
  <Popover
    label={t("card.name")}
    anchor={button}
    first={() => card?.querySelector<HTMLElement>("[aria-pressed=true]") ?? card?.querySelector("button")}
    onclose={() => (open = false)}
  >
    <div class="p-1">
      <p class="m-0 mb-2 text-muted">{t("card.heading")}</p>
      <div class="grid grid-cols-4 gap-1" role="group" aria-label={t("card.name")} bind:this={card}>
        {#each places as at (`${at.x},${at.y}`)}
          {@const here = at.x === x && at.y === y}
          <button
            type="button"
            class="flex size-10 items-center justify-center rounded-ui border font-mono text-mono {here
              ? 'border-accent bg-accent-background text-accent-text'
              : 'border-transparent bg-field text-faint hover:border-muted hover:text-normal'}"
            title={t("card.place", at)}
            aria-pressed={here}
            onclick={() => {
              open = false;
              button?.focus();
              onpick(at.x, at.y);
            }}
          >
            {at.x},{at.y}
          </button>
        {/each}
      </div>
    </div>
  </Popover>
{/if}
