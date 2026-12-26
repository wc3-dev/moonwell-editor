<script lang="ts">
/** The dialogs the open map asks with (see `Question`). */
import { Dialog, DialogButton, t } from "../controls/index.ts";
import type { Session } from "./session.svelte.ts";

let { session }: { session: Session } = $props();

let path = $state("");

const close = () => (session.question = null);

function give(event?: SubmitEvent): void {
  event?.preventDefault();
  const typed = path.trim();
  if (typed === "") return;
  const saves = session.question?.about === "saveAs";
  close();
  void (saves ? session.saveAs(typed) : session.open(typed));
}
</script>

{#if session.question?.about === "unsaved"}
  {@const { text, canSave, answer } = session.question}
  <Dialog title={t("dialog.unsaved.title")} oncancel={() => answer("cancel")}>
    <p class="m-0">{t("dialog.unsaved.text", { question: text })}</p>
    {#snippet actions()}
      <DialogButton onclick={() => answer("cancel")}>{t("dialog.cancel")}</DialogButton>
      <DialogButton look={canSave ? "plain" : "danger"} onclick={() => answer("discard")}>
        {t("dialog.unsaved.discard")}
      </DialogButton>
      {#if canSave}
        <DialogButton look="primary" onclick={() => answer("save")}>{t("dialog.unsaved.save")}</DialogButton>
      {/if}
    {/snippet}
  </Dialog>
{:else if session.question?.about === "changedOnDisk"}
  <Dialog title={t("dialog.changedOnDisk.title")} oncancel={close}>
    <p class="m-0">{session.question.text}</p>
    {#snippet actions()}
      <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
      <DialogButton
        look="primary"
        onclick={() => {
          close();
          void session.reload();
        }}
      >
        {t("dialog.changedOnDisk.reload")}
      </DialogButton>
    {/snippet}
  </Dialog>
{:else if session.question?.about === "reload"}
  <Dialog title={t("dialog.reload.title")} oncancel={close}>
    <p class="m-0">{t("dialog.reload.text")}</p>
    {#if session.map?.state.dirty}
      <p class="mt-2 mb-0 flex items-center gap-1.5 text-changed">
        <span class="size-1.5 shrink-0 rounded-full bg-changed"></span>
        {t("dialog.reload.unsaved")}
      </p>
    {/if}
    {#snippet actions()}
      <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
      <DialogButton
        look="primary"
        onclick={() => {
          close();
          void session.reloadAnyway();
        }}
      >
        {t("dialog.reload.reload")}
      </DialogButton>
    {/snippet}
  </Dialog>
{:else if session.question?.about === "path" || session.question?.about === "saveAs"}
  {@const saves = session.question.about === "saveAs"}
  <Dialog title={saves ? t("dialog.path.saveTitle") : t("dialog.path.title")} oncancel={close}>
    <form onsubmit={give}>
      <label>
        {saves ? t("dialog.path.saveLabel") : t("dialog.path.label")}
        <input
          class="mt-1 w-full rounded-ui border border-transparent bg-field px-2 py-1 font-mono text-mono text-normal outline-none focus:border-accent"
          spellcheck="false"
          bind:value={path}
        />
      </label>
    </form>
    {#snippet actions()}
      <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
      <DialogButton look="primary" onclick={give}>
        {saves ? t("dialog.path.save") : t("dialog.path.open")}
      </DialogButton>
    {/snippet}
  </Dialog>
{/if}
