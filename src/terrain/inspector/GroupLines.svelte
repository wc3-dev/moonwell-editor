<script lang="ts">
/** What a random group has: its positions, and its lines, each with a type for each position. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import type { GroupPosition, RandomGroup } from "../../bridge/index.ts";
import { IconButton, NumberInput, Section, Select, TextButton, t } from "../../controls/index.ts";
import type { Listed, ObjectLists } from "../../lists/index.ts";
import { positionNames } from "../looks.ts";
import { holding, newLine, withAt, withPosition } from "../parts/chances.ts";
import PercentLeft from "../parts/PercentLeft.svelte";
import TypePick from "../parts/TypePick.svelte";
import { randomCreeps, randomItems } from "../types.ts";

type Props = {
  lists: ObjectLists;
  group: RandomGroup;
  onset: (change: Partial<RandomGroup>) => unknown;
  /** Takes one of the positions out, by its place. */
  onremove: (position: number) => unknown;
};

let { lists, group, onset, onremove }: Props = $props();

const { positions, lines } = $derived(group);

const kinds = Object.entries(positionNames).map(([value, label]) => ({ value, label }));
const others: Record<GroupPosition, readonly Listed[]> = {
  unit: randomCreeps,
  building: [],
  item: randomItems,
};
</script>

<Section title={t("terrain.tables.positions")}>
  <div class="flex flex-col items-start gap-1">
    {#each positions as held, at (at)}
      <div class="grid w-full grid-cols-[14px_minmax(0,1fr)_20px] items-center gap-1">
        <span class="text-right text-small text-faint">{at + 1}</span>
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
          onclick={() => onremove(at)}
        />
      </div>
    {/each}
    <TextButton onclick={() => onset(withPosition(group))}>
      <Plus size={12} />{t("terrain.tables.addPosition")}
    </TextButton>
  </div>
</Section>
<Section title={t("terrain.tables.lines")}>
  <div class="flex flex-col items-start gap-1.5">
    {#each lines as line, row (row)}
      {@const name = t("terrain.tables.line", { number: row + 1 })}
      <section class="w-full rounded-ui border border-line-faint p-1.5" aria-label={name}>
        <div class="mb-1 grid grid-cols-[minmax(0,1fr)_64px_20px] items-center gap-1 text-small text-faint">
          {name}
          <NumberInput
            label={t("terrain.chance")}
            value={line.percent}
            least={0}
            most={100}
            whole
            onset={(percent) => onset({ lines: withAt(lines, row, { percent }) })}
          />
          <IconButton
            name={t("terrain.takeOut")}
            icon={X}
            size={13}
            onclick={() => onset({ lines: lines.toSpliced(row, 1) })}
          />
        </div>
        <div class="flex flex-col gap-1">
          {#each positions as held, at (at)}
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
          {/each}
        </div>
      </section>
    {/each}
    <div class="flex items-center">
      <TextButton onclick={() => onset({ lines: [...lines, newLine(group)] })}>
        <Plus size={12} />{t("terrain.tables.addLine")}
      </TextButton>
      <PercentLeft chances={lines} />
    </div>
  </div>
</Section>
