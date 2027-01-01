<script lang="ts">
/**
 * The stage of the terrain page: the map in its view, and over it the minimap and the name of what is chosen or under the
 * mouse. The left button is the tool's in hand, and so is the wheel with Ctrl or Shift (mouse.svelte.ts); the others and the keys move the view (mapView/steering.ts), but
 * for the arrows, which move what is chosen when anything is. As the right button flies the camera, the menu is on it with
 * Ctrl (mdlsvensson, 2026-12-27).
 */
import { dialogOpen, type OpenMenu, PopMenu, type Shell, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { settings } from "../settings/index.ts";
import Dialogs from "./dialogs/Dialogs.svelte";
import Gizmo from "./Gizmo.svelte";
import { isHandle, isRing } from "./gizmo.ts";
import Letterbox from "./Letterbox.svelte";
import Minimap from "./Minimap.svelte";
import { menuOf } from "./menu.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

type Props = { editor: TerrainEditor; lists: ObjectLists; shell: Shell };

let { editor, lists, shell }: Props = $props();

// svelte-ignore state_referenced_locally
editor.follow();

const { gizmo, mouse, named, sight } = $derived(editor);
const box = $derived(mouse.drag?.box);
const cursor = $derived.by(() => {
  const part = gizmo.held ?? gizmo.over;
  if (part && isRing(part)) return gizmo.held ? "grabbing" : "grab";
  if (part && isHandle(part)) return "nwse-resize";
  return part ? "move" : editor.cursor;
});

let menu = $state.raw<OpenMenu | null>(null);

/** Whether the right button went down with Ctrl, which may be let go before it. */
let asksMenu = false;

function onpointerdowncapture({ button, ctrlKey }: PointerEvent): void {
  if (button === 2) asksMenu = ctrlKey;
}

function oncontextmenu(event: MouseEvent): void {
  event.preventDefault();
  // The keyboard's own key for a menu has no button.
  if (event.button === 2 && !asksMenu) return;
  const items = menuOf(editor, shell, lists);
  menu = items && { items, at: { x: event.clientX, y: event.clientY } };
}

function ondblclick(): void {
  // Two clicks put down two.
  if (editor.places) return;
  const { over } = mouse;
  const { chosen } = editor;
  const mark = editor.markUnder;
  const isChosen = mark
    ? chosen.has(mark)
    : over?.what === "thing" && editor.choosesThings && chosen.numbers.includes(over.number);
  if (isChosen) editor.editValues();
}

const arrows: Record<string, [right: number, ahead: number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};

function onkeydowncapture(event: KeyboardEvent): void {
  if (event.code === "NumpadDecimal") editor.look();
  else {
    const arrow = arrows[event.key];
    if (!arrow || !editor.nudges || event.ctrlKey || event.altKey) return;
    void editor.things.nudge(...arrow);
  }
  // The view does not get it.
  event.preventDefault();
  event.stopPropagation();
}

/** Esc works wherever the focus is, unless a panel, a box or a dialog has its own use for it. */
function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape" || event.defaultPrevented || dialogOpen()) return;
  event.preventDefault();
  editor.letGo();
}

const room = $state({ width: 0, height: 0 });

/** How many frames a second the map is drawn, while the user wants to see it. */
let rate = $state<number | null>(null);

$effect(() => {
  if (!settings.fpsCounter) return;
  const { view } = editor;
  view.heard = (now) => {
    rate = now;
  };
  return () => {
    view.heard = null;
    rate = null;
  };
});
</script>

<svelte:window {onkeydown} />

<div
  class="relative min-h-0 overflow-hidden rounded-ui bg-[#0d0d12]"
  bind:clientWidth={room.width}
  bind:clientHeight={room.height}
>
  <!-- The view's canvas takes the focus and the keys. -->
  <div
    class="h-full"
    style:cursor
    role="application"
    aria-label={t("terrain.map")}
    {@attach editor.view.attach}
    onpointerdown={mouse.down}
    onpointermove={mouse.moved}
    onpointerup={mouse.up}
    onwheelcapture={mouse.wheel}
    onpointerleave={mouse.left}
    onpointercancel={mouse.drop}
    onlostpointercapture={mouse.drop}
    {onpointerdowncapture}
    {onkeydowncapture}
    {ondblclick}
    {oncontextmenu}
  ></div>
  {#if sight.letterbox || editor.looksThrough}<Letterbox />{/if}
  {#if gizmo.shape}<Gizmo shape={gizmo.shape} held={gizmo.held} over={gizmo.over} />{/if}
  {#if box}
    <div
      class="pointer-events-none absolute border border-accent bg-accent-background/30"
      style:left="{box.left}px"
      style:top="{box.top}px"
      style:width="{box.width}px"
      style:height="{box.height}px"
    ></div>
  {/if}
  <div class="pointer-events-none absolute left-3 top-3 flex max-w-md flex-col items-start gap-1">
    {#each editor.notes as { text, warn } (text)}
      <p class="m-0 rounded-ui bg-panel/90 px-2 py-1 {warn ? 'text-warning' : 'text-muted'}">{text}</p>
    {/each}
  </div>
  {#if rate !== null}
    <p
      class="pointer-events-none absolute right-3 top-3 m-0 rounded-ui bg-panel/90 px-2 py-1 font-mono text-mono text-normal"
    >
      {t("terrain.fps", { rate })}
    </p>
  {/if}
  {#if editor.minimap}<Minimap {editor} {room} />{/if}
  {#if named}
    <p
      class="pointer-events-none absolute bottom-3 left-3 m-0 max-w-[60%] truncate rounded-ui bg-panel/90 px-2 py-1 text-normal"
      aria-label={t("terrain.under")}
    >
      {named.text}{#if named.owner}<span class="text-muted">{` · ${named.owner}`}</span>{/if}
    </p>
  {/if}
</div>

<PopMenu label={t("terrain.group.select")} bind:menu />
<Dialogs {editor} {lists} />
