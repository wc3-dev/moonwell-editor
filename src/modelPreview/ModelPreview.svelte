<script lang="ts">
/**
 * One of the game's models, turning (mdlsvensson, 2026-10-27), as the map draws it in the graphics mode chosen. The mouse turns
 * it, the wheel zooms, and Ctrl with the wheel lifts it, or zooms where the settings say that the user has a touchpad: two fingers
 * that spread are told so. Under it are its animations and the team colour, to pick from.
 */
import MoveVertical from "@lucide/svelte/icons/move-vertical";
import RotateCw from "@lucide/svelte/icons/rotate-cw";
import { readGameFile, readings } from "../bridge/index.ts";
import {
  IconButton,
  PlayerColors,
  Popover,
  playerColors,
  playerOf,
  Select,
  t,
  tCount,
} from "../controls/index.ts";
import { type ModelState, ModelView } from "../mapView/index.ts";
import { currentTheme, settings } from "../settings/index.ts";

type Props = {
  /** The model's path, as object data has it. */
  path: string;
  /** The path of the one to show where the mode has none at `path`; "" for none. */
  instead?: string;
  /** The path of the one of the two that shows. */
  shown?: string;
  /** What the model's replaceable texture takes (a destructable's); without one it takes one of the game's. */
  texture?: string;
  /** How wide and high it is, in pixels. */
  size: number;
  /** Whether it is the map's file of exactly that path, whatever the graphics mode shows in its place. */
  exact?: boolean;
  /** Whether the animations and the team colour can be picked. */
  choices?: boolean;
};

let {
  path,
  instead = "",
  shown = $bindable(""),
  texture = "",
  size,
  exact = false,
  choices = false,
}: Props = $props();

let model = $state.raw<ModelState | null>(null);
const view = new ModelView({
  // Its textures are the ones that the mode shows.
  read: (asked, mode, use, how) =>
    readGameFile(asked, { mode, tileset: null, exact: exact && asked === file }, use, how),
  touchpad: () => settings.cameraControls === "touchpad",
  changed: (state) => {
    if (state.status === "notFound" && instead && shown !== instead) load(instead);
    else model = state;
  },
});

// Each a value of its own, so that an edit of the object does not load its model anew.
const file = $derived(path);
const mode = $derived(settings.graphicsMode);
// The data has "_" where a model has no texture of its own.
const own = $derived(["", "_"].includes(texture.trim()) ? null : texture);

function load(asked: string): void {
  shown = asked;
  void view.show({ path: asked, mode, texture: own });
}

$effect(() => {
  view.canvas.setAttribute("aria-label", t("model.name", { path: shown }));
});
$effect(() => {
  // Loaded anew too once the map is read again: its own files may be others.
  void readings();
  load(file);
});
// It stands on the theme's colour, and draws nothing by itself while it keeps still.
$effect(() => {
  void currentTheme();
  view.repaint();
});

// It starts as the settings' and follows them (mdlsvensson, 2026-10-29).
let player = $derived(playerOf(settings.teamColor));
$effect(() => {
  view.player = player;
});

const problem = $derived.by(() => {
  switch (model?.status) {
    case "noWebGl":
      return t("model.noWebGl");
    case "notFound":
      return t("model.notFound");
    case "notLoaded":
      return t("model.notLoaded");
    case "notRead":
      return t("model.notRead");
    case "nothing":
      return t("model.nothing");
    default:
      return "";
  }
});
const loading = $derived(!model || model.status === "loading");
const animations = $derived(
  (model?.animations ?? []).map((name, number) => ({
    value: String(number),
    label: name || t("model.unnamed", { number }),
  })),
);

let colorButton = $state<HTMLButtonElement>();
let picking = $state(false);
const color = $derived(playerColors[player]);
</script>

<div class="flex shrink-0 flex-col gap-1.5" style:width="{size}px">
  <div
    class="relative overflow-hidden rounded-ui border border-line bg-field"
    style:height="{size}px"
    {@attach view.attach}
  >
    {#if loading}
      <p class="pointer-events-none absolute inset-0 m-0 flex items-center justify-center text-faint">
        {t("model.loading")}
      </p>
    {:else if problem}
      <p
        class="pointer-events-none absolute inset-0 m-0 flex items-center justify-center p-3 text-center text-warning"
        role="alert"
      >
        {problem}
      </p>
    {/if}
    {#if model && model.missing.length > 0}
      <p
        class="absolute right-0 bottom-0 m-0 truncate px-2 py-1 text-small text-faint"
        title={model.missing.join("\n")}
      >
        {tCount("model.missing", model.missing.length)}
      </p>
    {/if}
    {#if model?.status === "shows"}
      <div class="absolute bottom-1.5 left-1.5 flex gap-1">
        {#if !model.turning}
          <IconButton
            name={t("model.turn")}
            icon={RotateCw}
            class="rounded-ui bg-panel/70 p-1.5 opacity-70 hover:opacity-100"
            onclick={() => view.turn()}
          />
        {/if}
        {#if model.lifted}
          <IconButton
            name={t("model.lower")}
            icon={MoveVertical}
            class="rounded-ui bg-panel/70 p-1.5 opacity-70 hover:opacity-100"
            onclick={() => view.lower()}
          />
        {/if}
      </div>
    {/if}
  </div>

  {#if choices}
    <!-- There while the model loads too, so that what is under it stays where it is (mdlsvensson, 2026-10-28). -->
    <div class="flex gap-1.5">
      <div class="min-w-0 flex-1">
        <Select
          label={t("model.animation")}
          options={animations}
          value={String(model?.playing ?? -1)}
          missing={loading ? t("model.animationsLoading") : t("model.noAnimations")}
          disabled={animations.length === 0}
          onpick={(number) => view.play(Number(number))}
        />
      </div>
      <button
        type="button"
        class="w-5 shrink-0 rounded-ui border border-line hover:border-muted"
        style:background-color={color?.css}
        title={t("model.teamColorTitle", { color: color?.name ?? "" })}
        aria-label={t("model.teamColor")}
        aria-haspopup="dialog"
        aria-expanded={picking}
        bind:this={colorButton}
        onclick={() => (picking = !picking)}
      ></button>
    </div>
  {/if}
</div>

{#if picking && colorButton}
  <Popover label={t("model.teamColor")} anchor={colorButton} onclose={() => (picking = false)}>
    <PlayerColors
      label={t("model.teamColor")}
      {player}
      onpick={(picked) => {
        player = picked;
        picking = false;
      }}
    />
  </Popover>
{/if}
