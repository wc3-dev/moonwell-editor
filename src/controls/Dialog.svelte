<script lang="ts">
/**
 * A small dialog over the page: a title bar with a close button, its text and its buttons, on Bits UI's dialog (mdlsvensson,
 * 2026-10-28). It scrolls when it is taller than the window, between its title and its buttons. The window's own buttons are over the
 * veil and work as ever. The close button, Esc or a click on the veil cancels; the first input, else the first button, gets the
 * focus when it opens, Tab stays inside it, and the focus goes back where it was when it closes. It stays open until
 * the page takes it away: a cancel the page does not act on (the settings' Esc while a hotkey is being pressed) leaves
 * it there, where Bits UI had closed it on its own and the page, still thinking it open, could not open it again (mdlsvensson,
 * 2026-10-29).
 */
import X from "@lucide/svelte/icons/x";
import { Dialog } from "bits-ui";
import type { Component, Snippet } from "svelte";
import { dialogOpens } from "./dialogs.ts";
import { t } from "./text.ts";

type Props = {
  title: string;
  oncancel: () => void;
  children: Snippet;
  /** What stands at the bottom right; a dialog that only closes has none (mdlsvensson, 2026-11-02). */
  actions?: Snippet;
  /** A wider dialog (the settings). */
  wide?: boolean;
  /** A short text beside the title, in the ids' type (an object's id). */
  note?: string;
  /** A large dialog (the tooltip editor). */
  large?: boolean;
  /** An icon before the title (the alpha notice's warning). */
  icon?: Component<{ size?: number; class?: string }>;
  /** False when nothing in it takes the focus as it opens, only the dialog itself (the settings, mdlsvensson, 2026-10-29). */
  focus?: boolean;
};

let {
  title,
  oncancel,
  children,
  actions,
  wide = false,
  note,
  large = false,
  icon: Icon,
  focus = true,
}: Props = $props();

let box: HTMLDivElement | null = $state(null);
let open = $state(true);

$effect(dialogOpens);

function onOpenChange(next: boolean): void {
  if (next) return;
  open = true;
  oncancel();
}

function onInteractOutside(event: PointerEvent): void {
  const { target } = event;
  if (target instanceof Element && target.closest("[data-window-buttons]")) event.preventDefault();
}

// The first input (its text selected), else the button marked primary, else the first button; or the dialog itself.
function focusFirst(event: Event): void {
  event.preventDefault();
  if (!focus) {
    box?.focus();
    return;
  }
  const first =
    box?.querySelector<HTMLElement>("input, select, textarea") ??
    box?.querySelector<HTMLElement>("[data-primary]") ??
    box?.querySelector<HTMLElement>("button:not([tabindex='-1'])") ??
    box;
  first?.focus();
  if (first instanceof HTMLInputElement) first.select();
}
</script>

<Dialog.Root bind:open {onOpenChange}>
  <Dialog.Portal>
    <Dialog.Overlay class="fixed inset-0 z-30 bg-black/30" />
    <Dialog.Content
      bind:ref={box}
      tabindex={-1}
      onOpenAutoFocus={focusFirst}
      {onInteractOutside}
      class="fixed left-1/2 z-30 -translate-x-1/2 scroll-py-10 overflow-auto {large
        ? 'top-[60px] max-h-[calc(100%-90px)] w-[760px]'
        : wide
          ? 'top-[60px] max-h-[calc(100%-90px)] w-[620px]'
          : 'top-[120px] max-h-[calc(100%-150px)] w-[460px]'} max-w-[calc(100%-32px)] rounded-ui border border-line bg-panel px-2.5 outline-none"
    >
      <div class="sticky top-0 z-10 -mx-2.5 mb-2 flex bg-raised">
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
          <X size={15} strokeWidth={1.5} />
        </button>
      </div>
      <div class="text-soft {actions ? '' : 'pb-2.5'}">{@render children()}</div>
      {#if actions}
        <div class="sticky bottom-0 z-10 -mx-2.5 flex justify-end gap-1.5 bg-panel p-2.5">
          {@render actions()}
        </div>
      {/if}
    </Dialog.Content>
  </Dialog.Portal>
</Dialog.Root>
