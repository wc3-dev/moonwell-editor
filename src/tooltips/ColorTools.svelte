<script lang="ts">
/**
 * The colours for what is selected in a text: those the game's own tooltips use, none, and the user's own. A click on one of
 * those colours, + adds one with the picker, and a right click changes one or removes it (mdlsvensson, 2026-11-02).
 */
import Eraser from "@lucide/svelte/icons/eraser";
import Plus from "@lucide/svelte/icons/plus";
import { ColorPicker, Menu, type MenuPlace, Popover, t } from "../controls/index.ts";
import { changeColors, mostColors, ownColors } from "./ownColors.ts";

/** Gives what is selected a colour, or none. */
let { oncolor }: { oncolor: (color: string | null) => void } = $props();

// As often as the game's ability and item texts have them (mdlsvensson, 2026-10-29).
const presets = [
  { color: "#ffcc00", name: t("tooltipColor.gold") },
  { color: "#c3dbff", name: t("tooltipColor.autocast") },
  { color: "#aeaeae", name: t("tooltipColor.common") },
  { color: "#40da00", name: t("tooltipColor.uncommon") },
  { color: "#6295e3", name: t("tooltipColor.rare") },
  { color: "#7c2abb", name: t("tooltipColor.epic") },
  { color: "#f28302", name: t("tooltipColor.legendary") },
  { color: "#ffff00", name: t("tooltipColor.quest") },
  { color: "#87ceeb", name: t("tooltipColor.consumable") },
];

const own = $derived(ownColors());

// The picker, under the button it was opened from: for the user's colour of a number, or for a new one.
let picking = $state.raw<{ at: number | null; button: HTMLElement } | null>(null);
let menu = $state.raw<{ at: number; button: HTMLElement; place: MenuPlace } | null>(null);

function pick(color: string): void {
  const at = picking?.at ?? null;
  changeColors({ remove: at === null ? undefined : own[at], add: color });
  if (at === null) oncolor(color);
  picking = null;
}

/** The text keeps the focus, and with it what is selected. */
const keepFocus = (event: PointerEvent) => event.preventDefault();
</script>

{#each presets as { color, name } (color)}
  <button
    type="button"
    class="size-5 rounded-ui border border-line hover:border-normal"
    style:background-color={color}
    title={t("tooltipColor.preset", { name, color })}
    aria-label={t("tooltipColor.preset", { name, color })}
    onpointerdown={keepFocus}
    onclick={() => oncolor(color)}
  ></button>
{/each}
<button
  type="button"
  class="flex size-5 items-center justify-center rounded-ui bg-raised text-muted hover:text-normal"
  title={t("tooltipColor.none")}
  aria-label={t("tooltipColor.none")}
  onpointerdown={keepFocus}
  onclick={() => oncolor(null)}
>
  <Eraser size={12} />
</button>
<span class="mx-1 h-4 w-px bg-line" aria-hidden="true"></span>
{#each own as color, at (at)}
  <button
    type="button"
    class="size-5 rounded-ui border hover:border-normal {picking?.at === at ? 'border-normal' : 'border-line'}"
    style:background-color={color}
    title={t("tooltipColor.own", { color })}
    aria-label={t("tooltipColor.own", { color })}
    onpointerdown={keepFocus}
    onclick={() => oncolor(color)}
    oncontextmenu={(event) => {
      event.preventDefault();
      picking = null;
      const place = { x: event.clientX, y: event.clientY };
      menu = { at, button: event.currentTarget, place };
    }}
  ></button>
{/each}
{#if own.length < mostColors}
  <button
    type="button"
    class="flex size-5 items-center justify-center rounded-ui border border-dashed text-muted hover:border-accent hover:text-normal {picking?.at ===
    null
      ? 'border-accent'
      : 'border-line'}"
    title={t("tooltipColor.add", { max: mostColors })}
    aria-label={t("tooltipColor.add", { max: mostColors })}
    aria-haspopup="dialog"
    aria-expanded={picking?.at === null}
    onpointerdown={keepFocus}
    onclick={({ currentTarget }) => {
      picking = picking?.at === null ? null : { at: null, button: currentTarget };
    }}
  >
    <Plus size={12} />
  </button>
{/if}

{#key picking}
  {#if picking}
    {@const { at, button } = picking}
    {@const action = at === null ? t("colorPicker.add") : t("colorPicker.change")}
    <Popover label={action} anchor={button} onclose={() => (picking = null)}>
      <ColorPicker
        color={(at === null ? own.at(-1) : own[at]) ?? "#ffcc00"}
        {action}
        onpick={pick}
      />
    </Popover>
  {/if}
{/key}

{#if menu}
  {@const { at, button, place } = menu}
  <Menu
    label={own[at] ?? ""}
    at={place}
    items={[
      { name: t("tooltipColor.change"), run: () => (picking = { at, button }) },
      { name: t("tooltipColor.remove"), danger: true, run: () => changeColors({ remove: own[at] }) },
    ]}
    onclose={() => (menu = null)}
  />
{/if}
