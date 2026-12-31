<script lang="ts">
/**
 * The table of what the players have of the technology: the objects by their tree, and a column for each player. A click on a
 * cell turns it, for all the rows that are chosen when its row is one of them, and in a group's row for all that is in the group.
 */
import type { UpgradeState } from "../bridge/index.ts";
import {
  foldByKey,
  goByKey,
  type Icon,
  icons,
  LongList,
  type MenuPlace,
  type OpenMenu,
  PopMenu,
  t,
} from "../controls/index.ts";
import { fullName, iconPath, kindLooks, Picture } from "../lists/index.ts";
import PlayerMark from "./PlayerMark.svelte";
import { sectionLooks } from "./sections.ts";
import type { State, TechLine } from "./tally.ts";
import type { Technology } from "./technology.svelte.ts";

let { technology }: { technology: Technology } = $props();

const { editable, kind, lines, view } = $derived(technology);
const players = $derived(view?.players ?? []);
const rowHeight = 22;
const grid = $derived(`minmax(220px, 480px) repeat(${players.length + 1}, 26px)`);
const least = $derived(220 + (players.length + 1) * 26 + 16);

const stateNames: Record<State, string> = {
  available: t("mapSettings.state.available"),
  unavailable: t("mapSettings.state.unavailable"),
  researched: t("mapSettings.state.researched"),
  mixed: t("mapSettings.state.mixed"),
};
const looks: Record<State, { icon: Icon | null; class: string }> = {
  available: { icon: null, class: "text-faint" },
  unavailable: { icon: icons.x, class: "text-warning" },
  researched: { icon: icons.check, class: "text-accent-text" },
  mixed: { icon: icons.minus, class: "text-changed" },
};

let list: LongList<TechLine> | undefined = $state();
let headings: HTMLDivElement | undefined = $state();
let menu = $state.raw<OpenMenu | null>(null);

const at = $derived(lines?.findIndex(({ key }) => key === technology.last) ?? -1);

function nameOf(line: TechLine): string {
  if (line.type === "level") return t("mapSettings.level", { level: line.level });
  if (line.type === "entry") return fullName(line.entry);
  return line.depth < 0 ? `${line.name} ${kindLooks[line.kind].name}` : line.name;
}

/** Whether a row opens; null for one that holds nothing. */
function opensOf(line: TechLine): boolean | null {
  if (line.type === "group") return line.open;
  return line.type === "entry" ? (line.levels ?? null) : null;
}

const whose = (column: number): string => {
  const player = players[column - 1];
  return player === undefined
    ? t("mapSettings.allPlayers")
    : t("mapSettings.playerNumber", { number: player + 1 });
};

function pick(line: TechLine, event?: MouseEvent): void {
  list?.focus();
  technology.pick(line.key, event);
}

/** What the players of a column can have, for one row or those chosen with it. */
function openMenu(line: TechLine, column: number, at: MenuPlace): void {
  if (!technology.isChosen(line.key)) technology.pick(line.key);
  technology.column = column;
  list?.focus();
  const states: UpgradeState[] =
    kind === "upgrades" ? ["researched", "available", "unavailable"] : ["available", "unavailable"];
  menu = {
    at,
    items: states.map((state) => ({
      name: t("mapSettings.stateFor", { state: stateNames[state], players: whose(column) }),
      get off() {
        return !technology.editable || technology.stateOf(line, column) === state;
      },
      run: () => technology.set(line, column, state),
    })),
  };
}

function onkeydown(event: KeyboardEvent & { currentTarget: HTMLElement }): void {
  if (event.target !== event.currentTarget || !lines) return;
  const line = lines[at];
  const page = Math.max(1, Math.floor(event.currentTarget.clientHeight / rowHeight) - 1);
  const to = goByKey(event, { at, count: lines.length, page });
  const side = foldByKey(event);
  if (to !== null) {
    const next = lines[to];
    if (next) technology.pick(next.key, { shiftKey: event.shiftKey });
    list?.show(to);
  } else if (side !== null && line) {
    // From side to side the keys go along the columns. At the names they open and close.
    const open = opensOf(line);
    if (technology.column === 0 && open !== null && open !== side) technology.toggle(line.key);
    else
      technology.column = Math.min(
        Math.max(technology.column + (side ? 1 : -1), 0),
        players.length,
      );
  } else if (event.key === " " && line && !event.ctrlKey && !event.altKey) {
    void technology.turn(line, technology.column);
  } else {
    return;
  }
  event.preventDefault();
}

/** The key for a menu goes to the list, and opens the menu of the row that the keys are at. */
function menuByKey(event: MouseEvent & { currentTarget: HTMLElement }): void {
  const line = lines?.[at];
  if (event.button === 2 || event.target !== event.currentTarget || !line || !list) return;
  event.preventDefault();
  openMenu(line, technology.column, list.menuPlaceOf(at));
}
</script>

