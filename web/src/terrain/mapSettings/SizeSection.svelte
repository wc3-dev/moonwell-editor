<script lang="ts">
/** The map's size, dragged on the map from above or typed, and how much of it at each side is not played on. */
import { part, type SetBoundsArgs, toolRules } from "../../bridge/index.ts";
import { IconButton, icons, NumberRow, Rows, Section, t } from "../../controls/index.ts";
import { Asking } from "../dialogs/asking.svelte.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { boundsOf, resized, sizeAfter } from "./bounds.ts";
import GroundSection from "./GroundSection.svelte";
import type { GroundEdits } from "./groundEdits.svelte.ts";
import SizeFrame from "./SizeFrame.svelte";

let { edits, editor }: { edits: GroundEdits; editor: TerrainEditor } = $props();

const messages = part("terrain");

const { drawn } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

const { scene } = $derived(drawn);
const now = $derived(scene && boundsOf(scene));
/** What an edit is made from. */
const from = $derived(scene && [scene.columns, scene.rows, now]);
/** What was changed; null while nothing is. */
const edit = $derived(edits.size.of(from));
const bounds = $derived(edit ?? now);
const size = $derived(scene && bounds && sizeAfter(scene, bounds));
const cuts = $derived(
  bounds !== null && Math.min(bounds.addLeft, bounds.addRight, bounds.addBottom, bounds.addTop) < 0,
);

/** What the width stays to the height: the map's own to begin with. Null for anything. */
const ratio = $derived(
  edits.locked === undefined && scene
    ? (scene.columns - 1) / (scene.rows - 1)
    : (edits.locked ?? null),
);

const margins = [
  { name: t("terrain.edge.left"), side: "left" },
  { name: t("terrain.edge.right"), side: "right" },
  { name: t("terrain.edge.top"), side: "top" },
  { name: t("terrain.edge.bottom"), side: "bottom" },
] as const;
const steps = { step: toolRules.sizeStep, least: toolRules.leastSize, most: toolRules.mostSize };
const limits = { ...steps, whole: true };

const change = (edit: SetBoundsArgs) => edits.size.set(edit, from);

async function apply(): Promise<void> {
  const bounds = edit;
  if (bounds && (await asking.send(() => messages.setBounds(bounds)))) edits.dropSize();
}
</script>

<GroundSection
  {editor}
  {asking}
  problem={drawn.ready ? "" : drawn.problem}
  waits={edit !== null}
  onapply={apply}
  ondiscard={() => edits.dropSize()}
>
  {#if scene && bounds && size}
    <div class="grid grid-cols-[minmax(0,1fr)_190px] gap-x-4">
      <SizeFrame {editor} map={scene} edit={bounds} {ratio} onset={change} />
      <div class="flex flex-col gap-4">
        <Section title={t("terrain.bounds.size")}>
          <div class="flex items-center gap-1.5">
            <div class="min-w-0 flex-1">
              <Rows>
                <NumberRow
                  label={t("terrain.bounds.width")}
                  value={size.across}
                  {...limits}
                  onset={(across) =>
                    change(resized(scene, bounds, { across, up: size.up }, ratio))}
                />
                <NumberRow
                  label={t("terrain.bounds.height")}
                  value={size.up}
                  {...limits}
                  onset={(up) =>
                    change(resized(scene, bounds, { across: ratio ? up * ratio : size.across, up }, ratio))}
                />
              </Rows>
            </div>
            <IconButton
              name={t("terrain.bounds.lock")}
              icon={ratio === null ? icons.lockOpen : icons.lock}
              pressed={ratio !== null}
              size={15}
              class="rounded-ui p-1.5"
              onclick={() => (edits.locked = ratio === null ? size.across / size.up : null)}
            />
          </div>
        </Section>
        <Section title={t("terrain.bounds.margins")}>
          <Rows>
            {#each margins as { name, side } (side)}
              <NumberRow
                label={name}
                value={bounds[side]}
                least={0}
                whole
                onset={(tiles) => change({ ...bounds, [side]: tiles })}
              />
            {/each}
          </Rows>
          <p class="mt-2 mb-0 text-muted">
            {t("terrain.bounds.playable", { across: size.playAcross, up: size.playUp })}
          </p>
        </Section>
        {#if cuts}<p class="m-0 text-warning">{t("terrain.bounds.cuts")}</p>{/if}
        <p class="mt-auto mb-0 text-faint">{t("terrain.bounds.hint", steps)}</p>
      </div>
    </div>
  {:else if drawn.ready}
    <p class="m-0">{t("terrain.bounds.none")}</p>
  {:else if !drawn.problem}
    <p class="m-0">{t("terrain.loading")}</p>
  {/if}
</GroundSection>
