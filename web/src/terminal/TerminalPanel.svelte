<script lang="ts">
/**
 * The panel under the page (mdlsvensson, 2026-11-01): a tab for each shell, a button for a new one and a list of the shells on
 * the computer. Its top edge drags to change its height, which is remembered.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { Tabs } from "bits-ui";
import { untrack } from "svelte";
import { part } from "../bridge/index.ts";
import { IconButton, Menu, type MenuItem, t } from "../controls/index.ts";
import { remember, remembered } from "../settings/index.ts";
import TerminalScreen from "./TerminalScreen.svelte";
import type { Tab, Terminals } from "./terminals.svelte.ts";

let { terminals }: { terminals: Terminals } = $props();

const label = t("terminal.label");
const small = { size: 13, class: "rounded-ui p-1" };

$effect(() => {
  const { map } = terminals;
  untrack(() => terminals.follow(map));
});

const kept = remembered("terminalHeight");
let height = $state(typeof kept === "number" ? kept : 240);
let drag: { from: number; height: number } | null = null;

// The page keeps some room of its own. The classes say the same, for a window that is made smaller.
const fitting = (wanted: number) => Math.max(100, Math.min(wanted, window.innerHeight - 200));

function startDrag(event: PointerEvent & { currentTarget: HTMLElement }): void {
  event.currentTarget.setPointerCapture(event.pointerId);
  drag = { from: event.clientY, height: fitting(height) };
}

function moveDrag(event: PointerEvent): void {
  if (drag) height = fitting(drag.height + drag.from - event.clientY);
}

/** The button was let go, or the browser took the pointer away, as it does when the window loses the focus. */
function endDrag(): void {
  if (!drag) return;
  drag = null;
  remember("terminalHeight", height);
  void terminals.focus();
}

let menu = $state.raw<{ at: HTMLElement; items: MenuItem[] } | null>(null);

async function listShells(at: HTMLElement): Promise<void> {
  const shells = await part("terminal").shells();
  menu = { at, items: shells.map(({ id, name }) => ({ name, run: () => terminals.add(id) })) };
}

/** Shows a tab with the cursor in its shell, also when it shows already. */
function goTo(tab: Tab): void {
  terminals.shown = tab;
  void terminals.focus();
}

function onkeydown(event: KeyboardEvent, tab: Tab): void {
  if (event.key === "Enter") goTo(tab);
  else if (event.key === "Delete") terminals.close(tab);
  else return;
  // Neither the shell nor the page gets it too.
  event.preventDefault();
}
</script>

{#if terminals.tabs.length > 0}
  <section
    class="relative mx-1 mb-1 flex max-h-[calc(100vh-200px)] min-h-[100px] flex-col overflow-hidden rounded-ui bg-panel {terminals.open
      ? ''
      : 'hidden'}"
    style:height="{height}px"
    aria-label={label}
  >
    <!-- svelte-ignore a11y_no_static_element_interactions -->
    <div
      class="absolute inset-x-0 top-0 z-10 h-1 cursor-row-resize"
      title={t("terminal.resize")}
      onpointerdown={startDrag}
      onpointermove={moveDrag}
      onpointerup={endDrag}
      onpointercancel={endDrag}
      onlostpointercapture={endDrag}
    ></div>
    <div class="flex shrink-0 items-center gap-0.5 bg-raised px-1">
      <Tabs.Root
        class="min-w-0"
        value={terminals.shown?.key ?? ""}
        onValueChange={(key) => {
          terminals.shown = terminals.tabs.find((tab) => tab.key === key) ?? null;
        }}
      >
        <Tabs.List class="flex gap-0.5" aria-label={label}>
          {#each terminals.tabs as tab (tab.key)}
            {@const name = tab.name || label}
            <Tabs.Trigger
              value={tab.key}
              onclick={() => goTo(tab)}
              onkeydown={(event) => onkeydown(event, tab)}
            >
              {#snippet child({ props })}
                <div
                  {...props}
                  class="flex min-w-0 cursor-default items-center gap-1 px-2 py-0.5 {tab ===
                  terminals.shown
                    ? 'bg-panel text-normal'
                    : 'text-muted hover:text-normal'}"
                >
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
      <IconButton {...small} name={t("terminal.hide")} icon={X} onclick={terminals.toggle} />
    </div>
    <div class="relative m-1 min-h-0 flex-1">
      {#each terminals.tabs as tab (tab.key)}
        <TerminalScreen {terminals} {tab} />
      {/each}
    </div>
  </section>
{/if}

{#if menu}
  <Menu
    label={t("terminal.pickShell")}
    items={menu.items}
    at={menu.at}
    onclose={() => (menu = null)}
  />
{/if}
