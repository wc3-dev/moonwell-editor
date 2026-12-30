<script module lang="ts">
const shape = "min-w-[72px] rounded-ui border px-4 py-0.5 disabled:opacity-45";

const looks = {
  primary: `${shape} border-transparent bg-button text-normal hover:brightness-110`,
  plain: `${shape} border-transparent bg-raised text-normal hover:border-accent`,
  danger: `${shape} border-warning bg-warning-background text-normal hover:brightness-125`,
};
</script>

<script lang="ts">
import type { Snippet } from "svelte";

type Props = {
  look?: keyof typeof looks;
  /** More than its text says, for its tooltip. */
  title?: string;
  disabled?: boolean;
  children: Snippet;
} & (
  | { onclick: () => void; form?: undefined }
  /** Sends the form of an id, as Enter in one of its boxes does then, once the browser finds nothing wrong in them. */
  | { form: string; onclick?: undefined }
);

let { look = "plain", title, disabled = false, onclick, form, children }: Props = $props();
</script>

<!-- A dialog gives its primary button the focus when it opens. -->
<button
  type={form ? "submit" : "button"}
  {form}
  class={looks[look]}
  data-primary={look === "primary" ? "" : undefined}
  {title}
  {disabled}
  {onclick}
>
  {@render children()}
</button>
