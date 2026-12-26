<script lang="ts">
/**
 * The contents of the terrain page: all that stands on the map by its kind and type, the regions and cameras, and the tables. A
 * click chooses it, on a type all of it, with Ctrl beside what is chosen already and with Shift up to it, and a double click
 * takes the view there.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import Plus from "@lucide/svelte/icons/plus";
import {
  boxLook,
  IconButton,
  LongList,
  Menu,
  type MenuItem,
  type MenuPlace,
  type Shell,
  t,
} from "../../controls/index.ts";
import { iconPath, type ObjectLists, Picture } from "../../lists/index.ts";
import { toggled } from "../choosing.ts";
import { describeThing } from "../found.ts";
import { groupLooks, objectKindOf, thingLooks } from "../looks.ts";
import { menuOfThings } from "../menu.ts";
import type { TableKind } from "../tables.svelte.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import type { Heading, Line } from "./contents.svelte.ts";

type Props = {
  editor: TerrainEditor;
  lists: ObjectLists;
  shell: Pick<Shell, "keyOf" | "showObject">;
};

let { editor, lists, shell }: Props = $props();

const { chosen, contents, drawn } = $derived(editor);
const { lines } = $derived(contents);
const rowHeight = 22;

const looks: Record<Heading, { name: string; color?: string }> = {
  ...thingLooks,
  region: groupLooks.regions,
  camera: groupLooks.cameras,
  itemTable: { name: t("terrain.tables.items") },
  randomGroup: { name: t("terrain.tables.groups") },
};
/** The headings under which the user makes something new, with what the button for that is called. */
const makes: Partial<Record<Heading, { kind: TableKind; name: string }>> = {
  itemTable: { kind: "itemTable", name: t("terrain.tables.addTable") },
  randomGroup: { kind: "randomGroup", name: t("terrain.tables.addGroup") },
};

const numbers = $derived(new Set(chosen.numbers));
const marks = $derived(new Set(chosen.marks.map(({ kind, number }) => `${kind} ${number}`)));
/** How many things of each type are chosen. */
const byType = $derived.by(() => {
  const counts = new Map<string, number>();
  for (const { kind, typeId } of chosen.things) {
    const key = `${kind} ${typeId}`;
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }
  return counts;
});

function isChosen(line: Line): boolean {
  if (line.what === "thing") return numbers.has(line.number);
  if (line.what === "type") return byType.get(line.key) === line.numbers.length;
  if (line.what === "heading") return false;
  if (line.what === "table") {
    const { table } = chosen;
    return table?.kind === line.table.kind && table.number === line.table.number;
  }
  return marks.has(line.key);
}

let list: LongList<Line> | undefined = $state();
/** The line picked last, which the arrow keys go on from. */
let last = $state("");
let menu = $state.raw<{ items: MenuItem[]; at: MenuPlace } | null>(null);

// What is chosen on the map comes into view, unless it was here that it was chosen.
$effect(() => {
  const mark = chosen.mark ?? chosen.table;
  const number = chosen.numbers.at(-1);
  const key = mark ? `${mark.kind} ${mark.number}` : "";
  if (number === undefined && !mark) return;
  const at = mark ? lines.findIndex((line) => line.key === key) : contents.lineOf(number ?? 0);
  const line = lines[at];
  if (!line || line.key === last) return;
  const picked = lines.find((each) => each.key === last);
  if (picked && isChosen(picked)) return;
  last = line.key;
  list?.show(at);
});

// So does what the user asks for from a menu.
$effect(() => {
  const at = lines.findIndex(({ key }) => key === contents.asked);
  if (at < 0 || !list) return;
  // With as much under it as there is room for.
  list.show(Math.min(at + 8, lines.length - 1));
  list.show(at);
  list.focus();
  contents.asked = null;
});

/** The keys held in a click. */
type Held = { ctrlKey?: boolean; shiftKey?: boolean };

/** The things or regions from the line picked last to this one; null when there is no such line of the same sort. */
function numbersTo(line: Line): number[] | null {
  const [from, to] = [last, line.key].map((of) => lines.findIndex(({ key }) => key === of));
  if (from === undefined || to === undefined || from < 0) return null;
  const between = lines.slice(Math.min(from, to), Math.max(from, to) + 1);
  const all = between.flatMap((each) => {
    if (each.what === "mark" && each.mark.kind === "region") return [each.mark.number];
    return each.what === "thing" ? [each.number] : [];
  });
  const same = between.every(({ what }) => what === line.what);
  return same && all.length === between.length ? all : null;
}

/**
 * Chooses what a line stands for. With Ctrl it comes to what is chosen already, or goes from it. With Shift all come from the
 * line picked last to this one.
 */
function pick(line: Line, { ctrlKey, shiftKey }: Held = {}): void {
  list?.focus();
  const through = shiftKey ? numbersTo(line) : null;
  if (through) {
    if (line.what === "mark") editor.pickRegions(through);
    else editor.pickThings(through);
    return;
  }
  last = line.key;
  if (line.what === "heading") contents.toggle(line);
  else if (line.what === "mark") {
    const { kind, number } = line.mark;
    if (!ctrlKey || kind !== "region") editor.pickMark(line.mark);
    else
      editor.pickRegions(
        toggled(
          chosen.regions.map((region) => region.number),
          [number],
        ),
      );
  } else if (line.what === "table") editor.pickTable(line.table);
  else {
    const all = line.what === "type" ? line.numbers : [line.number];
    editor.pickThings(ctrlKey ? toggled(chosen.numbers, all) : all);
  }
}

