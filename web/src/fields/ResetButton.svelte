<script lang="ts">
/** ↺, which puts what the map changes back to the standard. */
import { t } from "../controls/index.ts";
import { type FieldPanel, nameOf } from "./panel.svelte.ts";
import type { Item } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  item: Item;
  /** What it says as standard. */
  standard: string;
  /** Why it was refused; "" when it was not. */
  problem: string;
  class?: string;
};

let { panel, item, standard, problem = $bindable(), class: more = "" }: Props = $props();
</script>

<button
  type="button"
  class="shrink-0 px-1 text-changed hover:text-normal {more}"
  title={t("fields.resetTo", { value: standard || t("field.empty") })}
  aria-label={t("fields.resetItem", { field: nameOf(item) })}
  data-reset
  onclick={async () => {
    problem = (await panel.reset(item)) ?? "";
  }}
>
  ↺
</button>
