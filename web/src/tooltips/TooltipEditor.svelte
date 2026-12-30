<script lang="ts">
/**
 * Edits the texts of an object's tooltip in the tooltip itself, at the level that shows (mdlsvensson, 2026-10-27). What is
 * selected gets a colour from the bar above, and the object's own values are put in from there or from the list a `/` opens.
 * The icon, the key and the costs show, and are edited in their fields. The fields' name, id and length are at the bottom,
 * for the text under the mouse or the cursor, where they cover nothing (mdlsvensson, 2026-10-29).
 */
import { untrack } from "svelte";
import type { FieldView, NewValue, ObjectView } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import ColorTools from "./ColorTools.svelte";
import Costs from "./Costs.svelte";
import { chipOf } from "./chips.ts";
import { Drafts } from "./drafts.svelte.ts";
import InsertValue from "./InsertValue.svelte";
import LevelPicker from "./LevelPicker.svelte";
import { boxLook, iconLook } from "./look.ts";
import RichText from "./RichText.svelte";
import { abilitiesOf, sourceOf } from "./source.ts";
import { suggest } from "./suggestions.ts";
import type { TextEditor } from "./textEditor.svelte.ts";
import { type Box, boxesOf, costsOf, iconOf, isCut } from "./tooltip.ts";

type Props = {
  object: ObjectView;
  /** The level that shows, from 1. An object with fewer shows its last. */
  level?: number;
  /** An ability as the map has it; null until it is there. */
  abilityOf: (id: string) => ObjectView | null;
  /** Sets fields of the object as one edit. Gives why it was refused, or null. */
  set: (values: NewValue[]) => Promise<string | null>;
  onclose: () => void;
};

let { object, level: asked = $bindable(1), abilityOf, set, onclose }: Props = $props();

const level = $derived(Math.min(asked, Math.max(1, object.levels)));
const drafts = new Drafts((values) => set(values));
const opened = untrack(() => object);
const boxes = $derived(boxesOf(object, level, opened));

const own = $derived(sourceOf(object));
// A unit's and an item's text can name the values of its abilities too (mdlsvensson, 2026-10-29).
const mostAbilities = 24;
const abilities = $derived(
  abilitiesOf(object)
    .slice(0, mostAbilities)
    .flatMap((id) => {
      const ability = abilityOf(id);
      return ability ? [sourceOf(ability, ability.name || id)] : [];
    }),
);
// The text of a custom ability can still name the one it is made from.
const base = $derived.by(() => {
  const { kind, baseId } = object;
  const ability = kind === "ability" && baseId !== null ? abilityOf(baseId) : null;
  return ability ? [sourceOf(ability, ability.name || ability.id)] : [];
});
const chips = $derived.by(() => {
  const [source, others] = [own, [...base, ...abilities]];
  return (code: string) => chipOf(code, source, others);
});
// A buff's text is cut at its first comma, and each value has one.
const isBuff = $derived(object.kind === "buff");
const listed = (asked: string) => (isBuff ? [] : suggest([own, ...abilities], asked, level));

/** What edits each text that shows, by its field. Another level has others. */
const editors = new Map<string, TextEditor>();
/** The field whose text the cursor was in last, which the bar above is for; "" for none yet. */
let active = "";

/** That text at the level that shows. Before the cursor was in one it is the first long one, else a title. */
function edits(): TextEditor | undefined {
  const texts = boxes.flatMap(({ text }) => text ?? []);
  const titles = boxes.flatMap(({ title }) => title ?? []);
  const [first] = [...texts, ...titles];
  return editors.get(active) ?? editors.get(first?.id ?? "");
}

const keepsEditor = (id: string) => (editor: TextEditor) => {
  editors.set(id, editor);
  return () => {
    if (editors.get(id) === editor) editors.delete(id);
  };
};

// The text under the mouse, else the one with the cursor.
let hovered = $state.raw<FieldView | null>(null);
let entered = $state.raw<FieldView | null>(null);
const named = $derived(hovered ?? entered);

const boxNames = { off: t("tooltipEditor.off"), learn: t("tooltipEditor.learn") };

/** A buff's long text with a comma at which the game cuts it, or may do so: that of one of its own buffs that the map changes. */
const cut = $derived(
  isBuff
    ? object.fields.filter((field) => {
        const text = drafts.textOf(field);
        const canBeCut = isCut(object) || text !== field.base;
        return field.id === "fube" && text.includes(",") && canBeCut;
      })
    : [],
);

