<script lang="ts">
/** A small button with an icon alone. Its name is its tooltip too. */
import type { HTMLButtonAttributes } from "svelte/elements";
import type { Icon as AnyIcon } from "./subject.ts";

type Props = {
  name: string;
  icon: AnyIcon;
  /** Whether it is on, for one that stays on or off. */
  pressed?: boolean;
  /** For one that opens a panel: whether it is open. */
  open?: boolean;
  size?: number;
  /**
   * For one that takes something out of a list: the second click of a double click does nothing, as the next one's button has slid under
   * the mouse by then.
   */
  once?: boolean;
  /** The button itself, such as a panel's anchor. */
  element?: HTMLButtonElement | undefined;
} & Pick<
  HTMLButtonAttributes,
  "title" | "class" | "disabled" | "tabindex" | "onclick" | "onmousedown"
>;

let {
  name,
  icon: Icon,
  pressed,
  open,
  size = 14,
  once = false,
  onclick,
  element = $bindable(),
  title = name,
  class: more = "rounded-ui p-[3px]",
  ...rest
}: Props = $props();
</script>

<button
  type="button"
  class="shrink-0 disabled:opacity-40 {pressed
    ? 'bg-accent-background text-accent-text'
    : `hover:bg-hover hover:text-normal disabled:hover:bg-transparent ${open ? 'text-accent-text' : 'text-muted'}`} {more}"
  {title}
  aria-label={name}
  aria-pressed={pressed}
  aria-haspopup={open === undefined ? undefined : "dialog"}
  aria-expanded={open}
  bind:this={element}
  {...rest}
  onclick={once ? (event) => event.detail < 2 && onclick?.(event) : onclick}
>
  <Icon {size} />
</button>
