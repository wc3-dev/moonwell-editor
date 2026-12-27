<script lang="ts">
/** The dialogs that the files' page asks with, and what it has to say of a move or an import (see `Question`). */
import { Confirm, Dialog, DialogButton, PathDialog, t, tCount } from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import type { Question } from "./questions.svelte.ts";
import { fileOf } from "./table.ts";
import UseList from "./UseList.svelte";

let { editor, question }: { editor: FilesEditor; question: Question } = $props();

const close = $derived(editor.questions.close);
</script>

{#snippet paths(list: readonly { path: string; note?: string }[])}
  <ul class="m-0 mt-2 max-h-60 list-none overflow-auto rounded-ui bg-field px-2 py-1">
    {#each list as { path, note }}
      <li class="font-mono text-mono break-all text-normal">
        {path}
        {#if note}<span class="font-sans text-warning"> · {note}</span>{/if}
      </li>
    {/each}
  </ul>
{/snippet}

{#if question.about === "path"}
  <PathDialog
    title={question.title}
    label={t("imports.path")}
    hint={question.hint}
    action={question.action}
    onpath={question.answer}
    oncancel={close}
  />
{:else if question.about === "taken"}
  {@const { answer } = question}
  <Dialog title={t("imports.taken.title")} oncancel={close}>
    <p class="m-0">{tCount("imports.taken", question.paths.length)}</p>
    {@render paths(question.paths.map((path) => ({ path })))}
    {#snippet actions()}
      <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
      <DialogButton onclick={() => answer(false)}>{t("imports.taken.keep")}</DialogButton>
      <DialogButton look="primary" onclick={() => answer(true)}>{t("imports.taken.replace")}</DialogButton>
    {/snippet}
  </Dialog>
{:else if question.about === "remove"}
  {@const { files, uses } = question}
  <Confirm
    title={files.length === 1
      ? t("imports.remove.title", { name: fileOf(files[0]?.path ?? "") })
      : tCount("imports.removeSeveral", files.length)}
    action={t("imports.remove")}
    onconfirm={() => {
      // The question takes its files with it.
      void editor.remove(files);
      close();
    }}
    oncancel={close}
  >
    <p class="m-0">{uses.length > 0 ? tCount("imports.remove.used", uses.length) : t("imports.remove.unused")}</p>
    {#if uses.length > 0}
      <div class="mt-2 max-h-60 overflow-auto"><UseList {editor} {uses} links={false} /></div>
    {/if}
  </Confirm>
{:else if question.about === "left"}
  <Dialog title={question.title} oncancel={close}>
    <p class="m-0">{tCount("imports.left", question.left.length)}</p>
    {@render paths(question.left.map(({ path, reason }) => ({ path, note: reason })))}
    {#snippet actions()}
      <DialogButton look="primary" onclick={close}>{t("dialog.close")}</DialogButton>
    {/snippet}
  </Dialog>
{:else}
  <Dialog title={t("imports.behind.title")} oncancel={close}>
    <p class="m-0">{t("imports.behind.text")}</p>
    <div class="mt-2 max-h-60 overflow-auto"><UseList {editor} uses={question.uses} links={false} /></div>
    {#snippet actions()}
      <DialogButton look="primary" onclick={close}>{t("dialog.close")}</DialogButton>
    {/snippet}
  </Dialog>
{/if}
