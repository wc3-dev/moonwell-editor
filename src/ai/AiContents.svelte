<script lang="ts">
/** The contents of the AI editor: the AIs of the map and of files beside it, under the one picked its parts, and the map's own scripts. */
import type { AiEntryView } from "../bridge/index.ts";
import { editorIcons, type Icon, RenameInput, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";
import { sectionIcons } from "./looks.ts";
import { aiMenu, groupMenu } from "./menus.ts";
import { type Section, sectionNames, sections } from "./texts.ts";

let { editor }: { editor: AiEditor } = $props();

const { ai, entries, entry, here, scripts, shown } = $derived(editor);

/** A row: an AI, a part of the one picked, a group of it, or a script that is beside no AI. */
type TreeRow = {
  key: string | number;
  depth: number;
  icon: Icon | null;
  name: string;
  note: string;
  title: string;
  entry?: AiEntryView;
  /** The path of a script. */
  script?: string;
  section: Section;
  group: number | null;
};

const rows = $derived.by(() => [
  ...(entries ?? []).flatMap((each): TreeRow[] => {
    const own: TreeRow = {
      key: here.numbers.of(each.id),
      depth: 0,
      icon: editorIcons.ai,
      name: each.name || fileOf(each.id),
      note: each.inMap ? t("ai.inMap") : fileOf(each.id),
      title: each.id,
      entry: each,
      section: "general",
      group: null,
    };
    if (each !== entry || !ai || each !== shown) return [own];
    return [own, ...sections.flatMap(partsOf)];
  }),
  // They wait for the AIs, which stand before them.
  ...((entries && scripts.paths) ?? []).map(
    (path): TreeRow => ({
      key: `script ${path}`,
      depth: 0,
      icon: editorIcons.ai,
      name: fileOf(path),
      note: t("ai.script"),
      title: path,
      script: path,
      section: "general",
      group: null,
    }),
  ),
]);

function partsOf(section: Section): TreeRow[] {
  const row = { depth: 1, note: countOf(section), title: "", section, group: null };
  const own = { ...row, key: section, icon: sectionIcons[section], name: sectionNames[section] };
  if (section !== "groups") return [own];
  const groups = (ai?.groups ?? []).map(({ id, name, units }) => ({
    ...row,
    key: `group ${id}`,
    depth: 2,
    icon: null,
    name,
    note: `${units.length}`,
    group: id,
  }));
  return [own, ...groups];
}

function countOf(section: Section): string {
  return ai && section !== "general" && section !== "heroes" ? `${ai[section].length}` : "";
}

/** The row of the part that shows, or of the AI while it has none: it is still loading, or cannot be read. */
const picked = $derived.by(() => {
  if (scripts.shown !== null) return rows.findIndex(({ script }) => script === scripts.shown);
  const group = editor.group?.id ?? null;
  const part = rows.findIndex(
    (row) => row.depth > 0 && row.section === editor.section && row.group === group,
  );
  return part < 0 ? rows.findIndex((row) => row.entry === entry) : part;
});

let tree: HTMLDivElement | undefined = $state();

function pick(row: TreeRow): void {
  tree?.focus({ preventScroll: true });
  if (row.script !== undefined) {
    scripts.show(row.script);
    return;
  }
  // A click on an AI that shows already goes to its first part.
  editor.show(row.section, row.group, row.entry?.id);
}

function openMenu(row: TreeRow, x: number, y: number): void {
  pick(row);
  const { group } = row;
  if (row.entry) here.menu = { items: aiMenu(editor, row.entry), at: { x, y } };
  else if (group !== null) here.menu = { items: groupMenu(editor, group), at: { x, y } };
}

function onkeydown(event: KeyboardEvent): void {
  if (event.target !== tree) return;
  const end = { Home: rows[0], End: rows.at(-1) }[event.key];
  if (end) {
    event.preventDefault();
    pick(end);
    return;
  }
  const by = { ArrowUp: -1, ArrowDown: 1 }[event.key];
  if (by === undefined) return;
  event.preventDefault();
  const next = rows[picked + by];
  // The AI above its first part shows that part, so the arrow goes on to the AI before.
  const to = next?.entry === entry && by < 0 ? rows[picked + 2 * by] : next;
  if (to) pick(to);
}

/** The key for a menu goes to the tree, and opens the menu of the row picked. */
function menuByKey(event: MouseEvent): void {
  const row = rows[picked];
  if (event.button === 2 || event.target !== tree || !row) return;
  event.preventDefault();
  const shown = tree?.querySelector<HTMLElement>('[aria-selected="true"]');
  if (!shown) return;
  reveal(shown);
  const { left, bottom } = shown.getBoundingClientRect();
  openMenu(row, left + 28, bottom);
}

function reveal(row: HTMLElement): void {
  row.scrollIntoView({ block: "nearest" });
}
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("ai.contents")}>
  <div
    class="min-h-0 flex-1 overflow-auto py-1 outline-none"
    role="tree"
    aria-label={t("ai.contents")}
    tabindex="0"
    bind:this={tree}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#each rows as row, at (`${row.entry ? "ai" : "part"} ${row.key}`)}
      {@const selected = at === picked}
      {@const RowIcon = row.icon}
      {@const renaming = row.group !== null && here.renaming === row.group}
      <!-- svelte-ignore a11y_click_events_have_key_events (the tree has the keys) -->
      <div
        class="flex h-[22px] items-center gap-1.5 pr-2 {selected
          ? 'bg-selection text-normal [&_*]:text-inherit'
          : row.entry && row.entry === entry
            ? 'text-normal hover:bg-hover'
            : 'text-soft hover:bg-hover'}"
        style:padding-left="{row.depth * 16 + 8}px"
        role="treeitem"
        aria-level={row.depth + 1}
        aria-selected={selected}
        aria-expanded={row.entry ? row.entry === entry : undefined}
        tabindex="-1"
        title={row.title || undefined}
        onclick={() => !renaming && pick(row)}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(row, event.clientX, event.clientY);
        }}
        {@attach selected && reveal}
      >
        {#if RowIcon}<span class="shrink-0 text-muted"><RowIcon size={15} /></span>{:else}<span class="w-[15px] shrink-0"></span>{/if}
        {#if renaming}
          <RenameInput
            value={row.name}
            label={t("ai.name")}
            onname={(name) =>
              editor.renamed(ai?.groups.findIndex(({ id }) => id === row.group) ?? -1, name)}
            next={() => tree}
          />
        {:else}
          <span class="min-w-0 flex-1 truncate">{row.name}</span>
          {#if row.entry?.changed}
            <span
              class="size-1.5 shrink-0 rounded-full bg-warning"
              role="img"
              aria-label={t("ai.hasChanges")}
              title={t("ai.hasChanges")}
            ></span>
          {/if}
          <span class="max-w-[50%] shrink-0 truncate text-small text-faint">{row.note}</span>
        {/if}
      </div>
    {/each}
  </div>
</aside>
