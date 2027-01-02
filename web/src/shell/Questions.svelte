<script lang="ts">
/** The dialogs the open map asks with (see `Question`). */
import { Confirm, Dialog, DialogButton, PathDialog, t } from "../controls/index.ts";
import type { Session } from "./session.svelte.ts";

let { session }: { session: Session } = $props();

/** The path typed last, which is there still when the user is asked again. */
let path = $state("");

const close = () => (session.question = null);
</script>

{#if session.question?.about === "unsaved"}
  {@const { text, canSave, keeps, answer } = session.question}
  {@const isCampaign = session.at === "campaign"}
  <Dialog title={t("dialog.unsaved.title")} oncancel={() => answer("cancel")}>
    <p class="m-0">
      {isCampaign
        ? t("dialog.unsaved.campaignText", { question: text })
        : t("dialog.unsaved.text", { question: text })}
    </p>
    {#snippet actions()}
      {#if canSave}
        <DialogButton look="primary" onclick={() => answer("save")}>{t("dialog.unsaved.save")}</DialogButton>
      {/if}
      <DialogButton look={canSave ? "plain" : "danger"} onclick={() => answer("discard")}>
        {keeps ? t("dialog.unsaved.keep") : t("dialog.unsaved.discard")}
      </DialogButton>
    {/snippet}
  </Dialog>
{:else if session.question?.about === "changedOnDisk"}
  {@const info = session.map?.info}
  {@const answer = (go: () => unknown) => () => {
    close();
    void go();
  }}
  <Dialog title={t("dialog.changedOnDisk.title")} oncancel={close}>
    <p class="m-0">{session.question.text}</p>
    {#snippet actions()}
      <DialogButton look="primary" onclick={answer(() => session.reload())}>
        {t("dialog.changedOnDisk.reload")}
      </DialogButton>
      <!-- The core makes no other one of a campaign then, nor of a map in it. -->
      {#if info && !info.isCampaign && info.campaign === null}
        <DialogButton onclick={answer(() => session.saveAs())}>{t("command.saveAs")}</DialogButton>
      {/if}
    {/snippet}
  </Dialog>
{:else if session.question?.about === "reload"}
  <Confirm
    title={t("dialog.reload.title")}
    action={t("dialog.reload.reload")}
    danger={false}
    onconfirm={() => {
      close();
      return session.reloadAnyway();
    }}
    oncancel={close}
  >
    <p class="m-0">{t("dialog.reload.text")}</p>
    {#if session.map?.state.dirty}
      <p class="mt-2 mb-0 flex items-center gap-1.5 text-changed">
        <span class="size-1.5 shrink-0 rounded-full bg-changed"></span>
        {t("dialog.reload.unsaved")}
      </p>
    {/if}
  </Confirm>
{:else if session.question?.about === "path"}
  <PathDialog
    title={t("dialog.path.title")}
    label={t("dialog.path.label")}
    action={t("dialog.path.open")}
    bind:path
    onpath={(typed) => {
      close();
      return session.open(typed);
    }}
    oncancel={close}
  />
{:else if session.question?.about === "saveAs"}
  <PathDialog
    title={t("dialog.path.saveTitle")}
    label={t("dialog.path.saveLabel")}
    action={t("dialog.path.save")}
    bind:path
    onpath={(typed) => {
      close();
      return session.saveAs(typed);
    }}
    oncancel={close}
  />
{:else if session.question?.about === "newCampaign"}
  <PathDialog
    title={t("dialog.path.campaignTitle")}
    label={t("dialog.path.campaignLabel")}
    action={t("dialog.path.make")}
    bind:path
    onpath={(typed) => {
      close();
      return session.newCampaign(typed);
    }}
    oncancel={close}
  />
{/if}
