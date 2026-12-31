<script lang="ts">
/** The numbers of a table of damage: one for each type of armor or attack, with its name over it. */
import type { ChoiceList, FieldView } from "../bridge/index.ts";
import { NumberBox, t } from "../controls/index.ts";
import { typeLook } from "../values/index.ts";
import { numbersOf } from "./values.ts";

type Props = {
  field: FieldView;
  /** The types, in the order of the numbers. */
  list: ChoiceList;
  /** Why the last value was refused; "" when it was not. */
  problem: string;
  set: (value: string) => Promise<boolean>;
  dropped: () => void;
};

let { field, list, problem, set, dropped }: Props = $props();

const numbers = $derived(numbersOf(field.value, list.entries.length));

// The number that is on its way: another one goes in beside it, so it waits for what comes of that.
let underway: Promise<unknown> | null = null;
async function setAt(at: number, typed: string): Promise<boolean> {
  while (underway) await underway;
  last = at;
  const answer = set(numbers.with(at, typed).join(","));
  underway = answer.catch(() => {}).then(() => (underway = null));
  return answer;
}

/** Which of the numbers was set last: what is wrong is wrong with that one. */
let last = $state(0);
const isWrong = (at: number) => (problem !== "" && at === last) || field.warning !== null;
</script>

<span class="flex flex-wrap gap-x-1 py-0.5">
  {#each list.entries as { value, label }, at (value)}
    <span class="flex flex-col">
      <span class="px-1.5 text-small text-faint" aria-hidden="true">{label}</span>
      <NumberBox
        label={t("fields.partOf", { field: field.label, part: label })}
        shown={numbers[at] ?? ""}
        now={Number(numbers[at])}
        step={0.05}
        class={typeLook({ wrong: isWrong(at), changed: field.changed })}
        wrong={isWrong(at)}
        data-field={at === 0 ? `${field.id}:${field.level}` : undefined}
        set={(typed) => setAt(at, typed)}
        {dropped}
      />
    </span>
  {/each}
</span>
