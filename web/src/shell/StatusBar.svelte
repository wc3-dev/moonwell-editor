<script lang="ts">
/** The bottom line: whether the map has edits that are not saved, a short message, the map's problems, the game's data. */
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import X from "@lucide/svelte/icons/x";
import { t, tCount } from "../controls/index.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const map = $derived(shell.map);
const problems = $derived(map?.info.problems ?? []);
const folder = $derived(shell.game.state?.folder ?? "");
const folderName = $derived(folder.split(/[\\/]/).filter(Boolean).at(-1) ?? "");

// The problems of a map show when it opens, until the user closes them.
let closed = $state.raw<unknown>(null);
const showsProblems = $derived(problems.length > 0 && closed !== map?.info);
</script>

<footer class="relative flex min-w-0 items-center gap-4 px-2 text-muted">
  {#if shell.problem}
    <span class="shrink-0 text-warning" role="alert">{shell.problem}</span>
  {/if}
  {#if map}
    <span class="shrink-0 {map.state.dirty ? 'text-changed' : ''}">
      {map.state.dirty ? t("status.unsaved") : t("status.saved")}
    </span>
  {/if}
  <span
    class="min-w-0 truncate {shell.notice?.warn ? 'text-warning' : 'text-accent-text'}"
    title={shell.notice ? [shell.notice.text, shell.notice.more].filter(Boolean).join("\n") : undefined}
    role="status"
  >
    {shell.notice?.text ?? ""}
  </span>
  {#if problems.length > 0}
    <button
      type="button"
      class="flex shrink-0 items-center gap-1 text-warning hover:underline"
      aria-expanded={showsProblems}
      onclick={() => (closed = showsProblems ? map?.info : null)}
    >
      <TriangleAlert size={13} />
      {tCount("status.problems", problems.length)}
    </button>
  {/if}
  <span class="ml-auto shrink-0" title={folder}>
    {#if shell.game.view === "loading"}
      {t("status.gameLoading", { folder: folderName })}
    {:else if shell.game.view === "ready"}
      {t("status.gameReady", { folder: folderName })}
    {:else if shell.game.view === "failed"}
      <span class="text-warning">{t("status.gameFailed")}</span>
    {:else if shell.game.view === "missing"}
      {t("status.gameMissing")}
    {/if}
  </span>

  {#if showsProblems}
    <div
      class="absolute bottom-[26px] left-1 z-10 w-[560px] max-w-[calc(100%-24px)] rounded-ui border border-line bg-panel p-3 text-soft"
      role="region"
      aria-label={t("status.problemsTitle")}
    >
      <div class="mb-2 flex items-center">
        <span class="font-semibold text-normal">{t("status.problemsTitle")}</span>
        <button
          type="button"
          class="ml-auto text-muted hover:text-normal"
          aria-label={t("dialog.close")}
          onclick={() => (closed = map?.info)}
        >
          <X size={14} />
        </button>
      </div>
      <ul class="m-0 flex list-disc flex-col gap-1 pl-5">
        {#each problems as problem, index (index)}<li>{problem}</li>{/each}
      </ul>
    </div>
  {/if}
</footer>
