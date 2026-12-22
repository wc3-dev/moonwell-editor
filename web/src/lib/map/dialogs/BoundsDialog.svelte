<script lang="ts">
/** The map's size and the part of it that is played on, World Editor's Camera Bounds and Map Size. */
import { terrainWhole } from "../../api.ts";
import type { BoundsEdit } from "../../bridge.gen.ts";
import { type TextKey, t } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import NumberRow from "../NumberRow.svelte";
import { mapActions } from "../terrainTools.svelte.ts";
import { sizedMap } from "../wholeMap.ts";

type Props = { mode: string; onclose: () => void };

let { mode, onclose }: Props = $props();

const scene = mapActions.now?.scene() ?? null;
const [columns, rows] = [
  Math.max((scene?.columns ?? 1) - 1, 0),
  Math.max((scene?.rows ?? 1) - 1, 0),
];
const bounds = scene?.bounds ?? null;

let edit = $state<BoundsEdit>({
  addLeft: 0,
  addBottom: 0,
  addRight: 0,
  addTop: 0,
  left: bounds?.left ?? 0,
  bottom: bounds?.bottom ?? 0,
  right: bounds?.right ?? 0,
  top: bounds?.top ?? 0,
});
let refused = $state("");
let busy = $state(false);

const now = $derived(sizedMap(columns, rows, edit));
const sides: { add: keyof BoundsEdit; margin: keyof BoundsEdit; key: TextKey }[] = [
  { add: "addLeft", margin: "left", key: "terrain.edge.left" },
  { add: "addRight", margin: "right", key: "terrain.edge.right" },
  { add: "addTop", margin: "top", key: "terrain.edge.top" },
  { add: "addBottom", margin: "bottom", key: "terrain.edge.bottom" },
];

async function apply(): Promise<void> {
  busy = true;
  const result = await mapActions.now?.whole(() =>
    terrainWhole.bounds($state.snapshot(edit), mode),
  );
  busy = false;
  if (typeof result === "string") refused = result;
  else onclose();
}
</script>

<Dialog title={t("terrain.menu.bounds")} oncancel={onclose}>
  {#if bounds}
    <div class="grid grid-cols-2 gap-x-4">
      <section>
        <h3 class="m-0 mb-1 text-small text-faint">{t("terrain.bounds.add")}</h3>
        <div class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
          {#each sides as { add, key } (add)}
            <NumberRow label={t(key)} value={edit[add]} step={32} onset={(to) => (edit[add] = Math.round(to))} />
          {/each}
        </div>
      </section>
      <section>
        <h3 class="m-0 mb-1 text-small text-faint">{t("terrain.bounds.margins")}</h3>
        <div class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
          {#each sides as { margin, key } (margin)}
            <NumberRow label={t(key)} value={edit[margin]} min={0} step={1} onset={(to) => (edit[margin] = Math.round(to))} />
          {/each}
        </div>
      </section>
    </div>
    <p class="mb-0 mt-2">
      {t("terrain.bounds.now", { across: now.columns, up: now.rows, playAcross: now.playColumns, playUp: now.playRows })}
    </p>
    <p class="mb-0 mt-1 text-faint">{t("terrain.bounds.hint")}</p>
  {:else}
    <p class="m-0">{t("terrain.bounds.none")}</p>
  {/if}
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={onclose}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" disabled={busy || !bounds} onclick={apply}>{t("terrain.apply")}</DialogButton>
  {/snippet}
</Dialog>
