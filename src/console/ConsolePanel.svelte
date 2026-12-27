<script lang="ts">
/**
 * The console, which has the shelf's place while it is open: a tab with what is wrong with the map, one with what came of playing
 * it once it was played, one for each shell (mdlsvensson, 2026-11-01), a button for a new one and a list of the shells on the computer.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { Tabs } from "bits-ui";
import { untrack } from "svelte";
import { IconButton, Menu, type MenuItem, t } from "../controls/index.ts";
import TerminalScreen from "./TerminalScreen.svelte";
import type { Tab, Terminals } from "./terminals.svelte.ts";

let { terminals }: { terminals: Terminals } = $props();

const { play } = $derived(terminals);
const label = t("terminal.label");
const small = { size: 13, class: "rounded-ui p-1" };

$effect(() => {
  const { map } = terminals;
  untrack(() => terminals.follow(map));
});

const count = $derived(terminals.problems.length + terminals.warnings.length);
const lists = $derived(
  [
    { title: t("console.ofSave"), items: terminals.warnings },
    { title: t("console.ofMap"), items: terminals.problems },
  ].filter(({ items }) => items.length > 0),
);

let menu = $state.raw<{ at: HTMLElement; items: MenuItem[] } | null>(null);

async function listShells(at: HTMLElement): Promise<void> {
  const shells = await terminals.shells();
  // The console may be hidden by then, and the button with it.
  if (shells.length === 0 || !at.isConnected || !terminals.open) return;
  menu = { at, items: shells.map(({ id, name }) => ({ name, run: () => terminals.add(id) })) };
}

function onkeydown(event: KeyboardEvent, tab: Tab): void {
  // Shows it with the cursor in its shell, also when it shows already.
  if (event.key === "Enter") terminals.show(tab);
  else if (event.key === "Delete") terminals.close(tab);
  else return;
  // Neither the shell nor the page gets it too.
  event.preventDefault();
}

/** The arrow keys go to a tab and leave the focus on it. */
function goTo(key: string): void {
  const shell = terminals.tabs.find((tab) => tab.key === key);
  terminals.goTo(shell ?? (key === "game" ? "game" : "problems"));
}

/** Those of the shells get narrower when there are many, and cut their names off. */
const look = (shows: boolean) =>
  `flex cursor-default items-center gap-1 px-2 py-0.5 ${shows ? "bg-panel text-normal" : "text-muted hover:text-normal"}`;
</script>

<section
  class="min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel {terminals.open ? 'flex' : 'hidden'}"
  aria-label={t("console.label")}
>
  <div class="flex shrink-0 items-center gap-0.5 bg-raised px-1">
    <Tabs.Root
      class="min-w-0"
      value={typeof terminals.shown === "string" ? terminals.shown : terminals.shown.key}
      onValueChange={goTo}
    >
      <Tabs.List class="flex gap-0.5" aria-label={t("console.label")}>
        <Tabs.Trigger
          value="problems"
          class="shrink-0 {look(terminals.shown === 'problems')} {terminals.warnings.length > 0 ? 'text-warning' : ''}"
        >
          {count > 0 ? t("console.problemsCount", { count }) : t("console.problems")}
        </Tabs.Trigger>
        {#if play.lines.length > 0}
          <Tabs.Trigger
            value="game"
            class="shrink-0 {look(terminals.shown === 'game')} {play.lines.at(-1)?.warn ? 'text-warning' : ''}"
          >
            {t("play.tab")}
          </Tabs.Trigger>
        {/if}
        {#each terminals.tabs as tab (tab.key)}
          {@const name = tab.name || label}
          <Tabs.Trigger
            value={tab.key}
            onclick={() => terminals.show(tab)}
            onkeydown={(event) => onkeydown(event, tab)}
          >
            {#snippet child({ props })}
              <div {...props} class="min-w-0 {look(tab === terminals.shown)}">
                <span class="truncate">{name}</span>
                <!-- For the mouse. A tab has only its name for a screen reader, and closes with Delete. -->
                <button
                  type="button"
                  class="shrink-0 rounded-ui text-faint hover:text-normal"
                  title={t("terminal.close", { name })}
                  tabindex="-1"
                  aria-hidden="true"
                  onclick={(event) => {
                    event.stopPropagation();
                    terminals.close(tab);
                  }}
                >
                  <X size={12} />
                </button>
              </div>
            {/snippet}
          </Tabs.Trigger>
        {/each}
      </Tabs.List>
    </Tabs.Root>
    <IconButton {...small} name={t("terminal.new")} icon={Plus} onclick={() => terminals.add()} />
    <IconButton
      {...small}
      name={t("terminal.pickShell")}
      icon={ChevronDown}
      onclick={(event) => {
        if (menu) menu = null;
        else void listShells(event.currentTarget);
      }}
    />
    <div class="flex-1"></div>
    <IconButton {...small} name={t("console.hide")} icon={X} onclick={terminals.toggleOpen} />
  </div>
  <div class="relative m-1 min-h-0 flex-1">
    {#if terminals.shown === "problems"}
      <div class="h-full overflow-auto px-2 py-1" role="tabpanel" aria-label={t("console.problems")}>
        {#each lists as { title, items } (title)}
          <h2 class="m-0 mt-2 mb-1 text-[length:inherit] font-semibold text-normal first:mt-0">{title}</h2>
          <ul class="m-0 flex list-disc flex-col gap-1 pl-5 select-text">
            {#each items as item, index (index)}<li>{item}</li>{/each}
          </ul>
        {:else}
          <p class="m-0 text-faint">{t("console.noProblems")}</p>
        {/each}
      </div>
    {/if}
    {#if terminals.shown === "game"}
      <div class="h-full overflow-auto px-2 py-1" role="tabpanel" aria-label={t("play.tab")}>
        <ul class="m-0 flex list-none flex-col gap-0.5 p-0 select-text">
          {#each play.lines as { key, time, text, warn } (key)}
            <li class="flex gap-3 {warn ? 'text-warning' : ''}">
              <span class="shrink-0 font-mono text-mono text-faint">{time}</span>{text}
            </li>
          {/each}
        </ul>
      </div>
    {/if}
    {#each terminals.tabs as tab (tab.key)}
      <TerminalScreen {terminals} {tab} />
    {/each}
  </div>
</section>

{#if menu}
  <Menu
    label={t("terminal.pickShell")}
    items={menu.items}
    at={menu.at}
    onclose={() => (menu = null)}
  />
{/if}
