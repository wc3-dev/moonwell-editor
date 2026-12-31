<script lang="ts">
/** An object's fields by category, each of which opens and closes. */
import { onMount } from "svelte";
import { PopMenu, t, tCount } from "../controls/index.ts";
import { ValueSection } from "../values/index.ts";
import ChangeMarks from "./ChangeMarks.svelte";
import FieldRow from "./FieldRow.svelte";
import Later from "./Later.svelte";
import LevelGrid from "./LevelGrid.svelte";
import { columnWidth } from "./measure.ts";
import type { FieldPanel } from "./panel.svelte.ts";
import { blocksOf, countOf, isChanged, isTotal, runsOf } from "./rows.ts";
import TotalRow from "./TotalRow.svelte";

let { panel }: { panel: FieldPanel } = $props();

// Every field counts, shown or not, so the values stay where they are while the filter changes.
let fontsReady = $state(false);
void document.fonts?.ready.then(() => {
  fontsReady = true;
});
const names = $derived.by(() => {
  void fontsReady;
  return columnWidth(
    panel.everyCategory.flatMap(({ rows }) => rows),
    panel.showIds,
  );
});

// After a look at another page they are where they were.
onMount(() => {
  const { list, object } = panel;
  if (list && object) list.scrollTop = panel.scrolledOf(object) ?? 0;
});

/** Why no field shows. */
const none = $derived.by(() => {
  const fields = panel.object?.fields ?? [];
  if (fields.length === 0) return t("fields.none");
  if (panel.changedOnly && !panel.filter && !fields.some(({ changed }) => changed)) {
    return panel.kind ? t("fields.noneChanged") : t("fields.noneChangedSettings");
  }
  return t("fields.noneMatch");
});
</script>

<div class="relative flex min-h-0 flex-1">
  <div
    class="min-h-0 flex-1 overflow-auto pb-16"
    style:--names="{names}px"
    bind:this={panel.list}
    onscroll={panel.keepScroll}
  >
    {#if panel.categories.length === 0}
      <p class="mx-2 mt-1.5 text-muted">
        {none}
      </p>
    {/if}

    <!-- Another object's boxes are made anew, so nothing typed for one shows in the next. -->
    {#key `${panel.object?.kind}:${panel.object?.id}`}
      {#each panel.categories as { key, name, rows } (key)}
        {@const changed = rows.some(({ items }) => items.some(isChanged))}
        <ValueSection title={name} {key} folding={panel.folding} {changed}>
          {#snippet note()}
            {tCount("fields.count", countOf(rows))}
            {#if changed}· <span class="text-changed">{t("fields.changedHere")}</span>{/if}
          {/snippet}
          <!-- By its place: the first of its rows can go, and the box with the cursor may be in another. -->
          {#each runsOf(rows) as run, at (at)}
            {#if run[0]?.levels}
              <LevelGrid {panel} rows={run} aside={({ id }) => panel.standsAside(key, id)} />
            {:else}
              {#each blocksOf(run) as block, at (at)}
                <!-- Those with a change are there for its mark beside the scroll bar. -->
                <Later
                  list={panel.list}
                  count={block.length}
                  now={at === 0 || block.some(({ items }) => items.some(isChanged))}
                >
                  {#each block as { id, items } (id)}
                    {@const aside = panel.standsAside(key, id)}
                    {#each items as item (id)}
                      {#if isTotal(item)}
                        <TotalRow {panel} total={item} {aside} />
                      {:else}
                        <FieldRow {panel} field={item} {aside} />
                      {/if}
                    {/each}
                  {/each}
                </Later>
              {/each}
            {/if}
          {/each}
        </ValueSection>
      {/each}
    {/key}
  </div>
  <ChangeMarks {panel} />
</div>

<PopMenu label={t("fields.menu")} bind:menu={panel.menu} />
