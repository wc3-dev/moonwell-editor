<script lang="ts">
/**
 * One box to run any command by its name (mdlsvensson, 2026-11-01), on Bits UI's command list: typing narrows it by the
 * letters of a name, the arrow keys move and Enter runs. It lists what can run where the user is, as it was when it opened.
 * Esc, a click beside it or its own key closes it. The focus goes back where it was before the command runs, so a command
 * that moves the focus keeps it. A button does not get it back: after a key its focus ring would show (mdlsvensson,
 * 2026-11-02).
 */
import { computeCommandScore, Command as List } from "bits-ui";
import { untrack } from "svelte";
import { type Command, dialogOpens, t } from "../controls/index.ts";
import { isOwn, keysOfPress } from "./keys.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

// svelte-ignore state_referenced_locally
const commands = shell.offers();
const before = document.activeElement;
let box = $state<HTMLInputElement | null>(null);
let typed = $state("");

/** Those whose names fit what is typed, the best first. Bits UI would leave them in their order, whichever fits best. */
const found = $derived.by(() => {
  if (typed.trim() === "") return commands;
  return commands
    .map((command) => ({ command, fit: computeCommandScore(command.name, typed) }))
    .filter(({ fit }) => fit > 0)
    .sort((one, other) => other.fit - one.fit)
    .map(({ command }) => command);
});

$effect(dialogOpens);
$effect(() => box?.focus());
// What the open map asks, as when the window is to close, is not to be under it.
$effect(() => {
  if (shell.session.question) untrack(close);
});

function close(): void {
  shell.dialog = null;
  if (before instanceof HTMLElement && !(before instanceof HTMLButtonElement)) before.focus();
}

function choose(command: Command): void {
  close();
  void command.run();
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Tab") event.preventDefault();
  // The palette's own key can be a letter, which is for the box then.
  const closes = keysOfPress(event).some(
    (key) => !isOwn(event.target, key) && shell.commandOf(key)?.id === "commandPalette",
  );
  if (event.key !== "Escape" && !closes) return;
  event.preventDefault();
  event.stopPropagation();
  close();
}
</script>

<div class="fixed inset-0 z-40 bg-black/30" role="presentation" onclick={close}></div>
<div
  class="fixed top-[60px] left-1/2 z-40 w-[520px] max-w-[calc(100%-32px)] -translate-x-1/2 rounded-ui border border-line bg-panel p-1 text-soft"
  role="dialog"
  aria-label={t("palette.label")}
  tabindex="-1"
  {onkeydown}
>
  <List.Root label={t("palette.label")} shouldFilter={false} loop vimBindings={false}>
    <List.Input
      bind:ref={box}
      bind:value={typed}
      class="w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
      placeholder={t("palette.placeholder")}
    />
    <List.List class="mt-1 max-h-[min(360px,calc(100vh-120px))] overflow-auto">
      <List.Viewport>
        {#if found.length === 0}<div class="px-2 py-1 text-muted" role="presentation">{t("palette.none")}</div>{/if}
        <!-- The list knows a command by its id, as two may have the same name. -->
        {#each found as command (command.id)}
          <List.Item
            value={command.id}
            class="flex cursor-default items-center gap-6 px-2 py-0.5 outline-none data-selected:bg-selection data-selected:text-normal"
            onSelect={() => choose(command)}
          >
            {command.name}
            <span class="ml-auto font-mono text-mono text-faint">{shell.keyOf(command.id)}</span>
          </List.Item>
        {/each}
      </List.Viewport>
    </List.List>
  </List.Root>
</div>
