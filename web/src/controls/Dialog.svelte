<script lang="ts">
/**
 * A small dialog over the page: a title bar with a close button, its text and its buttons, on Bits UI's dialog (mdlsvensson,
 * 2026-10-28). It scrolls when it is taller than the window, between its title and its buttons. The window's own buttons are over the
 * veil and work as ever. The close button, Esc or a click on the veil cancels. The first input, else the primary button, else
 * the one that leaves it, gets the focus when it opens: Enter takes nothing away in a dialog with a red button. Tab stays inside it, and the focus goes back where it was when it closes. It stays open until
 * the page takes it away: a cancel the page does not act on (the settings' Esc while a hotkey is being pressed) leaves
 * it there, where Bits UI had closed it on its own and the page, still thinking it open, could not open it again (mdlsvensson,
 * 2026-10-29).
 */

import { Dialog } from "bits-ui";
import type { Component, Snippet } from "svelte";
import DialogButton from "./DialogButton.svelte";
import { dialogHeld, dialogOpens } from "./dialogs.ts";
import { icons } from "./icons.ts";
import { t } from "./text.ts";

type Props = {
  title: string;
  oncancel: () => void;
  children: Snippet;
  /**
   * The buttons at the bottom right, the main one first. The one that leaves the dialog comes after them and is the dialog's own, so
   * that it is last in all of them (mdlsvensson, 2026-12-28). A dialog that only closes has none (mdlsvensson, 2026-11-02).
   */
  actions?: Snippet;
  /** What the button that leaves it is called, if not Cancel; without `actions` it is there only when this is given. */
  leave?: string;
  /** Whether it cannot be left for now. */
  busy?: boolean;
  /** What stands at the bottom left. */
  status?: Snippet;
  /** A wider dialog (a new map). */
  wide?: boolean;
  /** A short text beside the title, in the ids' type (an object's id). */
  note?: string;
  /** A large dialog (the tooltip editor). */
  large?: boolean;
  /** One with a stage in it, which gets all the room that the window has (a composite map). What is in it is as tall as it is. */
  stage?: boolean;
  /** An icon before the title (the alpha notice's warning). */
  icon?: Component<{ size?: number; class?: string }>;
  /** False when nothing in it takes the focus as it opens, only the dialog itself (the settings, mdlsvensson, 2026-10-29). */
  focus?: boolean;
  /** What in it takes the focus as it opens, for one that knows better. */
  first?: () => HTMLElement | undefined;
  /** For one with a menu at its left (`SettingsWindow`): it has two columns, which scroll by themselves, and always the same size. */
  sided?: boolean;
  /** What stands under the title, over all that scrolls. */
  top?: Snippet;
  /** Whether the editor's commands run while it is open (`SettingsWindow`). */
  commands?: boolean;
};

let {
  title,
  oncancel,
  children,
  actions,
  leave,
  busy = false,
  status,
  wide = false,
  note,
  large = false,
  stage = false,
  icon: Icon,
  focus = true,
  first,
  sided = false,
  top,
  commands = false,
}: Props = $props();

let box: HTMLDivElement | null = $state(null);
/** What scrolls in it. */
let body: HTMLDivElement | null = $state(null);
let open = $state(true);
const leaves = $derived(leave ?? (actions && t("dialog.cancel")));
const bottom = $derived(leaves !== undefined || status !== undefined);
const size = $derived.by(() => {
  if (sided) return "top-[60px] h-[min(760px,calc(100%-90px))] w-[960px]";
  if (stage) return "top-[44px] h-[calc(100%-74px)] w-[1120px]";
  if (large) return "top-[60px] max-h-[calc(100%-90px)] w-[760px]";
  return wide
    ? "top-[60px] max-h-[calc(100%-90px)] w-[620px]"
    : "top-[120px] max-h-[calc(100%-150px)] w-[460px]";
});

const isHeld = dialogHeld();

$effect(() => dialogOpens(commands));

function onOpenChange(next: boolean): void {
  if (next) return;
  open = true;
  oncancel();
}

function onInteractOutside(event: PointerEvent): void {
  const { target } = event;
  if (target instanceof Element && target.closest("[data-window-buttons]")) event.preventDefault();
}

// The first input (its text selected), else the primary button, else the one that leaves it, else the first; or what scrolls in it,
// so that the arrow keys and Page Down scroll it.
function focusFirst(event: Event): void {
  event.preventDefault();
  const asked = first?.() ?? (focus ? null : body);
  if (asked) {
    asked.focus();
    return;
  }
  const found =
    box?.querySelector<HTMLElement>("input, select, textarea") ??
    box?.querySelector<HTMLElement>("[data-primary]") ??
    box?.querySelector<HTMLElement>("[data-leaves] button") ??
    box?.querySelector<HTMLElement>("button:not([tabindex='-1'])") ??
    box;
  found?.focus();
  if (found instanceof HTMLInputElement) found.select();
}
</script>

<Dialog.Root bind:open {onOpenChange}>
  <Dialog.Portal>
    <Dialog.Overlay class="fixed inset-0 z-30 bg-black/30" />
    <Dialog.Content
      bind:ref={box}
      tabindex={-1}
      inert={isHeld() || undefined}
      onOpenAutoFocus={focusFirst}
      {onInteractOutside}
      class="fixed left-1/2 z-30 flex -translate-x-1/2 flex-col overflow-hidden {size} max-w-[calc(100%-32px)] rounded-ui border border-line bg-panel outline-none"
    >
      <div class="flex shrink-0 bg-raised">
        <Dialog.Title
          class="m-0 flex min-w-0 flex-1 gap-2 px-2 py-[3px] font-semibold text-normal {Icon ? 'items-center' : 'items-baseline'}"
        >
          {#if Icon}<Icon size={14} class="shrink-0 text-changed" />{/if}
          {title}
          {#if note}<span class="font-mono text-mono font-normal text-muted">{note}</span>{/if}
        </Dialog.Title>
        <!-- Like the window's own, it takes no keyboard focus. -->
        <button
          type="button"
          class="flex w-8 shrink-0 items-center justify-center text-muted outline-none hover:bg-line hover:text-normal"
          tabindex="-1"
          title={t("dialog.close")}
          aria-label={t("dialog.close")}
          onclick={oncancel}
        >
          <icons.x size={15} />
        </button>
      </div>
      {#if top}<div class="shrink-0">{@render top()}</div>{/if}
      <div
        bind:this={body}
        tabindex="-1"
        class="min-h-0 text-soft outline-none {sided
          ? 'grid flex-1 grid-cols-[170px_minmax(0,1fr)] grid-rows-[minmax(0,1fr)]'
          : `overflow-auto px-2.5 pt-2 ${bottom ? 'pb-1' : 'pb-2.5'} ${stage ? 'flex-1' : ''}`}"
      >
        {@render children()}
      </div>
      {#if bottom}
        <div class="flex shrink-0 justify-end gap-1.5 px-2.5 pt-1.5 pb-2.5">
          {@render status?.()}
          {@render actions?.()}
          {#if leaves !== undefined}
            <div class="contents" data-leaves>
              <DialogButton look={actions ? "plain" : "primary"} disabled={busy} onclick={oncancel}>{leaves}</DialogButton>
            </div>
          {/if}
        </div>
      {/if}
    </Dialog.Content>
  </Dialog.Portal>
</Dialog.Root>
