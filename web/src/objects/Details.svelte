<script lang="ts">
/** One object: where it comes from, and its fields by category. */
import type { ObjectView } from "../bridge/index.ts";
import { t, tCount } from "../controls/index.ts";
import { categoriesOf, FieldBox } from "../fields/index.ts";

type Props = {
  view: ObjectView;
  showIds: boolean;
  /** Sets a field. Gives why it was refused, or null once the view has the value. */
  onset: (
    object: ObjectView,
    field: string,
    level: number,
    value: string,
  ) => Promise<string | null>;
};

let { view, showIds, onset }: Props = $props();

const categories = $derived(categoriesOf(view.fields));
const changed = $derived(view.fields.filter((field) => field.changed).length);
</script>

<div class="shrink-0 px-2 py-[5px]">
  <h1 class="m-0 flex min-w-0 items-baseline gap-2 text-title font-semibold text-normal">
    <span class="truncate">{view.name}</span>
    <span class="font-mono text-mono font-normal text-muted">{view.id}</span>
  </h1>
  <div class="text-muted">
    {#each view.chain as link, index (index)}
      {#if index > 0}<span class="mx-1">›</span>{/if}
      {#if link.id}
        <b class="font-semibold {index === view.chain.length - 1 ? 'text-kind-unit' : 'text-soft'}">{link.name}</b>
      {:else}
        <span>{link.name}</span>
      {/if}
    {/each}
    · {changed === 0 ? t("details.unchanged") : tCount("details.changed", changed)}
  </div>
  {#if view.readOnly !== null}
    <p class="mt-2 mb-0 text-warning">{t("details.readOnly", { reason: view.readOnly })}</p>
  {/if}
</div>

<div class="min-h-0 flex-1 overflow-auto pb-4">
  <!-- Another object's boxes are made anew, so nothing typed for one shows in the next. -->
  {#key `${view.kind}:${view.id}`}
    {#each categories as category (category.key)}
      <section aria-label={category.name}>
        <h2 class="m-0 flex h-5 items-center bg-raised px-1.5 text-[length:inherit] font-semibold text-normal">
          {category.name}
        </h2>
        {#each category.fields as field (`${field.id}:${field.level}`)}
          <FieldBox
            {field}
            showId={showIds}
            editable={view.readOnly === null}
            onset={(value) => onset(view, field.id, field.level, value)}
          />
        {/each}
      </section>
    {/each}
  {/key}
</div>
