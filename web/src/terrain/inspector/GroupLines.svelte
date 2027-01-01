<script lang="ts">
/** What a random group has: its positions, and its lines, each with a type for each position. */
import type { GroupPosition, RandomGroup } from "../../bridge/index.ts";
import {
  IconButton,
  icons,
  NumberInput,
  SelectInput,
  TextButton,
  t,
} from "../../controls/index.ts";
import type { Listed, ObjectLists } from "../../lists/index.ts";
import { type Folding, ValueRow, ValueSection, valueLook } from "../../values/index.ts";
import { positionNames } from "../looks.ts";
import { holding, newLine, withAt, withPosition } from "../parts/chances.ts";
import PercentLeft from "../parts/PercentLeft.svelte";
import TypePick from "../parts/TypePick.svelte";
import { randomCreeps, randomItems } from "../types.ts";

type Props = {
  lists: ObjectLists;
  group: RandomGroup;
  folding: Folding;
  onset: (change: Partial<RandomGroup>) => unknown;
  /** Takes one of the positions out, by its place. */
  onremove: (position: number) => unknown;
};

let { lists, group, folding, onset, onremove }: Props = $props();

const { positions, lines } = $derived(group);

const kinds = (Object.keys(positionNames) as GroupPosition[]).map((of) => ({
  of,
  name: positionNames[of],
}));
const others: Record<GroupPosition, readonly Listed[]> = {
  unit: randomCreeps,
  building: [],
  item: randomItems,
};
</script>

<ValueSection title={t("terrain.tables.positions")} {folding}>
  {#each positions as held, at (at)}
    {@const label = t("terrain.tables.position", { number: at + 1 })}
    <ValueRow {label}>
      <SelectInput
        {label}
        options={kinds}
        value={held}
        snug
        class={valueLook()}
        onpick={(picked) => onset(holding(group, at, picked))}
      />
      <IconButton
        name={t("terrain.takeOut")}
        icon={icons.x}
        size={13}
        once
        disabled={positions.length === 1}
        onclick={() => onremove(at)}
      />
    </ValueRow>
  {/each}
  <div class="px-2 py-1.5">
    <TextButton onclick={() => onset(withPosition(group))}>
      <icons.plus size={12} />{t("terrain.tables.addPosition")}
    </TextButton>
  </div>
</ValueSection>
<ValueSection title={t("terrain.tables.lines")} {folding} padded>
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
            icon={icons.x}
            size={13}
            once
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
        <icons.plus size={12} />{t("terrain.tables.addLine")}
      </TextButton>
      <PercentLeft chances={lines} />
    </div>
  </div>
</ValueSection>
