<script lang="ts">
/**
 * Fields of each level, or of each of a doodad's variations, as one table: a row for each field and the levels across. Of many
 * levels only those in sight are drawn (`columnsOf`), with the one selected, where something may be typed.
 */
import { t } from "../controls/index.ts";
import { columnsOf, type Drawn, mostDrawn } from "./columns.ts";
import LevelCell from "./LevelCell.svelte";
import { levelNamesWidth, levelWidths } from "./measure.ts";
import type { FieldPanel } from "./panel.svelte.ts";
import { idOf, isChanged, isTotal, type Row } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  rows: Row[];
  /** Whether a row is only shown here. */
  aside: (row: Row) => boolean;
};

let { panel, rows, aside }: Props = $props();

const line = "border border-line-faint px-2 py-0.5";

const levels = $derived(Math.max(...rows.map(({ items }) => items.length)));
const many = $derived(levels > mostDrawn);
const names = $derived(many ? levelNamesWidth(rows, panel.showIds) : 0);
const widths = $derived(many ? levelWidths(rows, levels, panel.values) : []);
const all: Drawn = $derived({
  columns: Array.from({ length: levels }, (_, at) => ({ at, skipped: 0 })),
  after: 0,
});

let scroller: HTMLDivElement | undefined = $state();
let scrolled = $state(0);
let sight = $state(0);
const from = $derived(scrolled - names);
const selected = $derived.by(() => {
  const { selected } = panel;
  if (!selected || isTotal(selected)) return null;
  return rows.some(({ id }) => id === idOf(selected)) ? selected.level - 1 : null;
});
const { columns, after } = $derived(many ? columnsOf(widths, from, from + sight, selected) : all);

const pixels = (width = 0) => (many ? `${width}px` : undefined);
</script>

{#snippet leftOut(width: number)}
  {#if width > 0}<td style:width={pixels(width)}></td>{/if}
{/snippet}

<div
  class="overflow-x-auto border-b border-line-faint py-1 pr-2 pb-2 pl-2"
  bind:this={scroller}
  bind:clientWidth={sight}
  onscroll={() => (scrolled = scroller?.scrollLeft ?? 0)}
>
  <table
    class="border-collapse {many ? 'table-fixed' : ''}"
    style:width={pixels(widths.reduce((sum, width) => sum + width, names))}
    aria-colcount={many ? levels + 1 : undefined}
  >
    <thead>
      <tr>
        <td class={line} style:width={pixels(names)}></td>
        {#each columns as { at, skipped } (at)}
          {@render leftOut(skipped)}
          <th
            class="{line} text-right font-mono text-mono font-normal text-muted"
            style:width={pixels(widths[at])}
            aria-colindex={at + 2}
            scope="col">{at + 1}</th
          >
        {/each}
        {@render leftOut(after)}
      </tr>
    </thead>
    <tbody>
      {#each rows as row (row.id)}
        {@const off = aside(row)}
        {@const changed = row.items.some(isChanged)}
        <tr
          class={off ? "opacity-50" : ""}
          title={off ? t("fields.aside") : undefined}
          aria-label={row.label}
          data-changed={(changed && !off) || undefined}
        >
          <th
            class="{line} text-left font-normal whitespace-nowrap"
            scope="row"
            oncontextmenu={(event) => {
              event.preventDefault();
              const [first] = row.items;
              if (first) panel.showMenu(first, { x: event.clientX, y: event.clientY });
            }}
          >
            <span class="inline-flex items-center gap-1.5">
              <span class="h-3.5 w-1 rounded-ui {changed ? 'bg-changed' : ''}"></span>
              {row.label}
              {#if panel.showIds}<span class="font-mono text-mono text-faint">{row.id}</span>{/if}
            </span>
          </th>
          {#each columns as { at, skipped } (at)}
            {@const field = row.items[at]}
            {@render leftOut(skipped)}
            {#if field && !isTotal(field)}
              <LevelCell {panel} {field} editable={panel.editable && !off} />
            {/if}
          {/each}
        </tr>
      {/each}
    </tbody>
  </table>
</div>
