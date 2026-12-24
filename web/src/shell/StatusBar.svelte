<script lang="ts">
/**
 * The bottom line: whether the map has edits that are not saved, a short message, the map's problems, and the game's data
 * with the tables the map reads. In the middle a mark while something loads (mdlsvensson, 2026-10-28).
 */
import LoaderCircle from "@lucide/svelte/icons/loader-circle";
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import X from "@lucide/svelte/icons/x";
import { onWaiting } from "../bridge/index.ts";
import { dialogOpen, t, tCount } from "../controls/index.ts";
import { placeOf, tablesOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const map = $derived(shell.map);
const unsaved = $derived.by(() => {
  const what = shell.changed;
  if (!what) return t("status.unsaved");
  return t("status.changed", { what: what.charAt(0).toUpperCase() + what.slice(1) });
});
const problems = $derived(map?.info.problems ?? []);
const folder = $derived(shell.game.state?.folder ?? "");
const folderName = $derived(placeOf(folder).name);

// The values come from the tables of the map's data set, as World Editor's do (mdlsvensson, 2026-10-27).
const options = $derived(map?.info.options ?? null);
const tables = $derived(
  !options || options.values === "base" ? t("status.tables.base") : options.values,
);
const gameTitle = $derived.by(() => {
  if (shell.game.view !== "ready") return folder;
  const read = options
    ? t("status.gameTables", {
        dataSet: options.dataSet,
        dataVersion: options.dataVersion,
        values: tablesOf(options.values),
        objects: tablesOf(options.objects),
      })
    : t("status.gameTablesUnknown");
  return `${folder}\n${read}`;
});

// The core works on something for more than a moment, so what is quick does not make the mark flash. While one of its
// dialogs waits for the user, the window has not got the focus.
let waiting = $state(false);
let working = $state(false);
$effect(() => onWaiting((now) => (waiting = now)));
$effect(() => {
  working = false;
  if (!waiting) return;
  const since = performance.now();
  const timer = setInterval(() => {
    working = performance.now() - since > 150 && document.hasFocus();
  }, 50);
  return () => clearInterval(timer);
});
const loading = $derived.by(() => {
  if (!shell.game.state || shell.game.view === "loading") return t("status.loadingGame");
  if (shell.session.saving) return t("status.saving");
  return working ? t("status.loading") : "";
});

const keys = $derived({ undo: shell.keyOf("undo"), redo: shell.keyOf("redo") });

// The problems of a map show when it opens, until the user closes them.
let closed = $state.raw<unknown>(null);
const showsProblems = $derived(problems.length > 0 && closed !== map?.info);

const close = () => (closed = map?.info);
function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Escape" && !event.defaultPrevented && !dialogOpen()) close();
}
</script>

<svelte:window {onkeydown} />

<footer class="relative flex min-w-0 items-center gap-4 px-2 text-muted">
  {#if shell.problem}
    <span class="shrink-0 text-warning" role="alert">{shell.problem}</span>
  {/if}
  {#if map}
    <span class="shrink-0 {map.state.dirty ? 'text-changed' : ''}">
      {map.state.dirty ? unsaved : t("status.saved")}
    </span>
  {/if}
  <span class="flex min-w-0">
    <span
      class="truncate {shell.notice?.warn ? 'text-warning' : 'text-accent-text'}"
      title={shell.notice ? [shell.notice.text, shell.notice.more].filter(Boolean).join("\n") : undefined}
      role="status"
    >
      {shell.notice?.text ?? ""}
    </span>
    {#if map && !shell.notice && keys.undo && keys.redo}{t("status.undoRedo", keys)}{/if}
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
  <span class="ml-auto shrink-0" title={gameTitle}>
    {#if shell.game.view === "loading"}
      {t("status.gameLoading", { folder: folderName })}
    {:else if shell.game.view === "ready"}
      {t("status.gameReady", { folder: folderName, tables })}
    {:else if shell.game.view === "failed"}
      <span class="text-warning">{t("status.gameFailed")}</span>
    {:else if shell.game.view === "missing"}
      {t("status.gameMissing")}
    {/if}
  </span>

  {#if loading}
    <span
      class="pointer-events-none absolute left-1/2 flex -translate-x-1/2 items-center gap-1.5 bg-gutter px-2 text-normal"
    >
      <LoaderCircle size={13} class="animate-spin text-accent-text" />
      {loading}
    </span>
  {/if}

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
          onclick={close}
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
