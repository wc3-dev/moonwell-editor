<script lang="ts">
/** The map's size, and the part of it that is played on. */
import { part, type SetBoundsArgs, toolRules } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import NumberRow from "../parts/NumberRow.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import { boundsOf, sizeAfter } from "./bounds.ts";
import EditDialog from "./EditDialog.svelte";

let { editor, onclose }: { editor: TerrainEditor; onclose: () => void } = $props();

const messages = part("terrain");

const { drawn } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

/** What was changed; null while nothing is. */
let edit = $state.raw<SetBoundsArgs | null>(null);
const { scene } = $derived(drawn);
const bounds = $derived(edit ?? (scene && boundsOf(scene)));
const size = $derived(scene && bounds && sizeAfter(scene, bounds));

const sides = [
  { name: t("terrain.edge.left"), added: "addLeft", outside: "left" },
  { name: t("terrain.edge.right"), added: "addRight", outside: "right" },
  { name: t("terrain.edge.top"), added: "addTop", outside: "top" },
  { name: t("terrain.edge.bottom"), added: "addBottom", outside: "bottom" },
] as const;
const steps = { step: toolRules.sizeStep, least: toolRules.leastSize, most: toolRules.mostSize };

async function apply(): Promise<void> {
  const bounds = edit;
  if (!bounds || (await asking.send(() => messages.setBounds(bounds)))) onclose();
}
</script>

<EditDialog
  title={t("terrain.bounds.title")}
  {asking}
  action={{ name: t("terrain.apply"), ready: bounds !== null, run: apply }}
  {onclose}
>
  {#if bounds && size}
    <div class="grid grid-cols-2 gap-x-4">
      <Section title={t("terrain.bounds.add")}>
        <Rows>
          {#each sides as { name, added } (added)}
            <NumberRow
              label={name}
              value={bounds[added]}
              step={toolRules.sizeStep}
              whole
              onset={(tiles) => (edit = { ...bounds, [added]: tiles })}
            />
          {/each}
        </Rows>
      </Section>
      <Section title={t("terrain.bounds.margins")}>
        <Rows>
          {#each sides as { name, outside } (outside)}
            <NumberRow
              label={name}
              value={bounds[outside]}
              least={0}
              whole
              onset={(tiles) => (edit = { ...bounds, [outside]: tiles })}
            />
          {/each}
        </Rows>
      </Section>
    </div>
    <p class="mt-2 mb-0">{t("terrain.bounds.now", size)}</p>
    <p class="mt-1 mb-0 text-faint">{t("terrain.bounds.hint", steps)}</p>
  {:else}
    <p class="m-0">{t("terrain.bounds.none")}</p>
  {/if}
</EditDialog>
