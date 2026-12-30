<script lang="ts">
/** The places that name files. A click goes to one, where a page shows it. */
import type { FileUse, FileUser } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";

type Props = {
  editor: Pick<FilesEditor, "wayTo">;
  uses: readonly FileUse[];
  /** Whether a click goes there. */
  links?: boolean;
};

let { editor, uses, links = true }: Props = $props();

const users: Record<FileUser, string> = {
  object: t("imports.user.object"),
  trigger: t("imports.user.trigger"),
  variable: t("imports.user.variable"),
  script: t("imports.user.script"),
  sound: t("imports.user.sound"),
  light: t("imports.user.light"),
  screen: t("imports.user.screen"),
  file: t("imports.user.file"),
};

const typeOf = ({ user, kind }: FileUse) => (kind ? kindLooks[kind].name : users[user]);
const look =
  "mb-0.5 flex w-full items-center gap-2 rounded-ui border border-transparent bg-raised px-1.5 py-px text-left";
</script>

{#snippet inside(use: FileUse)}
  <span class="truncate {use.kind ? kindLooks[use.kind].color : 'text-normal'}">{use.name || typeOf(use)}</span>
  <span class="ml-auto min-w-0 shrink-[2] truncate text-small text-faint">{use.field || (use.name ? typeOf(use) : "")}</span>
{/snippet}

{#each uses as use}
  {@const way = links ? editor.wayTo(use) : null}
  {@const title = [typeOf(use), use.name, use.field].filter(Boolean).join(" · ")}
  {#if way}
    <button type="button" class="{look} hover:border-accent" {title} onclick={way}>{@render inside(use)}</button>
  {:else}
    <div class={look} {title}>{@render inside(use)}</div>
  {/if}
{/each}
