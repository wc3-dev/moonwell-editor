<script lang="ts">
/** A colour, which a click on it opens a picker for. */
import type { HTMLButtonAttributes } from "svelte/elements";
import { ColorPicker, Popover, t } from "../controls/index.ts";

type Props = {
  label: string;
  /** Such as `#ff8000`; more than one where those that it is for have others. The picker starts from the first. */
  colors: readonly string[];
  /** The picker is done with a colour. */
  onpick: (color: string) => unknown;
  /** The picker has another colour, which is not picked yet. */
  onpicking?: ((color: string) => void) | undefined;
  /** The picker is gone, also when this is. */
  onclose?: (() => void) | undefined;
  /** What the colour is of. The picker closes once that is something else. */
  of?: unknown;
  /** Its width. */
  class?: string;
} & Pick<HTMLButtonAttributes, "disabled"> & { "data-field"?: string };

let {
  label,
  colors,
  onpick,
  onpicking,
  onclose,
  of,
  class: width = "min-w-0 flex-1",
  ...rest
}: Props = $props();

/** The colour's button, and what the picker starts from, while that is open. */
let open = $state.raw<{ button: HTMLElement; from: string } | null>(null);
const css = $derived(
  colors.length > 1 ? `linear-gradient(to right, ${colors.join(", ")})` : (colors[0] ?? ""),
);

function close(): void {
  if (!open) return;
  open = null;
  onclose?.();
}

// Nothing else says so when what it is of goes, or the page.
$effect(() => {
  void of;
  return close;
});
</script>

<button
  type="button"
  class="mx-1.5 my-0.5 h-4 rounded-ui border border-line enabled:hover:border-accent {width}"
  style:background={css}
  title={colors.join(", ")}
  aria-label={label}
  aria-haspopup="dialog"
  aria-expanded={open !== null}
  onclick={({ currentTarget }) => {
    if (open) close();
    else open = { button: currentTarget, from: colors[0] ?? "" };
  }}
  {...rest}
></button>
{#if open}
  <Popover {label} anchor={open.button} onclose={close}>
    <ColorPicker
      color={open.from}
      action={t("colorPicker.set")}
      {onpicking}
      onpick={(color) => {
        close();
        onpick(color);
      }}
    />
  </Popover>
{/if}
