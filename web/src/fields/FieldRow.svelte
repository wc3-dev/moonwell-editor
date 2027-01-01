<script lang="ts">
/** The row of a field without levels. */
import type { FieldView } from "../bridge/index.ts";
import { Picture } from "../lists/index.ts";
import { doubleClick } from "../values/index.ts";
import CommandCard from "./CommandCard.svelte";
import FieldValue from "./FieldValue.svelte";
import FilePicker from "./FilePicker.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import Row from "./Row.svelte";
import { buttonOf } from "./rows.ts";
import { turned } from "./values.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  /** Whether it is only shown here. */
  aside: boolean;
  /** Whether it is one of a total's dice, under the total. */
  inset?: boolean;
};

let { panel, field, aside, inset = false }: Props = $props();

let problem = $state("");
const editable = $derived(panel.editable && !aside);
/** What there is to pick its file from; null for none. */
const picks = $derived.by(() => {
  // A sound of the campaign's screen is a file of its own, as the game's are picked in the row above.
  if (field.meta === "musicFile" || field.meta === "soundFile") return "music";
  if (field.asset === "icon" || field.asset === "model") return field.asset;
  // World Editor has a list of pictures for those of the game's interface alone.
  return field.asset === "texture" && panel.kind === null ? field.asset : null;
});
const button = $derived(buttonOf(field, panel.object?.fields ?? []));

async function set(values: Parameters<FieldPanel["set"]>[0]): Promise<void> {
  problem = (await panel.set(values)) ?? "";
}

const turning = doubleClick(() => void set([{ field, value: turned(panel.newest(field)) }]));
</script>

<Row
  {panel}
  item={field}
  standard={panel.values.standardOf(field)}
  {aside}
  {inset}
  bind:problem
  warning={field.warning}
  {...editable && field.type === "bool" ? turning : {}}
>
  {#if field.asset === "icon" || picks === "texture"}
    <!-- The icon the field names (mdlsvensson, 2026-10-27). -->
    <Picture path={field.value} />
  {/if}
  <span class="min-w-0 has-[textarea]:flex-1">
    <FieldValue {panel} {field} {editable} bind:problem />
  </span>
  {#if editable && button}
    <CommandCard
      place={button}
      onpick={(x, y) =>
        set([
          { field: button.x, value: String(x) },
          { field: button.y, value: String(y) },
        ])}
    />
  {/if}
  {#if editable && picks}
    <FilePicker {panel} {field} kind={picks} onpick={(value) => set([{ field, value }])} />
  {/if}
</Row>
