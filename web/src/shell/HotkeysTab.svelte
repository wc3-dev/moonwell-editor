<script lang="ts">
/**
 * What the mouse does on the stages, and the keys of every command: a click on a command's keys and then a key press gives it
 * another.
 */
import { type Command, icons, t } from "../controls/index.ts";
import { hasOwnKeys, hotkeyProblems, keysOf, resetKeys, setKeys } from "./hotkeys.ts";
import { keysOfPress, shownKey } from "./keys.ts";
import { ofHotkeys } from "./problems.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const commands = $derived(shell.everyCommand);
const stages = $derived(
  shell.subjects.flatMap(({ page, gestures }) =>
    gestures ? [{ name: t("hotkeys.mouse", { page: page.name }), gestures: gestures() }] : [],
  ),
);
const problems = $derived(hotkeyProblems(commands).map(ofHotkeys));

const shown = (keys: string[]) => keys.map(shownKey).join(", ") || t("hotkeys.none");

// The command whose new key is awaited.
let awaiting = $state.raw<Command | null>(null);

function listen(event: KeyboardEvent): void {
  if (!awaiting) return;
  event.preventDefault();
  event.stopPropagation();
  // By its place on the keyboard where it has one, as the commands' own keys are.
  const key = keysOfPress(event).at(-1);
  // The Enter that clicked the button repeats while it is held.
  if (key === undefined || event.repeat) return;
  if (key !== "Escape") setKeys(awaiting, [key]);
  awaiting = null;
}
</script>

<!-- It hears a key before the dialog does. One that Windows takes, such as Ctrl Esc, moves the focus away, and then none
     is awaited any more (mdlsvensson, 2026-10-29). Nor is one once something else on the page has the focus, such as a question. -->
<svelte:window onkeydowncapture={listen} onblur={() => (awaiting = null)} />

{#snippet heading(name: string)}
  <h3 class="m-0 mb-1 text-small font-normal tracking-wider text-faint uppercase">{name}</h3>
{/snippet}

{#if problems.length > 0}
  <div class="mb-2 flex flex-col gap-0.5 rounded-ui bg-warning-background px-2.5 py-1.5 text-warning">
    {#each problems as problem (problem)}<p class="m-0">{problem}</p>{/each}
  </div>
{/if}
{#each stages as { name, gestures } (name)}
  {@render heading(name)}
  <ul class="m-0 mb-4 list-none p-0">
    {#each gestures as { does, how } (does)}
      <li class="flex items-center gap-2 border-t border-line py-1 first:border-t-0">
        <span class="min-w-0 flex-1 truncate">{does}</span>
        <span class="px-2 text-right text-soft">{how}</span>
      </li>
    {/each}
  </ul>
{/each}
{#each shell.commandGroups as { name, commands } (name)}
  {@render heading(name)}
  <ul class="m-0 mb-4 list-none p-0">
    {#each commands as command (command.id)}
      {@const own = hasOwnKeys(command)}
      {@const rival = shell.rivalOf(command)}
      {@const awaits = awaiting?.id === command.id}
      <li class="flex items-center gap-2 border-t border-line py-1 first:border-t-0">
        <span class="min-w-0 flex-1 truncate {own ? 'text-changed' : ''}">{command.name}</span>
        {#if rival}
          <span class="text-small text-warning" title={t("hotkeys.rivalMore")}>
            {t("hotkeys.rival", { command: rival.name })}
          </span>
        {/if}
        <button
          type="button"
          class="min-w-28 rounded-ui border bg-field px-2 py-0.5 text-right font-mono text-mono {awaits
            ? 'border-accent text-accent-text'
            : 'border-transparent text-normal hover:border-muted'}"
          aria-label={`${command.name}: ${shown(keysOf(command))}`}
          onclick={() => (awaiting = awaits ? null : command)}
          onfocusout={() => (awaiting = null)}
        >
          {awaits ? t("hotkeys.press") : shown(keysOf(command))}
        </button>
        <button
          type="button"
          class="rounded-ui p-1 text-faint hover:text-normal disabled:opacity-30"
          title={t("hotkeys.resetTo", { keys: shown(command.keys) })}
          aria-label={t("hotkeys.reset", { command: command.name })}
          disabled={!own}
          onclick={() => resetKeys([command])}
        >
          <icons.rotateLeft size={13} />
        </button>
      </li>
    {/each}
  </ul>
{/each}
<button type="button" class="text-muted hover:text-normal" onclick={() => resetKeys(commands)}>
  {t("hotkeys.resetAll")}
</button>
