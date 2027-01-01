<script module lang="ts">
/** An entry of a menu, or a line between two. */
export type MenuItem =
  | {
      name: string;
      /** What stands small under its name, such as the folder of a map. */
      under?: string;
      /** What stands small at its right, such as its key. */
      note?: string;
      /** Whether it cannot be picked now. */
      off?: boolean;
      /** Whether it takes something away. */
      danger?: boolean;
      run: () => unknown;
    }
  | "line";

/** Where a menu opens: under a button, or at a point of the page. */
export type MenuPlace = HTMLElement | { x: number; y: number };

/** What had the focus before a menu took it. A menu that comes in the place of another is made while that one has it. */
let before: Element | null = null;
</script>

<script lang="ts">
/**
 * The menu of a button, or of what the user clicked with the right button (mdlsvensson, 2026-10-27), on Bits UI's dropdown
 * menu (mdlsvensson, 2026-10-28). The arrow keys and typed letters move between its entries, and Enter runs one. A press
 * outside it or Esc closes it, and the press does what it does there. Its button closes it itself. The focus goes back where
 * it was when it closes, unless what closed it has moved it.
 */
import { DropdownMenu } from "bits-ui";
import { untrack } from "svelte";
import { menuOpens } from "./dialogs.ts";

type Props = {
  /** The menu's name for screen readers. */
  label: string;
  items: MenuItem[];
  at: MenuPlace;
  /** Whether it hangs from the button as one shape with it (`.menu-list` in base.css), and is as high as it needs. */
  joined?: boolean;
  /** Left or right was pressed, where menus stand beside each other. */
  onbeside?: (by: 1 | -1) => void;
  onclose: () => void;
};

let { label, items, at, joined = false, onbeside, onclose }: Props = $props();

let box = $state<HTMLElement | null>(null);

function onkeydown(event: KeyboardEvent): void {
  // The focus would go on from the menu, which stays.
  if (event.key === "Tab") event.preventDefault();
  const by = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : null;
  if (by && onbeside) onbeside(by);
}

// This is asked once: what closes it lets go of where it was a moment before it is gone, and Bits UI may still ask for it.
const place = untrack(() => at);
const button = place instanceof HTMLElement ? place : null;
const anchor =
  place instanceof HTMLElement
    ? place
    : { getBoundingClientRect: () => new DOMRect(place.x, place.y, 0, 0) };

if (!document.activeElement?.closest("[role='menu']")) before = document.activeElement;

$effect(() => menuOpens(() => onclose()));

/** Bits UI goes by the left button alone. Another one may be about to open a menu elsewhere. */
function onpointerdowncapture({ button, target }: PointerEvent): void {
  if (button !== 0 && !(target instanceof Node && box?.contains(target))) onclose();
}

/** The focus is still in the menu, or nowhere once that is off the page. */
function giveBack(event: Event): void {
  event.preventDefault();
  const now = document.activeElement;
  if (now && now !== document.body && !now.closest("[role='menu']")) return;
  if (before instanceof HTMLElement) before.focus({ preventScroll: true });
}
</script>

<svelte:window {onpointerdowncapture} />

<DropdownMenu.Root open onOpenChange={(open) => !open && onclose()}>
  <DropdownMenu.Portal>
    <DropdownMenu.Content
      bind:ref={box}
      customAnchor={anchor}
      side="bottom"
      align="start"
      collisionPadding={4}
      preventScroll={false}
      onCloseAutoFocus={giveBack}
      onInteractOutside={(event) => {
        if (event.target instanceof Node && button?.contains(event.target)) event.preventDefault();
      }}
      aria-label={label}
      data-popup
      {onkeydown}
      class="z-50 min-w-[210px] overflow-auto rounded-ui border border-line bg-panel p-0.5 text-soft outline-none {joined
        ? 'menu-list max-h-[calc(100vh-60px)] max-w-[480px]'
        : 'max-h-[320px] max-w-[360px]'}"
    >
      {#each items as item, index (index)}
        {#if item === "line"}
          <DropdownMenu.Separator class="mx-px my-0.5 h-px bg-line" />
        {:else}
          <DropdownMenu.Item
            disabled={item.off}
            onSelect={() => void item.run()}
            class="flex w-full cursor-default items-center gap-6 px-4 py-0.5 text-left outline-none data-disabled:opacity-40 data-highlighted:bg-selection {item.danger
              ? 'text-warning'
              : 'data-highlighted:text-normal'}"
          >
            <span class="flex min-w-0 flex-col">
              <span class="truncate">{item.name}</span>
              {#if item.under}
                <span class="truncate font-mono text-[11px] leading-4 text-muted/75">{item.under}</span>
              {/if}
            </span>
            {#if item.note}
              <span class="ml-auto shrink-0 font-mono text-mono text-faint">{item.note}</span>
            {/if}
          </DropdownMenu.Item>
        {/if}
      {/each}
    </DropdownMenu.Content>
  </DropdownMenu.Portal>
</DropdownMenu.Root>
