<script lang="ts">
/**
 * Every property of the things chosen on the map (World Editor's Object Properties): what is changed goes to all of
 * them as one undo step, and what is left alone stays each one's own. The values shown are the first one's.
 */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { terrainDetails, terrainPlayers, terrainTables, terrainThing } from "../../api.ts";
import { getEditor } from "../../app/editor.svelte.ts";
import type {
  HeldAbility,
  HeldItem,
  MapTables,
  PlacePlayer,
  RandomPick,
  ThingDetails,
  ThingEdit,
} from "../../bridge.gen.ts";
import { errorText } from "../../errors.ts";
import { t } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import { boxClass, buttonClass, headingClass } from "../dock.ts";
import NumberRow from "../NumberRow.svelte";
import TypePick from "../TypePick.svelte";
import { chosen, mapActions } from "../terrainTools.svelte.ts";
import { itemClasses, mostItemLevel } from "../types.ts";
import ChanceList from "./ChanceList.svelte";
import DropsEditor from "./DropsEditor.svelte";

type Props = { onclose: () => void };

let { onclose }: Props = $props();

const { objects } = getEditor();

const things = chosen.things;
const several = things.length > 1;
let read = $state.raw<ThingDetails | null>(null);
let edit = $state.raw<ThingEdit>({});
let tables = $state.raw<MapTables>({ items: [], groups: [] });
let players = $state.raw<PlacePlayer[]>([]);
let refused = $state("");
let busy = $state(false);

$effect(() => {
  const [first] = things;
  if (!first) return;
  Promise.all([terrainDetails(first.number), terrainTables(), terrainPlayers()]).then(
    ([details, mapTables, mapPlayers]) => {
      read = details;
      tables = mapTables;
      players = mapPlayers;
    },
    (error) => (refused = errorText(error)),
  );
});

/** The first thing with what was changed here. */
const shown = $derived.by((): ThingDetails | null => {
  if (!read) return null;
  const changes = Object.fromEntries(
    Object.entries(edit).filter(([, value]) => value !== null && value !== undefined),
  );
  return { ...read, ...changes };
});
const isDoodad = $derived(read?.kind === "Doodad" || read?.kind === "Destructable");
const isUnit = $derived(read?.kind === "Unit" && !read.random);
const heroAttributes = [
  ["strength", "terrain.prop.strength"],
  ["agility", "terrain.prop.agility"],
  ["intelligence", "terrain.prop.intelligence"],
] as const;
/** The file has gold for every unit; only a mine shows it. */
const isMine = $derived(
  read?.typeId === "ngol" || objects.entryOf("unit", read?.typeId ?? "")?.baseId === "ngol",
);
const isHero = $derived(isUnit && /^[A-Z]/.test(read?.typeId ?? ""));
const drops = $derived(read?.kind === "Unit" || read?.kind === "Destructable");
const regions = mapActions.now?.scene()?.regions ?? [];
/** What drops: nothing, a table of the map's, or its own sets. */
const dropping = $derived(
  !shown
    ? ""
    : shown.dropTable >= 0
      ? String(shown.dropTable)
      : shown.drops.length > 0
        ? "own"
        : "",
);

function set(to: ThingEdit): void {
  edit = { ...edit, ...to };
}

function setDropping(to: string): void {
  if (to === "own") set({ dropTable: -1, drops: [{ items: [{ id: "", percent: 100 }] }] });
  else set({ dropTable: to === "" ? -1 : Number(to), drops: [] });
}

function setItem(slot: number, id: string): void {
  const others = (shown?.items ?? []).filter((each) => each.slot !== slot);
  const items: HeldItem[] = id ? [...others, { slot, id }] : others;
  set({ items: items.sort((a, b) => a.slot - b.slot) });
}

function setAbility(at: number, to: Partial<HeldAbility>): void {
  set({
    abilities: (shown?.abilities ?? []).map((each, index) =>
      index === at ? { ...each, ...to } : each,
    ),
  });
}

function setRandom(to: Partial<RandomPick>): void {
  if (shown?.random) set({ random: { ...shown.random, ...to } });
}

const group = $derived(tables.groups.find((each) => each.number === shown?.random?.group));

async function apply(): Promise<void> {
  busy = true;
  const numbers = things.map((thing) => thing.number);
  refused = (await mapActions.now?.things(() => terrainThing.edit(numbers, edit))) ?? "";
  busy = false;
  if (!refused) onclose();
}
</script>

