<script lang="ts">
/** A dialog that edits the map: what it edits, what came of its last edit, and the button that sends one. */
import type { Snippet } from "svelte";
import { Dialog, DialogButton, t } from "../../controls/index.ts";
import type { Asking } from "./asking.svelte.ts";

type Props = {
  title: string;
  /** A short text beside the title. */
  note?: string;
  asking: Asking;
  /** Why what it is about could not be read; "" when it could. */
  problem?: string;
  /** Its button; none for a dialog with a button for each thing it does. */
  action?: { name: string; ready: boolean; run: () => unknown };
  /** Whether it stays open after an edit, and so has nothing to cancel. */
  stays?: boolean;
  large?: boolean;
  onclose: () => void;
  children: Snippet;
};

let {
  title,
  note,
  asking,
  problem = "",
  action,
  stays = false,
  large = false,
  onclose,
  children,
}: Props = $props();

const wrong = $derived(asking.refused || problem);
</script>

{#snippet buttons()}
  {#if action}
    <DialogButton onclick={onclose}>{stays ? t("dialog.close") : t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" disabled={asking.busy || !action.ready} onclick={() => void action.run()}>
      {action.name}
    </DialogButton>
  {/if}
{/snippet}

<Dialog {title} {note} {large} focus={false} oncancel={onclose} actions={action && buttons}>
  {@render children()}
  {#if wrong}<p class="mt-2 mb-0 text-warning" role="alert">{wrong}</p>{/if}
  {#if asking.done}<p class="mt-2 mb-0 text-normal" role="status">{asking.done}</p>{/if}
</Dialog>
