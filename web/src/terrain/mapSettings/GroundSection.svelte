<script lang="ts">
/** A part of the map's settings that changes the whole ground: what waits to be applied, what is wrong with it, and its buttons. */
import type { Snippet } from "svelte";
import { DialogButton, t } from "../../controls/index.ts";
import type { Asking } from "../dialogs/asking.svelte.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";

type Props = {
  editor: TerrainEditor;
  asking: Asking;
  /** Why what it is about could not be read; "" when it could. */
  problem: string;
  /** Whether something waits. */
  waits: boolean;
  onapply: () => unknown;
  ondiscard: () => void;
  children: Snippet;
};

let { editor, asking, problem, waits, onapply, ondiscard, children }: Props = $props();

// The page under the window may be one that has no map, or its own way to follow it, which goes well with this.
// svelte-ignore state_referenced_locally
editor.followMap();

const wrong = $derived(asking.refused || problem);
</script>

<div class="flex min-h-0 flex-1 flex-col">
  <div class="min-h-0 flex-1 overflow-auto px-2 pt-1.5">
    {@render children()}
    {#if wrong}<p class="mt-2 mb-0 text-warning" role="alert">{wrong}</p>{/if}
  </div>
  <div class="flex shrink-0 justify-end gap-1.5 px-2 pt-1.5 pb-2.5">
    <DialogButton look="primary" disabled={asking.busy || !waits} onclick={() => void onapply()}>
      {t("terrain.apply")}
    </DialogButton>
    <DialogButton disabled={asking.busy || !waits} onclick={ondiscard}>{t("terrain.applyNot")}</DialogButton>
  </div>
</div>
