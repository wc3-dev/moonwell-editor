<script lang="ts">
/** The tiles or the cliff types that a tileset lists, to move, take off and add to. */
import ArrowDown from "@lucide/svelte/icons/arrow-down";
import ArrowUp from "@lucide/svelte/icons/arrow-up";
import X from "@lucide/svelte/icons/x";
import type { TilesetPlan, TilesetView } from "../../bridge/index.ts";
import { IconButton, Select, t } from "../../controls/index.ts";
import { iconAddress } from "../../lists/index.ts";
import Section from "../parts/Section.svelte";
import { addable, added, moved, type TypeList, takenOff, typesOf } from "./tilesetPlan.ts";

type Props = {
  view: TilesetView;
  plan: TilesetPlan;
  list: TypeList;
  /** The most it can have. */
  most: number;
  onset: (plan: TilesetPlan) => void;
};

let { view, plan, list, most, onset }: Props = $props();

const isTiles = $derived(list === "tiles");
const types = $derived(typesOf(view, list));
const ids = $derived(plan[list]);
const corners = $derived(new Map(view[list].map((use) => [use.id, use.corners])));
const add = $derived(isTiles ? t("terrain.tileset.addTile") : t("terrain.tileset.addCliff"));
</script>

<Section
  title={isTiles ? t("terrain.tiles") : t("terrain.tileset.cliffs")}
  note={t("terrain.tilesUsed", { used: ids.length, most })}
  class="min-w-0"
>
  <ul class="m-0 mb-1 flex max-h-[300px] list-none flex-col gap-0.5 overflow-auto p-0">
    {#each ids as id, at (id)}
      {@const type = types.get(id)}
      <li class="flex items-center gap-1 rounded-ui bg-raised py-0.5 pr-1 pl-1.5">
        <!-- A tile's texture has four rows of its variations: the first of them shows. -->
        <span
          class="mr-0.5 block size-6 shrink-0 rounded-ui bg-field"
          style:background="url('{iconAddress(type?.texture ?? "")}') 0 0 / {isTiles
            ? 'auto 400%'
            : 'cover'} no-repeat"
        ></span>
        <span class="min-w-0 flex-1 truncate" title={id}>{type?.name ?? id}</span>
        <span class="mr-1 font-mono text-mono text-faint" title={t("terrain.tileset.corners")}>
          {corners.get(id) ?? 0}
        </span>
        <IconButton
          name={t("terrain.tileset.moveUp")}
          icon={ArrowUp}
          size={13}
          class="rounded-ui p-px"
          disabled={at === 0}
          onclick={() => onset(moved(plan, list, at, -1))}
        />
        <IconButton
          name={t("terrain.tileset.moveDown")}
          icon={ArrowDown}
          size={13}
          class="rounded-ui p-px"
          disabled={at === ids.length - 1}
          onclick={() => onset(moved(plan, list, at, 1))}
        />
        <IconButton
          name={t("terrain.takeOut")}
          icon={X}
          size={13}
          class="rounded-ui p-px"
          disabled={ids.length === 1}
          onclick={() => onset(takenOff(plan, list, id))}
        />
      </li>
    {/each}
  </ul>
  <Select
    label={add}
    options={addable(plan, list, view)}
    value=""
    missing={add}
    disabled={ids.length >= most}
    onpick={(id) => onset(added(plan, list, id, view))}
  />
</Section>
