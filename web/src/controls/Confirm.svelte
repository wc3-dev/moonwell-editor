<script lang="ts">
/** A dialog that asks whether to go on with one thing. */
import type { Snippet } from "svelte";
import Dialog from "./Dialog.svelte";
import DialogButton from "./DialogButton.svelte";
import { t } from "./text.ts";

type Props = {
  title: string;
  /** A short text beside the title. */
  note?: string;
  /** What the button that goes on with it is called. */
  action: string;
  /** Whether that takes something away, as most of what is asked about does. */
  danger?: boolean;
  onconfirm: () => unknown;
  oncancel: () => void;
  children: Snippet;
};

let { title, note, action, danger = true, onconfirm, oncancel, children }: Props = $props();
</script>

<Dialog {title} {note} {oncancel}>
  {@render children()}
  {#snippet actions()}
    <DialogButton onclick={oncancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look={danger ? "danger" : "primary"} onclick={() => void onconfirm()}>{action}</DialogButton>
  {/snippet}
</Dialog>
