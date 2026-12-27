<script lang="ts">
/** A dialog that asks for the path of a file, such as where the core has no window to ask in. */
import Dialog from "./Dialog.svelte";
import DialogButton from "./DialogButton.svelte";
import { t } from "./text.ts";

type Props = {
  title: string;
  /** What the path is of. */
  label: string;
  /** What stands small under the box. */
  hint?: string;
  /** What the button that goes on with the path is called. */
  action: string;
  /** What is typed. */
  path?: string;
  /** Gets the path, without spaces around it, once there is one. */
  onpath: (path: string) => unknown;
  oncancel: () => void;
};

let { title, label, hint, action, path = $bindable(""), onpath, oncancel }: Props = $props();

function give(event?: SubmitEvent): void {
  event?.preventDefault();
  const typed = path.trim();
  if (typed) void onpath(typed);
}
</script>

<Dialog {title} {oncancel}>
  <form onsubmit={give}>
    <label>
      {label}
      <input
        class="mt-1 w-full rounded-ui border border-transparent bg-field px-2 py-1 font-mono text-mono text-normal outline-none focus:border-accent"
        spellcheck="false"
        bind:value={path}
      />
    </label>
  </form>
  {#if hint}<p class="mt-1.5 mb-0 text-muted">{hint}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={oncancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" onclick={give}>{action}</DialogButton>
  {/snippet}
</Dialog>
