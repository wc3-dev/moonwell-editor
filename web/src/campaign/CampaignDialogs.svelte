<script lang="ts">
/** What the Campaign Editor asks the user now (see `Question`). */
import { Confirm, Dialog, PathDialog, t, tCount } from "../controls/index.ts";
import type { CampaignEditor } from "./editor.svelte.ts";

let { editor }: { editor: CampaignEditor } = $props();

const { here } = $derived(editor);
const { question } = $derived(here);

const close = () => (here.question = null);
</script>

{#if question?.about === "path"}
  {@const { title, action, answer } = question}
  <PathDialog {title} {action} label={t("imports.path")} onpath={answer} oncancel={() => answer(null)} />
{:else if question?.about === "remove"}
  {@const { map, buttons } = question}
  <Confirm
    title={t("imports.remove.title", { name: map })}
    action={t("imports.remove")}
    onconfirm={() => editor.removeMap(map)}
    oncancel={close}
  >
    <p class="m-0">{tCount("campaign.removeUsed", buttons)}</p>
  </Confirm>
{:else if question?.about === "left"}
  <Dialog title={t("campaign.notAdded")} oncancel={close} leave={t("dialog.close")}>
    <p class="m-0">{tCount("imports.left", question.left.length)}</p>
    <ul class="m-0 mt-2 max-h-60 list-none overflow-auto rounded-ui bg-field px-2 py-1">
      {#each question.left as { path, reason }}
        <li class="font-mono text-mono break-all text-normal">
          {path}
          <span class="font-sans text-warning"> · {reason}</span>
        </li>
      {/each}
    </ul>
  </Dialog>
{/if}
