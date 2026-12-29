<script lang="ts">
/**
 * The row of a total of dice: the range the game rolls, in one box, so that `10-15` is typed in one go (mdlsvensson,
 * 2026-10-29). Its base, number of dice and sides show under it, each as a field of its own, once its arrow is clicked.
 */
import { untrack } from "svelte";
import { Draft, t } from "../controls/index.ts";
import { typeLook } from "../values/index.ts";
import { parseRange, rangeOf, rangeText, type Total, valuesFor } from "./dice.ts";
import FieldRow from "./FieldRow.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import Row from "./Row.svelte";
import { refusals } from "./refusals.svelte.ts";
import { fieldsOf, isChanged, keyOf } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  total: Total;
  /** Whether it is only shown here. */
  aside: boolean;
};

let { panel, total, aside }: Props = $props();

let problem = $state("");
const text = $derived(rangeText(rangeOf(total)));
const open = $derived(panel.showsDice(total.base.id));
// Those of its dice stand with them while they show.
const warned = $derived(open ? undefined : fieldsOf(total).find(({ warning }) => warning !== null));
const look = $derived(
  typeLook({
    wrong: problem !== "" || warned !== undefined,
    changed: isChanged(total),
    selected: panel.isSelected(total),
  }),
);

const refused = refusals(() => panel);

const draft = new Draft({
  value: () => text,
  send,
  dropped: () => {
    problem = refused("");
  },
});

// Its box can send what is typed as it goes, when another object shows already.
const of = untrack(() => panel.object);

async function send(typed: string): Promise<boolean> {
  const range = parseRange(typed);
  if (!range) {
    problem = refused(t("fields.notRange", { field: total.label, text: typed }));
    return false;
  }
  const values = valuesFor(total, range, panel.isSetting(total, of));
  problem = refused((values.length > 0 && (await panel.set(values, of))) || "");
  return problem === "";
}
</script>

<Row
  {panel}
  item={total}
  standard={rangeText(rangeOf(total, (field) => field.base))}
  {aside}
  {open}
  onswitch={() => panel.switchDice(total.base.id)}
  bind:problem
  warning={warned && t("fields.warningOf", { field: warned.label, warning: warned.warning ?? "" })}
>
  {#if panel.editable && !aside}
    <input
      class="min-w-[8ch] max-w-full px-1.5 field-sizing-content {look}"
      aria-label={total.label}
      aria-invalid={problem !== ""}
      spellcheck="false"
      data-field={keyOf(total)}
      value={draft.text ?? text}
      oninput={(event) => draft.type(event.currentTarget.value)}
      onkeydown={(event) => draft.key(event)}
      onblur={draft.send}
    />
  {:else}
    <span class="px-1.5 py-px font-mono text-mono {isChanged(total) ? 'text-changed' : 'text-normal'}">{text}</span>
  {/if}
</Row>
{#if open}
  {#each fieldsOf(total) as field (field.id)}
    <FieldRow {panel} {field} {aside} inset />
  {/each}
{/if}
