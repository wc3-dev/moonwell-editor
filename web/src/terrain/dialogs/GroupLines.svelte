<script lang="ts">
/** A random group: a table with a column for each position, and a line for each thing it can be. */
import X from "@lucide/svelte/icons/x";
import type { GroupPosition, RandomGroup } from "../../bridge/index.ts";
import { IconButton, Select, t } from "../../controls/index.ts";
import type { Listed, ObjectLists } from "../../lists/index.ts";
import { positionNames } from "../looks.ts";
import NumberInput from "../parts/NumberInput.svelte";
import TextButton from "../parts/TextButton.svelte";
import TypePick from "../parts/TypePick.svelte";
import { randomCreeps, randomItems } from "../types.ts";
import { holding, newLine, withAt, withoutPosition, withPosition } from "./chances.ts";
import PercentLeft from "./PercentLeft.svelte";

type Props = {
  lists: ObjectLists;
  group: RandomGroup;
  onset: (change: Partial<RandomGroup>) => void;
};

let { lists, group, onset }: Props = $props();

const { positions, lines } = $derived(group);

const kinds = Object.entries(positionNames).map(([value, label]) => ({ value, label }));
const others: Record<GroupPosition, readonly Listed[]> = {
  unit: randomCreeps,
  building: [],
  item: randomItems,
};
</script>

<div class="overflow-x-auto">
  <table class="border-separate border-spacing-1">
    <thead>
      <tr>
        <th class="w-16 text-left text-small font-normal text-faint">{t("terrain.percent")}</th>
        {#each positions as held, at (at)}
          <th class="min-w-[180px] text-left font-normal">
            <span class="flex items-center gap-1">
              <Select
                label={t("terrain.tables.position", { number: at + 1 })}
                options={kinds}
                value={held}
                onpick={(picked) => onset(holding(group, at, picked as GroupPosition))}
              />
              <IconButton
                name={t("terrain.takeOut")}
                icon={X}
                size={13}
                disabled={positions.length === 1}
                onclick={() => onset(withoutPosition(group, at))}
              />
            </span>
          </th>
        {/each}
      </tr>
    </thead>
    <tbody>
      {#each lines as line, row (row)}
        <tr>
          <td>
            <NumberInput
              label={t("terrain.chance")}
              value={line.percent}
              least={0}
              most={100}
              whole
              onset={(percent) => onset({ lines: withAt(lines, row, { percent }) })}
            />
          </td>
          {#each positions as held, at (at)}
            <td>
              <TypePick
                {lists}
                label={t("terrain.type")}
                kind={held === "item" ? "item" : "unit"}
                others={others[held]}
                value={line.ids[at] ?? ""}
                none={t("terrain.nothing")}
                clears
                onpick={(id) => onset({ lines: withAt(lines, row, { ids: line.ids.with(at, id) }) })}
              />
            </td>
          {/each}
          <td>
            <IconButton
              name={t("terrain.takeOut")}
              icon={X}
              size={13}
              onclick={() => onset({ lines: lines.toSpliced(row, 1) })}
            />
          </td>
        </tr>
      {/each}
    </tbody>
  </table>
</div>
<div class="mt-1 flex items-center gap-1">
  <TextButton onclick={() => onset({ lines: [...lines, newLine(group)] })}>
    {t("terrain.tables.addLine")}
  </TextButton>
  <TextButton onclick={() => onset(withPosition(group))}>{t("terrain.tables.addPosition")}</TextButton>
  <PercentLeft chances={lines} />
</div>
