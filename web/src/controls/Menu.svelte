<script module lang="ts">
/** An entry of a menu, or a line between two. */
export type MenuItem =
  | {
      name: string;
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
</script>

<script lang="ts">
/**
 * The menu of a button, or of what the user clicked with the right button (mdlsvensson, 2026-10-27), on Bits UI's dropdown
 * menu (mdlsvensson, 2026-10-28). The arrow keys and typed letters move between its entries, and Enter runs one. A click
 * outside it or Esc closes it. Its button closes it itself. The focus goes back where it was when it closes, unless what
 * closed it has moved it.
 */
import { DropdownMenu } from "bits-ui";
import { menuOpens } from "./dialogs.ts";

type Props = {
  /** The menu's name for screen readers. */
  label: string;
  items: MenuItem[];
  at: MenuPlace;
  /** Whether it hangs from the right end of the button, as one shape with it (`.menu-list` in base.css). */
  joined?: boolean;
  onclose: () => void;
};

let { label, items, at, joined = false, onclose }: Props = $props();

const button = $derived(at instanceof HTMLElement ? at : null);
const anchor = $derived.by(() => {
  if (at instanceof HTMLElement) return at;
  const { x, y } = at;
  return { getBoundingClientRect: () => new DOMRect(x, y, 0, 0) };
});

const before = document.activeElement;

$effect(menuOpens);

/** The focus is still in the menu, or nowhere once that is off the page. */
function giveBack(event: Event): void {
  event.preventDefault();
  const now = document.activeElement;
  if (now && now !== document.body && !now.closest("[role='menu']")) return;
  if (before instanceof HTMLElement) before.focus({ preventScroll: true });
}
</script>

<DropdownMenu.Root open onOpenChange={(open) => !open && onclose()}>
  <DropdownMenu.Portal>
    <DropdownMenu.Content
      customAnchor={anchor}
      side="bottom"
      align={joined ? "end" : "start"}
      collisionPadding={4}
      onCloseAutoFocus={giveBack}
      onInteractOutside={(event) => {
        if (event.target instanceof Node && button?.contains(event.target)) event.preventDefault();
      }}
      aria-label={label}
      data-popup
      class="z-50 max-h-[320px] min-w-[210px] max-w-[360px] overflow-auto rounded-ui border border-line bg-panel p-0.5 text-soft outline-none {joined
        ? 'menu-list'
        : ''}"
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
            <span class="min-w-0 truncate">{item.name}</span>
            {#if item.note}
              <span class="ml-auto shrink-0 font-mono text-mono text-faint">{item.note}</span>
            {/if}
          </DropdownMenu.Item>
        {/if}
      {/each}
    </DropdownMenu.Content>
  </DropdownMenu.Portal>
</DropdownMenu.Root>
