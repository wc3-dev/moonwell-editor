<script lang="ts">
/**
 * Asks what a new map is like, as World Editor's dialog does and with what that starts with, then where it goes, and opens it
 * (mdlsvensson, 2026-12-25). The script language, a map option in World Editor, is asked for here: it is hard to change later.
 */

import type { Snippet } from "svelte";
import {
  address,
  errorText,
  inSystemDialog,
  isRefusal,
  type NewTileset,
  type NewWater,
  part,
  newMapRules as rules,
  toolRules,
} from "../bridge/index.ts";
import {
  Choice,
  Dialog,
  DialogButton,
  icons,
  onlyIn,
  Select,
  TextButton,
  TilePicture,
  t,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const messages = part("newMap");
const close = () => (shell.dialog = null);
/** While the map is made there is nothing to cancel: it is there in a moment, and opens. */
const cancel = () => !making && close();

const numbers = (from: number, to: number, step = 1) =>
  Array.from({ length: (to - from) / step + 1 }, (_, at) => {
    const value = String(from + at * step);
    return { value, label: value };
  });
const sizes = numbers(toolRules.leastSize, toolRules.mostSize, toolRules.sizeStep);
const levels = numbers(0, rules.highestCliffLevel);
const waters: { of: NewWater; name: string }[] = [
  { of: "none", name: t("newMap.water.none") },
  { of: "shallow", name: t("newMap.water.shallow") },
  { of: "deep", name: t("newMap.water.deep") },
];
const languages = [
  { of: false, name: "JASS" },
  { of: true, name: "Lua" },
];

let width = $state(rules.size);
let height = $state(rules.size);
let letter = $state(rules.tileset);
/** The tile picked; "" for the tileset's first. */
let picked = $state("");
let cliffLevel = $state(rules.cliffLevel);
let water = $state<NewWater>("none");
let randomHeights = $state(false);
let lua = $state(false);
/** Where the map goes; null while the system's dialog asks for that. */
let path = $state<string | null>(null);

let tilesets = $state.raw<NewTileset[]>([]);
let making = $state(false);
let problem = $state("");

const mode = settings.graphicsMode;
messages.tilesets({ mode }).then(
  (all) => (tilesets = all),
  (error) => (problem = errorText(error)),
);

const tiles = $derived(tilesets.find((each) => each.letter === letter)?.tiles ?? []);
const tile = $derived((tiles.find(({ id }) => id === picked) ?? tiles[0])?.id ?? "");
const playable = $derived({
  width: width - rules.marginLeft - rules.marginRight,
  height: height - rules.marginBottom - rules.marginTop,
});
/** Why the map is no melee map, which World Editor says too; "" when it is one. */
const noMelee = $derived.by(() => {
  if (water !== "none") return t("newMap.noTownInWater");
  return tiles.find(({ id }) => id === tile)?.buildable === false ? t("newMap.noTown") : "";
});
const ready = $derived(!making && tile !== "" && path?.trim() !== "");

async function make(): Promise<void> {
  if (!ready) return;
  making = true;
  problem = "";
  try {
    const args = { width, height, tileset: letter, tile, cliffLevel, water, randomHeights, lua };
    await shell.session.openMade(async () => {
      const makes = () => messages.make({ ...args, path: path?.trim() ?? null });
      const made = await (path === null ? inSystemDialog(makes) : makes());
      if (made !== null) close();
      return made;
    });
  } catch (error) {
    if (isRefusal(error, "noDialogs")) path = "";
    else problem = errorText(error);
  } finally {
    making = false;
  }
}
</script>

{#snippet row(label: string, control: Snippet)}
  <div class="flex items-center gap-3">
    <span class="w-28 shrink-0 text-muted">{label}</span>
    {@render control()}
  </div>
{/snippet}

<Dialog title={t("newMap.title")} oncancel={cancel} busy={making} focus={false} wide>
  <div class="flex flex-col gap-2">
    {#snippet size()}
      <div class="flex items-center gap-1.5">
        <Select
          label={t("newMap.width")}
          options={sizes}
          value={String(width)}
          onpick={(value) => (width = Number(value))}
          snug
        />
        ×
        <Select
          label={t("newMap.height")}
          options={sizes}
          value={String(height)}
          onpick={(value) => (height = Number(value))}
          snug
        />
        <span class="ml-1.5 text-faint">{t("newMap.playable", playable)}</span>
      </div>
    {/snippet}
    {@render row(t("newMap.size"), size)}

    {#snippet tileset()}
      <div class="w-56">
        <Select
          label={t("newMap.tileset")}
          options={tilesets.map(({ letter, name, modes }) => ({ value: letter, label: name, badge: onlyIn(modes) }))}
          value={letter}
          missing=""
          onpick={(value) => {
            letter = value;
            picked = "";
          }}
        />
      </div>
    {/snippet}
    {@render row(t("newMap.tileset"), tileset)}

    <div class="flex gap-3">
      <span class="w-28 shrink-0 text-muted">{t("newMap.tile")}</span>
      <div class="flex min-h-[82px] flex-1 flex-wrap gap-1.5" role="group" aria-label={t("newMap.tile")}>
        {#each tiles as { id, name, texture } (id)}
          {@const on = id === tile}
          <button
            type="button"
            class="flex w-[62px] flex-col gap-0.5 text-left text-small {on
              ? 'text-accent-text'
              : 'text-soft hover:text-normal'}"
            title={name}
            aria-pressed={on}
            onclick={() => (picked = id)}
          >
            <TilePicture
              address={address("assets", "icon", { path: texture, mode })}
              class="aspect-square w-full border-2 {on ? 'border-accent' : 'border-transparent'}"
            />
            <span class="w-full truncate">{name}</span>
          </button>
        {/each}
      </div>
    </div>

    {#snippet level()}
      <Select
        label={t("newMap.cliffLevel")}
        options={levels}
        value={String(cliffLevel)}
        onpick={(value) => (cliffLevel = Number(value))}
        snug
      />
    {/snippet}
    {@render row(t("newMap.cliffLevel"), level)}

    {#snippet waterChoice()}
      <Choice label={t("newMap.water")} options={waters} bind:value={water} />
    {/snippet}
    {@render row(t("newMap.water"), waterChoice)}

    {#snippet language()}
      <Choice label={t("newMap.language")} options={languages} bind:value={lua} />
    {/snippet}
    {@render row(t("newMap.language"), language)}

    <label class="flex items-center gap-2">
      <input type="checkbox" bind:checked={randomHeights} />
      {t("newMap.randomHeights")}
    </label>

    {#if noMelee}<p class="m-0 text-muted" role="status">{noMelee}</p>{/if}

    {#if path !== null}
      <label>
        {t("newMap.path")}
        <input
          class="mt-1 w-full rounded-ui border border-transparent bg-field px-2 py-1 font-mono text-mono text-normal outline-none focus:border-accent"
          spellcheck="false"
          bind:value={path}
          onkeydown={(event) => event.key === "Enter" && void make()}
        />
      </label>
    {/if}
    {#if problem}<p class="m-0 text-warning" role="alert">{problem}</p>{/if}
  </div>
  {#snippet status()}
    <div class="mr-auto">
      <TextButton disabled={making} onclick={() => (shell.dialog = "compositeMap")}>
        <icons.puzzle size={13} />{t("command.compositeMap")}
      </TextButton>
    </div>
  {/snippet}
  {#snippet actions()}
    <DialogButton look="primary" disabled={!ready} onclick={make}>
      {making ? t("newMap.making") : t("newMap.make")}
    </DialogButton>
  {/snippet}
</Dialog>
