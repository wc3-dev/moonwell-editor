<script lang="ts">
/** Everything there is to set of some placed things, for all of them at once. */
import { untrack } from "svelte";
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { ChosenValues } from "./chosenValues.svelte.ts";
import DropValues from "./DropValues.svelte";
import { firstValue } from "./firstValue.ts";
import RandomValues from "./RandomValues.svelte";
import StandingValues from "./StandingValues.svelte";
import UnitValues from "./UnitValues.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { chosen, offers } = $derived(editor);
const values = untrack(() => new ChosenValues(editor, chosen.numbers));
const { now } = $derived(values);
</script>

{#if values.problem}<p class="m-0 text-warning" role="alert">{values.problem}</p>{/if}
{#if now}
  <div class="flex flex-col gap-3" {@attach firstValue(editor)}>
    <StandingValues {editor} {lists} {values} things={chosen.things} />
    {#if now.random && values.oneType}
      <RandomValues
        {values}
        {now}
        random={now.random}
        {lists}
        groups={offers.tables.get({})?.groups ?? []}
      />
    {/if}
    {#if values.has("health")}<UnitValues {values} {now} {lists} />{/if}
    {#if values.has("drops")}<DropValues {values} {offers} {lists} />{/if}
  </div>
{/if}
