<script lang="ts">
/** Fields of each level, or of each of a doodad's variations, as one table: a row for each field and the levels across. */
import { t } from "../controls/index.ts";
import LevelCell from "./LevelCell.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import { fieldsOf, isChanged, type Row } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  rows: Row[];
  /** Whether a row is only shown here. */
  aside: (row: Row) => boolean;
};

let { panel, rows, aside }: Props = $props();

const levels = $derived(Math.max(...rows.map(({ items }) => items.length)));
const line = "border border-line-faint px-2 py-0.5";
</script>

<div class="overflow-x-auto border-b border-line-faint py-1 pr-2 pb-2 pl-2">
  <table class="border-collapse">
    <thead>
      <tr>
        <td class={line}></td>
        {#each { length: levels } as _, at (at)}
          <th class="{line} text-right font-mono text-mono font-normal text-muted" scope="col">{at + 1}</th>
        {/each}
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
          {#each row.items.flatMap(fieldsOf) as field (field.level)}
            <LevelCell {panel} {field} editable={panel.editable && !off} />
          {/each}
        </tr>
      {/each}
    </tbody>
  </table>
</div>
