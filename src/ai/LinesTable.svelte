<script lang="ts">
/**
 * A list of an AI, a line to a row, in the order that counts. Several lines are selected with Shift and Ctrl, a drag or
 * Alt with an arrow moves them, and Enter or a double click opens a group.
 */

import type { AiList } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import LookIcon from "./LookIcon.svelte";
import { linesMenu } from "./menus.ts";
import { columns } from "./rows.ts";

type Props = { editor: AiEditor; list: AiList; title: string };

let { editor, list, title }: Props = $props();

const { here, place } = $derived(editor);
const { chosen: lines, rows, selected } = $derived(editor.lines);
const [first, ...others] = $derived(columns[list]);
const grid = $derived(`40px ${columns[list].map(({ width }) => width).join(" ")}`);

let box: HTMLDivElement | undefined = $state();
/** The line that the lines dragged would come before; null while none are. */
let drop = $state<number | null>(null);
let dragged = false;

const focus = () => box?.focus({ preventScroll: true });

function click(event: MouseEvent, line: number): void {
  focus();
  editor.lines.pick(line, { shift: event.shiftKey, ctrl: event.ctrlKey || event.metaKey });
}

function openMenu(x: number, y: number): void {
  here.menu = { items: linesMenu(editor), at: { x, y } };
}

function rightClick(event: MouseEvent, line: number): void {
  event.preventDefault();
  focus();
  if (!lines.includes(line)) editor.lines.pick(line);
  openMenu(event.clientX, event.clientY);
}

/** The key for a menu goes to the list, and opens the menu of the lines selected. */
function menuByKey(event: MouseEvent): void {
  if (event.button === 2 || event.target !== box) return;
  event.preventDefault();
  const row = box?.querySelector<HTMLElement>('[aria-selected="true"]');
  if (!row) return;
  reveal(row);
  const { left, bottom } = row.getBoundingClientRect();
  openMenu(left + 48, bottom);
}

function onkeydown(event: KeyboardEvent): void {
  if (event.target !== box) return;
  const last = rows.length - 1;
  const from = lines.length === 0 ? -1 : event.shiftKey ? end : selected.at;
  const to = {
    ArrowDown: from + 1,
    ArrowUp: from < 0 ? last : from - 1,
    Home: 0,
    End: last,
  }[event.key];
  // With Alt the arrows move the lines, which is a command.
  if (to !== undefined && !event.altKey && last >= 0) {
    editor.lines.pick(Math.min(Math.max(to, 0), last), { shift: event.shiftKey && from >= 0 });
  } else if (event.key === "Enter" && editor.lines.one !== null) {
    editor.openGroup(editor.lines.one);
  } else {
    return;
  }
  event.preventDefault();
}

/** The end of what is selected that Shift and an arrow moves. */
const end = $derived(lines[0] === selected.at ? (lines.at(-1) ?? 0) : (lines[0] ?? 0));

function dragStart(event: DragEvent, line: number): void {
  if (!lines.includes(line)) editor.lines.pick(line);
  dragged = true;
  if (!event.dataTransfer) return;
  // The browser wants something to carry. As text, any box under the mouse would take it.
  event.dataTransfer.setData("application/x-moonwell-ai-line", "");
  event.dataTransfer.effectAllowed = "move";
}

function dragOver(event: DragEvent, line: number): void {
  const { top, height } = (event.currentTarget as HTMLElement).getBoundingClientRect();
  dragTo(event, event.clientY - top < height / 2 ? line : line + 1);
}

function dragTo(event: DragEvent, place: number): void {
  if (!dragged) return;
  event.preventDefault();
  drop = place;
}

function dragLeave(event: DragEvent): void {
  if (!box?.contains(event.relatedTarget as Node | null)) drop = null;
}

/** The mouse button gave the row the focus, and no click comes to hand it on. */
function dragEnd(): void {
  dragged = false;
  drop = null;
  focus();
}

function dropped(event: DragEvent): void {
  if (!dragged) return;
  event.preventDefault();
  const to = drop;
  dragEnd();
  if (to !== null) void editor.lines.moveTo(to);
}

function dropLine(line: number): string {
  if (drop === line) return "shadow-[inset_0_2px_0_var(--accent-normal)]";
  const after = drop === rows.length && line === rows.length - 1;
  return after ? "shadow-[inset_0_-2px_0_var(--accent-normal)]" : "";
}

function reveal(row: HTMLElement): void {
  row.scrollIntoView?.({ block: "nearest" });
}
</script>

<div
  class="min-h-0 flex-1 scroll-pt-[26px] overflow-auto pb-1 outline-none"
  role="listbox"
  aria-multiselectable="true"
  aria-label={title}
  tabindex="0"
  bind:this={box}
  {onkeydown}
  oncontextmenu={menuByKey}
  ondragover={(event) => {
    // The room under the last line is the place at the end.
    if (event.target === box) dragTo(event, rows.length);
  }}
  ondragleave={dragLeave}
  ondrop={dropped}
>
  <div
    class="sticky top-0 z-10 grid items-center gap-x-3 border-b border-line-faint bg-panel px-3 py-1 text-small text-muted"
    style:grid-template-columns={grid}
    aria-hidden="true"
    ondragover={(event) => dragTo(event, 0)}
  >
    <span class="text-right">#</span>
    {#each columns[list] as { name } (name)}<span class="truncate">{name}</span>{/each}
  </div>
  {#each rows as { look, cells }, line (line)}
    {@const isSelected = lines.includes(line)}
    <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
    <div
      class="grid h-[24px] items-center gap-x-3 px-3 {isSelected
        ? 'bg-selection text-normal [&_*]:text-inherit'
        : 'text-soft hover:bg-hover'} {dropLine(line)}"
      style:grid-template-columns={grid}
      role="option"
      aria-selected={isSelected}
      tabindex="-1"
      draggable={place !== null}
      onclick={(event) => click(event, line)}
      ondblclick={() => editor.openGroup(line)}
      oncontextmenu={(event) => rightClick(event, line)}
      ondragstart={(event) => dragStart(event, line)}
      ondragover={(event) => dragOver(event, line)}
      ondragend={dragEnd}
      {@attach line === selected.lead && isSelected && reveal}
    >
      <span class="text-right font-mono text-mono text-faint">{line + 1}</span>
      <span class="flex min-w-0 items-center gap-1.5" title={first ? `${first.name}: ${look.name}` : look.name}>
        <LookIcon {look} />
        <span class="truncate">{look.name}</span>
      </span>
      {#each cells as cell, at (at)}
        <span class="truncate" title={cell ? `${others[at]?.name}: ${cell}` : undefined}>{cell}</span>
      {/each}
    </div>
  {:else}
    <p class="m-0 px-3 py-1 text-muted">{t("ai.listEmpty")}</p>
  {/each}
</div>
