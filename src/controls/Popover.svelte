<script lang="ts">
/**
 * A small panel under the element that opened it, on Bits UI's popover (mdlsvensson, 2026-10-28). It is placed on the page
 * and not in what scrolls there, so nothing cuts it off. It goes above the element where there is no room below, follows it as
 * the page under it scrolls, and hides while the element is out of view. A click outside it or Esc closes it. The element
 * closes it itself.
 *
 * Opened from a button that has the focus it takes that, and gives it back when it closes. A text or a box beside it that has the
 * focus keeps it, and with it what is selected.
 */
import { Popover } from "bits-ui";
import type { Snippet } from "svelte";
import { panelOpens, pressOpens } from "./dialogs.ts";

type Props = {
  /** Its name for screen readers. */
  label: string;
  /** The element that opened it. */
  anchor: HTMLElement;
  /** The user wants it closed, or a dialog opens that it would lie over. */
  onclose: () => void;
  children: Snippet;
  /** What in it gets the focus when it opens, whatever has it then. Without this it is its first control, from its button alone. */
  first?: () => HTMLElement | null | undefined;
  /** As big as what is in it, up to the window: a picker of icons or models. */
  large?: boolean;
  /** The list of a `.dropdown` button, as one shape with it (`.dropdown-list` in base.css). */
  dropdown?: boolean;
  /** Which of its edges is level with the element's. */
  align?: "start" | "end";
  /** Whether something else on the page belongs to it too: a click there does not close it. */
  has?: (target: Element) => boolean;
};

let {
  label,
  anchor,
  onclose,
  children,
  first,
  large = false,
  dropdown = false,
  align = "start",
  has,
}: Props = $props();

// One of the page itself is under a dialog that opens then; one of a dialog, or of another panel, is over that.
const isOver = $derived(anchor.closest("[role=dialog]") !== null);

$effect(pressOpens);
$effect(() => (isOver ? panelOpens(() => onclose()) : undefined));

let box = $state<HTMLElement | null>(null);
/** Whether the focus was in it last. A browser takes the focus from what is removed, and says nothing of where it goes. */
let within = false;
/** The button that opened it; null for a box that it is under, which keeps the focus. */
let button: HTMLButtonElement | null = null;

/** Moves the focus into it. Before this, a dialog that it was opened from would take the focus back. */
function moveFocus(event: Event): void {
  event.preventDefault();
  button = anchor instanceof HTMLButtonElement ? anchor : null;
  if (first) first()?.focus();
  else if (button && document.activeElement === button) firstControl()?.focus();
}

function firstControl(): HTMLElement | undefined {
  const all = box?.querySelectorAll<HTMLElement>("button, input, select, textarea, [tabindex]");
  return [...(all ?? [])].find((each) => each.tabIndex >= 0 && !each.matches(":disabled"));
}

/** Whether something else on the page has the focus. */
function isElsewhere(): boolean {
  const { activeElement: at } = document;
  return at !== null && at !== document.body && at !== button && !box?.contains(at);
}

function giveBack(event: Event): void {
  event.preventDefault();
  if (within && !isElsewhere()) button?.focus();
}
</script>

<!-- It is there until its parent takes it away, which can keep it, as for a value that is refused. It is no higher than there is room
     for on its side of the element, but where that is little: then it goes to the other side, also once more comes into it. -->
<Popover.Root bind:open={() => true, (open) => !open && onclose()}>
  <Popover.Portal>
    <Popover.Content
      bind:ref={box}
      role="dialog"
      aria-label={label}
      customAnchor={anchor}
      side="bottom"
      {align}
      sideOffset={dropdown ? 0 : 4}
      collisionPadding={8}
      hideWhenDetached
      trapFocus={false}
      onOpenAutoFocus={moveFocus}
      onCloseAutoFocus={giveBack}
      onEscapeKeydown={() => !isElsewhere() && anchor.focus()}
      onfocusin={() => (within = true)}
      onfocusout={({ relatedTarget }) => {
        if (relatedTarget instanceof Node && !box?.contains(relatedTarget)) within = false;
      }}
      onInteractOutside={(event) => {
        const { target } = event;
        const isOwn = target instanceof Node && anchor.contains(target);
        if (isOwn || (target instanceof Element && has?.(target))) event.preventDefault();
      }}
      data-popup
      class="[--panel-room:max(200px,var(--bits-popover-content-available-height))] {isOver ? 'z-40' : 'z-20'} w-max overflow-auto rounded-ui border border-line bg-panel p-0.5 text-soft outline-none {dropdown
        ? 'dropdown-list'
        : 'min-w-[200px]'} {large
        ? 'max-h-[var(--panel-room)] max-w-[calc(100vw-16px)]'
        : 'max-h-[min(320px,var(--panel-room))] max-w-[360px]'}"
    >
      {@render children()}
    </Popover.Content>
  </Popover.Portal>
</Popover.Root>
