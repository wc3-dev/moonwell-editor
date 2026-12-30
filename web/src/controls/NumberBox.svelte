<script lang="ts">
/**
 * The box of a number: one is typed, or a calculation (mdlsvensson, 2026-10-29), and the arrows beside it and those of the
 * keyboard go a step up or down.
 */

import { onDestroy } from "svelte";
import type { HTMLInputAttributes } from "svelte/elements";
import { calculate, pointed } from "./arithmetic.ts";
import { Draft } from "./draft.svelte.ts";
import { icons } from "./icons.ts";
import { t } from "./text.ts";
import { Underway } from "./underway.svelte.ts";

type Props = {
  /** Its name for screen readers. */
  label: string;
  /** What it shows while nothing is typed; "" for no number. */
  shown: string;
  /** The number it has, which the arrows and a calculation such as `*2` start from; NaN for none. */
  now: number;
  /** Takes what is typed, or what its calculation gives. True once the number is there, false when it was refused. */
  set: (typed: string) => Promise<boolean>;
  /** What was typed is gone without being sent. */
  dropped?: () => void;
  /** Whether it is for whole numbers. */
  whole?: boolean;
  /** How far an arrow goes. */
  step?: number;
  /** Whether what was typed is refused. */
  wrong?: boolean;
  /** Whether it fills its place, and is not as wide as its number. */
  wide?: boolean;
  /** The box's border, background and text. */
  class: string;
} & Pick<HTMLInputAttributes, "placeholder" | "disabled"> & { "data-field"?: string };

let {
  label,
  shown,
  now,
  set,
  dropped = () => {},
  whole = false,
  step = 1,
  wrong = false,
  wide = false,
  class: look,
  ...rest
}: Props = $props();

const draft = new Draft({ value: () => shown, send, dropped: () => dropped() });

const underway = new Underway<number>();

async function send(typed: string): Promise<boolean> {
  const result = calculate(typed, underway.last(now));
  const value =
    result === null ? pointed(typed) : String(whole ? Math.round(result) : exact(result));
  // A real number typed as it shows, 0.150, is the one there already.
  const number = value.trim() === "" ? Number.NaN : Number(value);
  const same = shown !== "" && number === now && !underway.any;
  if (!same) return underway.send(number, () => set(value));
  dropped();
  return true;
}

/** Without what is beyond a real's precision. */
const exact = (number: number) => Math.round(number * 1e6) / 1e6;

// The arrows send once they stop, or once anything else is pressed: they leave the focus where it is, so the box is not left
// then, and what its number is of may be gone a moment later.
let stopped: ReturnType<typeof setTimeout> | undefined;
let box = $state<HTMLElement>();

function settle(): void {
  clearTimeout(stopped);
  window.removeEventListener("pointerdown", onpressed, true);
}

function sendNow(): void {
  settle();
  void draft.send();
}

/** What is typed waits for the user, also right after an arrow. */
function type(text: string): void {
  settle();
  draft.type(text);
}

function onpressed({ target }: PointerEvent): void {
  if (!box?.contains(target as Node)) sendNow();
}

onDestroy(settle);

function go(steps: number): void {
  const from = draft.text === null ? now : Number(pointed(draft.text));
  if (!Number.isFinite(from)) return;
  draft.type(String(exact(from + steps * step)));
  settle();
  stopped = setTimeout(sendNow, 400);
  window.addEventListener("pointerdown", onpressed, true);
}

function onkeydown(event: KeyboardEvent): void {
  const steps = { ArrowUp: 1, ArrowDown: -1 }[event.key];
  if (steps === undefined) {
    draft.key(event);
    return;
  }
  event.preventDefault();
  go(steps);
}

const arrows = [
  { steps: 1, icon: icons.chevronUp, name: t("field.stepUp") },
  { steps: -1, icon: icons.chevronDown, name: t("field.stepDown") },
];
</script>

<span
  class="group/number relative inline-flex max-w-full align-top {wide ? 'w-full' : ''}"
  bind:this={box}
>
  <input
    class="min-w-[calc(3ch+30px)] pr-4 pl-1.5 {wide ? 'w-full' : 'max-w-full'} field-sizing-content {look}"
    inputmode="decimal"
    spellcheck="false"
    aria-label={label}
    aria-invalid={wrong}
    value={draft.text ?? shown}
    oninput={(event) => type(event.currentTarget.value)}
    {onkeydown}
    onblur={sendNow}
    {...rest}
  />
  {#if !rest.disabled}
    <!-- A click on them leaves the cursor where it is. -->
    <span
      class="absolute inset-y-px right-px flex w-3.5 flex-col opacity-0 group-focus-within/number:opacity-100 group-hover/number:opacity-100"
    >
      {#each arrows as { steps, icon: Icon, name } (steps)}
        <button
          type="button"
          tabindex="-1"
          class="flex min-h-0 flex-1 items-center justify-center text-faint hover:text-normal"
          aria-label={name}
          onmousedown={(event) => event.preventDefault()}
          onclick={() => go(steps)}
        >
          <Icon size={11} />
        </button>
      {/each}
    </span>
  {/if}
</span>
