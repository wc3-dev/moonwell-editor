<script lang="ts">
/** Everything there is to set of some placed things, for all of them at once. */
import { untrack } from "svelte";
import type { Shell } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { ChosenValues } from "./chosenValues.svelte.ts";
import DropValues from "./DropValues.svelte";
import { firstValue } from "./firstValue.ts";
import RandomValues from "./RandomValues.svelte";
import StandingValues from "./StandingValues.svelte";
import UnitValues from "./UnitValues.svelte";

type Props = {
  editor: TerrainEditor;
  lists: ObjectLists;
  /** Goes to an object that one of the values is. */
  onopen: Shell["showObject"];
};

let { editor, lists, onopen }: Props = $props();

const { chosen, folding, offers } = $derived(editor);
const values = untrack(() => new ChosenValues(editor, chosen.numbers));
const { now } = $derived(values);
</script>

{#if values.problem}<p class="m-0 px-2 py-1 text-warning" role="alert">{values.problem}</p>{/if}
{#if now}
  <div {@attach firstValue(editor)}>
    <StandingValues {editor} {lists} {values} things={chosen.things} />
    {#if now.random && values.oneType}
      <RandomValues
        {values}
        {now}
        random={now.random}
        {lists}
        {folding}
        groups={offers.tables.get({})?.groups ?? []}
      />
    {/if}
    {#if values.has("health")}<UnitValues {values} {now} {lists} {folding} {onopen} />{/if}
    {#if values.has("drops")}<DropValues {values} {offers} {lists} {folding} />{/if}
  </div>
{/if}