{#if lines && players.length === 0}
  <p class="mx-2 mt-1.5 text-muted">{t("mapSettings.noPlayers")}</p>
{:else if !lines}
  <p class="mx-2 mt-1.5 text-muted">{t("tree.loading")}</p>
{:else}
  <!-- The two scroll sideways together. -->
  <div
    class="shrink-0 overflow-hidden border-b border-line [scrollbar-gutter:stable]"
    bind:this={headings}
    onscroll={() => headings && list?.scrollSideways(headings.scrollLeft)}
  >
    <div class="grid h-6 items-center" style:grid-template-columns={grid} style:min-width="{least}px" aria-hidden="true">
      <span class="px-2 text-muted">{t("mapSettings.column.name")}</span>
      <span class="text-center text-small text-muted" title={t("mapSettings.allPlayers")}>{t("mapSettings.all")}</span>
      {#each players as number (number)}
        <span class="grid place-items-center"><PlayerMark {number} /></span>
      {/each}
    </div>
  </div>
  {#if lines.length === 0}
    <p class="mx-2 mt-1.5 text-muted">
      {technology.changedOnly && !technology.filter
        ? t("mapSettings.noneChanged")
        : t("tree.noMatch", { filter: technology.filter })}
    </p>
  {/if}
  <LongList
    label={kind ? sectionLooks[kind].name : ""}
    role="tree"
    items={lines}
    keyOf={({ key, kind }) => `${kind} ${key}`}
    {rowHeight}
    class="min-h-0 flex-1 [scrollbar-gutter:stable]"
    onsideways={(left) => {
      if (headings) headings.scrollLeft = left;
    }}
    bind:this={list}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#snippet row(line)}
      {@const on = technology.isChosen(line.key)}
      {@const open = opensOf(line)}
      {@const name = nameOf(line)}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="grid items-center {on ? 'bg-selection text-normal' : 'hover:bg-hover'}"
        style:height="{rowHeight}px"
        style:grid-template-columns={grid}
        style:min-width="{least}px"
        role="treeitem"
        aria-level={line.depth + 2}
        aria-selected={on}
        aria-expanded={open ?? undefined}
        aria-label={`${name}, ${whose(technology.column)}: ${stateNames[technology.stateOf(line, technology.column)]}`}
        tabindex="-1"
        onclick={(event) => pick(line, event)}
        ondblclick={() => open !== null && technology.toggle(line.key)}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(line, 0, { x: event.clientX, y: event.clientY });
        }}
      >
        <span
          class="flex min-w-0 items-center gap-1.5 whitespace-nowrap {line.depth < 0 ? 'font-semibold' : ''}"
          style:padding-left="{8 + (line.depth + 1) * 16}px"
        >
          {#if open !== null}
            <button
              type="button"
              class="flex w-3 shrink-0 text-faint hover:text-normal"
              tabindex="-1"
              aria-hidden="true"
              onclick={(event) => {
                event.stopPropagation();
                technology.toggle(line.key);
                list?.focus();
              }}
              ondblclick={(event) => event.stopPropagation()}
            >
              {#if open}<icons.chevronDown size={12} />{:else}<icons.chevronRight size={12} />{/if}
            </button>
          {:else}
            <span class="w-3 shrink-0"></span>
          {/if}
          {#if line.type === "entry"}
            <Picture path={iconPath(line.entry)} class="size-4" />
          {/if}
          <span class="truncate {line.type === 'entry' && line.entry.baseId !== null ? 'text-accent-text' : ''}">{name}</span>
          {#if line.type === "entry"}
            <span class="ml-auto pr-2 pl-2 font-mono text-mono text-faint">{line.entry.id}</span>
          {:else if line.type === "group"}
            <span class="ml-auto pr-2 font-mono text-mono font-normal text-faint">{line.count}</span>
          {/if}
        </span>
        {#each { length: players.length + 1 }, column}
          {@const state = technology.stateOf(line, column)}
          {@const { icon: StateIcon, class: color } = looks[state]}
          <!-- svelte-ignore a11y_no_static_element_interactions (Space turns the one that the keys are at) -->
          <span
            class="grid h-full cursor-pointer place-items-center border-l border-line-faint hover:bg-line {color} {line.key ===
              technology.last && column === technology.column
              ? 'outline-1 -outline-offset-1 outline-accent'
              : ''}"
            title={`${whose(column)}: ${stateNames[state]}`}
            data-state={state}
            onclick={(event) => {
              event.stopPropagation();
              list?.focus();
              if (!on) technology.pick(line.key);
              technology.column = column;
              if (editable) void technology.turn(line, column);
            }}
            ondblclick={(event) => event.stopPropagation()}
            oncontextmenu={(event) => {
              event.preventDefault();
              event.stopPropagation();
              openMenu(line, column, { x: event.clientX, y: event.clientY });
            }}
          >
            {#if StateIcon}<StateIcon size={11} />{:else}<span class="size-1 rounded-full bg-current opacity-60"></span>{/if}
          </span>
        {/each}
      </div>
    {/snippet}
  </LongList>
{/if}

<PopMenu label={kind ? sectionLooks[kind].name : ""} bind:menu />
