<script lang="ts">
/**
 * Picks a colour (mdlsvensson, 2026-10-29: the browser's own picker could not in WebView2). A square has its saturation and
 * brightness and a bar its hue, for the mouse or the arrow keys, and its code can be typed. A text beside it keeps what is
 * selected in it.
 */
import { untrack } from "svelte";
import { type Hsv, hexOf, hsvOf, readColor } from "./color.ts";
import { t } from "./text.ts";

type Props = {
  /** The colour it starts at, `#rrggbb`. */
  color: string;
  /** What its button says. */
  action: string;
  onpick: (color: string) => void;
  /** Is told each colour on the way there. */
  onpicking?: (color: string) => void;
};

let { color, action, onpick, onpicking = () => {} }: Props = $props();

let picked = $state.raw<Hsv>(untrack(() => hsvOf(color)));
// What is typed in the box of the code; null when it shows the colour's.
let typed = $state<string | null>(null);
const hex = $derived(hexOf(picked));
const isColor = $derived(typed === null || readColor(typed) !== null);

const between = (value: number, most = 1) => Math.min(most, Math.max(0, value));

function pick(part: Partial<Hsv>): void {
  picked = { ...picked, ...part };
  typed = null;
  onpicking(hex);
}

/** Follows the mouse while it drags, with its place in the element from 0 to 1 each way. */
const drag = (to: (x: number, y: number) => void) => (element: HTMLElement) => {
  const follow = ({ clientX, clientY }: PointerEvent) => {
    const { left, top, width, height } = element.getBoundingClientRect();
    to(between((clientX - left) / width), between((clientY - top) / height));
  };
  const start = (event: PointerEvent) => {
    event.preventDefault();
    element.focus();
    // The browser lets go of the pointer by itself when the button is let go, or when the window loses the focus.
    element.setPointerCapture(event.pointerId);
    follow(event);
  };
  const move = (event: PointerEvent) => {
    if (element.hasPointerCapture(event.pointerId)) follow(event);
  };
  element.addEventListener("pointerdown", start);
  element.addEventListener("pointermove", move);
  return () => {
    element.removeEventListener("pointerdown", start);
    element.removeEventListener("pointermove", move);
  };
};
const dragSquare = drag((x, y) => pick({ saturation: x, value: 1 - y }));
const dragHue = drag((x) => pick({ hue: between(x * 360, 359.9) }));

const arrows: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};
/** The arrow keys go one step, and with Shift a few. With Alt or Ctrl they are the page's. */
const steps = (by: (x: number, y: number, far: boolean) => void) => (event: KeyboardEvent) => {
  const arrow = arrows[event.key];
  if (!arrow || event.altKey || event.ctrlKey) return;
  event.preventDefault();
  by(...arrow, event.shiftKey);
};
const stepSquare = steps((x, y, far) => {
  const step = far ? 0.2 : 0.05;
  const { saturation, value } = picked;
  pick({ saturation: between(saturation + x * step), value: between(value + y * step) });
});
const stepHue = steps((x, y, far) => {
  pick({ hue: between(picked.hue + (x + y) * (far ? 30 : 5), 359.9) });
});

function type(text: string): void {
  typed = text;
  const color = readColor(text);
  if (!color) return;
  picked = hsvOf(color, picked.hue);
  onpicking(color);
}

/** Gives the colour, unless what is typed is none. */
function done(): void {
  if (isColor) onpick(hex);
}
</script>

<div class="flex w-[220px] flex-col gap-2 p-1.5">
  <div
    class="relative h-[140px] cursor-crosshair rounded-ui"
    style:background="linear-gradient(to top, #000, transparent), linear-gradient(to right, #fff, transparent),
    hsl({picked.hue} 100% 50%)"
    role="slider"
    tabindex="0"
    aria-label={t("colorPicker.square")}
    aria-valuenow={Math.round(picked.saturation * 100)}
    aria-valuetext={hex}
    onkeydown={stepSquare}
    {@attach dragSquare}
  >
    <div
      class="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-white shadow-[0_0_0_1px_rgb(0_0_0/0.6)]"
      style:left="{picked.saturation * 100}%"
      style:top="{(1 - picked.value) * 100}%"
    ></div>
  </div>
  <div
    class="relative h-3 cursor-pointer rounded-ui"
    style:background="linear-gradient(to right, #f00, #ff0, #0f0, #0ff, #00f, #f0f, #f00)"
    role="slider"
    tabindex="0"
    aria-label={t("colorPicker.hue")}
    aria-valuemin={0}
    aria-valuemax={360}
    aria-valuenow={Math.round(picked.hue)}
    onkeydown={stepHue}
    {@attach dragHue}
  >
    <div
      class="pointer-events-none absolute inset-y-[-2px] w-1.5 -translate-x-1/2 rounded-ui border border-white shadow-[0_0_0_1px_rgb(0_0_0/0.6)]"
      style:left="{(picked.hue / 360) * 100}%"
    ></div>
  </div>
  <div class="flex items-center gap-1.5">
    <span class="size-5 shrink-0 rounded-ui border border-line" style:background-color={hex}></span>
    <input
      class="w-0 flex-1 rounded-ui border bg-field px-1.5 py-px font-mono text-mono text-normal outline-none focus:border-accent {isColor
        ? 'border-transparent'
        : 'border-warning'}"
      value={typed ?? hex}
      spellcheck="false"
      aria-label={t("colorPicker.code")}
      oninput={(event) => type(event.currentTarget.value)}
      onkeydown={(event) => {
        if (event.key !== "Enter" || event.isComposing) return;
        event.preventDefault();
        done();
      }}
    />
    <button
      type="button"
      class="rounded-ui bg-button px-2.5 py-px text-normal hover:brightness-110 disabled:opacity-45 disabled:hover:brightness-100"
      disabled={!isColor}
      onpointerdown={(event) => event.preventDefault()}
      onclick={done}
    >
      {action}
    </button>
  </div>
</div>