/** Puts a character the game draws as a comma, U+201A, in the place of each (mdlsvensson, 2026-10-29). */
function swapCommas(): void {
  for (const field of cut) drafts.type(field, drafts.textOf(field).replaceAll(",", "\u201A"));
}

async function close(): Promise<void> {
  if (await drafts.close()) onclose();
}
</script>

{#snippet edited(field: FieldView, oneLine: boolean)}
  <div
    class="-mx-1 rounded-ui px-1 outline-1 outline-transparent outline-dashed hover:outline-white/30 focus-within:outline-accent"
    role="group"
    aria-label={field.id}
    onmouseenter={() => (hovered = field)}
    onmouseleave={() => (hovered = null)}
    onfocusin={() => (entered = field)}
    onfocusout={() => (entered = null)}
  >
    {#key `${field.id}:${field.level}`}
      <RichText
        markup={drafts.textOf(field)}
        label={field.label}
        {oneLine}
        limit={field.maxLength}
        chipOf={chips}
        suggest={listed}
        onchange={(markup) => drafts.type(field, markup)}
        onfocus={() => (active = field.id)}
        onthere={keepsEditor(field.id)}
      />
    {/key}
  </div>
{/snippet}

{#snippet main({ title, text, hotkey }: Box)}
  <div class="flex items-start gap-2">
    <div class={iconLook} title={t("tooltipEditor.notHere")}>
      <Picture path={iconOf(object, level)} class="size-full" />
    </div>
    <div class="min-w-0 flex-1">
      {#if title}
        <div class="flex items-baseline gap-1 font-semibold">
          <!-- As wide as its text, which the key follows. -->
          <div class="min-w-[3ch]">{@render edited(title, true)}</div>
          {#if hotkey}
            <span class="shrink-0" title={t("tooltipEditor.notHere")}
              >(<span class="text-[#ffcc00]">{hotkey}</span>)</span
            >
          {/if}
        </div>
      {/if}
      <div class="opacity-80" title={t("tooltipEditor.notHere")}>
        <Costs costs={costsOf(object, level)} />
      </div>
    </div>
  </div>
  {#if text}<div class="mt-2">{@render edited(text, false)}</div>{/if}
{/snippet}

<Dialog
  title={t("tooltipEditor.title", { name: object.name })}
  note={object.id}
  oncancel={close}
  large
>
  <div
    class="mb-2 flex flex-wrap items-center gap-1.5"
    role="group"
    aria-label={t("tooltipEditor.toolbar")}
  >
    <ColorTools oncolor={(color) => edits()?.color(color)} />
    {#if own.values.length > 0}
      <span class="mx-1 h-4 w-px bg-line" aria-hidden="true"></span>
      <InsertValue source={own} {level} oninsert={(code) => edits()?.insert(code)} />
    {/if}
    {#if object.levels > 1}
      <div class="ml-auto">
        <LevelPicker bind:level={() => level, (next) => (asked = next)} levels={object.levels} />
      </div>
    {/if}
  </div>

  {#each boxes as box (box.name)}
    {#if box.name !== "main"}
      <div class="mt-3 mb-1 text-faint">{boxNames[box.name]}</div>
    {/if}
    <div class={boxLook}>
      {#if box.name === "main"}
        {@render main(box)}
      {:else}
        {#if box.title}<div class="font-semibold">{@render edited(box.title, true)}</div>{/if}
        {#if box.text}<div class="mt-2">{@render edited(box.text, false)}</div>{/if}
      {/if}
    </div>
  {/each}

  {#if cut.length > 0}
    <p class="mt-3 mb-0 text-warning">{t("tooltipEditor.comma")}</p>
    <div class="mt-1.5 flex" title={t("tooltipEditor.swapCommasMore")}>
      <DialogButton onclick={swapCommas}>{t("tooltipEditor.swapCommas")}</DialogButton>
    </div>
  {/if}
  {#if drafts.problem}
    <p class="mt-3 mb-0 text-warning" role="alert">{drafts.problem}</p>
  {/if}

  {#snippet status()}
    <span class="mr-auto h-4 min-w-0 truncate text-muted">
      {#if named}
        {@const { label, id, level, maxLength } = named}
        {@const { length } = drafts.textOf(named)}
        {label} · <span class="font-mono text-mono">{id}</span>
        {#if level > 0}· {t("tooltipEditor.fieldLevel", { level })}{/if}
        {#if maxLength}
          · <span class="font-mono text-mono {length >= maxLength ? 'text-warning' : ''}"
            >{t("tooltipEditor.length", { length, max: maxLength })}</span
          >
        {/if}
      {/if}
    </span>
  {/snippet}
</Dialog>
