<script lang="ts">
/**
 * The map in its view, with the tools beside it, and over it: what of the map shows, the minimap, and what is chosen or under
 * the mouse. The left button is the tool's in hand (mouse.svelte.ts); another one and the keys move the view
 * (mapView/steering.ts), but for the arrows, which move the things chosen when there are any.
 */
import { dialogOpen, Menu, type MenuItem, RightPress, type Shell, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { settings } from "../settings/index.ts";
import Dialogs from "./dialogs/Dialogs.svelte";
import Dock from "./docks/Dock.svelte";
import Gizmo from "./Gizmo.svelte";
import LayersBar from "./LayersBar.svelte";
import { pickNames } from "./looks.ts";
import Minimap from "./Minimap.svelte";
import { menuOf } from "./menu.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

type Props = { editor: TerrainEditor; lists: ObjectLists; shell: Shell };

let { editor, lists, shell }: Props = $props();

// svelte-ignore state_referenced_locally
editor.follow();

const { gizmo, mouse, named, pointing } = $derived(editor);
// While the user points at something for another page, the tools are not what the mouse does.
const group = $derived(pointing.what ? null : editor.tools.group);
const box = $derived(mouse.drag?.box);
const cursor = $derived.by(() => {
  const part = gizmo.held ?? gizmo.over;
  if (part === "turn") return gizmo.held ? "cursor-grabbing" : "cursor-grab";
  return part ? "cursor-move" : "";
});

let menu = $state.raw<{ items: MenuItem[]; at: { x: number; y: number } } | null>(null);

// Only a touchpad's drags are with the right button.
const right = new RightPress();

function onpointerdowncapture(event: PointerEvent): void {
  if (settings.cameraControls === "touchpad") right.onpointerdown(event);
}

function oncontextmenu(event: MouseEvent): void {
  event.preventDefault();
  const items = menuOf(editor, shell, lists);
  menu = items && { items, at: { x: event.clientX, y: event.clientY } };
}

function ondblclick(): void {
  const { over } = mouse;
  if (!editor.choosesThings || over?.what !== "thing") return;
  if (editor.chosen.numbers.includes(over.number)) editor.dialog = "properties";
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
    const moves = editor.choosesThings && editor.chosen.numbers.length > 0;
    if (!arrow || !moves || event.ctrlKey || event.altKey) return;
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
</script>

<svelte:window {onkeydown} />

<main
  class="grid h-full min-h-0 {group
    ? 'grid-cols-[290px_minmax(0,1fr)] max-[1100px]:grid-cols-[230px_minmax(0,1fr)]'
    : ''}"
>
  {#if group}<Dock {editor} {lists} {group} />{/if}
  <div class="relative min-h-0 overflow-hidden rounded-ui bg-[#0d0d12]">
    <!-- The view's canvas takes the focus and the keys. -->
    <div
      class="h-full {cursor}"
      role="application"
      aria-label={t("terrain.map")}
      {@attach editor.view.attach}
      onpointerdown={mouse.down}
      onpointermove={mouse.moved}
      onpointerup={mouse.up}
      onpointerleave={mouse.left}
      onpointercancel={mouse.drop}
      onlostpointercapture={mouse.drop}
      {onpointerdowncapture}
      oncontextmenucapture={right.oncontextmenu}
      {onkeydowncapture}
      {ondblclick}
      {oncontextmenu}
    ></div>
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
    <LayersBar {editor} />
    {#if editor.minimap}<Minimap {editor} />{/if}
    {#if pointing.what}
      <p
        class="pointer-events-none absolute top-3 left-1/2 m-0 -translate-x-1/2 rounded-ui border border-accent bg-panel/95 px-3 py-1 text-normal"
        role="status"
      >
        {t("terrain.pointAt", { what: pickNames[pointing.what] })}
      </p>
    {/if}
    {#if named}
      <p
        class="pointer-events-none absolute bottom-3 left-3 m-0 max-w-[60%] truncate rounded-ui bg-panel/90 px-2 py-1 text-normal"
        aria-label={t("terrain.under")}
      >
        {named.text}{#if named.owner}<span class="text-muted">{` · ${named.owner}`}</span>{/if}
      </p>
    {/if}
  </div>
</main>

{#if menu}
  {#key menu}
    <Menu label={t("terrain.group.select")} items={menu.items} at={menu.at} onclose={() => (menu = null)} />
  {/key}
{/if}
<Dialogs {editor} {lists} />
