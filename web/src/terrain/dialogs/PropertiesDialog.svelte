<script lang="ts">
/** Everything there is to set of the things chosen on the map, for all of them at once. */
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import Drops from "./Drops.svelte";
import EditDialog from "./EditDialog.svelte";
import { type Dropping, Properties, shownOf } from "./properties.svelte.ts";
import RandomPart from "./RandomPart.svelte";
import StandingPart from "./StandingPart.svelte";
import UnitPart from "./UnitPart.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists; onclose: () => void };

let { editor, lists, onclose }: Props = $props();

const { chosen, drawn, offers } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);
// svelte-ignore state_referenced_locally
const first = { number: shownOf(chosen.things)?.number ?? 0 };
// svelte-ignore state_referenced_locally
const properties = new Properties(chosen.things, () => offers.properties.get(first));
const { several } = properties;

const { now } = $derived(properties);
const tables = $derived(offers.tables.get({}));
const drops = $derived<{ of: Dropping; name: string }[]>([
  { of: "none", name: t("terrain.nothing") },
  ...(tables?.items.map(({ number, name }) => ({ of: number, name })) ?? []),
  { of: "own", name: t("terrain.prop.ownDrops") },
]);
const title = $derived(
  several
    ? t("terrain.chosenMany", { count: properties.numbers.length })
    : (now?.name ?? t("terrain.prop.title")),
);

async function apply(): Promise<void> {
  if (!properties.changed || (await asking.send(properties.send))) onclose();
}
</script>

<EditDialog
  {title}
  note={several ? "" : (now?.ref ?? now?.typeId ?? "")}
  {asking}
  problem={offers.properties.problem(first) || offers.tables.problem({})}
  action={{ name: t("terrain.apply"), ready: now !== null, run: apply }}
  large
  {onclose}
>
  {#if now}
    <div class="flex flex-col gap-3">
      {#if several}<p class="m-0 text-faint">{t("terrain.prop.several", { name: now.name })}</p>{/if}
      <StandingPart {properties} {now} {offers} {lists} things={drawn.things} />
      {#if properties.isUnit}
        <UnitPart {properties} {now} {lists} regions={drawn.scene?.regions ?? []} />
      {/if}
      {#if now.random}
        <RandomPart {properties} {now} random={now.random} {lists} groups={tables?.groups ?? []} />
      {/if}
      {#if properties.canDrop}
        <Section title={t("terrain.prop.drops")}>
          <div class="mb-1.5">
            <Rows wide>
              <SelectRow
                label={t("terrain.type")}
                options={drops}
                value={properties.dropping}
                onpick={(what) => properties.drop(what)}
              />
            </Rows>
          </div>
          {#if properties.dropping === "own"}
            <Drops {lists} sets={now.drops} onset={(drops) => properties.set({ drops })} />
          {/if}
        </Section>
      {/if}
    </div>
  {/if}
</EditDialog>
