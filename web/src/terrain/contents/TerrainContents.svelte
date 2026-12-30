<script lang="ts">
/**
 * The contents of the terrain page: all that stands on the map by its kind and type, the regions and cameras, and the tables. A
 * click chooses it, with Ctrl beside what is chosen already and with Shift up to it, and a double click takes the view there. On a
 * type it only opens or closes that (mdlsvensson, 2026-12-28): its menu, a click with Ctrl and the arrow keys choose all of it.
 */
import { untrack } from "svelte";
import {
  FilterBox,
  FoldArrow,
  foldByKey,
  goByKey,
  type Held,
  IconButton,
  icons,
  LongList,
  type MenuPlace,
  type OpenMenu,
  PopMenu,
  type Shell,
  t,
} from "../../controls/index.ts";
import { iconPath, type ObjectLists, Picture } from "../../lists/index.ts";
import { toggled } from "../choosing.ts";
import { describeThing } from "../found.ts";
import { groupLooks, objectKindOf, thingLooks } from "../looks.ts";
import { menuOfThings, menuOfType } from "../menu.ts";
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
/** The line picked last, which the arrow keys go on from, and the lines there were then. */
let last = $state.raw<{ key: string; among: readonly Line[] }>({ key: "", among: [] });
const goOnFrom = ({ key }: Line) => {
  last = { key, among: lines };
};
/** What is chosen, the last of several, by the key of its own line; "" for nothing. */
const newest = $derived.by(() => {
  const mark = chosen.mark ?? chosen.table;
  const number = chosen.numbers.at(-1);
  if (mark) return `${mark.kind} ${mark.number}`;
  return number === undefined ? "" : `thing ${number}`;
});
/** What was chosen last by a pick here. */
let picked = "";
let menu = $state.raw<OpenMenu | null>(null);

// What is chosen on the map comes into view, unless it was here that it was chosen.
$effect(() => {
  const key = newest;
  untrack(() => {
    const own = key === picked;
    picked = "";
    if (key === "" || own) return;
    const number = chosen.numbers.at(-1);
    const at =
      number === undefined ? lines.findIndex((line) => line.key === key) : contents.lineOf(number);
    const line = lines[at];
    if (!line) return;
    goOnFrom(line);
    list?.show(at);
  });
});

// So does what the user asks for from a menu, and the keys go on from there.
$effect(() => {
  const at = lines.findIndex(({ key }) => key === contents.asked);
  const line = lines[at];
  if (!line || !list) return;
  goOnFrom(line);
  // With as much under it as there is room for.
  list.show(Math.min(at + 8, lines.length - 1));
  list.show(at);
  list.focus();
  contents.asked = null;
});

/** The things or regions from the line picked last to this one; null when there is no such line of the same sort. */
function numbersTo(line: Line): number[] | null {
  const [from, to] = [last.key, line.key].map((of) => lines.findIndex(({ key }) => key === of));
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
function pick(line: Line, held: Held = {}): void {
  list?.focus();
  choose(line, held);
  picked = newest;
}

/** Chooses all of a type. */
function pickAll(line: Line & { what: "type" }): void {
  list?.focus();
  goOnFrom(line);
  editor.picks.things(line.numbers);
  picked = newest;
}

function choose(line: Line, { ctrlKey, shiftKey }: Held): void {
  const through = shiftKey ? numbersTo(line) : null;
  if (through) {
    if (line.what === "mark") editor.picks.regions(through);
    else editor.picks.things(through);
    return;
  }
  goOnFrom(line);
  if (line.what === "heading" || (line.what === "type" && !ctrlKey)) contents.toggle(line);
  else if (line.what === "mark") {
    const { kind, number } = line.mark;
    if (!ctrlKey || kind !== "region") editor.picks.mark(line.mark);
    else
      editor.picks.regions(
        toggled(
          chosen.regions.map((region) => region.number),
          [number],
        ),
      );
  } else if (line.what === "table") editor.picks.table(line.table);
  else {
    const all = line.what === "type" ? line.numbers : [line.number];
    editor.picks.things(ctrlKey ? toggled(chosen.numbers, all) : all);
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
  const thing = drawn.things.get(line.what === "thing" ? line.number : (line.numbers[0] ?? 0));
  if (line.what === "type" && !isChosen(line)) {
    list?.focus();
    goOnFrom(line);
    menu = { items: menuOfType(editor, shell, lists, thing, () => pickAll(line)), at };
    return;
  }
  if (!isChosen(line)) pick(line);
  menu = { items: menuOfThings(editor, shell, lists, thing), at };
}

/**
 * The index of the line picked last, or of the one that it was folded into; below 0 for none. Once it is gone, as after a delete, it is
 * between two: half a line before the next one that is still there.
 */
function whereLast(): number {
  const { key, among } = last;
  const now = lines.findIndex((line) => line.key === key);
  const was = among.findIndex((line) => line.key === key);
  if (now >= 0 || was < 0) return now;
  const indexes = new Map(lines.map((line, index) => [line.key, index]));
  let depth = among[was]?.depth ?? 0;
  for (const above of among.slice(0, was).reverse()) {
    if (above.depth >= depth) continue;
    depth = above.depth;
    const at = indexes.get(above.key) ?? -1;
    const line = lines[at];
    if (line && "open" in line && !line.open) return at;
  }
  const next = among.slice(was + 1).find((line) => indexes.has(line.key));
  return (indexes.get(next?.key ?? "") ?? lines.length) - 0.5;
}

function onkeydown(event: KeyboardEvent): void {
  const from = whereLast();
  const at = event.key === "ArrowUp" ? Math.ceil(from) : Math.floor(from);
  // The headings only stand between what can be chosen.
  const passes = (index: number) => lines[index]?.what === "heading";
  const to = goByKey(event, { at, count: lines.length, passes });
  const opens = foldByKey(event);
  const line = lines[to ?? at];
  if (to !== null) {
    // There can be none further on from where one was that is gone.
    const stays = to === at && at !== from;
    if (line && line.what !== "heading" && !stays) {
      if (line.what === "type") pickAll(line);
      else pick(line);
      list?.show(to);
    }
  } else if (opens !== null) {
    if (line && "open" in line && line.open !== opens) {
      goOnFrom(line);
      contents.toggle(line);
    }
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
    <FilterBox label={t("terrain.contentsFilter")} bind:text={contents.filter} bind:asked={editor.asksFilter} />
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
        ondblclick={() => (line.what === "table" ? editor.editValues() : !("open" in line) && editor.look())}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(line, { x: event.clientX, y: event.clientY });
        }}
      >
        <FoldArrow
          open={"open" in line ? line.open : null}
          onclick={() => {
            list?.focus();
            contents.toggle(line);
          }}
        />
        {#if line.what === "heading"}
          <span class="truncate {looks[line.of].color ?? ''}">{looks[line.of].name}</span>
          {@const made = makes[line.of]}
          {#if made}
            <IconButton
              name={made.name}
              icon={icons.plus}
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

<PopMenu label={t("terrain.group.select")} bind:menu />
