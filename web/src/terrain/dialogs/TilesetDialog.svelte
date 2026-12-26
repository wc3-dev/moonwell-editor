<script lang="ts">
/**
 * The map's tileset: the tiles and cliff types it lists, in their order, what the ground gets for those taken off, and
 * another tileset for all of it.
 */
import { part, type TilesetPlan, toolRules } from "../../bridge/index.ts";
import { onlyIn, Rows, Section, Select, SelectRow, TextButton, t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import EditDialog from "./EditDialog.svelte";
import TypesList from "./TypesList.svelte";
import { planOf, replaced, replacementsIn, type TypeList, typesOf } from "./tilesetPlan.ts";

let { editor, onclose }: { editor: TerrainEditor; onclose: () => void } = $props();

const messages = part("terrain");

const { drawn, mode, offers } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

/** What was changed; null while nothing is. */
let edit = $state.raw<TilesetPlan | null>(null);
const view = $derived(offers.tileset.get({ mode }));
const plan = $derived(edit ?? (view && planOf(view)));

const change = (next: TilesetPlan) => {
  edit = next;
};

const lists: { list: TypeList; most: number }[] = [
  { list: "tiles", most: toolRules.mostTiles },
  { list: "cliffs", most: toolRules.mostCliffTypes },
];
const gone = $derived.by(() => {
  if (!view || !plan) return [];
  return lists.flatMap(({ list }) => {
    const types = typesOf(view, list);
    const named = (id: string) => types.get(id)?.name ?? id;
    return replacementsIn(plan, list, view).map(({ from, to }) => ({
      list,
      from,
      to,
      name: named(from),
      options: plan[list].map((id) => ({
        of: id,
        name: named(id),
        badge: onlyIn(types.get(id)?.modes ?? []),
      })),
    }));
  });
});

/** Lists the tiles and cliff types of the tileset picked, and turns the map's into them. */
async function convert(tileset: string): Promise<void> {
  await asking.send(async () => {
    edit = await messages.convertedTileset({ tileset });
  });
}

async function apply(): Promise<void> {
  const plan = edit;
  if (!plan || (await asking.send(() => messages.setTileset(plan)))) onclose();
}
</script>

<EditDialog
  title={t("terrain.tileset.title")}
  {asking}
  problem={offers.tileset.problem({ mode })}
  action={{ name: t("terrain.apply"), ready: plan !== null, run: apply }}
  large
  {onclose}
>
  {#if view && plan}
    <div class="flex flex-col gap-3">
      <div class="flex flex-wrap items-center gap-2">
        <div class="w-56">
          <Select
            label={t("terrain.tileset.kind")}
            options={view.tilesets.map(({ letter, name, modes }) => ({ value: letter, label: name, badge: onlyIn(modes) }))}
            value={plan.tileset}
            onpick={(tileset) => change({ ...plan, tileset })}
          />
        </div>
        <TextButton title={t("terrain.tileset.convertMore")} onclick={() => convert(plan.tileset)}>
          {t("terrain.tileset.convert")}
        </TextButton>
      </div>
      <div class="grid grid-cols-2 gap-3">
        {#each lists as { list, most } (list)}
          <TypesList {view} {plan} {list} {most} onset={change} />
        {/each}
      </div>
      {#if gone.length > 0}
        <Section title={t("terrain.tileset.replaced")}>
          <Rows wide>
            {#each gone as { list, from, to, name, options } (from)}
              <SelectRow
                label={name}
                {options}
                value={to}
                onpick={(by) => change(replaced(plan, list, from, by))}
              />
            {/each}
          </Rows>
        </Section>
      {/if}
    </div>
  {/if}
</EditDialog>