function openMenu(line: Line, at: MenuPlace): void {
  if (line.what === "table") {
    pick(line);
    const note = shell.keyOf("deleteObject");
    menu = {
      items: [{ name: t("terrain.remove"), note, danger: true, run: editor.tables.remove }],
      at,
    };
  }
  if (line.what !== "thing" && line.what !== "type") return;
  if (!isChosen(line)) pick(line);
  const thing = drawn.things.get(line.what === "thing" ? line.number : (line.numbers[0] ?? 0));
  menu = { items: menuOfThings(editor, shell, lists, thing), at };
}

function onkeydown(event: KeyboardEvent): void {
  const at = lines.findIndex(({ key }) => key === last);
  const line = lines[at];
  const step = { ArrowUp: -1, ArrowDown: 1 }[event.key];
  if (step !== undefined) {
    // The headings only stand between what can be chosen.
    let next = at < 0 ? 0 : at + step;
    while (lines[next]?.what === "heading") next += step;
    const beside = lines[next];
    if (beside) {
      pick(beside);
      list?.show(next);
    }
  } else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
    const opens = event.key === "ArrowRight";
    if (line && "open" in line && line.open !== opens) contents.toggle(line);
  } else {
    return;
  }
  event.preventDefault();
}

function iconOf(line: Line): string {
  const objects = line.what === "type" ? objectKindOf(line.kind) : null;
  const found = objects && line.what === "type" ? lists.find(objects, line.typeId) : null;
  return found ? iconPath(found) : "";
}

const place = (x: number, y: number) => `${Math.round(x)}, ${Math.round(y)}`;
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("terrain.contents")}>
  <div class="p-[3px]">
    <input
      class="w-full px-2 {boxLook()}"
      placeholder={t("terrain.contentsFilter")}
      aria-label={t("terrain.contentsFilter")}
      spellcheck="false"
      bind:value={contents.filter}
      onkeydown={(event) => {
        if (event.key !== "Escape" || !contents.filter) return;
        event.stopPropagation();
        contents.filter = "";
      }}
    />
  </div>
  {#if drawn.ready && lines.length === 0}
    <p class="m-0 px-2.5 text-muted">
      {contents.filter ? t("tree.noMatch", { filter: contents.filter }) : t("terrain.contentsEmpty")}
    </p>
  {/if}
  <LongList
    label={t("terrain.contents")}
    role="tree"
    items={lines}
    keyOf={({ key }) => key}
    {rowHeight}
    bind:this={list}
    {onkeydown}
  >
    {#snippet row(line)}
      {@const on = isChosen(line)}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="flex items-center gap-1.5 pr-2.5 whitespace-nowrap {on
          ? 'bg-selection text-normal'
          : 'hover:bg-hover'} {line.what === 'heading' ? 'font-semibold' : ''}"
        style:height="{rowHeight}px"
        style:padding-left="{4 + line.depth * 14}px"
        role="treeitem"
        aria-level={line.depth + 1}
        aria-selected={on}
        aria-expanded={"open" in line ? line.open : undefined}
        tabindex="-1"
        onclick={(event) => pick(line, event)}
        ondblclick={() => (line.what === "table" ? editor.editValues() : line.what !== "heading" && editor.look())}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(line, { x: event.clientX, y: event.clientY });
        }}
      >
        {#if "open" in line}
          <button
            type="button"
            class="shrink-0 text-faint hover:text-normal"
            tabindex="-1"
            aria-hidden="true"
            onclick={(event) => {
              event.stopPropagation();
              list?.focus();
              contents.toggle(line);
            }}
            ondblclick={(event) => event.stopPropagation()}
          >
            {#if line.open}<ChevronDown size={13} />{:else}<ChevronRight size={13} />{/if}
          </button>
        {:else}
          <span class="w-[13px] shrink-0"></span>
        {/if}
        {#if line.what === "heading"}
          <span class="truncate {looks[line.of].color ?? ''}">{looks[line.of].name}</span>
          {@const made = makes[line.of]}
          {#if made}
            <IconButton
              name={made.name}
              icon={Plus}
              size={13}
              tabindex={-1}
              onclick={(event) => {
                event.stopPropagation();
                void editor.addTable(made.kind);
              }}
            />
          {/if}
          <span class="ml-auto font-mono text-mono font-normal text-faint">{line.count}</span>
        {:else if line.what === "type"}
          {@const icon = iconOf(line)}
          {#if icon}<Picture path={icon} class="size-4" />{/if}
          <span class="truncate {byType.has(line.key) && !on ? 'text-accent-text' : ''}">{line.name}</span>
          <span class="ml-auto font-mono text-mono text-faint">{line.numbers.length}</span>
        {:else if line.what === "mark" || line.what === "table"}
          <span class="truncate">{line.name}</span>
        {:else}
          {@const thing = drawn.things.get(line.number)}
          {#if thing}
            <span class="truncate">{describeThing(thing).owner || thing.name}</span>
            <span class="ml-auto font-mono text-mono text-faint">{place(thing.x, thing.y)}</span>
          {/if}
        {/if}
      </div>
    {/snippet}
  </LongList>
</aside>

{#if menu}
  {#key menu}
    <Menu label={t("terrain.group.select")} items={menu.items} at={menu.at} onclose={() => (menu = null)} />
  {/key}
{/if}