{#snippet player(label: string, value: number, none: string | null, onset: (player: number) => void)}
  <label class="contents">
    <span class="text-soft">{label}</span>
    <select class={boxClass} {value} onchange={(event) => onset(Number(event.currentTarget.value))}>
      {#if none !== null}<option value={-1}>{none}</option>{/if}
      {#each players as each (each.number)}<option value={each.number}>{each.name}</option>{/each}
    </select>
  </label>
{/snippet}

<Dialog
  title={several ? t("mapView.chosen", { count: things.length }) : (read?.name ?? t("terrain.properties"))}
  note={several ? undefined : (read?.ref ?? read?.typeId)}
  oncancel={onclose}
  wide
  focus={false}
>
  {#if several}<p class="mt-0 mb-2 text-faint">{t("terrain.prop.several")}</p>{/if}
  {#if shown}
    <div class="grid grid-cols-2 gap-x-5 gap-y-3">
      <section class="grid grid-cols-[104px_minmax(0,1fr)] content-start items-center gap-x-2 gap-y-1">
        {#if !several}
          <NumberRow label={t("terrain.camera.x")} value={shown.x} onset={(x) => set({ x })} />
          <NumberRow label={t("terrain.camera.y")} value={shown.y} onset={(y) => set({ y })} />
        {/if}
        {#if read?.kind !== "StartLocation"}
          <NumberRow label={t("terrain.facing")} value={shown.facing} onset={(facing) => set({ facing })} />
        {/if}
        {#if read?.kind === "Unit" || read?.kind === "StartLocation"}
          {@render player(t("terrain.owner"), shown.owner, null, (owner) => set({ owner }))}
        {/if}
        {#if isDoodad}
          <span></span>
          <label class="flex items-center gap-2"
            ><input
              type="checkbox"
              checked={shown.fixedHeight}
              onchange={(event) => set({ fixedHeight: event.currentTarget.checked })}
            />{t("terrain.prop.fixedHeight")}</label
          >
          <NumberRow
            label={t("terrain.prop.z")}
            value={shown.z}
            disabled={!shown.fixedHeight}
            onset={(z) => set({ z, fixedHeight: true })}
          />
          {#if shown.variations > 1}
            <label class="contents">
              <span class="text-soft">{t("terrain.variation")}</span>
              <select
                class={boxClass}
                value={shown.variation}
                onchange={(event) => set({ variation: Number(event.currentTarget.value) })}
              >
                {#each { length: shown.variations } as _, at (at)}<option value={at}>{at + 1}</option>{/each}
              </select>
            </label>
          {/if}
        {/if}
        {#if isUnit}
          {@render player(t("terrain.prop.color"), shown.color, t("terrain.prop.ownersColor"), (color) => set({ color }))}
        {/if}
      </section>
      <section class="grid grid-cols-[104px_minmax(0,1fr)] content-start items-center gap-x-2 gap-y-1">
        {#if isDoodad}
          <NumberRow label={t("terrain.prop.scaleX")} value={shown.scaleX} min={0.1} max={10} step={0.05} onset={(scaleX) => set({ scaleX })} />
          <NumberRow label={t("terrain.prop.scaleY")} value={shown.scaleY} min={0.1} max={10} step={0.05} onset={(scaleY) => set({ scaleY })} />
          <NumberRow label={t("terrain.prop.scaleZ")} value={shown.scaleZ} min={0.1} max={10} step={0.05} onset={(scaleZ) => set({ scaleZ })} />
        {/if}
        {#if read?.kind === "Destructable"}
          <NumberRow label={t("terrain.prop.life")} value={shown.life} min={0} max={100} step={1} onset={(life) => set({ life: Math.round(life) })} />
        {/if}
        {#if isUnit}
          <NumberRow
            label={t("terrain.prop.life")}
            value={shown.health}
            min={0}
            max={100}
            step={1}
            empty={-1}
            placeholder={t("terrain.prop.itsTypes")}
            onset={(health) => set({ health: Math.round(health) })}
          />
          <NumberRow
            label={t("terrain.prop.mana")}
            value={shown.mana}
            min={0}
            step={1}
            empty={-1}
            placeholder={t("terrain.prop.itsTypes")}
            onset={(mana) => set({ mana: Math.round(mana) })}
          />
          <label class="contents">
            <span class="text-soft">{t("terrain.prop.acquisition")}</span>
            <select
              class={boxClass}
              value={shown.acquisition < 0 ? String(shown.acquisition) : "set"}
              onchange={(event) => {
                const to = event.currentTarget.value;
                set({ acquisition: to === "set" ? 500 : Number(to) });
              }}
            >
              <option value="-1">{t("terrain.prop.acquisitionNormal")}</option>
              <option value="-2">{t("terrain.prop.acquisitionCamp")}</option>
              <option value="set">{t("terrain.prop.acquisitionSet")}</option>
            </select>
          </label>
          {#if shown.acquisition >= 0}
            <NumberRow label={t("terrain.prop.range")} value={shown.acquisition} min={0} onset={(acquisition) => set({ acquisition })} />
          {/if}
          {#if isMine}
            <NumberRow label={t("terrain.prop.gold")} value={shown.gold} min={0} step={500} onset={(gold) => set({ gold: Math.round(gold) })} />
          {/if}
        {/if}
      </section>
      {#if isHero}
        <section class="col-span-2">
          <h3 class={headingClass}>{t("terrain.prop.hero")}</h3>
          <div class="grid grid-cols-[repeat(4,auto_minmax(0,1fr))] items-center gap-2">
            <NumberRow label={t("terrain.prop.level")} value={shown.level} min={1} step={1} onset={(level) => set({ level: Math.round(level) })} />
            {#each heroAttributes as [attribute, name] (attribute)}
              <NumberRow
                label={t(name)}
                value={shown[attribute]}
                min={0}
                step={1}
                empty={0}
                placeholder={t("terrain.prop.itsTypes")}
                onset={(to) => set({ [attribute]: Math.round(to) })}
              />
            {/each}
          </div>
        </section>
      {/if}
      {#if isUnit}
        <section class="col-span-2">
          <h3 class={headingClass}>{t("terrain.prop.items")}</h3>
          <div class="grid grid-cols-2 gap-1">
            {#each { length: 6 } as _, slot (slot)}
              <TypePick
                kinds={["item"]}
                value={shown.items.find((each) => each.slot === slot)?.id ?? ""}
                none={t("terrain.prop.emptySlot", { number: slot + 1 })}
                label={t("terrain.prop.slot", { number: slot + 1 })}
                onpick={(id) => setItem(slot, id)}
              />
            {/each}
          </div>
        </section>
        <section class="col-span-2">
          <h3 class={headingClass}>{t("terrain.prop.abilities")}</h3>
          {#each shown.abilities as ability, at (at)}
            <div class="mb-1 grid grid-cols-[minmax(0,1fr)_60px_auto_20px] items-center gap-2">
              <TypePick
                kinds={["ability"]}
                value={ability.id}
                label={t("terrain.type")}
                onpick={(id) => setAbility(at, { id })}
              />
              <input
                type="number"
                class="{boxClass} font-mono text-mono"
                min="1"
                aria-label={t("terrain.prop.level")}
                title={t("terrain.prop.level")}
                value={ability.level}
                onchange={(event) => setAbility(at, { level: Math.max(1, Math.round(event.currentTarget.valueAsNumber) || 1) })}
              />
              <label class="flex items-center gap-1.5"
                ><input
                  type="checkbox"
                  checked={ability.autocast}
                  onchange={(event) => setAbility(at, { autocast: event.currentTarget.checked })}
                />{t("terrain.prop.autocast")}</label
              >
              <button
                type="button"
                class="text-faint hover:text-warning"
                aria-label={t("terrain.takeOut")}
                title={t("terrain.takeOut")}
                onclick={() => set({ abilities: shown.abilities.filter((_, index) => index !== at) })}
                ><X size={13} /></button
              >
            </div>
          {/each}
          <button
            type="button"
            class="{buttonClass} flex items-center gap-1"
            disabled={shown.abilities.some((each) => !each.id)}
            onclick={() => set({ abilities: [...shown.abilities, { id: "", autocast: false, level: 1 }] })}
            ><Plus size={12} />{t("terrain.prop.addAbility")}</button
          >
        </section>
        <section class="col-span-2 grid grid-cols-[104px_minmax(0,1fr)] items-center gap-2">
          <span class="text-soft">{t("terrain.prop.waygate")}</span>
          <select
            class={boxClass}
            aria-label={t("terrain.prop.waygate")}
            value={shown.waygate}
            onchange={(event) => set({ waygate: Number(event.currentTarget.value) })}
          >
            <option value={-1}>{t("terrain.prop.waygateNone")}</option>
            {#each regions as region (region.creation)}<option value={region.creation}>{region.name}</option>{/each}
          </select>
        </section>
      {/if}
      {#if shown.random}
        {@const random = shown.random}
        <section class="col-span-2">
          <h3 class={headingClass}>{t("terrain.prop.random")}</h3>
          <div class="mb-1.5 grid grid-cols-[104px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
            <span class="text-soft">{t("terrain.prop.randomFrom")}</span>
            <select
              class={boxClass}
              aria-label={t("terrain.prop.randomFrom")}
              value={random.mode}
              onchange={(event) => {
                const mode = event.currentTarget.value;
                setRandom({ mode, ...(mode === "Group" ? { group: tables.groups[0]?.number ?? 0, position: 0 } : {}) });
              }}
            >
              <option value="Any">{t("terrain.prop.randomAny")}</option>
              <option value="Group" disabled={tables.groups.length === 0}>{t("terrain.prop.randomGroup")}</option>
              <option value="List">{t("terrain.prop.randomList")}</option>
            </select>
            {#if random.mode === "Any"}
              {#if read?.typeId !== "bDNR"}
                <span class="text-soft">{t("terrain.prop.level")}</span>
                <select
                  class={boxClass}
                  aria-label={t("terrain.prop.level")}
                  value={random.level}
                  onchange={(event) => setRandom({ level: Number(event.currentTarget.value) })}
                >
                  <option value={-1}>{t("terrain.prop.anyLevel")}</option>
                  {#each { length: read?.kind === "Item" ? mostItemLevel + 1 : 11 } as _, level (level)}
                    <option value={level}>{level}</option>
                  {/each}
                </select>
              {/if}
              {#if read?.kind === "Item"}
                <span class="text-soft">{t("terrain.prop.class")}</span>
                <select
                  class={boxClass}
                  aria-label={t("terrain.prop.class")}
                  value={random.class}
                  onchange={(event) => setRandom({ class: Number(event.currentTarget.value) })}
                >
                  {#each itemClasses as each (each.number)}<option value={each.number}>{t(each.key)}</option>{/each}
                </select>
              {/if}
            {:else if random.mode === "Group"}
              <span class="text-soft">{t("terrain.prop.group")}</span>
              <select
                class={boxClass}
                aria-label={t("terrain.prop.group")}
                value={random.group}
                onchange={(event) => setRandom({ group: Number(event.currentTarget.value), position: 0 })}
              >
                {#each tables.groups as each (each.number)}<option value={each.number}>{each.name}</option>{/each}
              </select>
              <span class="text-soft">{t("terrain.prop.position")}</span>
              <select
                class={boxClass}
                aria-label={t("terrain.prop.position")}
                value={random.position}
                onchange={(event) => setRandom({ position: Number(event.currentTarget.value) })}
              >
                {#each group?.positions ?? [] as _, position (position)}<option value={position}>{position + 1}</option>{/each}
              </select>
            {/if}
          </div>
          {#if random.mode === "List"}
            <ChanceList
              chances={random.list}
              kinds={[read?.kind === "Item" ? "item" : "unit"]}
              onset={(list) => setRandom({ list })}
            />
          {/if}
        </section>
      {/if}
      {#if drops}
        <section class="col-span-2">
          <h3 class={headingClass}>{t("terrain.prop.drops")}</h3>
          <select
            class="{boxClass} mb-1.5"
            aria-label={t("terrain.prop.drops")}
            value={dropping}
            onchange={(event) => setDropping(event.currentTarget.value)}
          >
            <option value="">{t("terrain.nothing")}</option>
            {#each tables.items as table (table.number)}<option value={String(table.number)}>{table.name}</option>{/each}
            <option value="own">{t("terrain.prop.ownDrops")}</option>
          </select>
          {#if dropping === "own"}
            <DropsEditor sets={shown.drops} onset={(to) => set({ drops: to, dropTable: -1 })} />
          {/if}
        </section>
      {/if}
    </div>
  {/if}
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={onclose}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" disabled={busy || Object.keys(edit).length === 0} onclick={apply}
      >{t("terrain.apply")}</DialogButton
    >
  {/snippet}
</Dialog>
